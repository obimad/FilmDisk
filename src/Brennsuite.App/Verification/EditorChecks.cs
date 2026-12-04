using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Reflection;
using Brennsuite.App;
using Brennsuite.Core;

internal static class EditorChecks
{
    public static void Run(Action<bool, string> assert)
    {
        var stageWindow = new MainWindow();
        object WindowField(string name) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(stageWindow)!;
        void SetWindowField(string name, object? value) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(stageWindow, value);
        void WindowCall(string name, params object[] arguments) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(stageWindow, arguments);
        var stageBar = (ProgressBar)WindowField("_stageProgress"); var stageText = (TextBlock)WindowField("_stageStatus");
        assert(!stageBar.IsIndeterminate && stageText.Text == "Keine aktive Phase.", "Phasenfortschritt startet ohne vorgetäuschte Aktivität");
        SetWindowField("_busy", true);
        using (var stageReports = (ThrottledJobProgress)typeof(MainWindow).GetMethod("OutputProgress", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(stageWindow, [])!)
        {
            stageReports.Report(new JobProgress(18, "Film analysieren · 00:01 / 00:04") { StagePercent = 25.5 }); stageReports.Flush();
            assert(!stageBar.IsIndeterminate && stageBar.Value == 25.5 && (stageText.Text.Contains("25,5") || stageText.Text.Contains("25.5")) && !stageText.Text.Contains("00:01 / 00:04") && ((TextBox)WindowField("_log")).Text.Contains("00:01 / 00:04"), "Phasenbalken übernimmt echte StagePercent; technische Positionszahlen bleiben ausschließlich im optionalen Protokoll");
            stageReports.Report(new JobProgress(20, "Kodierer vorbereiten")); stageReports.Flush();
            assert(stageBar.IsIndeterminate && stageText.Text.Contains("aktiv"), "Unbekannter Phasenfortschritt zeigt Aktivität ohne erfundene Prozentzahl");
            stageReports.Report(new JobProgress(100, "Fertig")); stageReports.Flush();
            assert(!stageBar.IsIndeterminate && stageBar.Value == 100, "Abgeschlossener Export beendet die Phasenanimation");
        }
        foreach (var status in new[] { "Phase abgebrochen.", "Phase beendet · Fehler" })
        {
            WindowCall("ApplyStageProgress", new JobProgress(10, "Aktiv")); WindowCall("EndStageProgress", status, false);
            assert(!stageBar.IsIndeterminate && stageBar.Value == 0 && stageText.Text == status, status + " stoppt den Phasenbalken");
        }
        using (var cancellation = new CancellationTokenSource())
        {
            SetWindowField("_job", cancellation); cancellation.Cancel(); WindowCall("ApplyStageProgress", new JobProgress(35, "Verspäteter Fortschritt") { StagePercent = 60 });
            assert(!stageBar.IsIndeterminate && stageText.Text.Contains("Abbruch"), "Verspätete Reports starten nach Abbruchanforderung keine neue Phasenanimation");
            SetWindowField("_job", null);
        }
        SetWindowField("_busy", false); WindowCall("ResetProject");
        assert(!stageBar.IsIndeterminate && stageText.Text == "Keine aktive Phase.", "Projektreset setzt die Phasenanzeige auf ihren Ruhezustand");
        OutputChecks.Run(assert);
        var a = new MenuElement { X = 0, Y = 40, Width = 100, Height = 50 };
        var b = new MenuElement { X = 250, Y = 100, Width = 200, Height = 120 };
        var c = new MenuElement { X = 800, Y = 300, Width = 150, Height = 80 };
        EditorGeometry.Distribute([a, b, c], true);
        assert(a.X == 0 && c.X == 800 && b.X == 350 && b.Y == 100, "Horizontal verteilen hält Endpunkte fest und berücksichtigt unterschiedliche Breiten");
        assert(Math.Abs(b.X - a.X - a.Width - (c.X - b.X - b.Width)) < 1e-8, "Horizontale freie Abstände sind gleich statt bloßer Mittelpunktabstände");
        a.Y = 0; b.Y = 400; c.Y = 900; EditorGeometry.Distribute([a, b, c], false);
        assert(a.Y == 0 && c.Y == 900 && b.Y == 415, "Vertikal verteilen berücksichtigt unterschiedliche Höhen mit festen Endpunkten");
        var tight = new[] { new MenuElement { X = 0, Width = 300 }, new MenuElement { X = 200, Width = 300 }, new MenuElement { X = 400, Width = 300 } };
        var refused = false; try { EditorGeometry.Distribute(tight, true); } catch (InvalidOperationException ex) { refused = ex.Message.Contains("wenig Platz"); }
        assert(refused && tight[1].X == 200, "Zu wenig Verteilungsplatz wird ohne Teiländerungen verständlich zurückgewiesen");
        foreach (var operation in Enum.GetValues<AlignmentOperation>())
        {
            a.X = 100; a.Y = 100; b.X = 600; b.Y = 500;
            EditorGeometry.Align([a, b], operation);
            var aligned = operation switch
            {
                AlignmentOperation.Left => a.X == b.X,
                AlignmentOperation.Right => a.X + a.Width == b.X + b.Width,
                AlignmentOperation.Top => a.Y == b.Y,
                AlignmentOperation.Bottom => a.Y + a.Height == b.Y + b.Height,
                AlignmentOperation.HorizontalCenter => a.X + a.Width / 2 == b.X + b.Width / 2,
                _ => a.Y + a.Height / 2 == b.Y + b.Height / 2
            };
            assert(aligned, "Ausrichten: " + operation);
        }
        var grid = EditorGeometry.Move(new Rect(13, 19, 100, 50), new Vector(10, 20), [], true, false);
        assert(grid.Bounds.X == 20 && grid.Bounds.Y == 40, "20-Pixel-Raster rastet in Designkoordinaten ein");
        var free = EditorGeometry.Move(new Rect(13, 19, 100, 50), new Vector(10, 20), [], false, false);
        assert(free.Bounds.X == 23 && free.Bounds.Y == 39, "Temporär freies Bewegen umgeht Raster und Magneten");
        var edge = EditorGeometry.Move(new Rect(100, 100, 100, 50), new Vector(97, 0), [new MenuElement { X = 300, Y = 300, Width = 200, Height = 100 }], false, true);
        assert(edge.Bounds.Right == 300 && edge.VerticalGuide == 300, "Objektkante rastet magnetisch mit Hilfslinie an Nachbarkante ein");
        var middle = EditorGeometry.Move(new Rect(850, 300, 200, 80), new Vector(8, 0), [], false, true);
        assert(middle.Bounds.X == 860 && middle.VerticalGuide == 960, "Objektmitte rastet an Canvas-Mittellinie ein");
        var resize = EditorGeometry.Resize(new Rect(100, 100, 100, 50), new Vector(97, 7), [new MenuElement { X = 300, Y = 300, Width = 100, Height = 100 }], false, true);
        assert(resize.Bounds.Right == 300 && resize.VerticalGuide == 300, "Auch Skalierung rastet an fremden Kanten ein");
        var clipped = EditorGeometry.Move(new Rect(1800, 1000, 100, 50), new Vector(300, 300), [], true, true);
        assert(clipped.Bounds.Right <= 1920 && clipped.Bounds.Bottom <= 1080, "Gruppen-Snapping hält die Auswahl auf der Canvas");
        var source = new MenuElement { FontFamily = "Arial", FontSize = 55, Bold = true, Italic = true, TextAlignment = "Right", Color = "#123456", TextOpacity = .65, Shape = ButtonShape.Arrow, Fill = "#010203", FocusColor = "#AABBCC", ActiveColor = "#DDEEFF", Opacity = .15, Width = 220, Height = 90 };
        var target = new MenuElement { X = 333, Y = 444, Width = 150, Height = 60, TargetId = "original-film", Action = ActionKind.Chapter, ChapterSeconds = 12.5, Text = "Eigener Text" };
        EditorGeometry.ApplyFont(source, [target]);
        assert(target.FontFamily == "Arial" && target.FontSize == 55 && target.Bold && target.Italic && target.TextAlignment == "Right" && target.Color == "#123456" && target.TextOpacity == .65, "Schriftübernahme kopiert ausschließlich die beauftragten Schriftattribute");
        EditorGeometry.ApplyButton(source, [target], false);
        assert(target.Shape == ButtonShape.Arrow && target.Fill == "#010203" && target.FocusColor == "#AABBCC" && target.ActiveColor == "#DDEEFF" && target.Opacity == .15 && target.Width == 150 && target.Height == 60, "Buttonformatübernahme lässt Größe ohne ausdrückliche Auswahl unverändert");
        assert(target.X == 333 && target.Y == 444 && target.TargetId == "original-film" && target.Action == ActionKind.Chapter && target.ChapterSeconds == 12.5 && target.Text == "Eigener Text", "Formatübernahme verändert weder Positionen noch Texte oder Navigationsziele");
        EditorGeometry.ApplyButton(source, [target], true);
        assert(target.Width == 220 && target.Height == 90 && target.X == 333, "Optionale Größenübernahme ändert nur die Abmessungen");
        foreach (var shape in Enum.GetValues<ButtonShape>())
        {
            foreach (var state in new[] { (false, false), (true, false), (false, true) })
            {
                var button = new MenuElement { Shape = shape, Opacity = .12, TextOpacity = .78 };
                var root = (Grid)MenuRenderer.CreateElement(button, state.Item1, state.Item2);
                var text = root.Children.OfType<TextBlock>().Single();
                assert(root.Opacity == 1 && text.Opacity == .78 && root.Children.OfType<FrameworkElement>().Where(item => Equals(item.Tag, "graphic-surface")).All(item => item.Opacity == .12), $"{shape} normal/focus/active: Grafik- und Schriftdeckkraft sind getrennt");
            }
        }
        var now = DateTimeOffset.UtcNow; var inbox = new JobProgressInbox(() => now);
        for (var index = 0; index < 100_000; index++) inbox.Report(new JobProgress(index / 1001d, $"Film kodieren · {index / 1000d:0.0} %"));
        var first = inbox.Drain(); assert(first.Entries.Length == 1 && first.Latest != null && first.Latest.Percent > 99, "100.000 Worker-Fortschritte werden vor dem Dispatcher auf letzten Status und einen Logeintrag verdichtet");
        now += TimeSpan.FromSeconds(5); inbox.Report(new JobProgress(99, "Film kodieren · 99 %")); inbox.Report(new JobProgress(99, "Menüs erzeugen"));
        assert(inbox.Drain().Entries.Length == 2, "Log wird nach fünf Sekunden oder bei Phasenwechsel aktualisiert");
        var log = new BoundedJobLog(); for (var index = 0; index < 10_000; index++) log.Append(new string('x', 500) + index);
        assert(log.Count <= 1000 && log.Length <= 256 * 1024 && log.ToString().Contains("9999") && !log.ToString().Contains("x0\n"), "Langzeitprotokoll bleibt bei höchstens 1000 Zeilen/256KB und verwirft älteste Einträge");
    }
}
