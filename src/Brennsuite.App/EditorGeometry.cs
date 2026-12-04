using System.Windows;
using Brennsuite.Core;

namespace Brennsuite.App;

public enum AlignmentOperation { Left, Right, Top, Bottom, HorizontalCenter, VerticalCenter }
public enum FormatScope { Selection, Page, AllMenus }
public sealed record SnapResult(Rect Bounds, double? VerticalGuide = null, double? HorizontalGuide = null);

/// <summary>Design-space operations shared by pointer interaction and deterministic editor verification.</summary>
public static class EditorGeometry
{
    public static Rect Bounds(IEnumerable<MenuElement> elements)
    {
        var result = Rect.Empty;
        foreach (var item in elements) result.Union(new Rect(item.X, item.Y, item.Width, item.Height));
        return result;
    }

    public static SnapResult Move(Rect initial, Vector delta, IEnumerable<MenuElement> others, bool grid, bool magnetic, double gridSize = 20, double tolerance = 8)
    {
        var rawX = initial.X + delta.X; var rawY = initial.Y + delta.Y;
        var x = grid ? Math.Round(rawX / gridSize) * gridSize : rawX;
        var y = grid ? Math.Round(rawY / gridSize) * gridSize : rawY;
        double? guideX = null, guideY = null;
        if (magnetic)
        {
            var targets = others.ToArray();
            var snapX = Match([rawX, rawX + initial.Width / 2, rawX + initial.Width], new[] { 0d, 960d, 1920d }.Concat(targets.SelectMany(item => new[] { item.X, item.X + item.Width / 2, item.X + item.Width })), tolerance);
            var snapY = Match([rawY, rawY + initial.Height / 2, rawY + initial.Height], new[] { 0d, 540d, 1080d }.Concat(targets.SelectMany(item => new[] { item.Y, item.Y + item.Height / 2, item.Y + item.Height })), tolerance);
            if (snapX.HasValue) { x = rawX + snapX.Value.Offset; guideX = snapX.Value.Target; }
            if (snapY.HasValue) { y = rawY + snapY.Value.Offset; guideY = snapY.Value.Target; }
        }
        x = Math.Clamp(x, 0, Math.Max(0, 1920 - initial.Width)); y = Math.Clamp(y, 0, Math.Max(0, 1080 - initial.Height));
        return new SnapResult(new Rect(x, y, initial.Width, initial.Height), guideX, guideY);
    }

    public static SnapResult Resize(Rect initial, Vector delta, IEnumerable<MenuElement> others, bool grid, bool magnetic, double gridSize = 20, double tolerance = 8)
    {
        var rawRight = initial.Right + delta.X; var rawBottom = initial.Bottom + delta.Y;
        var right = grid ? Math.Round(rawRight / gridSize) * gridSize : rawRight;
        var bottom = grid ? Math.Round(rawBottom / gridSize) * gridSize : rawBottom;
        double? guideX = null, guideY = null;
        if (magnetic)
        {
            var targets = others.ToArray();
            var sx = Match([rawRight], new[] { 0d, 960d, 1920d }.Concat(targets.SelectMany(item => new[] { item.X, item.X + item.Width / 2, item.X + item.Width })), tolerance);
            var sy = Match([rawBottom], new[] { 0d, 540d, 1080d }.Concat(targets.SelectMany(item => new[] { item.Y, item.Y + item.Height / 2, item.Y + item.Height })), tolerance);
            if (sx.HasValue) { right = rawRight + sx.Value.Offset; guideX = sx.Value.Target; }
            if (sy.HasValue) { bottom = rawBottom + sy.Value.Offset; guideY = sy.Value.Target; }
        }
        right = Math.Clamp(right, Math.Min(1920, initial.X + 20), 1920); bottom = Math.Clamp(bottom, Math.Min(1080, initial.Y + 20), 1080);
        return new SnapResult(new Rect(initial.X, initial.Y, right - initial.X, bottom - initial.Y), guideX, guideY);
    }

