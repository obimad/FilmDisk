using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Brennsuite.Core;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private enum WorkspacePage { Media, Chapters, Menu, Preview, Output, Archive }
    private void AddWorkspace(WorkspacePage page, string title, UIElement content)
    {
        var tab = Tab(title, content); tab.Tag = page; _tabs.Items.Add(tab);
    }
    private bool IsWorkspace(WorkspacePage page) => _tabs.SelectedItem is TabItem tab && Equals(tab.Tag, page);
    private void SelectWorkspace(WorkspacePage page) => _tabs.SelectedItem = _tabs.Items.Cast<TabItem>().Single(tab => Equals(tab.Tag, page));

    private readonly ListBox _chapterFilms = new(), _chapterList = new();
    private readonly MediaElement _chapterPlayer = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, ScrubbingEnabled = true, Stretch = Stretch.Uniform };
    private readonly DispatcherTimer _chapterTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
    private readonly Slider _chapterTimeline = new() { Minimum = 0, Maximum = 1, TickPlacement = TickPlacement.BottomRight, IsMoveToPointEnabled = true, Margin = new Thickness(0, 10, 0, 4) };
    private readonly TextBlock _chapterClock = new() { FontFamily = new FontFamily("Consolas"), FontSize = 17, Margin = new Thickness(0, 8, 0, 3) };
    private readonly TextBlock _chapterMessage = new() { TextWrapping = TextWrapping.Wrap, Foreground = B("#A9C0D1"), Margin = new Thickness(0, 8, 0, 0), MinHeight = 42 };
    private readonly TextBlock _chapterCount = new() { Foreground = B("#A9C0D1"), Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBlock _chapterHint = new() { TextWrapping = TextWrapping.Wrap, Foreground = B("#F5C66C"), Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _chapterName = new(), _chapterJump = new() { Text = "00:00:00.000", Width = 135 };
    private readonly Button _chapterAdd = new() { Content = "＋ Kapitelmarke setzen", Background = B("#146E65") };
    private readonly WrapPanel _chapterControls = new();
    private Button? _chapterRemove, _chapterPlay;
    private MediaAsset? _chapterFilm, _chapterRequestedFilm;
    private bool _chapterOpened, _chapterPlaying, _chapterSync;
    private double _chapterPosition;

    private UIElement BuildChapters()
    {
        var root = new DockPanel { Margin = new Thickness(20) };
        var heading = Heading("Kapitel am Filmbild setzen", "Film wählen, zur gewünschten Stelle gehen und eine Marke setzen. Die Marken stehen später als Ziele für Menübuttons bereit.");
        DockPanel.SetDock(heading, Dock.Top); root.Children.Add(heading);
        var layout = new Grid(); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) }); layout.ColumnDefinitions.Add(new ColumnDefinition()); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) }); root.Children.Add(layout);
        var left = new DockPanel { Margin = new Thickness(0, 0, 16, 0) };
        var filmLabel = Heading("Filme", "Hauptfilm und Bonusclips"); DockPanel.SetDock(filmLabel, Dock.Top); left.Children.Add(filmLabel); left.Children.Add(_chapterFilms); layout.Children.Add(left);
        var center = new DockPanel { Margin = new Thickness(0, 0, 16, 0) }; Grid.SetColumn(center, 1); layout.Children.Add(center);
        var transport = new StackPanel(); DockPanel.SetDock(transport, Dock.Bottom); center.Children.Add(transport);
        transport.Children.Add(_chapterTimeline); transport.Children.Add(_chapterClock);
        _chapterPlay = Btn("▶ Abspielen", ToggleChapterPlayback); _chapterControls.Children.Add(_chapterPlay);
        _chapterControls.Children.Add(Btn("−1 Bild", () => SeekChapter(_chapterPosition - ChapterStep())));
        _chapterControls.Children.Add(Btn("+1 Bild", () => SeekChapter(_chapterPosition + ChapterStep())));
        _chapterControls.Children.Add(Btn("−5 s", () => SeekChapter(_chapterPosition - 5)));
        _chapterControls.Children.Add(Btn("+5 s", () => SeekChapter(_chapterPosition + 5)));
        transport.Children.Add(_chapterControls);
        var jump = new WrapPanel(); jump.Children.Add(_chapterJump); jump.Children.Add(Btn("Gehe zu", JumpToChapterTime)); _chapterJump.Margin = new Thickness(0, 0, 8, 7); transport.Children.Add(jump);
        _chapterAdd.Click += (_, _) => AddChapterAtPlayhead(); transport.Children.Add(_chapterAdd); transport.Children.Add(_chapterMessage);
        center.Children.Add(new Border { Background = Brushes.Black, BorderBrush = B("#304054"), BorderThickness = new Thickness(1), Child = _chapterPlayer, MinHeight = 150 });
        var right = new DockPanel(); Grid.SetColumn(right, 2); layout.Children.Add(right);
        var listHeader = Heading("Kapitelmarken", "Anklicken springt zur Marke."); listHeader.Children.Add(_chapterCount); DockPanel.SetDock(listHeader, Dock.Top); right.Children.Add(listHeader);
        var inspector = new StackPanel { Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(inspector, Dock.Bottom); right.Children.Add(inspector);
        Label(inspector, "Kapitelname"); inspector.Children.Add(_chapterName);
        _chapterRemove = Btn("Marke entfernen", RemoveSelectedChapter); inspector.Children.Add(_chapterRemove); inspector.Children.Add(_chapterHint);
        Note(inspector, "Filmanfang ist immer ein Sprungziel. Bei Streamcopy können Marken auf das vorherige Schlüsselbild rücken.");
        right.Children.Add(_chapterList);
        _chapterFilms.SelectionChanged += (_, _) => LoadChapterFilm(_chapterFilms.SelectedItem as MediaAsset);
        _chapterList.SelectionChanged += (_, _) => SelectChapterMark();
        _chapterName.TextChanged += (_, _) =>
        {
            if (_chapterSync || _chapterList.SelectedItem is not Chapter chapter) return;
            chapter.Name = _chapterName.Text; _chapterList.Items.Refresh(); Dirty();
        };
        _chapterTimeline.ValueChanged += (_, _) => { if (!_chapterSync && _chapterOpened) SeekChapter(_chapterTimeline.Value); };
        _chapterTimer.Tick += (_, _) =>
        {
            if (!_chapterOpened || !_chapterPlaying) return;
            _chapterPosition = _chapterPlayer.Position.TotalSeconds; UpdateChapterPosition();
        };
        _chapterPlayer.MediaOpened += (_, _) =>
        {
            if (_chapterFilm == null || !IsWorkspace(WorkspacePage.Chapters) || _chapterPlayer.Source?.LocalPath != System.IO.Path.GetFullPath(_chapterFilm.Path)) return;
            if (_chapterFilm.Info is not { DurationSeconds: > 0 } info || !double.IsFinite(info.DurationSeconds))
            { _chapterMessage.Text = "Bitte die Datei unter Medien zuerst analysieren, damit die Laufzeit bekannt ist."; return; }
            _chapterOpened = true; _chapterPlayer.Pause(); SetChapterControls(); SeekChapter(_chapterPosition);
            _chapterMessage.Text = "Bereit. Zur gewünschten Stelle gehen und „Kapitelmarke setzen“ klicken.";
        };
        _chapterPlayer.MediaFailed += (_, e) =>
        {
            StopChapterPlayback(); _chapterMessage.Text = "Windows kann diese Vorschau nicht dekodieren. Benötigten Windows-Codec installieren oder eine abspielbare Quelle neu zuordnen. " + e.ErrorException.Message;
        };
        _chapterPlayer.MediaEnded += (_, _) => { _chapterPlaying = false; if (_chapterFilm != null) SeekChapter(_chapterFilm.Info?.DurationSeconds ?? 0); };
        SetChapterControls(); UpdateChapterPosition();
        return root;
    }

    private void RefreshChapterFilms()
    {
        var films = _project.Media.Where(film => film.Role != MediaRole.Intro).ToArray();
        var selected = films.Contains(_chapterRequestedFilm) ? _chapterRequestedFilm : films.Contains(_chapterFilm) ? _chapterFilm : films.FirstOrDefault();
        _chapterRequestedFilm = null;
        _chapterSync = true; _chapterFilms.ItemsSource = films; _chapterSync = false;
        _chapterFilms.SelectedItem = selected;
        if (selected == null) LoadChapterFilm(null);
        else if (!_chapterOpened && _chapterPlayer.Source == null) LoadChapterFilm(selected);
    }

    private void LoadChapterFilm(MediaAsset? film)
    {
        if (_chapterSync) return;
        var previous = _chapterFilm; StopChapterPlayback(); _chapterFilm = film;
        if (!ReferenceEquals(previous, film)) _chapterPosition = 0;
        _chapterList.ItemsSource = film?.Chapters;
        RefreshChapterMarks(); UpdateChapterPosition(); SelectChapterMark();
        if (film == null) { _chapterMessage.Text = "Zuerst unter „01 Medien“ einen Hauptfilm oder Bonusclip hinzufügen."; return; }
        if (!File.Exists(film.Path)) { _chapterMessage.Text = "Quelldatei nicht gefunden. Unter „Medien“ neu zuordnen."; return; }
        if (film.Info is not { DurationSeconds: > 0 } info || !double.IsFinite(info.DurationSeconds)) { _chapterMessage.Text = "Bitte den Film unter „Medien“ zuerst analysieren."; return; }
        _chapterMessage.Text = "Filmvorschau wird geöffnet …";
        try { _chapterPlayer.Source = new Uri(System.IO.Path.GetFullPath(film.Path)); _chapterPlayer.Play(); _chapterPlayer.Pause(); }
        catch (Exception ex) { StopChapterPlayback(); _chapterMessage.Text = "Vorschau konnte nicht geöffnet werden: " + ex.Message; }
    }

    private double ChapterStep() => _chapterFilm == null ? .04 : ChapterEditing.FrameDuration(_chapterFilm);

    private void SeekChapter(double seconds)
    {
        if (!_chapterOpened || _chapterFilm == null) return;
        _chapterPlaying = false; _chapterPlayer.Pause();
        _chapterPosition = ChapterEditing.Position(_chapterFilm, seconds);
        _chapterPlayer.Position = TimeSpan.FromSeconds(_chapterPosition); UpdateChapterPosition(); SetChapterControls();
    }

    private void ToggleChapterPlayback()
    {
        if (!_chapterOpened) return;
        if (_chapterPlaying) { _chapterPosition = _chapterPlayer.Position.TotalSeconds; SeekChapter(_chapterPosition); }
        else { _chapterPlayer.Play(); _chapterPlaying = true; _chapterTimer.Start(); SetChapterControls(); }
    }

    private void JumpToChapterTime()
    {
        if (!_chapterOpened) return;
        var text = _chapterJump.Text.Trim().Replace(',', '.');
        if (TimeSpan.TryParseExact(text, new[] { @"hh\:mm\:ss\.fff", @"hh\:mm\:ss", @"mm\:ss\.fff", @"mm\:ss" }, CultureInfo.InvariantCulture, out var time) && time.TotalSeconds >= 0 && time.TotalSeconds <= (_chapterFilm?.Info?.DurationSeconds ?? 0))
            SeekChapter(time.TotalSeconds);
        else _chapterMessage.Text = "Zeit innerhalb der Filmlaufzeit eingeben, z. B. 00:01:23.400.";
    }

    private void AddChapterAtPlayhead()
    {
        if (!_chapterOpened || _chapterFilm == null || _busy || _exportPreparing) return;
        if (_chapterPlaying) SeekChapter(_chapterPlayer.Position.TotalSeconds);
        var previousCount = _chapterFilm.Chapters.Count;
        var chapter = ChapterEditing.AddAt(_chapterFilm, _chapterPosition);
        RefreshChapterMarks(); _chapterList.SelectedItem = chapter; _chapterList.ScrollIntoView(chapter);
        var added = previousCount != _chapterFilm.Chapters.Count;
        if (added) Dirty();
        _chapterMessage.Text = added ? $"„{chapter.Name}“ bei {ChapterTime(chapter.Seconds)} gesetzt." : "An diesem Bild ist bereits eine Kapitelmarke vorhanden.";
    }

    private void SelectChapterMark()
    {
        var selected = _chapterList.SelectedItem as Chapter;
        _chapterSync = true; _chapterName.Text = selected?.Name ?? ""; _chapterName.IsEnabled = selected != null; _chapterSync = false;
        if (_chapterRemove != null) _chapterRemove.IsEnabled = selected != null;
        _chapterHint.Text = selected != null ? PreviewRules.ChapterNote(_chapterFilm?.Info, selected.Seconds) ?? "" : "";
        if (selected != null) SeekChapter(selected.Seconds);
    }

    private void RemoveSelectedChapter()
    {
        if (_chapterFilm == null || _chapterList.SelectedItem is not Chapter chapter || _busy || _exportPreparing) return;
        var references = ChapterEditing.References(_project, _chapterFilm, chapter).Length;
        var note = references > 0 ? $"\n\n{references} verknüpfte Menübuttons werden auf den Filmanfang umgestellt." : "";
        if (MessageBox.Show(this, $"Kapitel „{chapter.Name}“ entfernen?" + note, "Kapitel entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        ChapterEditing.Remove(_project, _chapterFilm, chapter); RefreshChapterMarks(); SelectChapterMark(); Dirty(); _chapterMessage.Text = "Kapitelmarke entfernt.";
    }

    private void RefreshChapterMarks()
    {
        _chapterList.Items.Refresh(); _chapterCount.Text = $"{_chapterFilm?.Chapters.Count ?? 0} Marken";
        _chapterTimeline.Ticks = new DoubleCollection(_chapterFilm?.Chapters.Select(chapter => chapter.Seconds) ?? []);
    }

    private static string ChapterTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"hh\:mm\:ss\.fff", CultureInfo.InvariantCulture);

    private void UpdateChapterPosition()
    {
        var duration = _chapterFilm?.Info?.DurationSeconds ?? 0;
        _chapterSync = true; _chapterTimeline.Maximum = double.IsFinite(duration) && duration > 0 ? duration : 1;
        _chapterTimeline.Value = Math.Clamp(_chapterPosition, 0, _chapterTimeline.Maximum); _chapterSync = false;
        _chapterClock.Text = ChapterTime(_chapterPosition) + " / " + ChapterTime(double.IsFinite(duration) ? duration : 0);
    }

    private void SetChapterControls()
    {
        _chapterControls.IsEnabled = _chapterTimeline.IsEnabled = _chapterJump.IsEnabled = _chapterAdd.IsEnabled = _chapterOpened;
        if (_chapterPlay != null) _chapterPlay.Content = _chapterPlaying ? "Ⅱ Pause" : "▶ Abspielen";
        if (!_chapterPlaying) _chapterTimer.Stop();
    }

    private void StopChapterPlayback()
    {
        if (_chapterOpened && _chapterPlaying) _chapterPosition = _chapterPlayer.Position.TotalSeconds;
        _chapterTimer.Stop(); _chapterPlaying = false; _chapterOpened = false;
        _chapterPlayer.Close(); _chapterPlayer.Source = null; SetChapterControls();
    }
}
