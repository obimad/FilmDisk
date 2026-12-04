using System.Windows.Input;
using Brennsuite.Core;

namespace Brennsuite.App;

/// <summary>Preview behavior mirrors the directional links and return behavior authored on disc.</summary>
public static class PreviewRules
{
    public static bool ShouldLoop(double positionSeconds, double startSeconds, double durationSeconds) =>
        double.IsFinite(positionSeconds) && double.IsFinite(startSeconds) && double.IsFinite(durationSeconds)
        && durationSeconds > 0 && positionSeconds >= Math.Max(0, startSeconds) + durationSeconds;

    public static int Nearest(IReadOnlyList<MenuElement> buttons, int current, Key direction)
    {
        if (buttons.Count == 0) return 0;
        current = Math.Clamp(current, 0, buttons.Count - 1);
        var source = buttons[current]; var cx = source.X + source.Width / 2; var cy = source.Y + source.Height / 2;
        var candidates = buttons.Select((button, index) => new { Index = index, Dx = button.X + button.Width / 2 - cx, Dy = button.Y + button.Height / 2 - cy })
            .Where(item => item.Index != current && (direction switch { Key.Up => item.Dy < 0, Key.Down => item.Dy > 0, Key.Left => item.Dx < 0, Key.Right => item.Dx > 0, _ => false }))
            .OrderBy(item => Math.Sqrt(item.Dx * item.Dx + item.Dy * item.Dy) + 2 * (direction is Key.Up or Key.Down ? Math.Abs(item.Dx) : Math.Abs(item.Dy)));
        return candidates.FirstOrDefault()?.Index ?? current;
    }

    public static MenuPage? ReturnMenu(DiscProject project, MediaAsset? film, string? callingMenuId, bool intro)
    {
        if (intro) return project.Menus.FirstOrDefault();
        return project.Menus.FirstOrDefault(x => x.Id == film?.ReturnMenuId)
            ?? project.Menus.FirstOrDefault(x => x.Id == callingMenuId)
            ?? project.Menus.FirstOrDefault();
    }

    public static string? ChapterNote(MediaInfo? info, double seconds)
    {
        if (info is not { FullScanCompleted: true } || info.KeyframeSeconds.Count == 0 || !double.IsFinite(seconds)) return null;
        var frame = info.Fps > 0 ? 1 / info.Fps : .04;
        if (info.KeyframeSeconds.Any(key => Math.Abs(key - seconds) <= frame + 1e-8)) return null;
        var previous = info.KeyframeSeconds.Where(key => key <= seconds).DefaultIfEmpty(0).Max();
        return $"Bei unveränderter Übernahme nächster vorheriger Einsprungpunkt: {TimeSpan.FromSeconds(Math.Max(0, previous)):hh\\:mm\\:ss\\.fff} (Abweichung {seconds - previous:0.###} s)";
    }
}
