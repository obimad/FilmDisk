using System.IO;
using System.Windows;
using System.Windows.Controls;
using Brennsuite.Core;
using Microsoft.Win32;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private readonly UserSettings _userSettings = UserSettingsStore.Load();
    private readonly BoundedJobLog _boundedOutputLog = new();
    private readonly TextBlock _actualEncoding = new() { Text = "Tatsächlich verwendete Encoder werden nach dem Exportstart je Film angezeigt.", TextWrapping = TextWrapping.Wrap, Foreground = B("#A9C0D1"), Margin = new Thickness(0, 0, 0, 14) };
    private readonly Dictionary<string, string> _actualEncoderByFilm = new(StringComparer.OrdinalIgnoreCase);
    private bool _advancedEngine;

    private bool ApplyLoadedRenderEnginePreference()
    {
        if (_project.RenderEngine != RenderEngine.Nvidia) return false;
        _project.RenderEngine = RenderEngine.Automatic; _advancedEngine = false; Dirty(); OutputProperties(); UpdateHardwareText();
        _status.Text = "Render-Engine auf Automatisch umgestellt. Die frühere NVIDIA-Vorgabe wurde entsprechend der neuen Automatik-Einstellung ersetzt; bitte Projekt speichern.";
        return true;
    }

    private void ApplyDefaultFolders()
    {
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
        TextField(panel, caption, _project, work ? nameof(_project.WorkFolder) : nameof(_project.OutputFolder), () =>
        {
            if (work) _output.WorkDirectory = _project.WorkFolder;
            else if (!string.IsNullOrWhiteSpace(_project.OutputFolder)) _output.Path = Path.Combine(_project.OutputFolder, SafeName(_project.Name) + (_output.Kind == OutputKind.Folder ? "-Disc" : ".iso"));
        });
        panel.Children.Add(Btn("Ordner wählen…", () =>
        {
            var dialog = new OpenFolderDialog { Title = caption, InitialDirectory = work ? _project.WorkFolder : _project.OutputFolder };
            if (dialog.ShowDialog(this) != true) return;
            if (work) { _project.WorkFolder = dialog.FolderName; _output.WorkDirectory = dialog.FolderName; }
            else { _project.OutputFolder = dialog.FolderName; _output.Path = Path.Combine(dialog.FolderName, SafeName(_project.Name) + (_output.Kind == OutputKind.Folder ? "-Disc" : ".iso")); }
            Dirty(); RememberFolders(); OutputProperties();
        }));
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
        if (latest != null) { _progress.Value = Math.Clamp(latest.Percent, 0, 100); _status.Text = latest.Message; ApplyStageProgress(latest); }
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
        if (_job?.IsCancellationRequested == true) { EndStageProgress("Abbruch angefordert."); return; }
        if (progress.Percent >= 100) { EndStageProgress(progress.Message + " · 100 %", true); return; }
        if (progress.StagePercent is double stage && double.IsFinite(stage))
        {
            _stageProgress.IsIndeterminate = false; _stageProgress.Value = Math.Clamp(stage, 0, 100);
            _stageStatus.Text = $"{progress.Message} · Phase {_stageProgress.Value:0.#} %";
        }
        else
        {
            _stageProgress.IsIndeterminate = _busy; _stageProgress.Value = 0;
            _stageStatus.Text = _busy ? progress.Message + " · Phase aktiv (Prozent noch nicht verfügbar)" : "Keine aktive Phase.";
        }
        _stageStatus.ToolTip = _stageStatus.Text;
    }

    private void EndStageProgress(string status, bool completed = false)
    {
        _stageProgress.IsIndeterminate = false; _stageProgress.Value = completed ? 100 : 0;
        _stageStatus.Text = status; _stageStatus.ToolTip = status;
    }

    private void CaptureEncoderStatus(string message)
    {
        if (!new[] { "Encoder", "NVENC", "Quick Sync", "libx264", "libx265", "mpeg2video", "_qsv", "_nvenc", "ohne Neukodierung", "Stream-Kopie" }.Any(word => message.Contains(word, StringComparison.OrdinalIgnoreCase))) return;
        var key = _project.Media.FirstOrDefault(media => message.Contains(media.Name, StringComparison.OrdinalIgnoreCase))?.Id ?? message.Split('·')[0];
        _actualEncoderByFilm[key] = message;
        while (_actualEncoderByFilm.Count > 64) _actualEncoderByFilm.Remove(_actualEncoderByFilm.Keys.First());
        _actualEncoding.Text = "Tatsächlich verwendete Encoder / Stream-Übernahme:\n" + string.Join("\n", _actualEncoderByFilm.Values);
    }
}
