using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brennsuite.App;
using Brennsuite.Core;

internal static class BurnVerificationChecks
{
    public static void Run(Action<bool, string> assert)
    {
        // Never show MainWindow: Loaded would perform automatic burner detection.
        var window = new MainWindow(false);
        object Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
        object? Call(string name, params object?[] values) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, values);
        var output = (OutputRequest)Field("_output"); var saved = new List<BurnVerificationMode>();
        var settings = (UserSettings)Field("_userSettings");
        output.Kind = OutputKind.Burn;
        foreach (var mode in new[] { BurnVerificationMode.Quick, BurnVerificationMode.Full, BurnVerificationMode.None })
        {
            Call("SetBurnVerification", mode, (Action<UserSettings>)(value => saved.Add(value.BurnVerification)));
            assert(output.Verification == mode && settings.BurnVerification == mode && saved.Last() == mode, "Prüfstufe " + mode + " wird in Ausgabe, Vorgabe und Speicherpfad synchronisiert");
            foreach (var name in new[] { "_outputProperties", "_archiveDetails" })
            {
                var panel = (StackPanel)Field(name);
                var choice = panel.Children.OfType<ComboBox>().Single(combo => combo.Items.Cast<object>().Any(option => Value(option) is BurnVerificationMode));
                assert(choice.Items.Cast<object>().Select(Value).SequenceEqual(new object[] { BurnVerificationMode.Quick, BurnVerificationMode.Full, BurnVerificationMode.None }) && Equals(choice.SelectedValue, mode), name + " bietet dieselben drei Prüfstufen mit aktueller Auswahl " + mode);
                assert(panel.Children.OfType<TextBlock>().Any(text => text.Text.StartsWith(BurnVerification.Description(mode))&&text.Text.Contains("DVD-DL")&&text.Text.Contains("bei jeder Auswahl")&&!text.Text.Contains("vollständiger Datenvergleich ist verbindlich")), "Hilfetext erklärt die Reichweite von " + mode+" und die verpflichtenden Abschlusskontrollen");
            }
        }
        output.Kind = OutputKind.Iso; Call("OutputProperties");
        assert(!((StackPanel)Field("_outputProperties")).Children.OfType<ComboBox>().Any(combo => combo.Items.Cast<object>().Any(option => Value(option) is BurnVerificationMode)), "ISO-Erstellung benötigt keine Brennprüfstufe und keinen Recorderzugriff");
        Call("SetBurnVerification", BurnVerificationMode.Quick, (Action<UserSettings>)(value => saved.Add(value.BurnVerification)));
        Call("ApplyArchiveProgress", new JobProgress(96, "Gebrannte Daten überprüfen · Schnellprüfung (Stichprobe) seit 00:00:02") { Indeterminate = true });
        assert(!((TextBlock)Field("_archiveStatus")).Text.Contains("vollständig") && ((ProgressBar)Field("_archiveProgress")).IsIndeterminate, "Schnellprüfstatus nennt Stichprobe und zeigt keinen erfundenen Prozentfortschritt");
        assert(!window.IsLoaded && !window.IsVisible, "WPF-Prüfung wurde ohne App-Start und automatische Hardwareerkennung ausgeführt");
        assert(!(bool)Field("_probeBurnersAtStartup"), "Gesonderter ISO-Start speichert die Vorgabe ohne automatische Brennerabfrage");
        Call("ApplyArchiveProgress", new JobProgress(0, "Bereit · Schnellprüfung als Vorgabe ausgewählt."));
        var project = (DiscProject)Field("_project"); project.Name = "Filmabend";
        Call("ResetProject"); var tabs = (TabControl)Field("_tabs"); tabs.SelectedIndex = 5;
        MetalTheme.Apply(window, "NightBlue"); var surface = (FrameworkElement)window.Content;
        surface.Measure(new Size(1250, 760)); surface.Arrange(new Rect(0, 0, 1250, 760)); surface.UpdateLayout();
        var bitmap = new RenderTargetBitmap(1250, 760, 96, 96, PixelFormats.Pbgra32); bitmap.Render(surface);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        var folder = Path.Combine(Path.GetTempPath(), "FilmDisk-verification-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        var screenshot = Path.Combine(folder, "verification-levels.png"); using (var stream = File.Create(screenshot)) png.Save(stream);
        Console.WriteLine("VERIFICATION-LEVELS-SCREENSHOT " + screenshot);
    }
    private static object? Value(object option) => option.GetType().GetProperty("Value")?.GetValue(option);
}
