namespace Brennsuite.Core;

/// <summary>Shared rules for chapter positions and their menu references.</summary>
public static class ChapterEditing
{
    public static double FrameDuration(MediaAsset film) => film.Info is { Fps: > 0 and <= 240 } info && double.IsFinite(info.Fps) ? 1 / info.Fps : .001;

    public static double Position(MediaAsset film, double seconds)
    {
        var duration = film.Info?.DurationSeconds ?? 0;
        if (film.Role == MediaRole.Intro || !double.IsFinite(duration) || duration <= 0 || !double.IsFinite(seconds))
            throw new ArgumentException("Für Kapitel wird ein analysierter Hauptfilm oder Bonusclip mit gültiger Laufzeit benötigt.");
        var step = FrameDuration(film);
        var lastFrame = Math.Max(0, Math.Ceiling(duration / step) - 1);
        return Math.Clamp(Math.Round(Math.Clamp(seconds, 0, duration) / step), 0, lastFrame) * step;
    }

    public static Chapter AddAt(MediaAsset film, double seconds)
    {
        var position = Position(film, seconds);
        var existing = film.Chapters.FirstOrDefault(chapter => Math.Abs(chapter.Seconds - position) < FrameDuration(film) / 2 + .000001);
        if (existing != null) return existing;
        var number = film.Chapters.Count + 1;
        while (film.Chapters.Any(chapter => chapter.Name == $"Kapitel {number}")) number++;
        var added = new Chapter { Name = $"Kapitel {number}", Seconds = position };
        film.Chapters.Add(added);
        var sorted = film.Chapters.OrderBy(chapter => chapter.Seconds).ToArray();
        for (var index = 0; index < sorted.Length; index++) film.Chapters.Move(film.Chapters.IndexOf(sorted[index]), index);
        return added;
    }

    public static MenuElement[] References(DiscProject project, MediaAsset film, Chapter chapter) => project.Menus
        .SelectMany(page => page.Elements).Where(button => button.Kind == ElementKind.Button && button.Action == ActionKind.Chapter && button.TargetId == film.Id && Math.Abs(button.ChapterSeconds - chapter.Seconds) < .000001).ToArray();

    /// <summary>Call after confirming that linked buttons should return to the film start.</summary>
    public static void Remove(DiscProject project, MediaAsset film, Chapter chapter)
    {
        if (!film.Chapters.Contains(chapter)) return;
        foreach (var button in References(project, film, chapter)) { button.Action = ActionKind.PlayFilm; button.ChapterSeconds = 0; }
        film.Chapters.Remove(chapter);
    }
}
