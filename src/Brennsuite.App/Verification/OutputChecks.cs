using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brennsuite.App;
using Brennsuite.Core;

internal static class OutputChecks
{
    public static void Run(Action<bool, string> assert)
    {
        var window = new MainWindow();
        object Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
        void Set(string name, object value) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, value);
        object? Call(string name, params object?[] values) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)!.Invoke(window, values);
        var project = (DiscProject)Field("_project"); project.Name = "Filmabend"; project.OutputFolder = @"D:\FilmDisk\Exporte"; project.WorkFolder = @"D:\FilmDisk\Disc-Dateien";
        project.Media.Add(new MediaAsset { Name = "Prüffilm", Role = MediaRole.MainFilm });
        project.Media.Add(new MediaAsset { Name = "Prüfbonus", Role = MediaRole.Bonus }); project.Media.Add(new MediaAsset { Name = "Prüfintro", Role = MediaRole.Intro });
        var output = (OutputRequest)Field("_output"); output.Path = @"D:\FilmDisk\Filmabend.iso"; output.WorkDirectory = project.WorkFolder;
        Call("ResetProject");
        var upper = (TextBlock)Field("_actualEncoding"); var status = (TextBlock)Field("_status"); var stage = (TextBlock)Field("_stageStatus"); var bar = (ProgressBar)Field("_stageProgress");
        assert((bool)Call("CaptureEncoderStatus", "Prüffilm: Encoder mpeg2_qsv · automatisch nach Disc-Format und verfügbarer Hardware")! && upper.Text == "Intel Quick Sync · MPEG-2", "Nur explizite kurze Encoder-Ereignisse erzeugen eine freundliche einzelne Engine-Zeile");
        var previousEngine = upper.Text;
        assert(!(bool)Call("CaptureEncoderStatus", "Prüffilm: Encoder mpeg2_qsv -i D:/FilmDisk/secret.mp4 -c:v h264_nvenc")! && upper.Text == previousEngine, "Encoderparser weist eingebettete Kommandoargumente zurück");
        Set("_busy", true);
        using (var progress = (ThrottledJobProgress)Call("OutputProgress")!)
        {
            var actualPhase = "Prüffilm: Video kodieren · 00:01 / 00:04 · 30.0 fps · Rest ca. 00:03";
            progress.Report(new JobProgress(35, actualPhase) { StagePercent = 25.5 }); progress.Flush();
            assert(bar.Value == 25.5 && stage.Text.StartsWith("Hauptfilm wird gerendert.") && status.Text == "Hauptfilm wird gerendert.", "Echter Phasenwert bleibt erhalten, die Standardanzeige benennt nur die aktive Aufgabe");
            assert(!stage.Text.Contains("00:01") && !stage.Text.Contains("fps") && !stage.Text.Contains("Rest") && ((TextBox)Field("_log")).Text.Contains(actualPhase), "Position, Geschwindigkeit und Restzeit bleiben ausschließlich im optionalen Protokoll");
            var previousTask = stage.Text; var previousFooter = status.Text;
            var raw = "[11:11:12] $ ffmpeg.exe -hide_banner -i D:/FilmDisk/Prueffilm.mp4 -c:v mpeg2_qsv " + new string('x', 1100);
            progress.Report(new JobProgress(90, raw) { StagePercent = 99 }); progress.Flush();
            assert(upper.Text == previousEngine && stage.Text == previousTask && status.Text == previousFooter && bar.Value == 25.5, "Über 1000 Zeichen rohe FFmpeg-Kommandozeile ändern weder Engine- noch Phasen- oder Footeranzeige");
            assert(((TextBox)Field("_log")).Text.Contains(raw), "Rohe technische Meldung bleibt vollständig im optionalen Protokoll vorhanden");
            assert((bool)Call("IsTechnicalCommand", "$ ffmpeg -i file.mp4")! && (bool)Call("IsTechnicalCommand", "[12:00:00] $ ffmpeg -i file.mp4")!, "Technische Präfixe Dollar und Zeitstempel-Dollar werden ausdrücklich erkannt");
            assert((string)Call("FriendlyTask", "Bildprüfung: Prüffilm · 00:01 / 00:04")! == "Hauptfilm wird analysiert." && (string)Call("FriendlyTask", "Fertig: D:/FilmDisk/Filmabend.iso")! == "Ausgabe abgeschlossen.", "Analyse-Medienrolle und Erfolgsmeldungen werden vor technischen Dateiendungen korrekt erkannt");
            assert((string)Call("FriendlyTask", "Prüfbonus: Video kodieren · 29 fps")! == "Bonusclip wird gerendert." && (string)Call("FriendlyTask", "Prüfintro: Encoder mpeg2_qsv")! == "Intro wird vorbereitet." && (string)Call("FriendlyTask", "Prüffilm: Audio kodieren · Rest ca. 00:03")! == "Ton wird vorbereitet.", "Bonus, Intro und Ton erhalten kurze verständliche Aufgabenbezeichnungen");
            var verifying = new JobProgress(96, "Gebrannte Daten überprüfen · vollständige Leseprüfung seit 00:17:12 · Windows meldet keinen Lesefortschritt") { Indeterminate = true };
            progress.Report(verifying); progress.Flush();
            assert(((ProgressBar)Field("_progress")).IsIndeterminate && !((TextBlock)Field("_totalStatus")).Text.Contains("96") && bar.IsIndeterminate, "Direkter Disc-Export zeigt Vollprüfung als Aktivität statt eingefrorenen 96 Prozent");
            Call("ApplyArchiveProgress", verifying);
            assert(((ProgressBar)Field("_archiveProgress")).IsIndeterminate && ((TextBlock)Field("_archiveStatus")).Text.Contains("00:17:12"), "ISO-Brennmodul zeigt Prüfaktivität und verstrichene Prüfzeit");
            Call("ApplyArchiveProgress", new JobProgress(100, "Disc gebrannt und mit Windows überprüft."));
            assert(!((ProgressBar)Field("_archiveProgress")).IsIndeterminate && ((ProgressBar)Field("_archiveProgress")).Value == 100, "Erfolg beendet die Prüfanimation im ISO-Brennmodul");
            progress.Report(new JobProgress(35, "Prüffilm: Video kodieren") { StagePercent = 25.5 }); progress.Flush();
            assert(!((ProgressBar)Field("_progress")).IsIndeterminate && !bar.IsIndeterminate, "Nächste messbare Phase kehrt zu echtem Prozentfortschritt zurück");
        }
        var expander = (Expander)Field("_detailsExpander");
        assert(!expander.IsExpanded && expander.Content == Field("_log"), "Verlauf und technische Details sind standardmäßig eingeklappt statt laufend sichtbar");
        var properties = (StackPanel)Field("_outputProperties");
        var currentProject = (DiscProject)Field("_project");
        var capacity = Controls(properties).OfType<ComboBox>().Single(combo => combo.Items.Cast<object>().Any(option => Equals(Value(option), 8.5)));
        capacity.SelectedIndex = 1;
        assert(currentProject.CapacityGb == 8.5 && Controls(properties).OfType<TextBlock>().Any(text => text.Text.Contains("Master-ISO") && text.Text.Contains("verbindlich") && text.Text.Contains("Prüfling")), "DVD-DL-Auswahl erklärt verbindliche Master-Schichtgrenze und Prüfling vor Serienkopien");
        currentProject.CapacityGb = 4.7; Call("OutputProperties");
        assert(!Controls(properties).OfType<TextBlock>().Any(text => text.Text.Contains("Master-ISO")), "DVD 4,7 GB entfernt die DL-Mastermeldung");
        assert(!Controls(properties).OfType<ComboBox>().Any(combo => combo.Items.Cast<object>().Any(option => Equals(Value(option), "NightBlue"))), "Die Ausgabe enthält keine globale Oberflächenwahl mehr");
        assert(Controls(properties).OfType<Expander>().Single(item => Equals(item.Header, "Erweiterte Kodieroptionen")).IsExpanded == false, "Manuelle Engine und Qualitätsoptionen sind standardmäßig eingeklappt");
        var settingsSaved = new List<string>(); var settings = (Window)Call("CreateSettingsDialog", (Action<UserSettings>)(settingsValue => settingsSaved.Add(settingsValue.SurfaceTheme)))!;
        var selector = Controls((DependencyObject)settings.Content).OfType<ComboBox>().Single();
        assert(selector.Items.Cast<object>().Select(Value).SequenceEqual(new object[] { "NightBlue", "Silver", "Black" }) && !Controls((DependencyObject)settings.Content).OfType<TextBox>().Any(), "Eigener Einstellungsdialog enthält genau drei Themes und keine Render-/Ordneroptionen");
        var originalTheme = ((UserSettings)Field("_userSettings")).SurfaceTheme;
        foreach (var theme in new[] { "Black", "Silver", "NightBlue" }) { selector.SelectedValue = theme; assert(MetalTheme.Current == theme && settingsSaved.Last() == theme, theme + " wird sofort angewendet und über den Settings-Speicherpfad persistiert"); }
        var folder = Path.Combine(Path.GetTempPath(), "FilmDisk-output-021-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        Save((FrameworkElement)settings.Content, 420, 260, Path.Combine(folder, "settings-dummy.png"));
        selector.SelectedValue = originalTheme; settings.Close(); MetalTheme.Apply(window, "NightBlue");
        Call("CaptureEncoderStatus", "Prüffilm: Encoder mpeg2_qsv"); ((TextBlock)Field("_hardware")).Text = "Automatik · Hardwareprüfung beim Start";
        var tabs = (TabControl)Field("_tabs"); tabs.SelectedIndex = 4; ((Button)Field("_export")).IsEnabled = false; ((Button)Field("_cancel")).IsEnabled = true;
        var surface = (FrameworkElement)window.Content; surface.Measure(new Size(1250, 760)); surface.Arrange(new Rect(0, 0, 1250, 760)); surface.UpdateLayout();
        var outputGrid = (Grid)((TabItem)tabs.Items[4]).Content; var left = (ScrollViewer)outputGrid.Children[0];
        assert(left.ScrollableHeight < 1, "Standardausgabe passt bei 1250×800-Fenster ohne vertikales Scrollen");
        Save(surface, 1536, 900, Path.Combine(folder, "output-dummy.png"));
        Console.WriteLine("OUTPUT-DUMMY-SCREENSHOT " + Path.Combine(folder, "output-dummy.png")); Console.WriteLine("SETTINGS-DUMMY-SCREENSHOT " + Path.Combine(folder, "settings-dummy.png"));
        Set("_busy", false);
    }
    private static object? Value(object option) => option.GetType().GetProperty("Value")?.GetValue(option);
    private static IEnumerable<DependencyObject> Controls(DependencyObject root)
    {
        yield return root;
        IEnumerable<DependencyObject> children = root switch { Panel panel => panel.Children.Cast<DependencyObject>(), TabControl tabs => tabs.Items.Cast<TabItem>().Select(item => item.Content).OfType<DependencyObject>(), ContentControl content when content.Content is DependencyObject child => [child], Decorator decorator when decorator.Child != null => [decorator.Child], _ => [] };
        foreach (var child in children) foreach (var descendant in Controls(child)) yield return descendant;
    }
    private static void Save(FrameworkElement element, int width, int height, string path)
    {
        element.Measure(new Size(width, height)); element.Arrange(new Rect(0, 0, width, height)); element.UpdateLayout(); var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(element);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap)); using var stream = File.Create(path); png.Save(stream);
    }
}
