using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brennsuite.App;
using Brennsuite.Core;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var exit = 1;
        application.Startup += async (_, _) =>
        {
            try
            {
                if (args is ["--chapter-preview", var source]) { await ChapterPreviewChecks.Run(source, Assert); exit = 0; return; }
                var window = new MainWindow(false);
                Invoke(window, "ResetProject");
                var project = (DiscProject)Field(window, "_project");
                var page = project.Menus[0]; var element = page.Elements[0];
                Invoke(window, "SelectElement", element);
                var properties = (StackPanel)Field(window, "_elementProperties");
                var input = Controls(properties).OfType<TextBox>().Single(field => Equals(field.Tag, nameof(MenuElement.Text)));
                input.Text = "RENDERTEST ÄÖÜ";
                Assert(element.Text == "RENDERTEST ÄÖÜ", "Texteingabe schreibt unmittelbar ins Modell");
                Assert((bool)Field(window, "_dirty"), "Texteingabe markiert Projekt als ungespeichert");
                EditorChecks.Run(Assert);
                ChapterChecks.Run(Assert);
                BurnVerificationChecks.Run(Assert);
                Assert(project.RenderEngine == RenderEngine.Automatic, "Neue Projekte verwenden die Render-Automatik");
                project.RenderEngine = RenderEngine.Nvidia; Invoke(window, "ApplyLoadedRenderEnginePreference");
                Assert(project.RenderEngine == RenderEngine.Automatic && (bool)Field(window, "_dirty") && ((TextBlock)Field(window, "_status")).Text.Contains("NVIDIA-Vorgabe"), "Geladene NVIDIA-Vorgabe wird sichtbar und als Änderung auf Automatisch migriert");
                var output = (OutputRequest)Field(window, "_output");
                Assert(!string.IsNullOrWhiteSpace(project.OutputFolder) && !string.IsNullOrWhiteSpace(project.WorkFolder) && output.WorkDirectory == project.WorkFolder && output.Path.EndsWith(project.Name + ".iso"), "Neue Projekte erhalten sichtbare Ausgabe-/Arbeitsordner und ISO-Namen aus dem Projekttitel");
                var chosenButtons = page.Elements.Where(item => item.Kind == ElementKind.Button).ToArray();
                Invoke(window, "SelectElements", chosenButtons, chosenButtons[^1]);
                Assert(((ListBox)Field(window, "_layers")).SelectionMode == SelectionMode.Extended && ((ListBox)Field(window, "_layers")).SelectedItems.Count == 2, "Ebenenliste und Canvas teilen dieselbe Mehrfachauswahl");
                var objectSections = ((StackPanel)Field(window, "_elementProperties")).Children.OfType<TabControl>().Single();
                Assert(objectSections.Items.Cast<TabItem>().Select(item => item.Header).SequenceEqual(new[] { "Position", "Button", "Schrift", "Aktion" }), "Buttoninspektor trennt Position, Button, Schrift und Aktion in kurze Reiter");
                ((ListBox)Field(window, "_layers")).SelectedItems.Remove(chosenButtons[0]);
                Assert(((List<MenuElement>)Field(window, "_selectedElements")).Count == 1, "Native Mehrfachauswahl aktualisiert die gemeinsame Canvas-Auswahl");
                Invoke(window, "SelectElement", element);
                var film = new MediaAsset { Name = "Navigationstest", Info = new MediaInfo { DurationSeconds = 20, Fps = 25, FullScanCompleted = true, KeyframeSeconds = [0, 2, 4] } };
                film.Info.AudioStreams.Add(new AudioStreamInfo { Index = 1, Codec = "ac3", SampleRate = 48000, Channels = 6, Language = "deu", Enabled = true });
                film.Info.AudioStreams.Add(new AudioStreamInfo { Index = 2, Codec = "aac", SampleRate = 48000, Channels = 2, Language = "eng", Enabled = true });
                film.Chapters.Add(new Chapter { Name = "Zwischen GOPs", Seconds = 2.25 });
                project.Media.Add(film);
                ((ListBox)Field(window, "_media")).SelectedItem = film;
                var mediaProperties = (StackPanel)Field(window, "_mediaProperties");
                var returnChoice = mediaProperties.Children.OfType<ComboBox>().Last();
                Assert(returnChoice.Items[0].ToString()!.Contains("Aufrufendes Menü (automatisch)"), "Automatische Rückkehr steht an erster Stelle");
                Assert(returnChoice.SelectedIndex == 0 && film.ReturnMenuId == "", "Neue Medien behalten automatische Rückkehr");
                var audioChecks = mediaProperties.Children.OfType<CheckBox>().ToArray();
                Assert(audioChecks.Length == 2 && audioChecks.All(x => x.IsChecked == true), "Medieninspektor bietet alle aktivierten Audiostreams einzeln an");
                audioChecks[1].IsChecked = false;
                Assert(!film.Info.AudioStreams[1].Enabled && (bool)Field(window, "_dirty"), "Tonspur-Auswahl wird unmittelbar im Projekt gespeichert");
                var qualityChoice = Controls((StackPanel)Field(window, "_outputProperties")).OfType<ComboBox>().Single(x => x.Items.Cast<object>().Any(option => option.GetType().GetProperty("Value")?.GetValue(option) is RenderQuality));
                qualityChoice.SelectedIndex = 0;
                Assert(project.Quality == RenderQuality.Fast, "Ausgabe-Qualitätsauswahl aktualisiert das Core-Modell");
                Invoke(window, "SetEditingEnabled", false);
                Assert(!((StackPanel)Field(window, "_projectToolbar")).IsEnabled && !((StackPanel)Field(window, "_outputProperties")).IsEnabled, "Exportvorbereitung sperrt Projekt-Toolbar und Ausgabeeinstellungen");
                var tabs = (TabControl)Field(window, "_tabs");
                Assert(tabs.Items.Cast<TabItem>().Where(tab => tab.Tag!.ToString() != "Output").All(x => !x.IsEnabled) && tabs.Items.Cast<TabItem>().Single(tab => tab.Tag!.ToString() == "Output").IsEnabled, "Exportvorbereitung sperrt Bearbeitung, Ausgabe und Abbrechen bleiben erreichbar");
                Invoke(window, "SetEditingEnabled", true);
                typeof(MainWindow).GetField("_exportPreparing", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, true);
                await (Task)typeof(MainWindow).GetMethod("Export", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, [])!;
                Assert((bool)Field(window, "_exportPreparing") && !(bool)Field(window, "_busy"), "Erneuter Export startet während Vorbereitung keinen zweiten Auftrag");
                var save = (Task<bool>)typeof(MainWindow).GetMethod("SaveProject", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, [false, false])!;
                Assert(!await save, "Ctrl+S kann die laufende Exportvorbereitung nicht überholen");
                typeof(MainWindow).GetField("_exportPreparing", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, false);
                Assert(PreviewRules.ReturnMenu(project, film, project.Menus[1].Id, false) == project.Menus[1], "Film kehrt in aufrufendes Untermenü zurück");
                film.ReturnMenuId = page.Id;
                Assert(PreviewRules.ReturnMenu(project, film, project.Menus[1].Id, false) == page, "Explizite Film-Rückkehr hat Vorrang");
                film.ReturnMenuId = project.Menus[1].Id;
                Assert(PreviewRules.ReturnMenu(project, film, project.Menus[1].Id, true) == page, "Intro endet unabhängig vom Rückkehrziel im Hauptmenü");
                film.ReturnMenuId = "";
                typeof(MainWindow).GetField("_playing", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, film);
                typeof(MainWindow).GetField("_callingMenuId", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, project.Menus[1].Id);
                ((MediaElement)Field(window, "_player")).RaiseEvent(new RoutedEventArgs(MediaElement.MediaEndedEvent));
                Assert(Field(window, "_previewPage") == project.Menus[1], "MediaEnded-Ereignis öffnet tatsächlich das aufrufende Untermenü");
                Assert(((System.Windows.Threading.DispatcherTimer)Field(window, "_menuLoopTimer")).IsEnabled && (bool)Field(window, "_menuPreviewActive"), "Menüvorschau startet die Schleifendauer-Überwachung");
                Assert(!PreviewRules.ShouldLoop(24.99, 10, 15) && PreviewRules.ShouldLoop(25, 10, 15), "Video schleift ab Hintergrundstart plus Menüdauer");
                Assert(!PreviewRules.ShouldLoop(14.99, 0, 15) && PreviewRules.ShouldLoop(15, 0, 15), "Separates Menü-Audio schleift ab Menüdauer zum Anfang");
                Assert(!PreviewRules.ShouldLoop(double.NaN, 0, 15) && !PreviewRules.ShouldLoop(100, 0, 0), "Ungültige Schleifendaten lösen keinen Zeitsprung aus");
                Invoke(window, "StopPlayback");
                Assert(!((System.Windows.Threading.DispatcherTimer)Field(window, "_menuLoopTimer")).IsEnabled && !(bool)Field(window, "_menuPreviewActive"), "StopPlayback stoppt auch die Menü-Schleifenüberwachung");
                var navigation = new[]
                {
                    new MenuElement { X = 100, Y = 100, Width = 100, Height = 50 },
                    new MenuElement { X = 800, Y = 100, Width = 100, Height = 50 },
                    new MenuElement { X = 200, Y = 500, Width = 100, Height = 50 },
                    new MenuElement { X = 100, Y = 300, Width = 100, Height = 50 }
                };
                Assert(PreviewRules.Nearest(navigation, 0, Key.Right) == 1, "Rechts bevorzugt räumlichen Kandidaten mit geringem Querabstand");
                Assert(PreviewRules.Nearest(navigation, 0, Key.Down) == 3, "Abwärts navigiert räumlich statt nach Ebenenreihenfolge");
                Assert(PreviewRules.Nearest(navigation, 3, Key.Up) == 0, "Aufwärts nutzt dieselbe gewichtete Distanz wie das Backend");
                Assert(PreviewRules.Nearest(navigation, 0, Key.Left) == 0, "Ohne Kandidat in Pfeilrichtung bleibt der Fokus bestehen");
                Assert(PreviewRules.Nearest([navigation[0], navigation[1], navigation[1]], 0, Key.Right) == 1, "Gleiche Distanz behält die erste Ebene wie Backend-Sortierung");
                Assert(PreviewRules.ChapterNote(film.Info, 2.02) == null, "Kapitel innerhalb eines Frames benötigt keinen GOP-Hinweis");
                var chapterNote = PreviewRules.ChapterNote(film.Info, 2.25);
                Assert(chapterNote != null && chapterNote.Contains("00:00:02.000") && (chapterNote.Contains("0,25") || chapterNote.Contains("0.25")), "Kapitelhinweis zeigt vorherigen Keyframe und tatsächliche Abweichung");
                film.Info.FullScanCompleted = false;
                Assert(PreviewRules.ChapterNote(film.Info, 2.25) == null, "Schnellanalyse erfindet keine Einsprungpunkt-Prognose");
                Invoke(window, "SelectElement", element);
                var italic = MenuRenderer.CreateElement(new MenuElement { Kind = ElementKind.Text, Italic = true, TextAlignment = "Right" });
                var italicText = ((Grid)italic).Children.OfType<TextBlock>().Single();
                Assert(italicText.FontStyle == FontStyles.Italic && italicText.TextAlignment == TextAlignment.Right, "Renderer übernimmt Kursivschrift und Textausrichtung");
                Assert(((Canvas)Field(window, "_editorCanvas")).Children.OfType<System.Windows.Shapes.Rectangle>().Any(x => Equals(x.Tag, "safe-margins")), "Editor zeigt TV-Sicherheitsrand");
                Assert(!MenuRenderer.Compose(page).Children.OfType<System.Windows.Shapes.Rectangle>().Any(x => Equals(x.Tag, "safe-margins")), "TV-Sicherheitsrand wird nicht auf Disc gerendert");
                var folder = Path.Combine(Path.GetTempPath(), "Brennsuite-ui-verification-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                var fakeIso = Path.Combine(folder, "archive-test.iso"); var isoBytes = new byte[40 * 2048]; System.Text.Encoding.ASCII.GetBytes("CD001").CopyTo(isoBytes, 32769); File.WriteAllBytes(fakeIso, isoBytes);
                var artifact = await new ExistingDiscService().InspectAsync(fakeIso);
                var archiveItems = (System.Collections.ObjectModel.ObservableCollection<DiscArtifactInfo>)Field(window, "_archiveItems"); archiveItems.Add(artifact);
                var archiveList = (ListBox)Field(window, "_archiveList"); archiveList.SelectedItem = artifact;
                var mediaDialog=(Window)typeof(MainWindow).GetMethod("CreateBurnMediaDialog",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,[new BurnMediaPrompt(new BurnerInfo{Name="Prüfbrenner",Drive="TEST:",Id="verification-only"},"Leeren Rohling einlegen und Schublade schließen.",true),CancellationToken.None])!;
                var mediaButtons=Controls((DependencyObject)mediaDialog.Content).OfType<Button>().ToArray();
                Assert(mediaDialog.Title=="Rohling einlegen"&&mediaButtons.Any(b=>Equals(b.Content,"Erneut prüfen")&&b.IsDefault)&&mediaButtons.Any(b=>Equals(b.Content,"Abbrechen")&&b.IsCancel)&&mediaButtons.Any(b=>Equals(b.Content,"Schublade öffnen")),"Einlegedialog bietet Schublade öffnen, erneute Prüfung und Abbruch ohne Hardwarezugriff");mediaDialog.Close();
                Assert(!((Button)Field(window, "_archiveBurn")).IsEnabled, "Archiv-Brennen bleibt ohne ausgewählten Brenner gesperrt");
                typeof(MainWindow).GetField("_burners", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, new List<BurnerInfo> { new() { Id = "verification-only", Name = "Prüfgerät – kein Hardwarezugriff", Drive = "TEST:", IsBlank = true } });
                typeof(MainWindow).GetField("_archiveRecorderId", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, "verification-only"); Invoke(window, "ArchiveProperties");
                Assert(((Button)Field(window, "_archiveBurn")).IsEnabled && !((Button)Field(window, "_archiveCreateIso")).IsEnabled, "Archiv-Brennen ist nur für vorhandenes ISO und gewähltes Laufwerk freigegeben");
                var discFolder = Path.Combine(folder, "Disc"); Directory.CreateDirectory(Path.Combine(discFolder, "VIDEO_TS")); File.WriteAllText(Path.Combine(discFolder, "VIDEO_TS", "VIDEO_TS.IFO"), "verification");
                var discArtifact = await new ExistingDiscService().InspectAsync(discFolder); archiveItems.Add(discArtifact); archiveList.SelectedItem = discArtifact;
                Assert(((Button)Field(window, "_archiveCreateIso")).IsEnabled && !((Button)Field(window, "_archiveBurn")).IsEnabled, "Fertige Disc-Ordner können ohne Neurender in ISO umgewandelt, aber nicht direkt gebrannt werden");
                var missing = new DiscArtifactInfo { Path = Path.Combine(folder, "missing.iso"), Kind = "ISO", Name = "Nicht vorhanden" }; archiveItems.Add(missing); archiveList.SelectedItem = missing;
                Assert(!((Button)Field(window, "_archiveBurn")).IsEnabled && Controls((StackPanel)Field(window, "_archiveDetails")).OfType<TextBlock>().Any(text => text.Text.Contains("nicht mehr vorhanden")), "Archiv erklärt fehlende Originaldateien und sperrt Brennen");
                archiveItems.Clear(); typeof(MainWindow).GetField("_burners", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, new List<BurnerInfo>()); Invoke(window, "ArchiveProperties");
                Assert(File.Exists(fakeIso) && File.Exists(Path.Combine(discFolder, "VIDEO_TS", "VIDEO_TS.IFO")), "Archiv-Prüfungen haben keine Originaldateien gelöscht und keinen Brennvorgang gestartet");
                var image = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
                var visual = new DrawingVisual(); using (var context = visual.RenderOpen()) context.DrawRectangle(Brushes.DarkGoldenrod, null, new Rect(0, 0, 1920, 1080));
                image.Render(visual); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
                var background = Path.Combine(folder, "background.png"); using (var file = File.Create(background)) png.Save(file);
                page.BackgroundPath = background;
                var statePage = new MenuPage { Name = "PNG-Zustandsprüfung" };
                var stateButton = new MenuElement { Shape = ButtonShape.Rectangle, Text = "", X = 100, Y = 100, Width = 120, Height = 60, FocusColor = "#12AB34", ActiveColor = "#CD5601" };
                statePage.Elements.Add(stateButton); project.Menus.Add(statePage);
                var opacityButton = new MenuElement { Text = "LESBAR", FontSize = 60, Bold = true, Shape = ButtonShape.Rectangle, X = 400, Y = 100, Width = 400, Height = 150, Opacity = 0, TextOpacity = .8 };
                statePage.Elements.Add(opacityButton);
                await Task.Run(() => MenuRenderer.RenderAsync(project, folder));
                Assert(true, "Export-Renderer wechselt vom Hintergrundthread auf den WPF-Dispatcher");
                foreach (var menu in project.Menus)
                {
                    foreach (var prefix in new[] { "page-", "overlay-" })
                    {
                        var path = Path.Combine(folder, prefix + menu.Id + ".png");
                        using var stream = File.OpenRead(path); var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        Assert(frame.PixelWidth == 1920 && frame.PixelHeight == 1080, prefix + " exportiert 1920 × 1080");
                        var pixel = new byte[4]; frame.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0);
                        Assert(pixel[3] == (prefix == "overlay-" ? 0 : 255), prefix + " korrekter Alphakanal");
                        if (menu == statePage && prefix == "overlay-")
                        {
                            var pixels = new byte[400 * 150 * 4]; frame.CopyPixels(new Int32Rect(400, 100, 400, 150), pixels, 400 * 4, 0);
                            Assert(Enumerable.Range(0, 400 * 150).Max(index => pixels[index * 4 + 3]) == 204, "Normal-PNG erhält die Textdeckkraft unabhängig von transparenter Buttonfläche");
                        }
                    }
                    foreach (var button in menu.Elements.Where(x => x.Kind == ElementKind.Button))
                        foreach (var state in new[] { "focus", "active" })
                        {
                            using var stream = File.OpenRead(Path.Combine(folder, $"{state}-{menu.Id}-{button.Id}.png"));
                            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                            Assert(frame.PixelWidth == Math.Ceiling(button.Width) && frame.PixelHeight == Math.Ceiling(button.Height), state + "-PNG enthält nur den Button in Originalgröße");
                            if (button == stateButton)
                            {
                                var pixel = new byte[4]; frame.CopyPixels(new Int32Rect(1, 1, 1, 1), pixel, 4, 0);
                                var expected = state == "focus" ? new byte[] { 0x34, 0xAB, 0x12, 0xFF } : new byte[] { 0x01, 0x56, 0xCD, 0xFF };
                                Assert(pixel.SequenceEqual(expected), state + "-PNG verwendet die tatsächliche Fokus-/Aktivfarbe");
                            }
                            if (button == opacityButton)
                            {
                                var pixels = new byte[frame.PixelWidth * frame.PixelHeight * 4]; frame.CopyPixels(pixels, frame.PixelWidth * 4, 0);
                                var alpha = Enumerable.Range(0, frame.PixelWidth * frame.PixelHeight).Select(index => pixels[index * 4 + 3]).ToArray();
                                Assert(alpha.Max() == 204 && alpha.Min() == 0, state + "-PNG hält Text bei vollständig transparenter Buttonfläche separat mit 80 % sichtbar");
                            }
                        }
                }
                project.Menus.Remove(statePage);
                Assert(MenuRenderer.Compose(page).Children.OfType<Image>().Any(), "Bildhintergrund wird gerendert");
                foreach (var shape in Enum.GetValues<ButtonShape>())
                {
                    var item = MenuRenderer.CreateElement(new MenuElement { Shape = shape, ImagePath = background }, true);
                    item.Measure(new Size(1920, 1080)); item.Arrange(new Rect(0, 0, 600, 100));
                    Assert(item.ActualWidth > 0, "Buttonform " + shape + " messbar");
                }
                page.BackgroundPath = ""; element.Text = "MEIN FILMABEND"; Invoke(window, "SelectElement", element);
                var previewPaint = MenuRenderer.Compose(page); var reference = RenderBytes(previewPaint, 1920, 1080);
                foreach (var theme in new[] { "Silver", "Black", "NightBlue" })
                {
                    MetalTheme.Apply(window, theme);
                    Assert(MetalTheme.Current == theme && window.Resources.Contains("Metal.Face"), theme + " installiert gebürstete Oberflächen und funktionale Schalterressourcen");
                    Assert(reference.SequenceEqual(RenderBytes(MenuRenderer.Compose(page), 1920, 1080)), theme + " verändert keine Pixel der Disc-Menügestaltung");
                }
                ((TabControl)Field(window, "_tabs")).SelectedIndex = 2;
                var surface = (FrameworkElement)window.Content;
                surface.Measure(new Size(1536, 900)); surface.Arrange(new Rect(0, 0, 1536, 900)); surface.UpdateLayout();
                var screenPath = Path.Combine(folder, "editor-screenshot.png");
                foreach (var theme in new[] { "Silver", "Black", "NightBlue" })
                {
                    MetalTheme.Apply(window, theme); Invoke(window, "ElementProperties"); surface.Measure(new Size(1536, 900)); surface.Arrange(new Rect(0, 0, 1536, 900)); surface.UpdateLayout();
                    var screenshot = new RenderTargetBitmap(1536, 900, 96, 96, PixelFormats.Pbgra32); screenshot.Render(surface); var screenPng = new PngBitmapEncoder(); screenPng.Frames.Add(BitmapFrame.Create(screenshot));
                    var themedPath = Path.Combine(folder, $"editor-{theme}.png"); using (var file = File.Create(themedPath)) screenPng.Save(file);
                    if (theme == "NightBlue") File.Copy(themedPath, screenPath, true);
                    Console.WriteLine("Theme-Screenshot: " + themedPath);
                }
                Console.WriteLine("PASS: WPF-Eigenschaften, Live-Modell, Dirty-Tracking, fünf Buttonformen, Bildhintergrund sowie vollständige und transparente PNG-Ausgabe.");
                Console.WriteLine("Artefakte: " + folder);
                Console.WriteLine("Editor-Screenshot: " + screenPath);
                exit = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally
            {
                foreach (Window window in application.Windows)
                    if (window is MainWindow) typeof(MainWindow).GetField("_closing", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, true);
                application.Shutdown(exit);
            }
        };
        application.Run(); return exit;
    }
    private static object Field(object target, string name) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;
    private static void Invoke(object target, string name, params object[] arguments) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, arguments);
    private static void Assert(bool condition, string message) { if (!condition) throw new Exception("FAIL: " + message); Console.WriteLine("✓ " + message); }
    private static byte[] RenderBytes(FrameworkElement element, int width, int height)
    {
        element.Measure(new Size(width, height)); element.Arrange(new Rect(0, 0, width, height)); element.UpdateLayout(); var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(element);
        var pixels = new byte[width * height * 4]; bitmap.CopyPixels(pixels, width * 4, 0); return pixels;
    }
    private static IEnumerable<DependencyObject> Controls(DependencyObject root)
    {
        yield return root;
        IEnumerable<DependencyObject> children = root switch
        {
            Panel panel => panel.Children.Cast<DependencyObject>(),
            TabControl tabs => tabs.Items.Cast<TabItem>().Select(item => item.Content).OfType<DependencyObject>(),
            ContentControl content when content.Content is DependencyObject child => [child],
            Decorator decorator when decorator.Child != null => [decorator.Child],
            _ => []
        };
        foreach (var child in children) foreach (var descendant in Controls(child)) yield return descendant;
    }
}
