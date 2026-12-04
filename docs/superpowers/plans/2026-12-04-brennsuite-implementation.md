# Brennsuite Implementation Plan

> Ausführung: freigegebener Entwurf, Umsetzung in diesem Chat. Skills writing-plans und subagent-driven-development für abgegrenzte Arbeit und anschließende Prüfung. Projektpfade sind relativ zum Repository.

**Goal:** Startbare Windows-Brennsuite mit editierbaren Disc-Menüs, Intro, Medienprüfung, Hardwarekodierung und laufwerksunabhängiger ISO-Ausgabe.

**Architecture:** WPF-Oberfläche, unabhängiges C#-Projektmodell und Validierung, getrennte Verarbeitungsdienste. Externe Authoring-Werkzeuge werden über Argumentlisten gestartet; kein Shell-String aus Projektinhalt. Nero ist optional.

**Tech Stack:** .NET 8/WPF, System.Text.Json, FFmpeg/ffprobe, formatabhängige lokale Authoring-Backends.

## 1. Projektmodell und Regeln
- [x] Brennsuite.Core mit DiscProject, Medien, Menüseiten, Elementen, Kapitelmarkern und Ausgabeeinstellungen erstellen.
- [x] Tests zuerst: Projekt-Roundtrip, ungültige Verknüpfungen, fehlende Dateien, ISO ohne Brenner, konservative Streamcopy-Entscheidung und Encoderwahl.
- [x] JSON atomar speichern; Formatprüfung und Encoderwahl getrennt halten.
- [x] Prüfen: `dotnet run --project tests/Brennsuite.Tests`.

## 2. Windows-Oberfläche
- [x] Brennsuite.App: dunkle deutschsprachige WPF-Werkbank mit Medien-, Menü-, Vorschau- und Ausgabebereich.
- [x] Dateidialoge, Drag-and-drop, Kapitel, Menübaum, Ebenen, Texte, Logos und Buttonaktionen bearbeiten.
- [x] Visuelle Eigenschaften auf einer proportionalen Fläche bearbeiten; Menübilder über denselben Renderer exportieren.
- [x] Projekte speichern/laden und fehlende Medien neu verknüpfen.
- [x] Prüfen: Release-Build und Start; tatsächliche Oberfläche visuell kontrollieren.

## 3. Medien und Hardware
- [x] ProcessRunner mit getrennten Argumenten, vollständiger Fehlerausgabe und Abbruch des Prozessbaums.
- [x] ffprobe-Analyse und Hardware-Smoke-Tests für h264_nvenc, hevc_nvenc und mpeg2_qsv.
- [x] RTX 3090 als bevorzugter H.264-/HEVC-Weg, Quick Sync nur bei erfolgreichem Funktionstest, MPEG-2-CPU als verlässlicher Weg.
- [x] Kompatible Streams kopieren; Unklarheiten nicht als sichere Kompatibilität deklarieren.

## 4. Authoring und ISO
- [x] Vertrauenswürdige lokale Open-Source-Werkzeuge ermitteln; vor Nutzung Quelltexte/Metadaten gerahmt prüfen.
- [x] DVD: Titel, Kapitel, Menüseiten, Highlight-Masken, First Play und Intro-Sperren kompilieren.
- [x] DVD-ISO unabhängig vom Brenner erzeugen und mounten/Struktur prüfen.
- [x] Blu-ray/UHD: Muxing, Playlists und echten Menücompiler integrieren; keine Daten-ISO als Video-Disc ausgeben.
- [x] Nicht nachgewiesene Backendfunktionen mit genauer Ursache blockieren, keine Erfolgsmeldung vortäuschen.
- [x] Kurze synthetische Testfilme durch den vollständigen Ausgabeweg schicken.

## 5. Brennen und Auslieferung
- [x] Laufwerkserkennung separat; NeroCmd-Image-Brennen mit explizitem Benutzerklick in der Anwendung.
- [x] Kein tatsächliches Brennen während der Entwicklung ohne geeignetes Testmedium.
- [x] Startskript, Release-Anwendung, README, lokale Protokolle und Funktionsmatrix liefern.
- [x] Gesamttests, Release-Build, visueller Starttest und Review von Spezifikation und Code.

## Verbindliche Prüffälle
`ISO_NoRecorder_DoesNotRequireDevice`: Ausgabe ISO, leere Recorderliste → erlaubter Ausgabeweg.
`NoReencode_UnknownStream_FailsClosed`: unbekannte GOP/Kompatibilität → keine stillschweigende Kodierung.
`AudioOnlyConversion_KeepsVideoCopy`: kompatibles Video, inkompatibler Ton → Video Copy, Ton Encode.
`DanglingButton_BlocksExport`: Buttonziel fehlt → lesbarer Fehler mit Menü-/Elementname.
`ProjectRoundtrip_PreservesNestedMenus`: Haupt-/Bonusmenü, PNG, Typografie, Kapitel und Intro bleiben erhalten.
`Rtx3090_ChoosesNvenc`: Hardwaretest erfolgreich → h264_nvenc/hevc_nvenc; DVD niemals h264_nvenc.
`CancelledJob_KillsProcessTree`: Abbruch beendet gestartete Kindprozesse und markiert keine Ausgabe als fertig.

Ergebnisse und Abweichungen werden in docs/VERIFICATION.md festgehalten. Der Gesamtauftrag bleibt offen, solange eine geforderte Ausgabeart technisch nicht nachgewiesen ist.
