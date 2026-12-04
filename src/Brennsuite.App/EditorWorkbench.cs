using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Brennsuite.Core;
using Microsoft.Win32;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private readonly List<MenuElement> _selectedElements = [];
    private bool _selectionSync, _snapGrid = true, _snapObjects = true;
    private Rect _dragBounds;
    private readonly Dictionary<MenuElement, Rect> _dragSnapshot = [];
    private double? _guideX, _guideY;
    private string _objectSection = "Position";

    private void SelectElement(MenuElement element) => SelectElements([element], element);

    private void SelectElements(IEnumerable<MenuElement> elements, MenuElement? active = null)
    {
        _selectionSync = true;
        try
        {
            _selectedElements.Clear();
            if (_page != null) _selectedElements.AddRange(_page.Elements.Where(elements.Contains));
            _layers.SelectedItems.Clear(); foreach (var item in _selectedElements) _layers.SelectedItems.Add(item);
            _element = active != null && _selectedElements.Contains(active) ? active : _selectedElements.LastOrDefault();
        }
        finally { _selectionSync = false; }
        if (_element != null) _inspectorTabs.SelectedIndex = 1;
        ElementProperties(); RenderEditor();
    }

    private void LayerSelectionChanged()
    {
        if (_selectionSync) return;
        _selectedElements.Clear(); _selectedElements.AddRange(_layers.SelectedItems.Cast<MenuElement>());
        _element = _layers.SelectedItem as MenuElement ?? _selectedElements.LastOrDefault();
        if (_element != null) _inspectorTabs.SelectedIndex = 1;
        ElementProperties(); RenderEditor();
    }

    private bool SelectForPointer(MenuElement element)
    {
        var modifiers = Keyboard.Modifiers;
        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            var next = _selectedElements.ToList(); if (!next.Remove(element)) next.Add(element);
            SelectElements(next, element); return false;
        }
        if (modifiers.HasFlag(ModifierKeys.Shift) && _page != null && _element != null)
        {
            var start = _page.Elements.IndexOf(_element); var end = _page.Elements.IndexOf(element);
            SelectElements(_selectedElements.Concat(_page.Elements.Skip(Math.Min(start, end)).Take(Math.Abs(end - start) + 1)).ToArray(), element); return false;
        }
        if (!_selectedElements.Contains(element)) SelectElement(element);
        else { _element = element; ElementProperties(); }
        return true;
    }

    private MenuElement[] ArrangementTargets() => _page == null ? [] : _selectedElements.Count > 1 ? _selectedElements.ToArray() : _page.Elements.Where(x => x.Kind == ElementKind.Button).ToArray();

    private void ArrangeElements(AlignmentOperation operation)
    {
        if (_busy || _exportPreparing) return; var targets = ArrangementTargets();
        if (targets.Length < 2) { _status.Text = "Zum Ausrichten mindestens zwei Objekte auswählen oder zwei Buttons anlegen."; return; }
        EditorGeometry.Align(targets, operation); Dirty(); ElementProperties(); RenderEditor();
        _status.Text = $"{targets.Length} Objekte ausgerichtet. Positionen gelten für die Auswahl; bei einer Auswahl für alle Buttons der Seite.";
    }

    private void DistributeElements(bool horizontal)
    {
        if (_busy || _exportPreparing) return;
        try { var targets = ArrangementTargets(); EditorGeometry.Distribute(targets, horizontal); Dirty(); ElementProperties(); RenderEditor(); _status.Text = $"{targets.Length} Objekte mit gleichen freien Abständen verteilt; äußere Positionen unverändert."; }
        catch (InvalidOperationException ex) { MessageBox.Show(this, ex.Message, "Objekte verteilen", MessageBoxButton.OK, MessageBoxImage.Information); }
    }

    private IEnumerable<MenuElement> FormatTargets(FormatScope scope) => scope switch
    {
        FormatScope.Selection => _selectedElements.ToArray(),
        FormatScope.Page => _page?.Elements.ToArray() ?? [],
        _ => _project.Menus.SelectMany(page => page.Elements).ToArray()
    };

    private void AddFormatApply(Panel panel, bool font)
    {
        panel.Children.Add(new Separator { Margin = new Thickness(0, 15, 0, 12) });
        Note(panel, font ? "Schriftformat übernehmen: Schrift, Größe, Schnitt, Ausrichtung, Farbe und Textdeckkraft. Texte, Positionen und Aktionen bleiben erhalten." : "Buttonformat übernehmen: Form, Füllung, Fokus-/Aktivfarbe und Grafikdeckkraft. Ziele und Positionen bleiben erhalten.");
        var scope = FormatScope.Selection; var includeSize = false;
        Choice(panel, "Übernehmen auf", new[] { new Option("Ausgewählte Objekte", FormatScope.Selection), new Option("Aktuelle Menüseite", FormatScope.Page), new Option("Alle Menüseiten", FormatScope.AllMenus) }, scope, value => scope = (FormatScope)value);
        if (!font) Check(panel, "Buttongröße ebenfalls übernehmen", false, value => includeSize = value);
        panel.Children.Add(Btn(font ? "Schriftformat übernehmen" : "Buttonformat übernehmen", () =>
        {
            if (_element == null || _busy || _exportPreparing) return;
            var targets = FormatTargets(scope).Where(item => font ? item.Kind != ElementKind.Image : item.Kind == ElementKind.Button).ToArray();
            if (targets.Length == 0) { _status.Text = "Im gewählten Bereich gibt es keine passenden Objekte."; return; }
            if (scope != FormatScope.Selection && MessageBox.Show(this, $"{(font ? "Schriftformat" : "Buttonformat")} von „{_element}“ auf {targets.Length} passende Objekte {(scope == FormatScope.Page ? "der aktuellen Seite" : "aller Menüseiten")} übernehmen?", "Format übernehmen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { if (font) EditorGeometry.ApplyFont(_element, targets); else EditorGeometry.ApplyButton(_element, targets, includeSize); Dirty(); ElementProperties(); RenderEditor(); _status.Text = $"Format auf {targets.Length} Objekte übernommen."; }
            catch (InvalidOperationException ex) { MessageBox.Show(this, ex.Message, "Format übernehmen"); }
        }));
    }

    private void ElementProperties()
    {
        _elementProperties.Children.Clear();
        if (_element == null) { _elementProperties.Children.Add(Heading("Objekte")); Note(_elementProperties, "Objekt auf der Bühne oder in der Ebenenliste auswählen. Strg schaltet einzelne Objekte um, Umschalt erweitert die Auswahl."); return; }
        var element = _element;
        Note(_elementProperties, _selectedElements.Count > 1 ? $"{_selectedElements.Count} Objekte ausgewählt · Eigenschaften des aktiven Objekts: {element}" : element.ToString());
        var sections = new TabControl { Background = Background, BorderBrush = B("#304054") };
        var compact = new Style(typeof(TabItem), (Style)Resources[typeof(TabItem)]); compact.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 10, 9, 10))); sections.Resources[typeof(TabItem)] = compact;
        _elementProperties.Children.Add(sections);
        StackPanel Section(string name)
        {
            var panel = new StackPanel { Margin = new Thickness(8, 12, 8, 8) }; sections.Items.Add(Tab(name, panel)); return panel;
        }
        var position = Section("Position");
        NumberField(position, "X", element, nameof(element.X), 0, 1919); NumberField(position, "Y", element, nameof(element.Y), 0, 1079);
        NumberField(position, "Breite", element, nameof(element.Width), 1, 1920); NumberField(position, "Höhe", element, nameof(element.Height), 1, 1080);
        Note(position, "Ausrichten/Verteilen arbeitet mit der Mehrfachauswahl. Bei einer einzelnen Auswahl werden alle Buttons der Seite verwendet. Die äußeren Objekte bleiben beim Verteilen fest.");
        var align = new WrapPanel();
        foreach (var (label, op) in new[] { ("Links", AlignmentOperation.Left), ("Rechts", AlignmentOperation.Right), ("Oben", AlignmentOperation.Top), ("Unten", AlignmentOperation.Bottom), ("H-Mitte", AlignmentOperation.HorizontalCenter), ("V-Mitte", AlignmentOperation.VerticalCenter) }) align.Children.Add(Btn(label, () => ArrangeElements(op)));
        position.Children.Add(align); var distribute = new WrapPanel(); distribute.Children.Add(Btn("Horizontal verteilen", () => DistributeElements(true))); distribute.Children.Add(Btn("Vertikal verteilen", () => DistributeElements(false))); position.Children.Add(distribute);
        if (element.Kind == ElementKind.Button)
        {
            var button = Section("Button");
            Choice(button, "Form", new[] { new Option("Nur Text", ButtonShape.Text), new Option("Rechteck", ButtonShape.Rectangle), new Option("Abgerundet", ButtonShape.Rounded), new Option("Pfeil", ButtonShape.Arrow), new Option("Vorschaubild", ButtonShape.Thumbnail) }, element.Shape, value => { element.Shape = (ButtonShape)value; ChangedElement(); ElementProperties(); });
            NumberField(button, "Grafikdeckkraft (0–1)", element, nameof(element.Opacity), 0, 1);
            Note(button, "Diese Deckkraft gilt für die Buttonfläche und das Vorschaubild. Die Schrift bleibt unabhängig davon lesbar.");
            ColorField(button, "Füllung", element, nameof(element.Fill)); ColorField(button, "Fokusfarbe", element, nameof(element.FocusColor)); ColorField(button, "Aktivfarbe", element, nameof(element.ActiveColor));
            AddFormatApply(button, false);
        }
        if (element.Kind != ElementKind.Image)
        {
            var font = Section("Schrift");
            TextField(font, "Text", element, nameof(element.Text), () => { _layers.Items.Refresh(); RenderEditor(); }, true);
            Choice(font, "Schriftfamilie", Fonts.SystemFontFamilies.Select(item => item.Source).OrderBy(item => item).Select(item => new Option(item, item)), element.FontFamily, value => { element.FontFamily = (string)value; ChangedElement(); });
            NumberField(font, "Schriftgröße", element, nameof(element.FontSize), 1, 500);
            Check(font, "Fettschrift", element.Bold, value => { element.Bold = value; ChangedElement(); }); Check(font, "Kursivschrift", element.Italic, value => { element.Italic = value; ChangedElement(); });
            Choice(font, "Textausrichtung", new[] { new Option("Linksbündig", "Left"), new Option("Zentriert", "Center"), new Option("Rechtsbündig", "Right") }, element.TextAlignment, value => { element.TextAlignment = (string)value; ChangedElement(); });
            ColorField(font, "Textfarbe", element, nameof(element.Color)); NumberField(font, "Textdeckkraft (0–1)", element, nameof(element.TextOpacity), 0, 1); AddFormatApply(font, true);
        }
        if (element.Kind == ElementKind.Button) BuildActionSection(Section("Aktion"), element);
        if (element.Kind == ElementKind.Image || element.Shape == ButtonShape.Thumbnail)
        {
            var image = Section("Bild"); Note(image, element.ImagePath.Length == 0 ? "Noch keine Grafik zugeordnet." : element.ImagePath);
            image.Children.Add(Btn("Grafik wählen…", () => { var dialog = new OpenFileDialog { Filter = "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff" }; if (dialog.ShowDialog(this) == true) { element.ImagePath = dialog.FileName; ChangedElement(); _layers.Items.Refresh(); ElementProperties(); } }));
            if (element.Kind == ElementKind.Image) NumberField(image, "Bilddeckkraft (0–1)", element, nameof(element.Opacity), 0, 1);
        }
        sections.SelectedItem = sections.Items.Cast<TabItem>().FirstOrDefault(tab => Equals(tab.Header, _objectSection)) ?? sections.Items[0];
        sections.SelectionChanged += (_, e) => { if (e.Source == sections && sections.SelectedItem is TabItem selected) _objectSection = (string)selected.Header; };
    }

    private void BuildActionSection(StackPanel panel, MenuElement element)
    {
        Choice(panel, "Aktion", new[] { new Option("Film abspielen", ActionKind.PlayFilm), new Option("Menü öffnen", ActionKind.OpenMenu), new Option("Kapitel starten", ActionKind.Chapter), new Option("Zurück zu Menü", ActionKind.Back) }, element.Action, value => { element.Action = (ActionKind)value; element.TargetId = ""; Dirty(); ElementProperties(); });
        if (element.Action is ActionKind.OpenMenu or ActionKind.Back) Choice(panel, "Zielmenü", _project.Menus.Select(item => new Option(item.Name, item.Id)), element.TargetId, value => { element.TargetId = (string)value; Dirty(); });
        else
        {
            Choice(panel, "Zielfilm", _project.Media.Where(item => item.Role != MediaRole.Intro).Select(item => new Option(item.Name, item.Id)), element.TargetId, value => { element.TargetId = (string)value; Dirty(); ElementProperties(); });
            if (element.Action == ActionKind.Chapter)
            {
                var film = _project.Media.FirstOrDefault(item => item.Id == element.TargetId);
                Choice(panel, "Vorhandenes Kapitel", (film?.Chapters ?? []).Select(item => new Option(item.ToString(), item.Seconds)), element.ChapterSeconds, value => { element.ChapterSeconds = (double)value; Dirty(); ElementProperties(); });
                var hint = new TextBlock { Foreground = B("#F5C66C"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
                void UpdateHint() { hint.Text = PreviewRules.ChapterNote(film?.Info, element.ChapterSeconds) ?? ""; hint.Visibility = hint.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible; }
                NumberField(panel, "Kapitelposition (Sekunden)", element, nameof(element.ChapterSeconds), 0, film?.Info?.DurationSeconds ?? 86400, UpdateHint); UpdateHint(); panel.Children.Add(hint);
            }
        }
    }

    private void ChangedElement() { Dirty(); RenderEditor(); }

    private void RenderEditor()
    {
        if (_page == null) { _editorView.Child = null; return; }
        if (_dragging) return;
        _thumbnails.TryGetValue(_page.Id, out var thumbnail);
        var canvas = MenuRenderer.Compose(_page, thumbnail: thumbnail); _editorCanvas = canvas;
        foreach (FrameworkElement visual in canvas.Children)
            if (visual.Tag is MenuElement item) { visual.Cursor = Cursors.SizeAll; visual.MouseLeftButtonDown += (_, e) => BeginDrag(item, e, false); }
        DrawEditorAdornments(canvas);
        canvas.MouseLeftButtonDown += (_, e) => { if (e.Source == canvas) SelectElements([]); };
        canvas.MouseMove += OnCanvasMove; canvas.MouseLeftButtonUp += EndDrag;
        canvas.LostMouseCapture += (_, _) => { if (_dragging) FinishDrag(); };
        _editorView.Child = canvas;
        if (_page.BackgroundIsVideo && thumbnail == null) RequestThumbnail(_page);
    }

    private void DrawEditorAdornments(Canvas canvas)
    {
        if (_showSafeMargins)
        {
            var safe = new Rectangle { Width = 1728, Height = 972, Stroke = B("#F5C66C"), StrokeThickness = 2, StrokeDashArray = [8, 6], Opacity = .65, IsHitTestVisible = false, Tag = "safe-margins" };
            Canvas.SetLeft(safe, 96); Canvas.SetTop(safe, 54); canvas.Children.Add(safe);
        }
        foreach (var item in _selectedElements)
        {
            var outline = new Rectangle { Width = item.Width, Height = item.Height, Stroke = MenuRenderer.Brush("#50D5C0"), StrokeThickness = 3, StrokeDashArray = [4, 3], IsHitTestVisible = false, Tag = "selection-outline" };
            Canvas.SetLeft(outline, item.X); Canvas.SetTop(outline, item.Y); canvas.Children.Add(outline);
        }
        if (_selectedElements.Count > 0 && _element != null)
        {
            var bounds = EditorGeometry.Bounds(_selectedElements);
            var handle = new Rectangle { Width = 28, Height = 28, Fill = MenuRenderer.Brush("#50D5C0"), Stroke = MenuRenderer.Brush("#0B1722"), StrokeThickness = 3, Cursor = Cursors.SizeNWSE, Tag = "resize-handle" };
            Canvas.SetLeft(handle, bounds.Right - 28); Canvas.SetTop(handle, bounds.Bottom - 28); handle.MouseLeftButtonDown += (_, e) => BeginDrag(_element, e, true); canvas.Children.Add(handle);
        }
        if (_guideX is double x) canvas.Children.Add(new Line { X1 = x, X2 = x, Y1 = 0, Y2 = 1080, Stroke = B("#FA6DB5"), StrokeThickness = 3, IsHitTestVisible = false, Tag = "snap-guide" });
        if (_guideY is double y) canvas.Children.Add(new Line { X1 = 0, X2 = 1920, Y1 = y, Y2 = y, Stroke = B("#FA6DB5"), StrokeThickness = 3, IsHitTestVisible = false, Tag = "snap-guide" });
    }

    private void BeginDrag(MenuElement element, MouseButtonEventArgs e, bool resize)
    {
        if (_busy || _exportPreparing || _page == null || _editorCanvas == null) return;
        e.Handled = true;
        var start = e.GetPosition(_editorCanvas);
        if (!resize && !SelectForPointer(element)) return;
        _dragStart = start; _dragBounds = EditorGeometry.Bounds(_selectedElements); _dragSnapshot.Clear();
        foreach (var item in _selectedElements) _dragSnapshot[item] = new Rect(item.X, item.Y, item.Width, item.Height);
        RenderEditor(); _dragging = true; _resizing = resize; _editorCanvas?.CaptureMouse();
    }

    private void OnCanvasMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || _page == null || _editorCanvas == null || e.LeftButton != MouseButtonState.Pressed || _dragSnapshot.Count == 0) return;
        var delta = e.GetPosition(_editorCanvas) - _dragStart; var alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        var others = _page.Elements.Except(_selectedElements).ToArray();
        var snap = _resizing ? EditorGeometry.Resize(_dragBounds, delta, others, _snapGrid && !alt, _snapObjects && !alt) : EditorGeometry.Move(_dragBounds, delta, others, _snapGrid && !alt, _snapObjects && !alt);
        _guideX = snap.VerticalGuide; _guideY = snap.HorizontalGuide;
        foreach (var (item, initial) in _dragSnapshot)
        {
            if (_resizing)
            {
                var sx = snap.Bounds.Width / _dragBounds.Width; var sy = snap.Bounds.Height / _dragBounds.Height;
                item.X = snap.Bounds.X + (initial.X - _dragBounds.X) * sx; item.Y = snap.Bounds.Y + (initial.Y - _dragBounds.Y) * sy;
                item.Width = Math.Max(1, initial.Width * sx); item.Height = Math.Max(1, initial.Height * sy);
            }
            else { item.X = initial.X + snap.Bounds.X - _dragBounds.X; item.Y = initial.Y + snap.Bounds.Y - _dragBounds.Y; }
        }
        // Preserve the captured canvas; replace selected visuals and temporary decorations only.
        for (var index = _editorCanvas.Children.Count - 1; index >= 0; index--)
        {
            var visual = (FrameworkElement)_editorCanvas.Children[index];
            if (visual.Tag is MenuElement item && _selectedElements.Contains(item))
            {
                var replacement = MenuRenderer.CreateElement(item); replacement.Tag = item; Canvas.SetLeft(replacement, item.X); Canvas.SetTop(replacement, item.Y);
                _editorCanvas.Children.RemoveAt(index); _editorCanvas.Children.Insert(index, replacement);
            }
            else if (visual.Tag is string) _editorCanvas.Children.RemoveAt(index);
        }
        DrawEditorAdornments(_editorCanvas); Dirty();
    }

    private void FinishDrag()
    {
        _dragging = false; _guideX = null; _guideY = null; _editorCanvas?.ReleaseMouseCapture(); ElementProperties(); RenderEditor();
    }
    private void EndDrag(object sender, MouseButtonEventArgs e) { if (_dragging) FinishDrag(); }
}
