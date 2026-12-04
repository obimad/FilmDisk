#if DVD_TEXT_PROBE
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Brennsuite.App;
using Brennsuite.Core;

internal static class DvdTextVerification
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            // Read-only diagnosis: source job and its menu assets are never written.
            var application = new Application();
            using var json = JsonDocument.Parse(File.ReadAllText(args[0]));
            var project = json.RootElement.GetProperty("project").Deserialize<DiscProject>(ProjectStore.Options)!;
            var folder = Path.GetFullPath(args[1]); Directory.CreateDirectory(folder);
            var page = project.Menus[0]; var textPage = new MenuPage { BackgroundColor = "#00000000" };
            foreach (var original in page.Elements.Where(item => item.Kind == ElementKind.Button))
            {
                var element = JsonSerializer.Deserialize<MenuElement>(JsonSerializer.Serialize(original, ProjectStore.Options), ProjectStore.Options)!;
                element.Fill = "#00000000"; element.FocusColor = "#00000000"; element.ActiveColor = "#00000000"; element.Opacity = 0;
                textPage.Elements.Add(element);
                var family = new FontFamily(element.FontFamily);
                var face = family.GetTypefaces().First(); var available = face.TryGetGlyphTypeface(out var glyph);
                Console.WriteLine($"FONT {element.FontFamily}: actualGlyphTypeface={available}; uri={glyph?.FontUri}; size={element.FontSize}; graphicOpacity={element.Opacity}; textOpacity={element.TextOpacity}");
                Assert(available && glyph!.FontUri.ToString().Contains("ACOUSTICA", StringComparison.OrdinalIgnoreCase), "Tatsächliche Acoustica-Schrift ohne Fontsubstitution geladen");
            }
            Save(Render(MenuRenderer.Compose(textPage, true), 1920, 1080), Path.Combine(folder, "text-1920.png"));
            Save(Render(MenuRenderer.Compose(textPage, true), 720, project.Pal ? 576 : 480), Path.Combine(folder, "text-native-dvd.png"));
            Save(Render(MenuRenderer.Compose(page), 720, project.Pal ? 576 : 480), Path.Combine(folder, "page-native-dvd.png"));
            var ffmpeg = new ToolPaths().Ffmpeg;
            Run(ffmpeg, "-hide_banner", "-loglevel", "error", "-y", "-i", Path.Combine(folder, "text-1920.png"), "-vf", $"scale=720:{(project.Pal ? 576 : 480)}:flags=lanczos", Path.Combine(folder, "text-lanczos-dvd.png"));
            foreach (var name in new[] { "text-native-dvd.png", "text-lanczos-dvd.png" })
            {
                using var stream = File.OpenRead(Path.Combine(folder, name)); var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                var normalized = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0); var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4]; normalized.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
                var alpha = Enumerable.Range(0, bitmap.PixelWidth * bitmap.PixelHeight).Select(index => (int)pixels[index * 4 + 3]).ToArray();
                Console.WriteLine($"ALPHA {name}: visible={alpha.Count(value => value > 0)}; weak1to63={alpha.Count(value => value is > 0 and < 64)}; strong192plus={alpha.Count(value => value >= 192)}; max={alpha.Max()}; coverage={alpha.Sum() / 255d:F2}");
            }
            foreach (var pal in new[] { true, false })
            {
                project.Pal = pal; var nativeFolder = Path.Combine(folder, pal ? "assets-pal" : "assets-ntsc");
                Pump(MenuRenderer.RenderAsync(project, nativeFolder), application.Dispatcher);
                foreach (var menu in project.Menus)
                    foreach (var prefix in new[] { "page-dvd-", "overlay-dvd-", "page-", "overlay-" })
                    {
                        using var stream = File.OpenRead(Path.Combine(nativeFolder, prefix + menu.Id + ".png"));
                        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        var dvd = prefix.Contains("-dvd-");
                        Assert(frame.PixelWidth == (dvd ? 720 : 1920) && frame.PixelHeight == (dvd ? pal ? 576 : 480 : 1080), $"{prefix} {(pal ? "PAL" : "NTSC")}: native DVD-Größe und unveränderte Masterassets");
                    }
            }
            var textProject = new DiscProject { Format = DiscFormat.Dvd, Pal = true }; textProject.Menus.Add(textPage);
            var textFolder = Path.Combine(folder, "text-native-assets"); Pump(MenuRenderer.RenderAsync(textProject, textFolder), application.Dispatcher);
            using (var stream = File.OpenRead(Path.Combine(textFolder, "overlay-dvd-" + textPage.Id + ".png")))
            {
                var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                var pixels = new byte[frame.PixelWidth * frame.PixelHeight * 4]; new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, frame.PixelWidth * 4, 0);
                var alpha = Enumerable.Range(0, frame.PixelWidth * frame.PixelHeight).Select(index => (int)pixels[index * 4 + 3]).ToArray();
                Assert(alpha.Max() > 200 && alpha.Count(value => value >= 192) > 100, "Natives DVD-Asset hält solide Acoustica-Glyphendeckung bei vollständig transparenter Buttonfläche");
            }
            var firstButton = page.Elements.First(item => item.Kind == ElementKind.Button);
            foreach (var shape in Enum.GetValues<ButtonShape>())
            {
                var button = JsonSerializer.Deserialize<MenuElement>(JsonSerializer.Serialize(firstButton, ProjectStore.Options), ProjectStore.Options)!; button.Shape = shape; button.TextOpacity = .73;
                var normal = (Grid)MenuRenderer.CreateElement(button, dvdHighlight: true);
                foreach (var active in new[] { false, true })
                {
                    var state = (Grid)MenuRenderer.CreateElement(button, focused: !active, active: active, dvdHighlight: true);
                    var text = state.Children.OfType<TextBlock>().Single();
                    Assert(((SolidColorBrush)text.Foreground).Color == ((SolidColorBrush)MenuRenderer.Brush(button.Color)).Color && text.Opacity == .73 && text.FontFamily.Source == "Acoustica", $"DVD-{shape}: Fokus/Aktiv ändern weder Schriftfarbe noch TextOpacity oder Schriftfamilie");
                    var contour = state.Children.OfType<Border>().Single(item => Equals(item.Tag, "dvd-focus-outline"));
                    Assert(contour.BorderThickness == new Thickness(6) && ((SolidColorBrush)contour.Background).Color.A == 0, $"DVD-{shape}: nur farbige Kontur mit transparentem Inneren");
                    var a = Pixels(RenderElement(normal)); var b = Pixels(RenderElement(state)); var width = (int)button.Width; var height = (int)button.Height; var same = true;
                    for (var y = 7; y < height - 7 && same; y++) for (var x = 7; x < width - 7; x++) for (var channel = 0; channel < 4; channel++) if (a[(y * width + x) * 4 + channel] != b[(y * width + x) * 4 + channel]) same = false;
                    Assert(same, $"DVD-{shape}: Buttoninnenraum einschließlich gerenderter Schrift bleibt pixelgleich");
                }
            }
            var first = page.Elements.First(item => item.Kind == ElementKind.Button);
            var oldFocus = Path.Combine(Path.GetDirectoryName(args[0])!, "menus", $"focus-{page.Id}-{first.Id}.png");
            if (File.Exists(oldFocus))
            {
                using var stream = File.OpenRead(oldFocus); var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                var bitmap = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0); var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4]; bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
                Console.WriteLine($"OLD-FOCUS {frame.PixelWidth}x{frame.PixelHeight}: maximumAlpha={Enumerable.Range(0, frame.PixelWidth * frame.PixelHeight).Max(index => pixels[index * 4 + 3])}");
            }
            Console.WriteLine("OUTPUT " + folder); application.Shutdown(); return 0;
        }
        catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
    }

    private static BitmapSource Render(Canvas canvas, int width, int height)
    {
        canvas.Measure(new Size(1920, 1080)); canvas.Arrange(new Rect(0, 0, 1920, 1080)); canvas.UpdateLayout();
        var drawing = new DrawingVisual(); using (var context = drawing.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(width / 1920d, height / 1080d));
            context.DrawRectangle(new VisualBrush(canvas), null, new Rect(0, 0, 1920, 1080)); context.Pop();
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(drawing); return bitmap;
    }
    private static void Save(BitmapSource bitmap, string path) { var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using var stream = File.Create(path); encoder.Save(stream); }
    private static BitmapSource RenderElement(FrameworkElement element)
    {
        element.Measure(new Size(element.Width, element.Height)); element.Arrange(new Rect(0, 0, element.Width, element.Height)); element.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)element.Width, (int)element.Height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(element); return bitmap;
    }
    private static byte[] Pixels(BitmapSource bitmap) { var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4]; bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0); return pixels; }
    private static void Pump(Task task, Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame(); _ = task.ContinueWith(_ => dispatcher.BeginInvoke(new Action(() => frame.Continue = false)), TaskScheduler.Default);
        Dispatcher.PushFrame(frame); task.GetAwaiter().GetResult();
    }
    private static void Assert(bool condition, string description) { if (!condition) throw new Exception("FAIL: " + description); Console.WriteLine("PASS: " + description); }
    private static void Run(string file, params string[] arguments)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info)!; var error = process.StandardError.ReadToEnd(); process.WaitForExit(); if (process.ExitCode != 0) throw new Exception(error);
    }
}
#endif
