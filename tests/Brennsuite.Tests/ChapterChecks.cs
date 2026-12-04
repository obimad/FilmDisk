using Brennsuite.Core;

internal static class ChapterChecks
{
    public static async Task Run(Action<string, bool> check)
    {
        var film = new MediaAsset { Name = "Kapiteltest", Info = new MediaInfo { DurationSeconds = 10, Fps = 25 } };
        var later = ChapterEditing.AddAt(film, 7.01); var earlier = ChapterEditing.AddAt(film, 2.025);
        check("Kapitelauswahl wird auf Quellbilder gerundet und zeitlich sortiert", film.Chapters.SequenceEqual(new[] { earlier, later }) && Math.Abs(earlier.Seconds - 2.04) < .00001);
        check("Erneutes Setzen im selben Bild dupliziert keine Kapitel", ReferenceEquals(earlier, ChapterEditing.AddAt(film, 2.04)) && film.Chapters.Count == 2);
        check("Filmende wird auf das letzte Bild vor Laufzeit begrenzt", Math.Abs(ChapterEditing.AddAt(film, 10).Seconds - 9.96) < .00001);
        check("Negative Position wird auf Filmanfang begrenzt", ChapterEditing.AddAt(film, -3).Seconds == 0);
        var invalid = 0;
        foreach (var asset in new[] { new MediaAsset(), new MediaAsset { Role = MediaRole.Intro, Info = film.Info }, new MediaAsset { Info = new MediaInfo { DurationSeconds = double.NaN } } })
            try { ChapterEditing.AddAt(asset, 1); } catch (ArgumentException) { invalid++; }
        try { ChapterEditing.AddAt(film, double.NaN); } catch (ArgumentException) { invalid++; }
        check("Fehlende Laufzeit, Intro und ungültige Position werden abgewiesen", invalid == 4);
        var project = DiscProject.CreateDefault(); project.Media.Add(film);
        var linked = new MenuElement { TargetId = film.Id, Action = ActionKind.Chapter, ChapterSeconds = earlier.Seconds };
        var other = new MenuElement { TargetId = "anderer-film", Action = ActionKind.Chapter, ChapterSeconds = earlier.Seconds };
        project.Menus[0].Elements.Add(linked); project.Menus[0].Elements.Add(other);
        check("Kapitelverweise werden filmspezifisch gefunden", ChapterEditing.References(project, film, earlier).SequenceEqual(new[] { linked }));
        ChapterEditing.Remove(project, film, earlier);
        check("Löschen setzt nur betroffene Menübuttons auf Filmstart", !film.Chapters.Contains(earlier) && linked.Action == ActionKind.PlayFilm && linked.ChapterSeconds == 0 && other.Action == ActionKind.Chapter);
        var filename = Path.Combine(Path.GetTempPath(), "filmdisk-chapters-" + Guid.NewGuid().ToString("N") + ".json");
        try { await ProjectStore.SaveAsync(project, filename); var loaded = await ProjectStore.LoadAsync(filename); check("Kapitelname und Bildposition überstehen Speichern und Laden", loaded.Media[0].Chapters.Select(c => (c.Name, c.Seconds)).SequenceEqual(film.Chapters.Select(c => (c.Name, c.Seconds)))); }
        finally { File.Delete(filename); }
    }
}
