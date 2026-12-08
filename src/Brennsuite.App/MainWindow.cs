using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Brennsuite.Core;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace Brennsuite.App;

public sealed partial class MainWindow : Window
{
    private readonly bool _probeBurnersAtStartup;
    private readonly SuiteService _service = new();
    private DiscProject _project = DiscProject.CreateDefault();
    private string? _projectFile;
    private bool _dirty, _loading, _closing, _busy, _exportPreparing;
    private bool _showSafeMargins = true;
    private MenuPage? _page;
    private MenuElement? _element;
    private readonly ListBox _media = new(), _menus = new(), _layers = new();
    private readonly StackPanel _mediaProperties = new(), _pageProperties = new(), _elementProperties = new(), _outputProperties = new();
    private readonly Viewbox _editorView = new() { Stretch = Stretch.Uniform };
    private Canvas? _editorCanvas;
    private readonly TabControl _tabs = new();
    private readonly TabControl _inspectorTabs = new();
    private readonly StackPanel _projectToolbar = new() { Orientation = Orientation.Horizontal };
    private int _scans;
    private readonly TextBlock _status = new(), _hardware = new(), _previewStatus = new();
    private readonly TextBox _log = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ProgressBar _progress = new() { Height = 8, Minimum = 0, Maximum = 100 };
    private readonly TextBlock _totalStatus = new() { Text = "Gesamtfortschritt · 0 %", Foreground = B("#A9C0D1"), Margin = new Thickness(0, 16, 0, 6) };
    private readonly Expander _detailsExpander = new() { Header = "Verlauf und technische Details", IsExpanded = false, Margin = new Thickness(0, 18, 0, 0), Foreground = B("#A9C0D1") };
    private readonly ProgressBar _stageProgress = new() { Height = 6, Minimum = 0, Maximum = 100, Foreground = B("#50D5C0"), Background = B("#0D1420"), Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock _stageStatus = new() { Text = "Keine aktive Phase.", Foreground = B("#A9C0D1"), Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap, MaxHeight = 72 };
    private readonly OutputRequest _output = new();
    private string[] _recorders = [];
    private CancellationTokenSource? _job;
    private readonly Button _export = new() { Content = "Disc erstellen", MinWidth = 160 }, _cancel = new() { Content = "Abbrechen", IsEnabled = false };
    private readonly Dictionary<string, string> _thumbnails = new();
    private readonly HashSet<string> _thumbnailJobs = [];
    private Point _dragStart;
    private bool _dragging, _resizing;
    private readonly Grid _previewStage = new() { Width = 1920, Height = 1080, Background = Brushes.Black };
    private readonly MediaElement _player = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
    private readonly MediaElement _backgroundPlayer = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
    private readonly MediaElement _menuAudio = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer _menuLoopTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
    private bool _menuPreviewActive;
    private Canvas? _previewCanvas;
    private MenuPage? _previewPage;
    private MediaAsset? _playing;
    private double _seek;
    private int _focused;
    private bool _introPlaying;
    private string? _callingMenuId;
    private readonly Button _returnToMenu = new() { Content = "Zum Hauptmenü" };

    public MainWindow() : this(true) { }

    public MainWindow(bool probeBurnersAtStartup)
    {
        _probeBurnersAtStartup = probeBurnersAtStartup;
        Title = "FilmDisk"; Width = 1550; Height = 940; MinWidth = 1250; MinHeight = 800;
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Brennsuite;component/Assets/Brennsuite.ico"));
        ApplyDefaultFolders();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = B("#101722"); Foreground = B("#E5EDF4"); FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
        InstallStyles();
        _menuLoopTimer.Tick += (_, _) => CheckMenuLoops();
        BuildWindow();
        Loaded += async (_, _) => { MetalTheme.Apply(this, _userSettings.SurfaceTheme); ResetProject(); if (_probeBurnersAtStartup) await LoadArchive(); await DetectEncodingHardware(_probeBurnersAtStartup); };
        Closing += OnClosing;
        PreviewKeyDown += OnWindowKey;
    }

    private static Brush B(string value) => MetalTheme.Brush(value);
    private void InstallStyles()
    {
        var text = new Style(typeof(TextBox));
        text.Setters.Add(new Setter(Control.BackgroundProperty, B("#0D1420")));
        text.Setters.Add(new Setter(Control.ForegroundProperty, B("#E5EDF4")));
        text.Setters.Add(new Setter(Control.BorderBrushProperty, B("#3A4B61")));
        text.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 6)));
        text.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 0, 0, 7)));
        Resources.Add(typeof(TextBox), text);
        var button = new Style(typeof(Button));
        button.Setters.Add(new Setter(Control.BackgroundProperty, B("#263B50")));
        button.Setters.Add(new Setter(Control.ForegroundProperty, B("#F3F8FC")));
        button.Setters.Add(new Setter(Control.BorderBrushProperty, B("#4C657C")));
        button.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(13, 8, 13, 8)));
        button.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 0, 7, 7)));
        button.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.AppendChild(content); template.VisualTree = border; button.Setters.Add(new Setter(Control.TemplateProperty, template));
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true }; hover.Setters.Add(new Setter(Control.BackgroundProperty, B("#375871"))); button.Triggers.Add(hover);
        var disabled = new Trigger { Property = IsEnabledProperty, Value = false }; disabled.Setters.Add(new Setter(OpacityProperty, .45)); button.Triggers.Add(disabled);
        Resources.Add(typeof(Button), button);
        var list = new Style(typeof(ListBox));
        list.Setters.Add(new Setter(Control.BackgroundProperty, B("#111D2B"))); list.Setters.Add(new Setter(Control.ForegroundProperty, B("#E5EDF4")));
        list.Setters.Add(new Setter(Control.BorderBrushProperty, B("#304054"))); list.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(5)));
        Resources.Add(typeof(ListBox), list);
        var item = new Style(typeof(ListBoxItem)); item.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 10, 9, 10))); item.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch)); Resources.Add(typeof(ListBoxItem), item);
        var combo = new Style(typeof(ComboBox)); combo.Setters.Add(new Setter(Control.ForegroundProperty, B("#101D2C"))); combo.Setters.Add(new Setter(Control.BackgroundProperty, B("#DCE7EF"))); combo.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(7))); combo.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 0, 0, 8))); Resources.Add(typeof(ComboBox), combo);
        var check = new Style(typeof(CheckBox)); check.Setters.Add(new Setter(Control.ForegroundProperty, B("#E5EDF4"))); check.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 6, 0, 12))); Resources.Add(typeof(CheckBox), check);
        var tab = new Style(typeof(TabItem)); tab.Setters.Add(new Setter(Control.BackgroundProperty, B("#192A3C"))); tab.Setters.Add(new Setter(Control.ForegroundProperty, B("#BDD0DE"))); tab.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(22, 12, 22, 12)));
        var tabTemplate = new ControlTemplate(typeof(TabItem)); var tabBorder = new FrameworkElementFactory(typeof(Border));
        tabBorder.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        tabBorder.SetValue(Border.BorderBrushProperty, B("#3A5268")); tabBorder.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 1, 2));
        var tabContent = new FrameworkElementFactory(typeof(ContentPresenter)); tabContent.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        tabContent.SetBinding(MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        tabBorder.AppendChild(tabContent); tabTemplate.VisualTree = tabBorder; tab.Setters.Add(new Setter(Control.TemplateProperty, tabTemplate));
        var selectedTab = new Trigger { Property = TabItem.IsSelectedProperty, Value = true }; selectedTab.Setters.Add(new Setter(Control.BackgroundProperty, B("#24453F"))); selectedTab.Setters.Add(new Setter(Control.ForegroundProperty, B("#76E3CF"))); tab.Triggers.Add(selectedTab); Resources.Add(typeof(TabItem), tab);
    }

    private void BuildWindow()
    {
        var root = new DockPanel { Background = Background }; Content = root;
        var top = new Grid { Margin = new Thickness(22, 18, 16, 12) }; top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        var brandRow = Row(); brandRow.Children.Add(new Image { Source = MenuRenderer.LoadImage(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Brennsuite.png")) ?? new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Brennsuite;component/Assets/Brennsuite.png")), Width = 56, Height = 56, Margin = new Thickness(0, 0, 12, 0) });
        var brand = new StackPanel(); brand.Children.Add(new TextBlock { Text = "FilmDisk", FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = B("#50D5C0") }); brand.Children.Add(new TextBlock { Text = "by Digital Audit", Foreground = B("#8DABC1"), Margin = new Thickness(0, 3, 0, 0) }); brandRow.Children.Add(brand); top.Children.Add(brandRow);
        var topActions = Row(); Grid.SetColumn(topActions, 1); top.Children.Add(topActions); var toolbar = _projectToolbar; topActions.Children.Add(toolbar);
        toolbar.Children.Add(Btn("Neues Projekt", async () => { if (await ConfirmSave()) { _project = DiscProject.CreateDefault(); _project.RenderEngine = RenderEngine.Automatic; _output.Path = ""; _output.Kind = OutputKind.Iso; _advancedEngine = false; ApplyDefaultFolders(); _projectFile = null; ResetProject(); } }));
        toolbar.Children.Add(Btn("Öffnen…", OpenProject)); toolbar.Children.Add(Btn("Speichern", () => SaveProject())); toolbar.Children.Add(Btn("Speichern unter…", () => SaveProject(true)));
        topActions.Children.Add(Btn("⚙ Einstellungen", ShowSettings, "Oberfläche und Darstellung"));
        var bottom = new Border { Background = B("#0A111B"), Padding = new Thickness(22, 10, 22, 10) }; DockPanel.SetDock(bottom, Dock.Bottom); _status.Text = "Bereit"; _status.Foreground = B("#9BB2C5"); bottom.Child = _status; root.Children.Add(bottom);
        _tabs.Margin = new Thickness(16, 0, 16, 12); _tabs.Background = B("#101722"); _tabs.BorderBrush = B("#314359"); root.Children.Add(_tabs);
        AddWorkspace(WorkspacePage.Media, "01  Medien", BuildMedia());
        AddWorkspace(WorkspacePage.Chapters, "02  Kapitel", BuildChapters());
        AddWorkspace(WorkspacePage.Menu, "03  Menü gestalten", BuildEditor());
        AddWorkspace(WorkspacePage.Preview, "04  Vorschau", BuildPreview());
        AddWorkspace(WorkspacePage.Output, "05  Ausgabe", BuildOutput());
        AddWorkspace(WorkspacePage.Archive, "06  Disc-Archiv & Brennen", BuildArchive());
        _tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != _tabs) return;
            if (IsWorkspace(WorkspacePage.Media)) MediaProperties();
            if (IsWorkspace(WorkspacePage.Menu)) ElementProperties();
            if (IsWorkspace(WorkspacePage.Preview)) ShowPreviewMenu(_page ?? _project.Menus.FirstOrDefault()); else StopPlayback();
            if (IsWorkspace(WorkspacePage.Chapters))
            {
                if (e.RemovedItems.OfType<TabItem>().Any(tab => Equals(tab.Tag, WorkspacePage.Media))) _chapterRequestedFilm = _media.SelectedItem as MediaAsset;
                RefreshChapterFilms();
            }
            else StopChapterPlayback();
        };
    }

    private UIElement BuildMedia()
    {
        var grid = Columns(2.2, 1); grid.Margin = new Thickness(18);
        var left = new DockPanel { Margin = new Thickness(0, 0, 18, 0) }; grid.Children.Add(left);
        var heading = new StackPanel(); heading.Children.Add(Heading("Deine Mediathek", "Hauptfilm, Bonus und optionales Startintro – Dateien hierher ziehen."));
        var tools = Row(); tools.Children.Add(Btn("+ Hauptfilm", () => AddMedia(MediaRole.MainFilm))); tools.Children.Add(Btn("+ Bonus", () => AddMedia(MediaRole.Bonus))); tools.Children.Add(Btn("+ Intro", () => AddMedia(MediaRole.Intro))); tools.Children.Add(Btn("Entfernen", RemoveMedia)); heading.Children.Add(tools); DockPanel.SetDock(heading, Dock.Top); left.Children.Add(heading);
        _media.SelectionChanged += (_, _) => { _chapterRequestedFilm = _media.SelectedItem as MediaAsset; MediaProperties(); };
        _media.AllowDrop = true; _media.Drop += async (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] files) await ImportFiles(files, MediaRole.MainFilm); };
        _media.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && !_busy ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        left.Children.Add(_media);
        var panel = Panel(_mediaProperties); Grid.SetColumn(panel, 1); grid.Children.Add(panel);
        return grid;
    }

    private UIElement BuildEditor()
    {
        var grid = new Grid { Margin = new Thickness(14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
        var left = new Grid { Margin = new Thickness(0, 0, 12, 0) }; left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.3, GridUnitType.Star) }); grid.Children.Add(left);
        var pages = new DockPanel(); var ph = new StackPanel(); ph.Children.Add(Heading("Menübaum")); var pt = Row(); pt.Children.Add(Btn("+ Seite", AddPage)); pt.Children.Add(Btn("− Seite", RemovePage)); ph.Children.Add(pt); DockPanel.SetDock(ph, Dock.Top); pages.Children.Add(ph); _menus.SelectionChanged += (_, _) => SelectPage(_menus.SelectedItem as MenuPage); pages.Children.Add(_menus); left.Children.Add(pages);
        var layers = new DockPanel { Margin = new Thickness(0, 18, 0, 0) }; Grid.SetRow(layers, 1); left.Children.Add(layers);
        var lh = new StackPanel(); lh.Children.Add(Heading("Ebenen", "Strg/Umschalt: Mehrfachauswahl. Letzte Ebene oben.")); var lt = Row(); lt.Children.Add(Btn("Text", () => AddElement(ElementKind.Text))); lt.Children.Add(Btn("Bild", () => AddElement(ElementKind.Image))); lt.Children.Add(Btn("Button", () => AddElement(ElementKind.Button))); lh.Children.Add(lt); var order = Row(); order.Children.Add(Btn("↑", () => MoveElement(-1), "Ebene nach hinten")); order.Children.Add(Btn("↓", () => MoveElement(1), "Ebene nach vorn")); order.Children.Add(Btn("Löschen", RemoveElement)); lh.Children.Add(order); DockPanel.SetDock(lh, Dock.Top); layers.Children.Add(lh); _layers.SelectionMode = SelectionMode.Extended; _layers.SelectionChanged += (_, _) => LayerSelectionChanged(); layers.Children.Add(_layers);
        var center = new DockPanel { Margin = new Thickness(0, 0, 12, 0) }; Grid.SetColumn(center, 1); grid.Children.Add(center);
        var help = new DockPanel { Margin = new Thickness(8, 8, 8, 12) };
        var safeMargins = new CheckBox { Content = "TV-Sicherheitsrand", IsChecked = _showSafeMargins, Margin = new Thickness(12, 0, 0, 0), ToolTip = "5 % Abstand zum Bildschirmrand, nur im Editor sichtbar." };
        safeMargins.Checked += (_, _) => { _showSafeMargins = true; RenderEditor(); }; safeMargins.Unchecked += (_, _) => { _showSafeMargins = false; RenderEditor(); };
        DockPanel.SetDock(safeMargins, Dock.Right); help.Children.Add(safeMargins);
        help.Children.Add(new TextBlock { Text = "1920 × 1080  ·  Ziehen: Position  ·  Ecke: Größe", Foreground = B("#9BB2C5") }); DockPanel.SetDock(help, Dock.Top); center.Children.Add(help);
        var snapping = new WrapPanel { Margin = new Thickness(8, 0, 0, 8) };
        Check(snapping, "Raster 20 px", _snapGrid, value => _snapGrid = value); Check(snapping, "Magnetische Kanten/Mitten", _snapObjects, value => _snapObjects = value); snapping.Children.Add(new TextBlock { Text = "  Alt: frei bewegen/skalieren", Foreground = B("#91ABBF"), Margin = new Thickness(8, 7, 0, 0) }); DockPanel.SetDock(snapping, Dock.Top); center.Children.Add(snapping);
        var art = new Border { Background = B("#080D14"), Padding = new Thickness(14), BorderBrush = B("#2B3C4F"), BorderThickness = new Thickness(1), Child = _editorView }; center.Children.Add(art);
        _inspectorTabs.Items.Add(Tab("Seite", Panel(_pageProperties))); _inspectorTabs.Items.Add(Tab("Objekt", Panel(_elementProperties)));
        _inspectorTabs.Background = Background; _inspectorTabs.BorderBrush = B("#304054"); Grid.SetColumn(_inspectorTabs, 2); grid.Children.Add(_inspectorTabs);
        return grid;
    }

    private UIElement BuildPreview()
    {
        var dock = new DockPanel { Margin = new Thickness(18), Focusable = true };
        var tools = new StackPanel(); tools.Children.Add(Heading("So fühlt sich deine Disc an", "Menübuttons anklicken oder mit Pfeiltasten und Enter bedienen. Medienwiedergabe nutzt die lokalen Windows-Codecs."));
        var row = Row(); row.Children.Add(Btn("Von Anfang starten", StartPreview)); _returnToMenu.Click += (_, _) => ShowPreviewMenu(_project.Menus.FirstOrDefault()); row.Children.Add(_returnToMenu); row.Children.Add(Btn("Pause / Weiter", TogglePlayback)); row.Children.Add(Btn("Im Systemplayer öffnen", OpenSystemPlayer)); row.Children.Add(Btn("Stoppen", () => { StopPlayback(); ShowPreviewMenu(_page ?? _project.Menus.FirstOrDefault()); })); tools.Children.Add(row);
        _previewStatus.Foreground = B("#A9C0D1"); _previewStatus.Margin = new Thickness(0, 0, 0, 10); tools.Children.Add(_previewStatus); DockPanel.SetDock(tools, Dock.Top); dock.Children.Add(tools);
        _previewStage.Children.Add(_backgroundPlayer); _previewStage.Children.Add(_menuAudio); _previewStage.Children.Add(_player);
        _player.MediaOpened += (_, _) => { if (_seek > 0) _player.Position = TimeSpan.FromSeconds(_seek); _player.Play(); };
        _player.MediaEnded += (_, _) => ShowPreviewMenu(PreviewRules.ReturnMenu(_project, _playing, _callingMenuId, _introPlaying));
        _player.MediaFailed += (_, e) => { _previewStatus.Text = "Windows kann diese Datei nicht dekodieren. „Im Systemplayer öffnen“ verwenden. " + e.ErrorException.Message; };
        _backgroundPlayer.MediaEnded += (_, _) => { if (_menuPreviewActive && _playing == null && _previewPage != null) { _backgroundPlayer.Position = TimeSpan.FromSeconds(Math.Max(0, _previewPage.BackgroundStart)); if (!_paused) _backgroundPlayer.Play(); } };
        _backgroundPlayer.MediaOpened += (_, _) => { if (_menuPreviewActive && _playing == null && _previewPage != null) { _backgroundPlayer.Position = TimeSpan.FromSeconds(Math.Max(0, _previewPage.BackgroundStart)); if (!_paused) _backgroundPlayer.Play(); } };
        _backgroundPlayer.MediaFailed += (_, _) => _previewStatus.Text = "Videohintergrund: Windows-Codec fehlt; Menüinteraktion und Export bleiben verfügbar.";
        _menuAudio.MediaEnded += (_, _) => { if (_menuPreviewActive && _playing == null) { _menuAudio.Position = TimeSpan.Zero; if (!_paused) _menuAudio.Play(); } };
        var view = new Viewbox { Child = _previewStage, Stretch = Stretch.Uniform }; dock.Children.Add(new Border { Background = Brushes.Black, Child = view, Padding = new Thickness(14) });
        return dock;
    }

    private UIElement BuildOutput()
    {
        var grid = Columns(1, 1.4); grid.Margin = new Thickness(20);
        grid.Children.Add(Panel(_outputProperties));
        var right = new Grid { Margin = new Thickness(22, 0, 0, 0) }; right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); right.RowDefinitions.Add(new RowDefinition()); right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid.SetColumn(right, 1); grid.Children.Add(right);
        var header = new StackPanel(); header.Children.Add(Heading("Ausgabe erstellen", "ISO-Dateien funktionieren auch ohne eingebautes Laufwerk.")); _hardware.TextWrapping = TextWrapping.Wrap; _hardware.Foreground = B("#A9C0D1"); _hardware.Margin = new Thickness(0, 0, 0, 8); header.Children.Add(_hardware); header.Children.Add(_actualEncoding);
        var controls = new WrapPanel(); _export.Background = B("#146E65"); _export.Click += async (_, _) => await Export(); controls.Children.Add(_export); _cancel.Click += (_, _) => { _job?.Cancel(); _status.Text = "Abbruch angefordert – aktueller Prozess wird beendet…"; EndStageProgress("Abbruch angefordert."); }; controls.Children.Add(_cancel); controls.Children.Add(Btn("Hardware prüfen", DetectHardware)); header.Children.Add(controls); header.Children.Add(_totalStatus); header.Children.Add(_progress); header.Children.Add(new TextBlock { Text = "Aktuelle Phase", Foreground = B("#A9C0D1"), Margin = new Thickness(0, 16, 0, 0) }); header.Children.Add(_stageProgress); header.Children.Add(_stageStatus); right.Children.Add(header);
        _log.Margin = new Thickness(0, 10, 0, 0); _log.Height = 220; _detailsExpander.Content = _log; Grid.SetRow(_detailsExpander, 2); right.Children.Add(_detailsExpander); return grid;
    }

    private void ResetProject()
    {
        StopPlayback();
        StopChapterPlayback(); _chapterFilm = null;
        _progress.Value = 0; _totalStatus.Text = "Gesamtfortschritt · 0 %"; EndStageProgress("Keine aktive Phase."); ResetEncodingStatus();
        _loading = true;
        _element = null; _page = null; _media.ItemsSource = _project.Media; _menus.ItemsSource = _project.Menus;
        _menus.SelectedIndex = _project.Menus.Count > 0 ? 0 : -1;
        _media.SelectedIndex = _project.Media.Count > 0 ? 0 : -1;
        RefreshMediaList(); MediaProperties(); OutputProperties(); _loading = false; _dirty = false; UpdateTitle();
        _status.Text = "Projekt bereit · Dateien bleiben an ihrem ursprünglichen Speicherort.";
        if (IsWorkspace(WorkspacePage.Preview)) ShowPreviewMenu(_project.Menus.FirstOrDefault());
        if (IsWorkspace(WorkspacePage.Chapters)) RefreshChapterFilms();
    }

    private void Dirty()
    {
        if (_loading) return;
        _dirty = true; UpdateTitle();
    }
    private void UpdateTitle() => Title = $"{(_dirty ? "● " : "")}{_project.Name} – FilmDisk{(_probeBurnersAtStartup ? "" : " · ISO-Start")}";

    private async Task<bool> SaveProject(bool saveAs = false, bool exportPreparation = false)
    {
        if (_busy || _scans > 0 || _exportPreparing && !exportPreparation) return false;
        Keyboard.ClearFocus();
        var path = _projectFile;
        if (path == null || saveAs)
        {
            var dialog = new SaveFileDialog { Filter = "Brennsuite-Projekt (*.brennsuite.json)|*.brennsuite.json", FileName = SafeName(_project.Name) + ".brennsuite.json", AddExtension = true, DefaultExt = ".brennsuite.json" };
            if (dialog.ShowDialog(this) != true) return false; path = dialog.FileName;
        }
        try { await ProjectStore.SaveAsync(_project, path); _projectFile = path; _dirty = false; UpdateTitle(); _status.Text = "Gespeichert: " + path; return true; }
        catch (Exception ex) { Error(ex); return false; }
    }

    private async Task<bool> ConfirmSave()
    {
        if (_busy || _exportPreparing || _scans > 0) { MessageBox.Show(this, "Bitte zuerst den laufenden Export oder die Medienprüfung beenden lassen.", "Vorgang läuft"); return false; }
        if (!_dirty) return true;
        var answer = MessageBox.Show(this, "Änderungen an diesem Projekt speichern?", "Ungespeicherte Änderungen", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return answer == MessageBoxResult.No || answer == MessageBoxResult.Yes && await SaveProject();
    }

    private async Task OpenProject()
    {
        if (!await ConfirmSave()) return;
        var dialog = new OpenFileDialog { Filter = "Brennsuite-Projekt|*.brennsuite.json|JSON-Datei|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try { var loaded = await ProjectStore.LoadAsync(dialog.FileName); StopPlayback(); _project = loaded; _projectFile = dialog.FileName; _output.Path = ""; _output.Kind = OutputKind.Iso; _advancedEngine = false; ApplyDefaultFolders(); ResetProject(); ApplyLoadedRenderEnginePreference(); }
        catch (Exception ex) { Error(ex); }
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closing) return;
        e.Cancel = true;
        if (await ConfirmSave()) { _closing = true; StopPlayback(); StopChapterPlayback(); _ = Dispatcher.BeginInvoke(Close); }
    }

    private async Task AddMedia(MediaRole role)
    {
        var dialog = new OpenFileDialog { Filter = "Videodateien|*.mp4;*.mkv;*.mov;*.avi;*.m2ts;*.mts;*.mpg;*.mpeg;*.vob;*.webm;*.wmv|Alle Dateien|*.*", Multiselect = role != MediaRole.Intro };
        if (dialog.ShowDialog(this) == true) await ImportFiles(dialog.FileNames, role);
    }

    private async Task ImportFiles(IEnumerable<string> paths, MediaRole role)
    {
        if (_busy || _scans > 0) return;
        _scans++; _export.IsEnabled = false; _projectToolbar.IsEnabled = false;
        try
        {
            foreach (var path in paths)
            {
                if (role == MediaRole.Intro && _project.Intro != null) { MessageBox.Show(this, "Es ist bereits ein Intro vorhanden. Dessen Datei kann neu zugeordnet oder das Intro entfernt werden.", "Startintro"); break; }
                _status.Text = "Analysiere " + System.IO.Path.GetFileName(path) + "…";
                try
                {
                    var info = await _service.ProbeAsync(path);
                    var asset = new MediaAsset { Name = System.IO.Path.GetFileNameWithoutExtension(path), Path = path, Role = role, Info = info, ReturnMenuId = "" };
                    asset.Chapters.Add(new Chapter { Name = "Filmanfang", Seconds = 0 });
                    _project.Media.Add(asset); _media.SelectedItem = asset;
                    if (role != MediaRole.Intro)
                    {
                        var unassigned = _project.Menus.SelectMany(x => x.Elements).FirstOrDefault(x => x.Kind == ElementKind.Button && x.Action == ActionKind.PlayFilm && x.TargetId.Length == 0);
                        if (unassigned != null) unassigned.TargetId = asset.Id;
                    }
                    Dirty();
                }
                catch (Exception ex) { Error(ex); }
            }
            RefreshMediaList(); _status.Text = $"{_project.Media.Count} Medien im Projekt";
        }
        finally { _scans--; _export.IsEnabled = !_busy; _projectToolbar.IsEnabled = !_busy; }
    }

    private void RemoveMedia()
    {
        if (_media.SelectedItem is not MediaAsset asset || _busy) return;
        var references = _project.Menus.SelectMany(x => x.Elements).Count(x => x.TargetId == asset.Id);
        if (MessageBox.Show(this, $"„{asset.Name}“ aus dem Projekt entfernen?{(references > 0 ? $" {references} Menüverknüpfung(en) müssen danach neu zugeordnet werden." : "")}", "Medium entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _project.Media.Remove(asset); Dirty(); MediaProperties();
    }

    private void RefreshMediaList()
    {
        _media.Items.Refresh();
        _media.ItemTemplate = MediaTemplate();
    }

    private static DataTemplate MediaTemplate()
    {
        var template = new DataTemplate(typeof(MediaAsset)); var stack = new FrameworkElementFactory(typeof(StackPanel));
        var title = new FrameworkElementFactory(typeof(TextBlock)); title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name")); title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); title.SetValue(TextBlock.FontSizeProperty, 16d); stack.AppendChild(title);
        var desc = new FrameworkElementFactory(typeof(TextBlock)); desc.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Description")); desc.SetValue(TextBlock.ForegroundProperty, B("#A5BDCE")); desc.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 5, 0, 0)); stack.AppendChild(desc);
        var path = new FrameworkElementFactory(typeof(TextBlock)); path.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Path")); path.SetValue(TextBlock.ForegroundProperty, B("#7C94A8")); path.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); stack.AppendChild(path); template.VisualTree = stack; return template;
    }

    private void MediaProperties()
    {
        _mediaProperties.Children.Clear(); _mediaProperties.Children.Add(Heading("Medien-Eigenschaften"));
        if (_media.SelectedItem is not MediaAsset asset) { Note(_mediaProperties, "Wähle einen Film aus der Mediathek."); return; }
        TextField(_mediaProperties, "Anzeigename", asset, nameof(asset.Name), () => _media.Items.Refresh());
        Choice(_mediaProperties, "Rolle", Enum.GetValues<MediaRole>().Select(x => new Option(RoleName(x), x)), asset.Role, value =>
        {
            var role = (MediaRole)value;
            if (role == MediaRole.Intro && _project.Media.Any(x => x != asset && x.Role == MediaRole.Intro)) { MessageBox.Show(this, "Nur ein Startintro ist erlaubt."); MediaProperties(); return; }
            asset.Role = role; Dirty();
        });
        Note(_mediaProperties, asset.Description); Note(_mediaProperties, asset.Path);
        if (asset.Info is MediaInfo info)
        {
            var decision = Compatibility.Decide(info, _project.Format, _project.EncodingPolicy, _project.Pal);
            Note(_mediaProperties, info.FullScanCompleted ? "Vollständige Streamprüfung abgeschlossen." : "Schnellanalyse: sichere Videoübernahme noch nicht nachgewiesen. Vollständige Prüfung starten oder automatisch beim Export prüfen lassen.");
            Note(_mediaProperties, "Video: " + decision.VideoReason + "\nAudio: " + decision.AudioReason);
            if (info.AudioStreams.Count > 0)
            {
                _mediaProperties.Children.Add(Heading("Tonspuren", "Aktivierte Tonspuren werden auf die Disc übernommen."));
                foreach (var stream in info.AudioStreams)
                {
                    var caption = $"Spur {stream.Index}: {stream.Codec.ToUpperInvariant()} · {stream.Channels} Kanäle · {stream.SampleRate} Hz";
                    if (!string.IsNullOrWhiteSpace(stream.Language)) caption += " · " + stream.Language;
                    if (!string.IsNullOrWhiteSpace(stream.Title)) caption += " · " + stream.Title;
                    Check(_mediaProperties, caption, stream.Enabled, enabled => { stream.Enabled = enabled; Dirty(); });
                }
            }
        }
        Button? scanButton = null;
        scanButton = Btn("Kompatibilität vollständig prüfen", async () =>
        {
            if (_busy || _scans > 0) return;
            var project = _project; var path = asset.Path; _scans++; scanButton!.IsEnabled = false; _export.IsEnabled = false; _projectToolbar.IsEnabled = false;
            _status.Text = "Vollständige Stream-/GOP-Prüfung: " + asset.Name + " – bei langen Filmen kann das mehrere Minuten dauern…";
            try
            {
                var deepInfo = await _service.ProbeAsync(path, true);
                if (_project == project && project.Media.Contains(asset) && asset.Path == path)
                {
                    foreach (var stream in deepInfo.AudioStreams)
                        if (asset.Info?.AudioStreams.FirstOrDefault(x => x.Index == stream.Index) is AudioStreamInfo existing) stream.Enabled = existing.Enabled;
                    asset.Info = deepInfo; Dirty(); RefreshMediaList(); MediaProperties();
                    _status.Text = "Vollständige Kompatibilitätsprüfung abgeschlossen: " + asset.Name;
                }
            }
            catch (Exception ex) { Error(ex); _status.Text = "Kompatibilitätsprüfung fehlgeschlagen."; }
            finally { _scans--; scanButton.IsEnabled = true; _export.IsEnabled = !_busy; _projectToolbar.IsEnabled = !_busy; }
        });
        _mediaProperties.Children.Add(scanButton);
        _mediaProperties.Children.Add(Btn("Datei neu zuordnen…", async () =>
        {
            if (_busy || _scans > 0) return;
            var dialog = new OpenFileDialog { Filter = "Medien|*.mp4;*.mkv;*.mov;*.m2ts;*.mpg;*.vob;*.avi;*.wmv|Alle Dateien|*.*" };
            if (dialog.ShowDialog(this) != true) return;
            _scans++; _export.IsEnabled = false; _projectToolbar.IsEnabled = false;
            try { var info = await _service.ProbeAsync(dialog.FileName); asset.Path = dialog.FileName; asset.Info = info; Dirty(); MediaProperties(); RefreshMediaList(); } catch (Exception ex) { Error(ex); }
            finally { _scans--; _export.IsEnabled = !_busy; _projectToolbar.IsEnabled = !_busy; }
        }));
        Choice(_mediaProperties, "Nach dem Film zurück zu", new[] { new Option("Aufrufendes Menü (automatisch)", "") }.Concat(_project.Menus.Select(x => new Option(x.Name, x.Id))), asset.ReturnMenuId, value => { asset.ReturnMenuId = (string)value; Dirty(); });
        if (asset.Role != MediaRole.Intro)
        {
            _mediaProperties.Children.Add(Heading("Kapitel", $"{asset.Chapters.Count} Marken · Direkt am Filmbild setzen."));
            _mediaProperties.Children.Add(Btn("In Kapitelvorschau bearbeiten", () => { _chapterRequestedFilm = asset; SelectWorkspace(WorkspacePage.Chapters); }));
        }
    }

    private static string RoleName(MediaRole role) => role switch { MediaRole.MainFilm => "Hauptfilm", MediaRole.Bonus => "Bonusmaterial", _ => "Startintro" };

    private void AddPage()
    {
        if (_busy) return;
        var page = new MenuPage { Name = $"Menü {_project.Menus.Count + 1}" };
        var first = _project.Menus.FirstOrDefault();
        page.Elements.Add(new MenuElement { Text = "Zurück", Action = ActionKind.Back, TargetId = first?.Id ?? page.Id, Y = 850, Width = 450 });
        _project.Menus.Add(page); _menus.SelectedItem = page; Dirty();
    }

    private void RemovePage()
    {
        if (_page == null || _busy) return;
        if (_project.Menus.Count == 1) { MessageBox.Show(this, "Mindestens eine Menüseite bleibt im Projekt."); return; }
        if (MessageBox.Show(this, $"Menü „{_page.Name}“ mit allen Ebenen entfernen? Verknüpfte Buttons müssen danach neu zugeordnet werden.", "Menü entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _project.Menus.Remove(_page); _menus.SelectedIndex = 0; Dirty();
    }

    private void SelectPage(MenuPage? page)
    {
        _selectionSync = true; _selectedElements.Clear(); _page = page; _element = null; _layers.ItemsSource = page?.Elements; _selectionSync = false; _inspectorTabs.SelectedIndex = 0; PageProperties(); ElementProperties(); RenderEditor();
    }

    private void PageProperties()
    {
        _pageProperties.Children.Clear(); if (_page == null) return;
        var page = _page; _pageProperties.Children.Add(Heading("Menüseite"));
        TextField(_pageProperties, "Name", page, nameof(page.Name), () => _menus.Items.Refresh());
        ColorField(_pageProperties, "Hintergrundfarbe", page, nameof(page.BackgroundColor));
        var background = Row(); background.Children.Add(Btn("Bild…", () => PickBackground(false))); background.Children.Add(Btn("Video…", () => PickBackground(true))); background.Children.Add(Btn("Entfernen", () => { page.BackgroundPath = ""; page.BackgroundIsVideo = false; Dirty(); PageProperties(); RenderEditor(); })); _pageProperties.Children.Add(background);
        Note(_pageProperties, string.IsNullOrEmpty(page.BackgroundPath) ? "Farbiger Hintergrund" : System.IO.Path.GetFileName(page.BackgroundPath));
        NumberField(_pageProperties, "Dauer (1–300 Sekunden)", page, nameof(page.DurationSeconds), 1, 300);
        NumberField(_pageProperties, "Video-Start (Sekunden)", page, nameof(page.BackgroundStart), 0, 86400, () => { _thumbnails.Remove(page.Id); RequestThumbnail(page); });
        var audio = Row(); audio.Children.Add(Btn("Menü-Audio…", () =>
        {
            var dialog = new OpenFileDialog { Filter = "Audio|*.mp3;*.wav;*.flac;*.aac;*.m4a;*.ac3|Alle Dateien|*.*" };
            if (dialog.ShowDialog(this) == true) { page.AudioPath = dialog.FileName; Dirty(); PageProperties(); }
        })); audio.Children.Add(Btn("Stumm", () => { page.AudioPath = ""; Dirty(); PageProperties(); })); _pageProperties.Children.Add(audio);
        Note(_pageProperties, page.AudioPath.Length > 0 ? System.IO.Path.GetFileName(page.AudioPath) : "Kein separates Menü-Audio");
    }

    private void PickBackground(bool video)
    {
        if (_page == null) return;
        var dialog = new OpenFileDialog { Filter = video ? "Video|*.mp4;*.mov;*.mkv;*.m2ts;*.avi;*.wmv|Alle Dateien|*.*" : "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Alle Dateien|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        _page.BackgroundPath = dialog.FileName; _page.BackgroundIsVideo = video; _thumbnails.Remove(_page.Id); Dirty(); PageProperties(); RenderEditor(); if (video) RequestThumbnail(_page);
    }

    private async void RequestThumbnail(MenuPage page)
    {
        if (!page.BackgroundIsVideo || !File.Exists(page.BackgroundPath) || !_thumbnailJobs.Add(page.Id)) return;
        var originalPath = page.BackgroundPath; var start = page.BackgroundStart;
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Brennsuite", "thumbnails", page.Id + "-" + Guid.NewGuid().ToString("N") + ".jpg");
        try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!); await _service.GenerateThumbnailAsync(originalPath, path, start); if (page.BackgroundPath == originalPath && page.BackgroundStart == start) { _thumbnails[page.Id] = path; if (_page == page) RenderEditor(); } }
        catch (Exception ex) { _status.Text = "Video-Standbild konnte nicht erstellt werden: " + ex.Message; }
        finally { _thumbnailJobs.Remove(page.Id); if (page.BackgroundIsVideo && (page.BackgroundPath != originalPath || page.BackgroundStart != start)) RequestThumbnail(page); }
    }

    private void AddElement(ElementKind kind)
    {
        if (_page == null || _busy) return;
        var limit = _project.Format == DiscFormat.Dvd ? 18 : 32;
        if (kind == ElementKind.Button && _page.Elements.Count(x => x.Kind == ElementKind.Button) >= limit)
        {
            MessageBox.Show(this, $"Für dieses Disc-Format sind höchstens {limit} Menübuttons je Seite vorgesehen. Bitte eine weitere Menüseite anlegen.", "Menübuttons"); return;
        }
        var element = new MenuElement { Kind = kind, Text = kind == ElementKind.Text ? "Dein Text" : "Neuer Button", X = 180, Y = Math.Min(850, 300 + _page.Elements.Count * 40), TargetId = _project.Media.FirstOrDefault(x => x.Role != MediaRole.Intro)?.Id ?? "" };
        if (kind == ElementKind.Text) element.TextAlignment = "Left";
        if (kind == ElementKind.Image)
        {
            var dialog = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff" };
            if (dialog.ShowDialog(this) != true) return; element.ImagePath = dialog.FileName; element.Width = 400; element.Height = 300;
        }
        _page.Elements.Add(element); _layers.SelectedItem = element; SelectElement(element); Dirty();
    }

    private void RemoveElement()
    {
        if (_page == null || _selectedElements.Count == 0 || _busy) return;
        if (MessageBox.Show(this, $"{_selectedElements.Count} ausgewählte Objekte entfernen?", "Ebenen entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var items = _selectedElements.ToArray(); _selectionSync = true; foreach (var item in items) _page.Elements.Remove(item); _selectionSync = false; SelectElements([]); Dirty();
    }

    private void MoveElement(int offset)
    {
        if (_page == null || _element == null || _busy) return;
        var old = _page.Elements.IndexOf(_element); var next = Math.Clamp(old + offset, 0, _page.Elements.Count - 1);
        if (old != next) { _page.Elements.Move(old, next); Dirty(); RenderEditor(); }
    }

    private void OutputProperties()
    {
        _outputProperties.Children.Clear(); var panel = _outputProperties; _outputPathInput = null;
        panel.Children.Add(new TextBlock { Text = "Disc & Ausgabe", FontSize = 19, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 9), Foreground = B("#E5EDF4") });
        TextField(panel, "Projekttitel", _project, nameof(_project.Name), () =>
        {
            UpdateTitle(); if (string.IsNullOrWhiteSpace(_project.OutputFolder)) return;
            _output.Path = Path.Combine(_project.OutputFolder, SafeName(_project.Name) + (_output.Kind == OutputKind.Folder ? "-Disc" : ".iso")); if (_outputPathInput != null) _outputPathInput.Text = _output.Path;
        });
        ((TextBlock)panel.Children[^2]).Margin = new Thickness(0, 1, 0, 3); ((TextBox)panel.Children[^1]).Padding = new Thickness(6, 4, 6, 4); ((TextBox)panel.Children[^1]).Margin = new Thickness(0, 0, 0, 5);
        var disc = CompactPair(panel);
        CompactChoice(disc.Left, "Disc-Format", new[] { new Option("DVD-Video · SD", DiscFormat.Dvd), new Option("Blu-ray · Full HD", DiscFormat.BluRay), new Option("Ultra HD Blu-ray · 4K", DiscFormat.Uhd) }, _project.Format, value => { _project.Format = (DiscFormat)value; _project.CapacityGb = _project.Format == DiscFormat.Dvd ? 4.7 : _project.Format == DiscFormat.BluRay ? 25 : 66; Dirty(); OutputProperties(); UpdateHardwareText(); });
        var capacities = _project.Format == DiscFormat.Dvd ? new[] { 4.7, 8.5 } : _project.Format == DiscFormat.BluRay ? new[] { 25d, 50d } : new[] { 66d, 100d };
        CompactChoice(disc.Right, "Rohling-Kapazität", capacities.Select(x => new Option(x.ToString("0.#", CultureInfo.CurrentCulture) + " GB", x)), _project.CapacityGb, value => { _project.CapacityGb = (double)value; Dirty(); OutputProperties(); });
        var video = CompactPair(panel);
        CompactChoice(video.Left, "Videonorm (DVD)", new[] { new Option("PAL · 25 Bilder/s", true), new Option("NTSC · 29,97 Bilder/s", false) }, _project.Pal, value => { _project.Pal = (bool)value; Dirty(); });
        CompactChoice(video.Right, "Kodierung", new[] { new Option("Automatisch", EncodingPolicy.Automatic), new Option("Nie neu kodieren", EncodingPolicy.Never), new Option("Immer neu kodieren", EncodingPolicy.Always) }, _project.EncodingPolicy, value => { _project.EncodingPolicy = (EncodingPolicy)value; Dirty(); });
        var advancedPanel = new StackPanel { Margin = new Thickness(7, 8, 7, 4) }; AddEngineChoices(advancedPanel);
        CompactChoice(advancedPanel, "Renderqualität", new[] { new Option("Schnell · kürzere Kodierzeit", RenderQuality.Fast), new Option("Ausgewogen · empfohlen", RenderQuality.Balanced), new Option("Hoch · längere Kodierzeit", RenderQuality.High) }, _project.Quality, value => { _project.Quality = (RenderQuality)value; Dirty(); });
        var advanced = new Expander { Header = "Erweiterte Kodieroptionen", Content = advancedPanel, IsExpanded = _advancedOutputExpanded, Foreground = B("#A9C0D1"), Margin = new Thickness(0, 4, 0, 5) };
        advanced.Expanded += (_, _) => _advancedOutputExpanded = true; advanced.Collapsed += (_, _) => _advancedOutputExpanded = false; panel.Children.Add(advanced);
        Check(panel, "Startintro gegen Überspringen sperren", _project.LockIntro, value => { _project.LockIntro = value; Dirty(); }); ((CheckBox)panel.Children[^1]).Margin = new Thickness(0, 3, 0, 6);
        CompactChoice(panel, "Ausgabe", new[] { new Option("ISO-Image (ohne Laufwerk)", OutputKind.Iso), new Option("Disc-Ordner", OutputKind.Folder), new Option("Auf Rohling brennen", OutputKind.Burn) }, _output.Kind, value => { _output.Kind = (OutputKind)value; _output.Path = Path.Combine(_project.OutputFolder, SafeName(_project.Name) + (_output.Kind == OutputKind.Folder ? "-Disc" : ".iso")); OutputProperties(); });
        if (_project.Format == DiscFormat.Dvd && _project.CapacityGb > 4.7)
            Note(panel, _output.Kind == OutputKind.Folder ? "DVD-DL: Zum Brennen mit fester Schichtgrenze zuerst einen Master als ISO erstellen." : DvdSafetyPolicy.DualLayerNotice);
        FolderField(panel, "ISO-/Ausgabeordner", false); FolderField(panel, "Disc-/Arbeitsdateien", true); OutputFileField(panel);
        if (_output.Kind == OutputKind.Burn)
        {
            CompactChoice(panel, "Brenner", _recorders.Select(x => new Option(x, x)), _output.Recorder, value => _output.Recorder = (string)value);
            BurnVerificationChoice(panel, compact: true);
            Note(panel, _recorders.Length == 0 ? "Kein Brenner gefunden. ISO und Disc-Ordner bleiben verfügbar." : "Bitte einen leeren, beschreibbaren Rohling einlegen.");
        }
    }

    private void PickOutput()
    {
        if (_output.Kind == OutputKind.Folder)
        {
            var dialog = new OpenFolderDialog { Title = "Zielordner für Disc-Dateien" }; if (dialog.ShowDialog(this) != true) return; _output.Path = dialog.FolderName;
        }
        else
        {
            var dialog = new SaveFileDialog { Filter = "Disc-Abbild (*.iso)|*.iso", DefaultExt = ".iso", AddExtension = true, FileName = SafeName(_project.Name) + ".iso", InitialDirectory = _project.OutputFolder };
            if (dialog.ShowDialog(this) != true) return; _output.Path = dialog.FileName;
        }
        if (!string.IsNullOrWhiteSpace(_output.Path)) { _project.OutputFolder = Path.GetDirectoryName(_output.Path)!; RememberFolders(); Dirty(); }
        OutputProperties();
    }

    private Task DetectHardware() => DetectEncodingHardware(true);

    private async Task DetectEncodingHardware(bool queryBurners)
    {
        _hardware.Text = "Hardware wird geprüft…";
        try
        {
            await _service.DetectHardwareAsync();
            if (queryBurners) { _recorders = await _service.GetRecordersAsync(); if (_output.Recorder.Length == 0) _output.Recorder = _recorders.FirstOrDefault() ?? ""; }
            UpdateHardwareText(); OutputProperties();
            if (queryBurners) await RefreshBurners();
            else _hardware.Text = "ISO-Start · keine automatische Brennerabfrage. Brenner erst bei Bedarf über „Hardware prüfen“ suchen.";
        }
        catch (Exception ex) { _hardware.Text = "Hardwareprüfung derzeit nicht verfügbar. ISO-Ausgabe bleibt möglich."; AppendOutputLog("Hardwareprüfung: " + ex.Message); }
    }
    private void UpdateHardwareText()
    {
        _hardware.Text = "Hardware bereit · " + _recorders.Length + (_recorders.Length == 1 ? " Brenner erkannt" : " Brenner erkannt");
        AppendHardwareDiagnostic(_service.Capabilities.Summary + "\nVorgesehener Encoder: " + Compatibility.ChooseEncoder(_project.Format, _project.RenderEngine, _service.Capabilities));
    }

    private async Task Export()
    {
        if (_busy || _exportPreparing || _scans > 0) return;
        _exportPreparing = true; _export.IsEnabled = false; SetEditingEnabled(false);
        try { await ExportPrepared(); }
        finally { _exportPreparing = false; _export.IsEnabled = !_busy; if (!_busy) SetEditingEnabled(true); }
    }

    private void SetEditingEnabled(bool enabled)
    {
        _projectToolbar.IsEnabled = enabled;
        foreach (TabItem tab in _tabs.Items) if (!Equals(tab.Tag, WorkspacePage.Output)) tab.IsEnabled = enabled;
        _outputProperties.IsEnabled = enabled;
        if (!enabled) { StopChapterPlayback(); StopPlayback(); }
    }

    private async Task ExportPrepared()
    {
        Keyboard.ClearFocus();
        _output.WorkDirectory = _project.WorkFolder; RememberFolders();
        var errors = DvdSafetyPolicy.ValidateOutput(_project,_output).Concat(ProjectValidator.Validate(_project)).Concat(ProjectValidator.ValidateOutput(_output, _recorders)).ToList();
        if (errors.Count > 0) { MessageBox.Show(this, string.Join("\n", errors), "Projekt bitte vervollständigen", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        if (_project.EncodingPolicy == EncodingPolicy.Automatic)
        {
            var candidates = _project.Media.Where(x => x.Info == null || Compatibility.Decide(x.Info, _project.Format, _project.EncodingPolicy, _project.Pal).NeedsEncoding).ToArray();
            if (candidates.Length > 0)
            {
                _status.Text = "Automatik: Kurzanalyse zuerst. Offensichtliche SDR-Umwandlungen starten ohne Vollscan; Übernahmekandidaten und HDR werden vollständig geprüft.";
            }
        }
        if (!await SaveProject(exportPreparation: true)) return;
        var effectiveVerification=_project.Format==DiscFormat.Dvd&&_project.CapacityGb>4.7?BurnVerificationMode.Full:_output.Verification;
        if (_output.Kind == OutputKind.Burn && MessageBox.Show(this, $"Disc jetzt auf den eingelegten Rohling brennen?\n\nPrüfung: {BurnVerification.Label(effectiveVerification)}", "Brennvorgang starten", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _output.Overwrite = false;
        if (File.Exists(_output.Path))
        {
            if (MessageBox.Show(this, "Die vorhandene Ausgabedatei ersetzen?\n" + _output.Path, "Datei vorhanden", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            _output.Overwrite = true;
        }
        _busy = true; _projectToolbar.IsEnabled = false; _export.IsEnabled = false; _cancel.IsEnabled = true; _job = new CancellationTokenSource(); _progress.Value = 0; _totalStatus.Text = "Gesamtfortschritt · 0 %"; _boundedOutputLog.Clear(); ResetEncodingStatus(); _log.Clear();
        ApplyStageProgress(new JobProgress(0, "Analyse / Kodierung wird vorbereitet"));
        if (_project.EncodingPolicy == EncodingPolicy.Automatic) _boundedOutputLog.Append("Automatik: Kurzanalyse zuerst. Offensichtliche SDR-Umwandlungen ohne Vollscan; nur Übernahmekandidaten und HDR werden vollständig geprüft. Passende Streams werden übernommen, übrige kompatibel umgewandelt.");
        // Disable editing for the duration: the renderer and authoring backend use one coherent project snapshot.
        SetEditingEnabled(false);
        _outputProperties.IsEnabled = false;
        try
        {
            using var progress = OutputProgress();
            var exportRequest=new OutputRequest{Kind=_output.Kind,Path=_output.Path,Recorder=_output.Recorder,Overwrite=_output.Overwrite,WorkDirectory=_output.WorkDirectory,Verification=effectiveVerification};
            var burnResult=await _service.ExportAsync(_project, exportRequest, folder => MenuRenderer.RenderAsync(_project, folder), progress, _job.Token,RequestBurnMediaAsync);
            progress.Flush(); _progress.Value = 100; _totalStatus.Text = "Gesamtfortschritt · 100 %"; EndStageProgress("Phase abgeschlossen · 100 %", true); _status.Text = "Ausgabe erfolgreich erstellt."; _boundedOutputLog.Append("Ausgabe erfolgreich erstellt: " + _output.Path); _log.Text = _boundedOutputLog.ToString(); if (_probeBurnersAtStartup) await LoadArchive();
            var outcome = burnResult?.Message ?? "Die Disc-Ausgabe wurde erfolgreich erstellt.";
            if(_output.Kind==OutputKind.Folder&&_project.Format==DiscFormat.Dvd&&_project.CapacityGb>4.7)outcome="DVD-DL-Masterordner erstellt. Vor dem Brennen sind externes Layer-Break-Mastering und eine Player-Abnahme erforderlich.";
            if(_output.Kind==OutputKind.Iso&&_project.Format==DiscFormat.Dvd&&File.Exists(_output.Path+".dvd-master.json"))outcome="DVD+R-DL-Master-ISO erstellt. Die Datei .dvd-master.json enthält Layer-Break und SHA256. Physische Player-Abnahme steht aus; noch keine Freigabe zur Verteilung.";
            MessageBox.Show(this, outcome + "\n" + _output.Path, "FilmDisk", MessageBoxButton.OK, string.IsNullOrEmpty(burnResult?.CompletionWarning)?MessageBoxImage.Information:MessageBoxImage.Warning);
        }
        catch (OperationCanceledException) { EndStageProgress("Phase abgebrochen."); _status.Text = _output.Kind==OutputKind.Burn?"Brennen oder Prüfung abgebrochen. Disc nicht zur Verwendung freigegeben.":"Export abgebrochen."; _boundedOutputLog.Append(_status.Text); _log.Text = _boundedOutputLog.ToString(); }
        catch (Exception ex) { EndStageProgress("Phase beendet · Fehler"); _status.Text = "Export fehlgeschlagen."; _boundedOutputLog.Append("FEHLER: " + ex.Message); _log.Text = _boundedOutputLog.ToString(); Error(ex); }
        finally { _busy = false; _job.Dispose(); _job = null; _cancel.IsEnabled = false; }
    }

    private void StartPreview()
    {
        if (_project.Intro is MediaAsset intro) PlayFilm(intro, 0, true); else ShowPreviewMenu(_project.Menus.FirstOrDefault());
    }

    private void StopPlayback()
    {
        _menuPreviewActive = false; _menuLoopTimer.Stop();
        _player.Close(); _backgroundPlayer.Close(); _menuAudio.Close(); _player.Visibility = Visibility.Collapsed; _playing = null; _introPlaying = false; _callingMenuId = null; _returnToMenu.IsEnabled = true; _paused = false;
    }

    private void ShowPreviewMenu(MenuPage? page)
    {
        StopPlayback(); _previewPage = page; _focused = 0;
        if (page == null) return;
        _menuPreviewActive = true;
        _previewStatus.Text = page.Name + " · Pfeiltasten wählen · Enter startet";
        _backgroundPlayer.Visibility = page.BackgroundIsVideo ? Visibility.Visible : Visibility.Collapsed;
        if (page.BackgroundIsVideo && File.Exists(page.BackgroundPath)) { _backgroundPlayer.Source = new Uri(System.IO.Path.GetFullPath(page.BackgroundPath)); _backgroundPlayer.Play(); }
        if (File.Exists(page.AudioPath)) { _backgroundPlayer.IsMuted = true; _menuAudio.Source = new Uri(System.IO.Path.GetFullPath(page.AudioPath)); _menuAudio.Play(); } else _backgroundPlayer.IsMuted = false;
        _menuLoopTimer.Start();
        RefreshPreview();
    }

    private void CheckMenuLoops()
    {
        if (!_menuPreviewActive || _paused || _playing != null || _previewPage is not MenuPage page) return;
        if (page.BackgroundIsVideo && File.Exists(page.BackgroundPath) && _backgroundPlayer.NaturalDuration.HasTimeSpan
            && PreviewRules.ShouldLoop(_backgroundPlayer.Position.TotalSeconds, page.BackgroundStart, page.DurationSeconds))
        {
            _backgroundPlayer.Position = TimeSpan.FromSeconds(Math.Max(0, page.BackgroundStart)); _backgroundPlayer.Play();
        }
        if (File.Exists(page.AudioPath) && _menuAudio.NaturalDuration.HasTimeSpan
            && PreviewRules.ShouldLoop(_menuAudio.Position.TotalSeconds, 0, page.DurationSeconds))
        {
            _menuAudio.Position = TimeSpan.Zero; _menuAudio.Play();
        }
    }

    private void RefreshPreview(string? active = null)
    {
        if (_previewPage == null) return;
        if (_previewCanvas != null) _previewStage.Children.Remove(_previewCanvas);
        var buttons = _previewPage.Elements.Where(x => x.Kind == ElementKind.Button).ToArray();
        _focused = buttons.Length == 0 ? 0 : Math.Clamp(_focused, 0, buttons.Length - 1);
        _previewCanvas = MenuRenderer.Compose(_previewPage, _previewPage.BackgroundIsVideo, focused: buttons.ElementAtOrDefault(_focused)?.Id, active: active, dvdHighlight: _project.Format == DiscFormat.Dvd);
        foreach (FrameworkElement visual in _previewCanvas.Children)
        {
            if (visual.Tag is not MenuElement element || element.Kind != ElementKind.Button) continue;
            visual.Cursor = Cursors.Hand;
            visual.MouseEnter += (_, _) => { var next = Array.IndexOf(buttons, element); if (next != _focused) { _focused = next; RefreshPreview(); } };
            visual.MouseLeftButtonDown += (_, e) => { e.Handled = true; Execute(element); };
        }
        _previewStage.Children.Add(_previewCanvas);
    }

    private async void Execute(MenuElement element)
    {
        RefreshPreview(element.Id); await Task.Delay(130);
        if (element.Action is ActionKind.OpenMenu or ActionKind.Back)
        {
            var menu = _project.Menus.FirstOrDefault(x => x.Id == element.TargetId);
            if (menu == null) { _previewStatus.Text = "Dieser Button hat noch kein gültiges Zielmenü."; RefreshPreview(); } else ShowPreviewMenu(menu);
        }
        else
        {
            var film = _project.Media.FirstOrDefault(x => x.Id == element.TargetId);
            if (film == null) { _previewStatus.Text = "Dieser Button hat noch keinen Zielfilm. Im Objektinspektor zuordnen."; RefreshPreview(); }
            else PlayFilm(film, element.Action == ActionKind.Chapter ? element.ChapterSeconds : 0);
        }
    }

    private void PlayFilm(MediaAsset film, double seconds, bool intro = false)
    {
        var callingMenuId = _previewPage?.Id;
        StopPlayback();
        if (!File.Exists(film.Path)) { _previewStatus.Text = "Datei fehlt: " + film.Path; return; }
        if (_previewCanvas != null) { _previewStage.Children.Remove(_previewCanvas); _previewCanvas = null; }
        _backgroundPlayer.Visibility = Visibility.Collapsed; _playing = film; _seek = seconds; _introPlaying = intro; _callingMenuId = callingMenuId;
        _returnToMenu.IsEnabled = !(intro && _project.LockIntro); _player.Visibility = Visibility.Visible; _player.Source = new Uri(System.IO.Path.GetFullPath(film.Path)); _player.Play(); _paused = false;
        _previewStatus.Text = (intro ? "Startintro: " : "Wiedergabe: ") + film.Name + (intro && _project.LockIntro ? " · Überspringen gesperrt" : "");
    }

    private bool _paused;
    private void TogglePlayback()
    {
        var player = _playing != null ? _player : _backgroundPlayer;
        if (_paused) { player.Play(); if (_playing == null) _menuAudio.Play(); } else { player.Pause(); if (_playing == null) _menuAudio.Pause(); } _paused = !_paused;
    }

    private void OpenSystemPlayer()
    {
        var path = _playing?.Path ?? _previewPage?.BackgroundPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) { _previewStatus.Text = "Zuerst einen Film oder Videohintergrund starten."; return; }
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { Error(ex); }
    }

    private async void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S) { e.Handled = true; await SaveProject(); return; }
        if (IsWorkspace(WorkspacePage.Menu) && e.Key == Key.Delete && Keyboard.FocusedElement is not TextBox) { e.Handled = true; RemoveElement(); }
        if (!IsWorkspace(WorkspacePage.Preview) || Keyboard.FocusedElement is TextBox || _playing != null || _previewPage == null) return;
        var buttons = _previewPage.Elements.Where(x => x.Kind == ElementKind.Button).ToArray(); if (buttons.Length == 0) return;
        if (e.Key is Key.Right or Key.Down or Key.Left or Key.Up)
        {
            _focused = PreviewRules.Nearest(buttons, _focused, e.Key); e.Handled = true; RefreshPreview();
        }
        else if (e.Key == Key.Enter) { e.Handled = true; Execute(buttons[_focused]); }
    }

    private sealed record Option(string Label, object Value);
    private static StackPanel Row() => new() { Orientation = Orientation.Horizontal };
    private static TabItem Tab(string title, UIElement content) => new() { Header = title, Content = content };
    private static Grid Columns(double first, double second)
    {
        var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(first, GridUnitType.Star) }); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(second, GridUnitType.Star) }); return grid;
    }
    private static ScrollViewer Panel(UIElement child) => new() { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(10, 4, 10, 10) };
    private static StackPanel Heading(string title, string? subtitle = null)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 14) }; panel.Children.Add(new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = B("#E5EDF4") }); if (subtitle != null) panel.Children.Add(new TextBlock { Text = subtitle, TextWrapping = TextWrapping.Wrap, Foreground = B("#91ABBF"), Margin = new Thickness(0, 6, 0, 0), LineHeight = 20 }); return panel;
    }
    private static void Note(Panel panel, string text) => panel.Children.Add(new TextBlock { Text = text, Foreground = B("#91ABBF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
    private static void Label(Panel panel, string text) => panel.Children.Add(new TextBlock { Text = text, Foreground = B("#A9C0D1"), Margin = new Thickness(0, 4, 0, 5) });
    private Button Btn(string title, Action action, string? tooltip = null)
    {
        var button = new Button { Content = title, ToolTip = tooltip ?? title }; button.Click += (_, _) => { try { action(); } catch (Exception ex) { Error(ex); } }; return button;
    }
    private Button Btn(string title, Func<Task> action, string? tooltip = null)
    {
        var button = new Button { Content = title, ToolTip = tooltip ?? title }; button.Click += async (_, _) => { try { await action(); } catch (Exception ex) { Error(ex); } }; return button;
    }

    private void TextField(Panel panel, string label, object target, string property, Action? after = null, bool multiline = false, bool projectChange = true)
    {
        Label(panel, label); var prop = target.GetType().GetProperty(property)!;
        var field = new TextBox { Text = (string?)prop.GetValue(target) ?? "", Tag = property, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 64 : 0 };
        field.TextChanged += (_, _) => { prop.SetValue(target, field.Text); if (projectChange) Dirty(); after?.Invoke(); if (target is MenuElement || target is MenuPage) RenderEditor(); }; panel.Children.Add(field);
    }

    private void NumberField(Panel panel, string label, object target, string property, double min, double max, Action? after = null)
    {
        Label(panel, label); var prop = target.GetType().GetProperty(property)!;
        var field = new TextBox { Text = ((double)prop.GetValue(target)!).ToString("0.###", CultureInfo.CurrentCulture), Tag = property };
        field.TextChanged += (_, _) =>
        {
            var valid = (double.TryParse(field.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) || double.TryParse(field.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) && double.IsFinite(value) && value >= min && value <= max;
            field.BorderBrush = B(valid ? "#3A4B61" : "#ED8A6A");
            field.ToolTip = valid ? null : $"Wert zwischen {min} und {max} eingeben. Der letzte gültige Wert bleibt erhalten.";
            if (!valid) return;
            prop.SetValue(target, value); Dirty(); after?.Invoke(); if (target is MenuElement || target is MenuPage) RenderEditor();
        };
        panel.Children.Add(field);
    }

    private void Choice(Panel panel, string label, IEnumerable<Option> options, object selected, Action<object> changed)
    {
        Label(panel, label); var values = options.ToArray(); var combo = new ComboBox { ItemsSource = values, DisplayMemberPath = "Label", SelectedValuePath = "Value", MaxDropDownHeight = 320 };
        combo.SelectedItem = values.FirstOrDefault(x => Equals(x.Value, selected));
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is Option option) changed(option.Value); }; panel.Children.Add(combo);
    }

    private void Check(Panel panel, string label, bool value, Action<bool> changed)
    {
        var check = new CheckBox { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, MaxWidth = 330 }, IsChecked = value }; check.Checked += (_, _) => changed(true); check.Unchecked += (_, _) => changed(false); panel.Children.Add(check);
    }

    private void ColorField(Panel panel, string label, object target, string property)
    {
        Label(panel, label); var prop = target.GetType().GetProperty(property)!; var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new TextBox { Text = (string?)prop.GetValue(target) ?? "#FFFFFF" }; row.Children.Add(text);
        var swatch = new Button { Content = "Farbe…", Background = MenuRenderer.Brush(text.Text), Foreground = Brushes.White, Margin = new Thickness(8, 0, 0, 7) }; Grid.SetColumn(swatch, 1); row.Children.Add(swatch);
        text.TextChanged += (_, _) =>
        {
            try { _ = (Color)ColorConverter.ConvertFromString(text.Text); prop.SetValue(target, text.Text); swatch.Background = MenuRenderer.Brush(text.Text); text.BorderBrush = B("#3A4B61"); Dirty(); RenderEditor(); }
            catch { text.BorderBrush = B("#ED8A6A"); }
        };
        swatch.Click += (_, _) => { var color = PickColor(text.Text); if (color != null) text.Text = color; }; panel.Children.Add(row);
    }

    private string? PickColor(string initial)
    {
        var window = new Window { Owner = this, Title = "Farbe wählen", Width = 360, Height = 375, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Background, Foreground = Foreground };
        var panel = new StackPanel { Margin = new Thickness(20) }; window.Content = panel;
        var preview = new Border { Height = 60, Background = MenuRenderer.Brush(initial), CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 0, 15) }; panel.Children.Add(preview);
        Color color; try { color = (Color)ColorConverter.ConvertFromString(initial); } catch { color = Colors.White; }
        var sliders = new List<Slider>();
        foreach (var (caption, value) in new[] { ("Rot", color.R), ("Grün", color.G), ("Blau", color.B), ("Alpha", color.A) })
        {
            Label(panel, caption); var slider = new Slider { Minimum = 0, Maximum = 255, Value = value, TickFrequency = 1, IsSnapToTickEnabled = true }; sliders.Add(slider); panel.Children.Add(slider);
        }
        string Hex() => $"#{(byte)sliders[3].Value:X2}{(byte)sliders[0].Value:X2}{(byte)sliders[1].Value:X2}{(byte)sliders[2].Value:X2}";
        foreach (var slider in sliders) slider.ValueChanged += (_, _) => preview.Background = MenuRenderer.Brush(Hex());
        string? result = null; panel.Children.Add(Btn("Farbe übernehmen", () => { result = Hex(); window.DialogResult = true; })); window.ShowDialog(); return result;
    }

    private static string SafeName(string value) => string.Concat(value.Select(x => System.IO.Path.GetInvalidFileNameChars().Contains(x) ? '_' : x));
    private void Error(Exception exception) => MessageBox.Show(this, exception.Message, "FilmDisk – Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
}
