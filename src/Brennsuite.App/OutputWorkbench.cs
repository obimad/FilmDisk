using System.IO;
using System.Windows;
using System.Windows.Controls;
using Brennsuite.Core;
using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private readonly UserSettings _userSettings = UserSettingsStore.Load();
    private readonly BoundedJobLog _boundedOutputLog = new();
    private readonly TextBlock _actualEncoding = new() { Text = "Die Engine wird beim Start gewählt.", TextTrimming = TextTrimming.CharacterEllipsis, Foreground = B("#A9C0D1"), Margin = new Thickness(0, 0, 0, 12) };
    private readonly Dictionary<string, string> _actualEncoderByFilm = new(StringComparer.OrdinalIgnoreCase);
    private bool _advancedEngine;
    private string? _lastHardwareDiagnostic;
    private bool _advancedOutputExpanded;
    private TextBox? _outputPathInput;

    private bool ApplyLoadedRenderEnginePreference()
    {
        if (_project.RenderEngine != RenderEngine.Nvidia) return false;
        _project.RenderEngine = RenderEngine.Automatic; _advancedEngine = false; Dirty(); OutputProperties(); UpdateHardwareText();
        _status.Text = "Render-Engine auf Automatisch umgestellt. Die frühere NVIDIA-Vorgabe wurde entsprechend der neuen Automatik-Einstellung ersetzt; bitte Projekt speichern.";
        return true;
    }

    private void ApplyDefaultFolders()
    {
        _output.Verification = Enum.IsDefined(_userSettings.BurnVerification) ? _userSettings.BurnVerification : BurnVerificationMode.Quick;
        if (string.IsNullOrWhiteSpace(_project.OutputFolder)) _project.OutputFolder = _userSettings.DefaultOutputFolder;
        if (string.IsNullOrWhiteSpace(_project.WorkFolder)) _project.WorkFolder = _userSettings.DefaultWorkFolder;
        _output.WorkDirectory = _project.WorkFolder;
        if (string.IsNullOrWhiteSpace(_output.Path)) _output.Path = Path.Combine(_project.OutputFolder, SafeName(_project.Name) + ".iso");
    }

    private void RememberFolders()
    {
        _userSettings.DefaultOutputFolder = _project.OutputFolder; _userSettings.DefaultWorkFolder = _project.WorkFolder;
        try { UserSettingsStore.Save(_userSettings); } catch (Exception ex) { _status.Text = "Ordner im Projekt gesetzt; Vorgaben konnten nicht gespeichert werden: " + ex.Message; }
    }

    private void FolderField(StackPanel panel, string caption, bool work)
    {
        CompactLabel(panel, caption);
        var row = FieldRow(); var field = new TextBox { Text = work ? _project.WorkFolder : _project.OutputFolder, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 7, 5), MinWidth = 0 };
        field.ToolTip = field.Text; field.TextChanged += (_, _) =>
        {
            if (work) { _project.WorkFolder = field.Text; _output.WorkDirectory = field.Text; }
            else { _project.OutputFolder = field.Text; if (!string.IsNullOrWhiteSpace(field.Text)) { _output.Path = Path.Combine(field.Text, SafeName(_project.Name) + (_output.Kind == OutputKind.Folder ? "-Disc" : ".iso")); if (_outputPathInput != null) _outputPathInput.Text = _output.Path; } }
            field.ToolTip = field.Text; Dirty();
        };
        row.Children.Add(field);
        var choose = Btn("Wählen…", () =>
        {
            var dialog = new OpenFolderDialog { Title = caption, InitialDirectory = work ? _project.WorkFolder : _project.OutputFolder };
            if (dialog.ShowDialog(this) != true) return;
            if (work) { _project.WorkFolder = dialog.FolderName; _output.WorkDirectory = dialog.FolderName; }
            else { _project.OutputFolder = dialog.FolderName; _output.Path = Path.Combine(dialog.FolderName, SafeName(_project.Name) + (_output.Kind == OutputKind.Folder ? "-Disc" : ".iso")); }
            Dirty(); RememberFolders(); OutputProperties();
        }); choose.Padding = new Thickness(10, 4, 10, 4); choose.Margin = new Thickness(0, 0, 0, 5); Grid.SetColumn(choose, 1); row.Children.Add(choose); panel.Children.Add(row);
    }

    private static Grid FieldRow() { var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); return row; }
    private static void CompactLabel(Panel panel, string label) => panel.Children.Add(new TextBlock { Text = label, Foreground = B("#A9C0D1"), Margin = new Thickness(0, 1, 0, 3) });
    private void CompactChoice(StackPanel panel, string label, IEnumerable<Option> options, object selected, Action<object> changed)
    {
        Choice(panel, label, options, selected, changed); ((TextBlock)panel.Children[^2]).Margin = new Thickness(0, 1, 0, 3);
        var combo = (ComboBox)panel.Children[^1]; combo.Margin = new Thickness(0, 0, 0, 5); combo.Padding = new Thickness(5, 3, 5, 3); combo.MinWidth = 0;
    }
    private static (StackPanel Left, StackPanel Right) CompactPair(Panel parent)
    {
        var row = Columns(1, 1); var left = new StackPanel { Margin = new Thickness(0, 0, 9, 0) }; var right = new StackPanel(); Grid.SetColumn(right, 1); row.Children.Add(left); row.Children.Add(right); parent.Children.Add(row); return (left, right);
    }
    private void OutputFileField(StackPanel panel)
    {
        CompactLabel(panel, _output.Kind == OutputKind.Folder ? "Disc-Ausgabeordner" : "ISO-Dateipfad"); var row = FieldRow();
        _outputPathInput = new TextBox { Text = _output.Path, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 7, 5), MinWidth = 0, ToolTip = _output.Path };
        _outputPathInput.TextChanged += (_, _) => { _output.Path = _outputPathInput.Text; _outputPathInput.ToolTip = _output.Path; }; row.Children.Add(_outputPathInput);
        var choose = Btn("Wählen…", PickOutput); choose.Padding = new Thickness(10, 4, 10, 4); choose.Margin = new Thickness(0, 0, 0, 5); Grid.SetColumn(choose, 1); row.Children.Add(choose); panel.Children.Add(row);
    }

    private void AddEngineChoices(StackPanel panel)
    {
        Note(panel, _project.Format == DiscFormat.Dvd ? "DVD benötigt MPEG-2: Intel Quick Sync oder CPU. NVIDIA NVENC unterstützt MPEG-2 nicht." : "Automatisch wählt einen verfügbaren, zum Disc-Codec passenden Encoder. Die tatsächlich genutzte Engine steht im Fortschritt pro Film.");
        Check(panel, "Erweitert: Render-Engine manuell festlegen", _advancedEngine || _project.RenderEngine != RenderEngine.Automatic, value => { _advancedEngine = value; if (!value) { _project.RenderEngine = RenderEngine.Automatic; Dirty(); UpdateHardwareText(); } OutputProperties(); });
        if (_advancedEngine || _project.RenderEngine != RenderEngine.Automatic)
            Choice(panel, "Render-Engine (bewusste Vorgabe)", new[] { new Option("Automatisch (empfohlen)", RenderEngine.Automatic), new Option("NVIDIA (NVENC, H.264/HEVC)", RenderEngine.Nvidia), new Option("Intel Quick Sync", RenderEngine.Intel), new Option("Prozessor (CPU)", RenderEngine.Cpu) }, _project.RenderEngine, value => { _project.RenderEngine = (RenderEngine)value; Dirty(); UpdateHardwareText(); });
        else Note(panel, "Render-Engine: Automatisch (empfohlen)");
    }

    private ThrottledJobProgress OutputProgress() => new(Dispatcher, (latest, entries) =>
    {
        if (latest != null && !IsTechnicalCommand(latest.Message))
        {
            _progress.IsIndeterminate = latest.Indeterminate;
            _progress.Value = Math.Clamp(latest.Percent, 0, 100); _totalStatus.Text = latest.Indeterminate ? "Datenprüfung läuft · kein Prozentwert verfügbar" : $"Gesamtfortschritt · {_progress.Value:0.#} %";
            _status.Text = FriendlyTask(latest.Message); ApplyStageProgress(latest);
        }
        foreach (var item in entries)
        {
            _boundedOutputLog.Append($"{DateTime.Now:HH:mm:ss}  {item.Message}");
            CaptureEncoderStatus(item.Message);
        }
        if (latest != null) CaptureEncoderStatus(latest.Message);
        _log.Text = _boundedOutputLog.ToString(); _log.ScrollToEnd();
    });

    private void ApplyStageProgress(JobProgress progress)
    {
        if (IsTechnicalCommand(progress.Message)) return;
        if (_job?.IsCancellationRequested == true) { EndStageProgress("Abbruch angefordert."); return; }
        if (progress.Percent >= 100) { EndStageProgress("Ausgabe abgeschlossen · 100 %", true); return; }
        if (progress.StagePercent is double stage && double.IsFinite(stage))
        {
            _stageProgress.IsIndeterminate = false; _stageProgress.Value = Math.Clamp(stage, 0, 100);
            _stageStatus.Text = $"{FriendlyTask(progress.Message)} · {_stageProgress.Value:0.#} %";
        }
        else
        {
            _stageProgress.IsIndeterminate = _busy; _stageProgress.Value = 0;
            _stageStatus.Text = _busy ? FriendlyTask(progress.Message) + " · aktiv" : "Keine aktive Phase.";
        }
        _stageStatus.ToolTip = _stageStatus.Text;
    }

    private void EndStageProgress(string status, bool completed = false)
    {
        _progress.IsIndeterminate = false;
        _stageProgress.IsIndeterminate = false; _stageProgress.Value = completed ? 100 : 0;
        _stageStatus.Text = status; _stageStatus.ToolTip = status;
    }

    private void AppendOutputLog(string message)
    {
        _boundedOutputLog.Append(message); _log.Text = _boundedOutputLog.ToString(); _log.ScrollToEnd();
    }

    private void AppendHardwareDiagnostic(string message)
    {
        if (message == _lastHardwareDiagnostic) return;
        _lastHardwareDiagnostic = message; AppendOutputLog("Hardwarediagnose: " + message);
    }

    private void ResetEncodingStatus()
    {
        _actualEncoderByFilm.Clear(); _actualEncoding.Text = "Die Engine wird beim Start gewählt."; _actualEncoding.ToolTip = null;
    }

    private static bool IsTechnicalCommand(string message)
    {
        var text = message.TrimStart();
        return text.StartsWith("$ ", StringComparison.Ordinal) || text.Contains("] $ ", StringComparison.Ordinal)
            || Regex.IsMatch(text, @"^\[[^\]\r\n]{1,80}\]\s+\$\s")
            || Regex.IsMatch(text, @"(?:^|\s)(?:\""[^\""\r\n]*[\\/])?ffmpeg(?:\.exe)?\""?\s+-", RegexOptions.IgnoreCase)
            || text.Contains(" -i ", StringComparison.Ordinal) && (text.Contains(" -c:v ", StringComparison.Ordinal) || text.Contains(" -filter_complex ", StringComparison.Ordinal));
    }

    private string FriendlyTask(string message)
    {
        var text = message.ToLowerInvariant();
        var media = _project.Media.FirstOrDefault(item => message.StartsWith(item.Name + ":", StringComparison.Ordinal) || message.StartsWith(item.Name + " ·", StringComparison.Ordinal) || message.Contains(": " + item.Name + " ·", StringComparison.Ordinal));
        if (media != null && message.StartsWith(media.Name, StringComparison.Ordinal)) text = message[(media.Name.Length + 1)..].ToLowerInvariant();
        var role = media?.Role switch { MediaRole.MainFilm => "Hauptfilm", MediaRole.Bonus => "Bonusclip", MediaRole.Intro => "Intro", _ => "Film" };
        if(text.StartsWith("dvd-abbild"))return "DVD-Abbild wird auf Video-Einsprungpunkte geprüft.";
        if(text.Contains("schublade öffnen"))return "Schublade wird geöffnet.";
        if (text.StartsWith("disc geschrieben")) return message;
        if (text.Contains("fertig:") || text.Contains("ausgabe fertig") || text.Contains("disc-dateien gespeichert")) return "Ausgabe abgeschlossen.";
        if (text.Contains("iso")) return "ISO-Datei wird erstellt.";
        if (text.Contains("menü") || text.Contains("menu")) return "Menüs werden erstellt.";
        if (text.Contains("disc-struktur") || text.Contains("navigation")) return "Disc-Struktur wird vorbereitet.";
        if (text.Contains("gebrannt") || text.Contains("brennvorgang abgeschlossen")) return "Disc wurde gebrannt.";
        if (text.Contains("gebrannte daten") || text.Contains("disc überprüfen")) return "Disc wird überprüft.";
        if (text.Contains("warte auf") && text.Contains("rohling")) return "Warte auf einen passenden Rohling.";
        if (text.Contains("rohling prüfen")) return "Rohling wird geprüft.";
        if (text.Contains("rohling") || text.Contains("brenner") || text.Contains("disc schreiben") || text.Contains("disc abschließen")) return "Disc wird gebrannt.";
        if (text.Contains("analyse") || text.Contains("prüf") || text.Contains("bitstream") || text.Contains("gop")) return media == null ? "Medien werden analysiert." : role + " wird analysiert.";
        if (text.Contains("audio") || text.Contains("ton")) return "Ton wird vorbereitet.";
        if (text.Contains("video unverändert") || text.Contains("stream-kopie") || text.Contains("übernehmen")) return role + " wird übernommen.";
        if (media?.Role == MediaRole.Intro) return "Intro wird vorbereitet.";
        if (media != null && (text.Contains("encoder") || text.Contains("kodier") || text.Contains("render"))) return role + " wird gerendert.";
        if (text.Contains("film") && (text.Contains("kodier") || text.Contains("render"))) return "Film wird gerendert.";
        return "Ausgabe wird vorbereitet.";
    }

    private static string? FriendlyEncoder(string encoder) => encoder switch
    {
        "mpeg2_qsv" => "Intel Quick Sync · MPEG-2", "h264_qsv" => "Intel Quick Sync · H.264", "hevc_qsv" => "Intel Quick Sync · HEVC",
        "h264_nvenc" => "NVIDIA NVENC · H.264", "hevc_nvenc" => "NVIDIA NVENC · HEVC",
        "mpeg2video" => "Prozessor · MPEG-2", "libx264" => "Prozessor · H.264", "libx265" => "Prozessor · HEVC", _ => null
    };

    private bool CaptureEncoderStatus(string message)
    {
        if (IsTechnicalCommand(message) || message.Length > 320 || message.Contains('\r') || message.Contains('\n')) return false;
        foreach (var media in _project.Media)
        {
            var prefix = media.Name + ": "; if (!message.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var detail = message[prefix.Length..]; string? friendly;
            if (detail == "Video unverändert übernehmen") friendly = "Video wird ohne Neukodierung übernommen.";
            else
            {
                var match = Regex.Match(detail, @"^Encoder ([a-z0-9_]+)(?: · (?:automatisch nach Disc-Format und verfügbarer Hardware|manuelle Vorgabe))?$", RegexOptions.CultureInvariant);
                friendly = match.Success ? FriendlyEncoder(match.Groups[1].Value) : null;
            }
            if (friendly == null) return false;
            _actualEncoderByFilm[media.Id] = friendly; _actualEncoding.Text = friendly; _actualEncoding.ToolTip = friendly; return true;
        }
        return false;
    }
}
