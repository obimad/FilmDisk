namespace Brennsuite.Core;

public static class ProjectValidator
{
    public static List<string> Validate(DiscProject p, bool checkFiles = true)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(p.Name)) errors.Add("Bitte einen Projekttitel eingeben.");
        if (!p.Media.Any(x => x.Role != MediaRole.Intro)) errors.Add("Mindestens einen Hauptfilm oder Bonusclip hinzufügen.");
        if (p.Media.Count(x => x.Role == MediaRole.Intro) > 1) errors.Add("Nur ein Startintro ist erlaubt.");
        if (p.Menus.Count == 0) errors.Add("Mindestens eine Menüseite ist erforderlich.");
        var ids = p.Media.Select(x => x.Id).Concat(p.Menus.Select(x => x.Id)).Concat(p.Menus.SelectMany(x => x.Elements).Select(x => x.Id)).ToList();
        if (ids.Distinct().Count() != ids.Count) errors.Add("Das Projekt enthält doppelte Objektkennungen.");
        foreach (var m in p.Media)
        {
            if (checkFiles && !File.Exists(m.Path)) errors.Add($"Datei fehlt: {m.Name} ({m.Path})");
            if (m.Chapters.Any(x => !double.IsFinite(x.Seconds) || x.Seconds < 0 || (m.Info != null && x.Seconds >= m.Info.DurationSeconds))) errors.Add($"Ungültige Kapitelposition in {m.Name}.");
            if(m.Info?.AudioStreams.Count(x=>x.Enabled) > (p.Format==DiscFormat.Dvd?8:32))errors.Add($"{m.Name}: Zu viele ausgewählte Tonspuren für das Disc-Format.");
        }
        foreach (var page in p.Menus)
        {
            if (!double.IsFinite(page.DurationSeconds) || page.DurationSeconds is < 1 or > 300) errors.Add($"{page.Name}: Menüdauer muss 1 bis 300 Sekunden betragen.");
            if (checkFiles && page.BackgroundPath.Length > 0 && !File.Exists(page.BackgroundPath)) errors.Add($"{page.Name}: Hintergrunddatei fehlt.");
            if (checkFiles && page.AudioPath.Length > 0 && !File.Exists(page.AudioPath)) errors.Add($"{page.Name}: Audiodatei fehlt.");
            var buttons = page.Elements.Where(x => x.Kind == ElementKind.Button).ToList();
            if (buttons.Count == 0) errors.Add($"{page.Name}: Die Seite hat keinen bedienbaren Button.");
            if (p.Format == DiscFormat.Dvd && buttons.Count > 18) errors.Add($"{page.Name}: Für DVD 16:9 sind höchstens 18 Buttons je Seite erlaubt.");
            if(p.Format!=DiscFormat.Dvd&&buttons.Count>32)errors.Add($"{page.Name}: Höchstens 32 Buttons pro Blu-ray-/UHD-Menüseite.");
            for(int n=0;n<buttons.Count;n++)for(int k=n+1;k<buttons.Count;k++){var a=buttons[n];var b=buttons[k];if(a.X<b.X+b.Width&&a.X+a.Width>b.X&&a.Y<b.Y+b.Height&&a.Y+a.Height>b.Y)errors.Add($"{page.Name}: Buttons „{a.Text}“ und „{b.Text}“ überlappen sich.");}
            foreach (var el in page.Elements)
            {
                if (!double.IsFinite(el.X + el.Y + el.Width + el.Height + el.FontSize + el.Opacity + el.TextOpacity) || el.X < 0 || el.Y < 0 || el.Width <= 0 || el.Height <= 0 || el.X + el.Width > 1920.1 || el.Y + el.Height > 1080.1 || el.FontSize <= 0 || el.Opacity is < 0 or > 1 || el.TextOpacity is <0 or >1) errors.Add($"{page.Name} / {el.Text}: Größe, Transparenz oder Position ungültig.");
                if (checkFiles && el.ImagePath.Length > 0 && !File.Exists(el.ImagePath)) errors.Add($"{page.Name}: Grafikdatei fehlt: {el.ImagePath}");
                if (el.Kind != ElementKind.Button) continue;
                if (el.Action is ActionKind.OpenMenu or ActionKind.Back)
                {
                    if (!p.Menus.Any(x => x.Id == el.TargetId)) errors.Add($"{page.Name} / {el.Text}: Zielmenü fehlt.");
                }
                else
                {
                    var target = p.Media.FirstOrDefault(x => x.Id == el.TargetId && x.Role != MediaRole.Intro);
                    if (target == null) errors.Add($"{page.Name} / {el.Text}: Zielfilm fehlt.");
                    else if (el.Action == ActionKind.Chapter && (!double.IsFinite(el.ChapterSeconds) || el.ChapterSeconds < 0 || target.Info != null && el.ChapterSeconds >= target.Info.DurationSeconds)) errors.Add($"{page.Name} / {el.Text}: Kapitelposition liegt außerhalb des Films.");
                }
            }
        }
        return errors;
    }
    public static List<string> ValidateOutput(OutputRequest output, IEnumerable<string> recorders)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(output.Path)) errors.Add("Bitte ein Ausgabeziel wählen.");
        if (output.Kind == OutputKind.Burn && !recorders.Contains(output.Recorder)) errors.Add("Kein passender Brenner ausgewählt.");
        if (output.Kind == OutputKind.Burn && !Enum.IsDefined(output.Verification)) errors.Add("Ungültige Prüfstufe nach dem Brennen.");
        return errors;
    }
}
