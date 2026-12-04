using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brennsuite.App;
using Brennsuite.Core;

internal static class ChapterPreviewChecks
{
    public static async Task Run(string source, Action<bool, string> assert)
    {
        var editor = new MainWindow();
        object Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(editor)!;
        object? Call(string name, params object?[] values) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(editor, values);
        var project = (DiscProject)Field("_project"); project.Name = "Filmabend";
        var folder = Path.Combine(Path.GetTempPath(), "FilmDisk-chapters-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        project.OutputFolder = folder; project.WorkFolder = Path.Combine(folder, "disc-files");
        var info = await new SuiteService().ProbeAsync(Path.GetFullPath(source));
        var film = new MediaAsset { Name = "Hauptfilm · Vorschautest", Path = Path.GetFullPath(source), Info = info };
        film.Chapters.Add(new Chapter { Name = "Filmanfang" }); project.Media.Add(film);
        project.Media.Add(new MediaAsset { Name = "Bonusclip", Role = MediaRole.Bonus });
        Call("ResetProject");
        var surface = (FrameworkElement)editor.Content; editor.Content = null;
        var host = new Window { Title = "FilmDisk – Kapitelvorschau prüfen", Width = 1250, Height = 800, ShowActivated = false, ShowInTaskbar = false, Content = surface, Resources = editor.Resources, Background = editor.Background, Foreground = editor.Foreground, FontFamily = editor.FontFamily, FontSize = editor.FontSize };
        try
        {
            var player = (MediaElement)Field("_chapterPlayer"); player.Volume = 0;
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            player.MediaOpened += (_, _) => opened.TrySetResult();
            player.MediaFailed += (_, e) => opened.TrySetException(e.ErrorException);
            host.Show(); MetalTheme.Apply(host, "NightBlue"); ((TabControl)Field("_tabs")).SelectedIndex = 1;
            await opened.Task.WaitAsync(TimeSpan.FromSeconds(15));
            assert((bool)Field("_chapterOpened") && player.NaturalVideoWidth > 0, "Echte H.264-Datei öffnet mit dekodierter Videovorschau");
            var input = (TextBox)Field("_chapterJump"); input.Text = "00:00:01.250"; Call("JumpToChapterTime");
            await Task.Delay(250);
            ((Button)Field("_chapterAdd")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(info.Fps == 24 && film.Chapters.Count == 2 && Math.Abs(film.Chapters[1].Seconds - 1.25) < .001, "Zeitansprung und echter Marke-setzen-Button übernehmen Bild 30 bei 24 fps");
            Call("SeekChapter", 1.25 + ChapterEditing.FrameDuration(film));
            assert(Math.Abs((double)Field("_chapterPosition") - 31.0 / 24) < .001, "Einzelbildschritt bewegt Vorschau zum nächsten Quellbild");
            Call("ToggleChapterPlayback"); await Task.Delay(600); Call("ToggleChapterPlayback");
            assert((double)Field("_chapterPosition") > 1.3 && !(bool)Field("_chapterPlaying"), "Abspielen und Pause folgen der echten Medienposition");
            ((ListBox)Field("_chapterList")).SelectedIndex = 0; ((ListBox)Field("_chapterList")).SelectedIndex = 1;
            assert(Math.Abs((double)Field("_chapterPosition") - 1.25) < .001, "Klick auf vorhandene Marke springt zur gespeicherten Position");
            ((TextBox)Field("_chapterName")).Text = "Die Begegnung";
            surface.UpdateLayout(); await Task.Delay(250);
            var width = (int)Math.Ceiling(surface.ActualWidth); var height = (int)Math.Ceiling(surface.ActualHeight);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(surface);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap)); var screenshot = Path.Combine(folder, "chapters.png"); using (var stream = File.Create(screenshot)) png.Save(stream);
            assert(surface.ActualHeight < 800 && ((ListBox)Field("_chapterFilms")).ActualHeight > 100 && player.ActualHeight > 150, "Kapitelarbeitsfläche passt ins 1250×800-Fenster ohne Formularscrollleiste");
            Console.WriteLine("CHAPTER-SCREENSHOT " + screenshot);
            var file = Path.Combine(folder, "chapters.brennsuite.json"); await ProjectStore.SaveAsync(project, file);
            var loaded = await ProjectStore.LoadAsync(file); assert(loaded.Media[0].Chapters[1].Name == "Die Begegnung", "Visuell gesetzte Marke wird im echten Projektspeicher erhalten");
            // A neutral one-title fixture connects this actual GUI result to the ISO integration runner.
            project.Media.Remove(project.Media[1]); project.Quality = RenderQuality.Fast;
            project.Menus.Remove(project.Menus[1]); var menu = project.Menus[0]; menu.DurationSeconds = 2;
            var start = menu.Elements.First(element => element.Kind == ElementKind.Button); start.TargetId = film.Id;
            var chapterButton = menu.Elements.Last(); chapterButton.Text = "Die Begegnung"; chapterButton.Action = ActionKind.Chapter; chapterButton.TargetId = film.Id; chapterButton.ChapterSeconds = 1.25;
            var job = Path.Combine(folder, "chapter-job.json"); await File.WriteAllTextAsync(job, System.Text.Json.JsonSerializer.Serialize(new { project }, ProjectStore.Options));
            Console.WriteLine("CHAPTER-INTEGRATION " + job);
            ((TabControl)Field("_tabs")).SelectedIndex = 2;
            assert(player.Source == null && !(bool)Field("_chapterOpened"), "Beim Verlassen wird der echte Decoder geschlossen");
        }
        finally { Call("StopChapterPlayback"); host.Close(); }
    }
}
