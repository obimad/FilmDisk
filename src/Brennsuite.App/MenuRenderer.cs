using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Brennsuite.Core;

namespace Brennsuite.App;

/// <summary>One composition implementation for editing, preview, and full-resolution authoring assets.</summary>
public static class MenuRenderer
{
    private static readonly Dictionary<string, (long Stamp, long Length, BitmapImage Image)> ImageCache = new(StringComparer.OrdinalIgnoreCase);
    public static Brush Brush(string value, string fallback = "#FFFFFF")
    {
        try { return (Brush)new BrushConverter().ConvertFromString(value)!; }
        catch { return (Brush)new BrushConverter().ConvertFromString(fallback)!; }
    }

    public static BitmapImage? LoadImage(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            var file = new FileInfo(path); var key = file.FullName;
            if (ImageCache.TryGetValue(key, out var cached) && cached.Stamp == file.LastWriteTimeUtc.Ticks && cached.Length == file.Length) return cached.Image;
            var image = new BitmapImage();
            image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(System.IO.Path.GetFullPath(path));
            image.EndInit(); image.Freeze(); if (ImageCache.Count >= 48) ImageCache.Clear(); ImageCache[key] = (file.LastWriteTimeUtc.Ticks, file.Length, image); return image;
        }
        catch { return null; }
    }

    public static Canvas Compose(MenuPage page, bool transparent = false, string? thumbnail = null, string? focused = null, string? active = null, bool dvdHighlight = false)
    {
        var canvas = new Canvas { Width = 1920, Height = 1080, ClipToBounds = true,
            Background = transparent ? Brushes.Transparent : Brush(page.BackgroundColor, "#101D2C") };
        if (!transparent)
        {
            var image = LoadImage(page.BackgroundIsVideo ? thumbnail ?? "" : page.BackgroundPath);
            if (image != null) canvas.Children.Add(new Image { Width = 1920, Height = 1080, Source = image, Stretch = Stretch.UniformToFill, IsHitTestVisible = false });
        }
        foreach (var element in page.Elements)
        {
            var visual = CreateElement(element, element.Id == focused, element.Id == active, dvdHighlight);
            Canvas.SetLeft(visual, element.X); Canvas.SetTop(visual, element.Y);
            visual.Tag = element; canvas.Children.Add(visual);
        }
        return canvas;
    }

    public static FrameworkElement CreateElement(MenuElement element, bool focused = false, bool active = false, bool dvdHighlight = false)
    {
        var width = double.IsFinite(element.Width) ? Math.Clamp(element.Width, 1, 1920) : 100;
        var height = double.IsFinite(element.Height) ? Math.Clamp(element.Height, 1, 1080) : 100;
        var root = new Grid { Width = width, Height = height, Background = Brushes.Transparent };
        var graphicOpacity = double.IsFinite(element.Opacity) ? Math.Clamp(element.Opacity, 0, 1) : 1;
        var image = LoadImage(element.ImagePath);
        if (element.Kind == ElementKind.Image)
        {
            if (image != null) root.Children.Add(new Image { Source = image, Stretch = Stretch.Uniform, Opacity = graphicOpacity, Tag = "graphic-surface" });
            return root;
        }
        if (element.Kind == ElementKind.Button)
        {
            var fill = Brush(!dvdHighlight && active ? element.ActiveColor : !dvdHighlight && focused ? element.FocusColor : element.Fill, "#263B50");
            if (element.Shape == ButtonShape.Arrow)
            {
                root.Children.Add(new Polygon { Points = new PointCollection { new(0, 0), new(width - Math.Min(width / 3, height / 2), 0), new(width, height / 2), new(width - Math.Min(width / 3, height / 2), height), new(0, height) }, Fill = fill, Opacity = graphicOpacity, Tag = "graphic-surface" });
            }
            else if (element.Shape != ButtonShape.Text)
            {
                var border = new Border { Background = fill, CornerRadius = element.Shape == ButtonShape.Rounded ? new CornerRadius(Math.Min(20, height / 4)) : new CornerRadius(0), Opacity = graphicOpacity, Tag = "graphic-surface" };
                if (element.Shape == ButtonShape.Thumbnail && image != null)
                {
                    border.BorderBrush = fill; border.BorderThickness = !dvdHighlight && (focused || active) ? new Thickness(6) : new Thickness(0);
                    border.Child = new Image { Source = image, Stretch = Stretch.UniformToFill };
                }
                root.Children.Add(border);
            }
            if (dvdHighlight && (focused || active))
                root.Children.Add(new Border { BorderBrush = Brush(active ? element.ActiveColor : element.FocusColor), BorderThickness = new Thickness(6), Background = Brushes.Transparent, IsHitTestVisible = false, Tag = "dvd-focus-outline" });
        }
        FontFamily font;
        try { font = new FontFamily(element.FontFamily); } catch { font = new FontFamily("Segoe UI"); }
        root.Children.Add(new TextBlock
        {
            Text = element.Text, Foreground = Brush(!dvdHighlight && element.Kind == ElementKind.Button && element.Shape == ButtonShape.Text ? active ? element.ActiveColor : focused ? element.FocusColor : element.Color : element.Color),
            FontFamily = font, FontSize = double.IsFinite(element.FontSize) ? Math.Clamp(element.FontSize, 1, 500) : 42,
            FontWeight = element.Bold ? FontWeights.Bold : FontWeights.Normal, FontStyle = element.Italic ? FontStyles.Italic : FontStyles.Normal, TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center, TextAlignment = element.TextAlignment switch { "Left" => TextAlignment.Left, "Right" => TextAlignment.Right, _ => TextAlignment.Center },
            Margin = element.Kind == ElementKind.Text ? new Thickness(0) : new Thickness(16, 0, 16, 0), IsHitTestVisible = false
            , Opacity = double.IsFinite(element.TextOpacity) ? Math.Clamp(element.TextOpacity, 0, 1) : 1, Tag = "element-text"
        });
        return root;
    }

    public static async Task RenderAsync(DiscProject project, string folder)
    {
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            Directory.CreateDirectory(folder);
            foreach (var page in project.Menus)
            {
                Write(Compose(page), System.IO.Path.Combine(folder, $"page-{page.Id}.png"));
                Write(Compose(page, true), System.IO.Path.Combine(folder, $"overlay-{page.Id}.png"));
                if (project.Format == DiscFormat.Dvd)
                {
                    WriteNativeDvd(Compose(page), System.IO.Path.Combine(folder, $"page-dvd-{page.Id}.png"), project.Pal ? 576 : 480);
                    WriteNativeDvd(Compose(page, true), System.IO.Path.Combine(folder, $"overlay-dvd-{page.Id}.png"), project.Pal ? 576 : 480);
                }
                foreach (var button in page.Elements.Where(x => x.Kind == ElementKind.Button))
                {
                    Write(CreateElement(button, true), System.IO.Path.Combine(folder, $"focus-{page.Id}-{button.Id}.png"));
                    Write(CreateElement(button, active: true), System.IO.Path.Combine(folder, $"active-{page.Id}-{button.Id}.png"));
                }
            }
        });
    }

    private static void WriteNativeDvd(Canvas canvas, string path, int height)
    {
        // Keep 1920×1080 layout coordinates, but rasterize glyph vectors directly at DVD resolution.
        TextOptions.SetTextRenderingMode(canvas, TextRenderingMode.Grayscale);
        canvas.Measure(new Size(1920, 1080)); canvas.Arrange(new Rect(0, 0, 1920, 1080)); canvas.UpdateLayout();
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(720d / 1920, height / 1080d));
            context.DrawRectangle(new VisualBrush(canvas), null, new Rect(0, 0, 1920, 1080));
            context.Pop();
        }
        var bitmap = new RenderTargetBitmap(720, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }

    private static void Write(FrameworkElement canvas, string path)
    {
        var width = Math.Max(1, (int)Math.Ceiling(canvas.Width)); var height = Math.Max(1, (int)Math.Ceiling(canvas.Height));
        canvas.Measure(new Size(width, height)); canvas.Arrange(new Rect(0, 0, width, height)); canvas.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); png.Save(stream);
    }
}
