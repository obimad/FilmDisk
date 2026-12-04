using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Brennsuite.App;
using Brennsuite.Core;

internal static class ChapterChecks
{
    public static void Run(Action<bool, string> assert)
    {
        var window = new MainWindow();
        object Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
        object? Call(string name, params object?[] values) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, values);
        void Set(string name, object value) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, value);
        var project = (DiscProject)Field("_project");
        var first = new MediaAsset { Name = "Hauptfilm", Info = new MediaInfo { DurationSeconds = 30, Fps = 25 } };
        var bonus = new MediaAsset { Name = "Bonusclip", Role = MediaRole.Bonus, Info = first.Info };
        project.Media.Add(first); project.Media.Add(bonus); project.Media.Add(new MediaAsset { Name = "Intro", Role = MediaRole.Intro });
        Call("ResetProject");
        var tabs = (TabControl)Field("_tabs");
        assert(tabs.Items.Cast<TabItem>().Select(tab => tab.Header!.ToString()!.Split("  ")[1]).SequenceEqual(new[] { "Medien", "Kapitel", "Menü gestalten", "Vorschau", "Ausgabe", "Disc-Archiv & Brennen" }), "Kapitelbereich steht zwischen Medien und Menügestaltung");
        tabs.SelectedIndex = 1;
        var films = (ListBox)Field("_chapterFilms"); var chapters = (ListBox)Field("_chapterList");
        assert(films.Items.Count == 2 && films.SelectedItem == first, "Kapitelbereich übernimmt gewählten Film und bietet Hauptfilm und Bonus ohne Intro");
        assert(!((Button)Field("_chapterAdd")).IsEnabled && ((TextBlock)Field("_chapterMessage")).Text.Contains("nicht gefunden"), "Fehlende Vorschauquelle lässt keine scheinbar gültigen Kapitel zu");
        Set("_chapterOpened", true); Call("SeekChapter", 12.02); Call("AddChapterAtPlayhead");
        assert(first.Chapters.Count == 1 && Math.Abs(first.Chapters[0].Seconds - 12) < .00001 && (bool)Field("_dirty"), "Marke setzen speichert sichtbare Position im ausgewählten Film und markiert ungespeichert");
        Call("AddChapterAtPlayhead");
        assert(first.Chapters.Count == 1 && ((TextBlock)Field("_chapterMessage")).Text.Contains("bereits"), "Marke am selben Bild wird gewählt statt dupliziert");
        var name = (TextBox)Field("_chapterName"); name.Text = "Die Begegnung";
        assert(first.Chapters[0].Name == "Die Begegnung", "Kapitelname ist direkt bearbeitbar");
        var target = project.Menus[0].Elements.First(element => element.Kind == ElementKind.Button);
        target.Action = ActionKind.Chapter; target.TargetId = first.Id; target.ChapterSeconds = first.Chapters[0].Seconds;
        var actions = new StackPanel(); Call("BuildActionSection", actions, target);
        assert(actions.Children.OfType<ComboBox>().Any(combo => combo.Items.Cast<object>().Any(option => option.GetType().GetProperty("Label")?.GetValue(option)?.ToString()?.Contains("Die Begegnung") == true)), "Visuell gesetzte und benannte Marke erscheint unmittelbar als Menübuttonziel");
        films.SelectedItem = bonus;
        assert(chapters.Items.Count == 0 && first.Chapters.Count == 1, "Filmwechsel trennt Kapitel und lässt bisherige Marken erhalten");
        tabs.SelectedIndex = 0; ((ListBox)Field("_media")).SelectedItem = first; tabs.SelectedIndex = 1;
        assert(films.SelectedItem == first && chapters.Items.Count == 1 && (double)Field("_chapterPosition") == 0, "Medienauswahl wird beim Wechsel in Kapitel übernommen und setzt die Position beim Filmwechsel zurück");
        Call("SetEditingEnabled", false);
        assert(tabs.Items.Cast<TabItem>().Where(tab => tab.Tag!.ToString() != "Output").All(tab => !tab.IsEnabled), "Laufende Ausgabe sperrt auch den neuen Kapitelbereich");
        Call("SetEditingEnabled", true); tabs.SelectedIndex = 2;
        assert(!(bool)Field("_chapterOpened") && !((System.Windows.Threading.DispatcherTimer)Field("_chapterTimer")).IsEnabled, "Tabwechsel schließt Kapitelplayer und stoppt Timer");
        Call("StopChapterPlayback");
    }
}
