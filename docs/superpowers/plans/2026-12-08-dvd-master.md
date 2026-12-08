# Neuer DVD-Master durch FilmDisk

Auftrag: Einen neuen Master erstellen und anschließend testen, ausdrücklich durch die Software und ihren regulären Exportweg. Original-ISO, Originalprojekt, Quelldateien, Nero und Brenner bleiben unverändert.

## Vorgehen

- [x] DVD-DL-Masterplanung mit Regressionen: Zellanfang im zulässigen DVD+R-DL-OTP-Fenster, ECC-Ausrichtung auf 16 Sektoren, L0 mindestens so groß wie L1, keine Überschreitung der Mediengrenzen.
- [x] ISO-Writer um begrenzte Vorlaufsektoren und auf 16 Sektoren gerundete Gesamtlänge erweitern. Alle DVD-Dateien gemeinsam verschieben; relative IFO-Adressen unverändert lassen und prüfen.
- [x] Gewählte Zelle im neu erzeugten IFO/BUP als nicht nahtlos kennzeichnen. Exakte Position und Grenzen als Master-Protokoll neben der ISO speichern.
- [x] Regulären DVD-DL-ISO-Export ermöglichen; physisches DVD-DL-Brennen bis zur Geräteabnahme gesperrt lassen. Keine Sonderumgehung im Nutzerauftrag.
- [x] Kurze Regressionen mit CPU und QSV sowie unabhängigem ISO-/IFO-Abgleich ausführen; Release separat bauen.
- [x] Ursprüngliches Projekt als getrennte Projektkopie laden und vollständigen Export über FilmDisk-Oberfläche starten: Analyse, WPF-Menürenderer, Kodierung, Authoring, Masterplanung und ISO.
- [x] Neue tatsächliche ISO prüfen: alle MPEG-2-GOP-Startinformationen, IFO/BUP, 29 Kapitel, sämtliche Titel vollständig dekodieren, direkte Kapiteleinstiege sowie Intro-/Haupt-/Bonusmenünavigation im Softwareplayer, kontinuierliche Wiedergabe um den geplanten Layer-Break.
- [x] Prüfbericht und SHA256 am Ausgabeziel ablegen. Softwaretests und ausstehende physische Abnahme klar unterscheiden.

Die ISO enthält keine Steuerung des Brennerlasers. Für einen späteren DVD+R-DL-OTP-Brennlauf muss die Brennsoftware die im Master-Protokoll ausgewiesene L0-Sektoranzahl unverändert verwenden. Die Medien-/Player-Abnahme wird durch Dateitests nicht ersetzt.
