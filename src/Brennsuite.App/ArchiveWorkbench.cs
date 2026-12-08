using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Brennsuite.Core;
using Microsoft.Win32;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private readonly ExistingDiscService _existingDiscs = new();
    private readonly NativeBurnerService _nativeBurner = new();
    private readonly ObservableCollection<DiscArtifactInfo> _archiveItems = [];
    private readonly ListBox _archiveList = new();
    private readonly StackPanel _archiveDetails = new();
    private readonly WrapPanel _archiveTools = new();
    private readonly TextBox _archiveLog = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ProgressBar _archiveProgress = new() { Minimum = 0, Maximum = 100, Height = 8 };
    private readonly TextBlock _archiveStatus = new() { Text = "Vorhandene Disc-Dateien wiederverwenden – ohne erneute Filmkodierung.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 12) };
    private readonly Button _archiveBurn = new() { Content = "Ausgewähltes ISO brennen…", IsEnabled = false }, _archiveCreateIso = new() { Content = "Disc-Ordner → ISO…", IsEnabled = false }, _archiveCancel = new() { Content = "Abbrechen", IsEnabled = false };
    private readonly BoundedJobLog _boundedArchiveLog = new();
    private List<BurnerInfo> _burners = [];
    private string _archiveRecorderId = "";
    private int _archiveSpeed;
    private CancellationTokenSource? _archiveJob;

    private UIElement BuildArchive()
    {
        var grid = Columns(1.1, 1.2); grid.Margin = new Thickness(20);
        var left = new DockPanel { Margin = new Thickness(0, 0, 20, 0) }; grid.Children.Add(left);
        var introduction = new StackPanel(); introduction.Children.Add(Heading("Dein Disc-Archiv", "ISO-Abbilder und fertige DVD-/Blu-ray-Ordner an einem Ort. Originaldateien bleiben an ihrem Speicherort."));
        _archiveTools.Children.Add(Btn("+ ISO importieren…", ImportArchiveIso)); _archiveTools.Children.Add(Btn("+ Disc-Ordner…", ImportArchiveFolder));
        _archiveTools.Children.Add(Btn("Eintrag entfernen", RemoveArchiveEntry)); _archiveTools.Children.Add(Btn("Aktualisieren", async () => { await LoadArchive(); await RefreshBurners(); })); introduction.Children.Add(_archiveTools);
        DockPanel.SetDock(introduction, Dock.Top); left.Children.Add(introduction); _archiveList.ItemsSource = _archiveItems; _archiveList.SelectionChanged += (_, _) => ArchiveProperties(); left.Children.Add(_archiveList);
        var right = new DockPanel(); Grid.SetColumn(right, 1); grid.Children.Add(right);
        var top = new StackPanel(); top.Children.Add(new ScrollViewer { Content = _archiveDetails, MaxHeight = 370, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var actions = new WrapPanel(); _archiveCreateIso.Click += async (_, _) => await CreateArchiveIso(); _archiveBurn.Click += async (_, _) => await BurnArchiveIso(); _archiveCancel.Click += (_, _) => { _archiveJob?.Cancel(); _archiveStatus.Text = "Abbruch angefordert – Windows beendet den Vorgang kontrolliert…"; };
        actions.Children.Add(_archiveCreateIso); actions.Children.Add(_archiveBurn); actions.Children.Add(_archiveCancel); top.Children.Add(actions); top.Children.Add(_archiveProgress); top.Children.Add(_archiveStatus);
        DockPanel.SetDock(top, Dock.Top); right.Children.Add(top); right.Children.Add(_archiveLog); ArchiveProperties(); return grid;
    }

    private async Task LoadArchive()
    {
        var selected = (_archiveList.SelectedItem as DiscArtifactInfo)?.Path;
        try
        {
            var items = await DiscLibraryStore.LoadAsync(); _archiveItems.Clear();
            foreach (var item in items.OrderByDescending(item => item.ModifiedUtc)) _archiveItems.Add(item);
            _archiveList.SelectedItem = _archiveItems.FirstOrDefault(item => item.Path.Equals(selected, StringComparison.OrdinalIgnoreCase)) ?? _archiveItems.FirstOrDefault();
            ArchiveProperties();
        }
        catch (Exception ex) { _archiveStatus.Text = "Archiv konnte nicht geladen werden: " + ex.Message; }
    }

    private async Task RefreshBurners()
    {
        if (_archiveJob != null) return;
        try
        {
            _burners = await _nativeBurner.GetBurnersAsync();
            if (!_burners.Any(burner => burner.Id == _archiveRecorderId)) _archiveRecorderId = _burners.FirstOrDefault()?.Id ?? "";
            ArchiveProperties();
        }
        catch (Exception ex) { _archiveStatus.Text = "Brenner konnten nicht abgefragt werden: " + ex.Message; _burners = []; ArchiveProperties(); }
    }

    private static bool ArtifactExists(DiscArtifactInfo artifact) => artifact.Kind == "ISO" ? File.Exists(artifact.Path) : Directory.Exists(artifact.Path);

    private void ArchiveProperties()
    {
        _archiveDetails.Children.Clear(); var panel = _archiveDetails; var artifact = _archiveList.SelectedItem as DiscArtifactInfo;
        panel.Children.Add(Heading("Disc-Datei & Brenner"));
        if (artifact != null)
        {
            Note(panel, artifact.Name + " · " + artifact.Kind + $"\n{artifact.SizeBytes / 1e9:0.00} GB · geändert {artifact.ModifiedUtc.ToLocalTime():dd.MM.yyyy HH:mm}");
            var path = new TextBox { Text = artifact.Path, IsReadOnly = true, TextWrapping = TextWrapping.Wrap }; panel.Children.Add(path);
            if(artifact.Kind=="ISO"&&File.Exists(artifact.Path+".dvd-master.json"))Note(panel,DvdSafetyPolicy.DualLayerNotice+" Der Wechselbereich wird auch bei ‚Keine Datenprüfung‘ gelesen.");
            if (!ArtifactExists(artifact)) panel.Children.Add(new TextBlock { Text = "Datei/Ordner nicht mehr vorhanden. Laufwerk verbinden oder den Eintrag mit dem richtigen Pfad erneut importieren.", Foreground = B("#F5C66C"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            panel.Children.Add(Btn("Speicherort öffnen", () => OpenArtifactFolder(artifact)));
        }
        else Note(panel, "Ein ISO-Abbild oder einen fertigen VIDEO_TS-/BDMV-Ordner importieren und links auswählen.");
        Choice(panel, "Brenner", _burners.Select(burner => new Option(burner.DisplayName, burner.Id)), _archiveRecorderId, value => { _archiveRecorderId = (string)value; _archiveSpeed = 0; ArchiveProperties(); });
        var selected = _burners.FirstOrDefault(burner => burner.Id == _archiveRecorderId);
        if (selected == null) Note(panel, "Kein Windows-Brenner gefunden. ISO-Dateien und Disc-Ordner lassen sich weiterhin archivieren und in ISO umwandeln.");
        else
        {
            if(!selected.MediaStateKnown)Note(panel,"Das Laufwerk ist noch nicht bereit. Beim Brennstart wird es erneut geprüft.");
            else if(!selected.MediaPresent)Note(panel,"Kein Rohling eingelegt. Beim Brennstart öffnet sich die Schublade zum Einlegen.");
            else Note(panel, $"Medium: {selected.MediaName} · {(selected.IsBlank ? "leer" : "nicht leer / kein beschreibbares Medium")} · frei {selected.FreeBytes / 1e9:0.00} GB");
            Choice(panel, "Geschwindigkeit", new[] { new Option("Automatisch (DVD-DL: niedrigste unterstützte Rate)", 0) }.Concat(selected.Speeds.Distinct().OrderBy(speed => speed).Select(speed => new Option($"{speed * 2048d / 1e6:0.0} MB/s", speed))), _archiveSpeed, value => _archiveSpeed = (int)value);
        }
        BurnVerificationChoice(panel);
        Note(panel, "Brennen startet erst nach deiner ausdrücklichen Bestätigung. DVD-DL wird immer vollständig mit dem ISO verglichen. Das Abschließen der Disc wird bei einem Abbruchwunsch zuerst beendet.");
        _archiveBurn.IsEnabled = !_busy && artifact is { Kind: "ISO" } && ArtifactExists(artifact) && selected != null;
        _archiveCreateIso.IsEnabled = !_busy && artifact != null && artifact.Kind != "ISO" && ArtifactExists(artifact);
    }

    private void OpenArtifactFolder(DiscArtifactInfo artifact)
    {
        if (!ArtifactExists(artifact)) { MessageBox.Show(this, "Der gespeicherte Pfad ist nicht mehr erreichbar:\n" + artifact.Path, "Speicherort fehlt"); return; }
        var path = artifact.Kind == "ISO" ? Path.GetDirectoryName(artifact.Path)! : artifact.Path;
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private async Task ImportArchiveIso()
    {
        if (_busy || _exportPreparing) return;
        var dialog = new OpenFileDialog { Filter = "Disc-Abbilder (*.iso)|*.iso", Multiselect = true };
        if (dialog.ShowDialog(this) != true) return;
        foreach (var path in dialog.FileNames) await AddArchivePath(path);
    }
    private async Task ImportArchiveFolder()
    {
        if (_busy || _exportPreparing) return;
        var dialog = new OpenFolderDialog { Title = "Fertigen Disc-Ordner mit VIDEO_TS oder BDMV wählen" };
        if (dialog.ShowDialog(this) == true) await AddArchivePath(dialog.FolderName);
    }
    private async Task AddArchivePath(string path)
    {
        if (_busy || _exportPreparing) return;
        await RunArchiveJob("Disc-Datei prüfen und aufnehmen", async (_, token) =>
        {
            var artifact = await _existingDiscs.InspectAsync(path, token);
            var entries = await DiscLibraryStore.LoadAsync(); entries.RemoveAll(item => item.Path.Equals(artifact.Path, StringComparison.OrdinalIgnoreCase)); entries.Add(artifact); await DiscLibraryStore.SaveAsync(entries);
            await LoadArchive(); _archiveList.SelectedItem = _archiveItems.FirstOrDefault(item => item.Path == artifact.Path);
        });
    }
    private async Task RemoveArchiveEntry()
    {
        if (_busy || _exportPreparing || _archiveList.SelectedItem is not DiscArtifactInfo artifact) return;
        if (MessageBox.Show(this, $"„{artifact.Name}“ aus der Bibliothek entfernen? Die Originaldatei bzw. der Disc-Ordner bleibt erhalten.", "Archiveintrag entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { var entries = await DiscLibraryStore.LoadAsync(); entries.RemoveAll(item => item.Path.Equals(artifact.Path, StringComparison.OrdinalIgnoreCase)); await DiscLibraryStore.SaveAsync(entries); await LoadArchive(); }
        catch (Exception ex) { Error(ex); }
    }

    private async Task CreateArchiveIso()
    {
        if (_busy || _exportPreparing || _archiveList.SelectedItem is not DiscArtifactInfo artifact || artifact.Kind == "ISO") return;
        var dialog = new SaveFileDialog { Title = "ISO aus vorhandenem Disc-Ordner erstellen", Filter = "ISO-Abbild|*.iso", DefaultExt = ".iso", AddExtension = true, FileName = SafeName(artifact.Name) + ".iso", InitialDirectory = _userSettings.DefaultOutputFolder, OverwritePrompt = false };
        if (dialog.ShowDialog(this) != true) return;
        if (File.Exists(dialog.FileName)) { MessageBox.Show(this, "Die Zieldatei existiert bereits. Bitte einen anderen Namen wählen. Vorhandene ISO-Dateien werden bei dieser Archivfunktion nicht ersetzt.", "ISO-Datei vorhanden"); return; }
        await RunArchiveJob("Disc-Ordner in ISO umwandeln", async (progress, token) => { await _existingDiscs.CreateIsoAsync(artifact.Path, dialog.FileName, progress, token); await LoadArchive(); _archiveList.SelectedItem = _archiveItems.FirstOrDefault(item => item.Path.Equals(dialog.FileName, StringComparison.OrdinalIgnoreCase)); });
    }

    private async Task BurnArchiveIso()
    {
        if (_busy || _exportPreparing || _archiveList.SelectedItem is not DiscArtifactInfo { Kind: "ISO" } artifact) return;
        var burner = _burners.FirstOrDefault(item => item.Id == _archiveRecorderId); if (burner == null) return;
        var verification = artifact.SizeBytes>DvdSafetyPolicy.SingleLayerLimit&&File.Exists(artifact.Path+".dvd-master.json")?BurnVerificationMode.Full:_output.Verification; var speed = _archiveSpeed;
        if (MessageBox.Show(this, $"ISO jetzt auf den eingelegten Rohling schreiben?\n\n{artifact.Name}\n{artifact.Path}\n\nBrenner: {burner.DisplayName}\nPrüfung: {BurnVerification.Label(verification)}\n\nDie Filme werden dabei nicht neu gerendert.", "Brennvorgang ausdrücklich starten", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        BurnResult? result=null;
        await RunArchiveJob("Vorhandenes ISO brennen · " + BurnVerification.Label(verification), async (progress, token) => { result=await _nativeBurner.BurnIsoAsync(artifact.Path, burner.Id, progress, token, verification, speed,RequestBurnMediaAsync); });
        if(result!=null)
        {
            _archiveStatus.Text=result.Message;
            if(result.CompletionWarning.Length>0)MessageBox.Show(this,result.Message,"FilmDisk – Schublade prüfen",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }

    private async Task RunArchiveJob(string title, Func<IProgress<JobProgress>, CancellationToken, Task> work)
    {
        if (_busy || _exportPreparing || _scans > 0) return;
        _busy = true; _archiveJob = new CancellationTokenSource(); _archiveTools.IsEnabled = false; _archiveDetails.IsEnabled = false; _archiveList.IsEnabled = false; _archiveBurn.IsEnabled = false; _archiveCreateIso.IsEnabled = false; _archiveCancel.IsEnabled = true;
        _projectToolbar.IsEnabled = false; _export.IsEnabled = false; StopChapterPlayback(); StopPlayback(); foreach (TabItem tab in _tabs.Items) if (!Equals(tab.Tag, WorkspacePage.Archive)) tab.IsEnabled = false;
        _archiveProgress.IsIndeterminate = false; _archiveProgress.Value = 0; _boundedArchiveLog.Clear(); _archiveLog.Clear(); _archiveStatus.Text = title;
        try
        {
            using var progress = new ThrottledJobProgress(Dispatcher, (latest, entries) =>
            {
                if (latest != null) { ApplyArchiveProgress(latest); }
                foreach (var entry in entries) _boundedArchiveLog.Append($"{DateTime.Now:HH:mm:ss}  {entry.Message}");
                _archiveLog.Text = _boundedArchiveLog.ToString(); _archiveLog.ScrollToEnd();
            });
            await work(progress, _archiveJob.Token); progress.Flush(); _archiveProgress.Value = 100; _archiveStatus.Text = title + " – abgeschlossen.";
        }
        catch (OperationCanceledException) { _archiveStatus.Text = title.StartsWith("Vorhandenes ISO brennen")?"Brennen oder Prüfung abgebrochen. Die Disc kann bereits beschrieben oder abgeschlossen sein; sie ist nicht zur Verwendung freigegeben.":"Vorgang abgebrochen. Vorhandene Originaldateien bleiben erhalten."; }
        catch (Exception ex) { _archiveStatus.Text = ex.Message; _boundedArchiveLog.Append("FEHLER: " + ex.Message); _archiveLog.Text = _boundedArchiveLog.ToString(); Error(ex); }
        finally
        {
            _archiveProgress.IsIndeterminate = false;
            _archiveJob.Dispose(); _archiveJob = null; _busy = false; _archiveTools.IsEnabled = true; _archiveDetails.IsEnabled = true; _archiveList.IsEnabled = true; _archiveCancel.IsEnabled = false;
            _projectToolbar.IsEnabled = true; _export.IsEnabled = true; foreach (TabItem tab in _tabs.Items) tab.IsEnabled = true; ArchiveProperties();
        }
    }

    private void ApplyArchiveProgress(JobProgress latest)
    {
        _archiveProgress.IsIndeterminate = latest.Indeterminate; _archiveProgress.Value = Math.Clamp(latest.Percent, 0, 100); _archiveStatus.Text = latest.Message;
    }
}