    private static (double Offset, double Target)? Match(IEnumerable<double> moving, IEnumerable<double> targets, double tolerance)
    {
        var pairs = moving.SelectMany(value => targets.Select(target => (Offset: target - value, Target: target))).Where(pair => Math.Abs(pair.Offset) <= tolerance).OrderBy(pair => Math.Abs(pair.Offset));
        return pairs.Select(pair => ((double Offset, double Target)?)pair).FirstOrDefault();
    }

    public static void Align(IReadOnlyCollection<MenuElement> elements, AlignmentOperation operation)
    {
        if (elements.Count == 0) return; var bounds = Bounds(elements);
        foreach (var item in elements)
            switch (operation)
            {
                case AlignmentOperation.Left: item.X = bounds.Left; break;
                case AlignmentOperation.Right: item.X = bounds.Right - item.Width; break;
                case AlignmentOperation.Top: item.Y = bounds.Top; break;
                case AlignmentOperation.Bottom: item.Y = bounds.Bottom - item.Height; break;
                case AlignmentOperation.HorizontalCenter: item.X = bounds.Left + (bounds.Width - item.Width) / 2; break;
                case AlignmentOperation.VerticalCenter: item.Y = bounds.Top + (bounds.Height - item.Height) / 2; break;
            }
    }

    public static void Distribute(IReadOnlyCollection<MenuElement> elements, bool horizontal)
    {
        if (elements.Count < 3) throw new InvalidOperationException("Zum Verteilen werden mindestens drei Objekte benötigt. Bei einer Auswahl werden alle Buttons der Menüseite verwendet.");
        var sorted = elements.OrderBy(item => horizontal ? item.X : item.Y).ToArray();
        double Position(MenuElement item) => horizontal ? item.X : item.Y;
        double Size(MenuElement item) => horizontal ? item.Width : item.Height;
        var span = Position(sorted[^1]) + Size(sorted[^1]) - Position(sorted[0]);
        var gap = (span - sorted.Sum(Size)) / (sorted.Length - 1);
        if (gap < -1e-7) throw new InvalidOperationException("Zwischen den äußeren Objekten ist zu wenig Platz für gleiche freie Abstände. Verschiebe zuerst die äußeren Objekte weiter auseinander oder verkleinere die Objekte.");
        gap = Math.Max(0, gap); var next = Position(sorted[0]) + Size(sorted[0]) + gap;
        for (var index = 1; index < sorted.Length - 1; index++)
        {
            if (horizontal) sorted[index].X = next; else sorted[index].Y = next;
            next += Size(sorted[index]) + gap;
        }
    }

    public static void ApplyFont(MenuElement source, IEnumerable<MenuElement> targets)
    {
        foreach (var target in targets.Where(item => item.Kind != ElementKind.Image))
        {
            target.FontFamily = source.FontFamily; target.FontSize = source.FontSize; target.Bold = source.Bold; target.Italic = source.Italic;
            target.TextAlignment = source.TextAlignment; target.Color = source.Color; target.TextOpacity = source.TextOpacity;
        }
    }

    public static void ApplyButton(MenuElement source, IEnumerable<MenuElement> targets, bool size)
    {
        var buttons = targets.Where(item => item.Kind == ElementKind.Button).ToArray();
        if (size && buttons.Any(item => item.X + source.Width > 1920 || item.Y + source.Height > 1080))
            throw new InvalidOperationException("Die gewählte Buttongröße würde mindestens ein Zielobjekt über den Bühnenrand vergrößern. Größe deaktivieren oder Zielobjekte zuerst verschieben.");
        foreach (var target in buttons)
        {
            target.Shape = source.Shape; target.Fill = source.Fill; target.FocusColor = source.FocusColor; target.ActiveColor = source.ActiveColor; target.Opacity = source.Opacity;
            if (size) { target.Width = source.Width; target.Height = source.Height; }
        }
    }
}
