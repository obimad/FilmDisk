# FilmDisk 0.3.8 – Schublade vor Brennvorbereitung

Vom Nutzer ausdrücklich beauftragter Ablauf: ausgewähltes Laufwerk, bestätigter Brennstart, bei fehlendem Rohling automatisch Schublade öffnen; danach Einlegedialog und erneute Prüfung. Keine Gerätezugriffe während Entwicklung/Tests und kein neuer Rohling.

## Ursachen im bisherigen Code

- Native Medienabfrage kann `CurrentPhysicalMediaType=UNKNOWN` und `IsCurrentMediaSupported=false` liefern, ohne NO_MEDIA-Ausnahme. Dann bleibt `mediaStateKnown=false`; die vorhandene Einlegevorbereitung öffnet vorsichtshalber nicht.
- Die Einlegevorbereitung folgt bisher der potenziell langen DVD-ISO-Prüfung. Das Öffnen erfolgt dadurch verzögert.

## Umsetzung und Tests

1. Gerätefreie Regressionen: native Klassifizierung für bestätigtes NO MEDIUM vs. beschäftigt/unbekannt, Core-Reihenfolge Auswurf/Dialog/Einlegen vor ISO-Prüfung und Abbruch ohne ISO-Prüfung.
2. Bei ansonsten unbekanntem Medienzustand TEST UNIT READY auswerten. Nur eindeutiges NO MEDIUM bestätigt leer; bei beschäftigt/Reset/zurückgestelltem Fehler nicht auswerfen. Kein exklusiver Zugriff/Schreibbefehl für die Abfrage.
3. Gemeinsame Brennvorbereitung prüft das ausgewählte Gerät vor der vollständigen ISO-Prüfung. Alle Master-/L0-/Prüfsummenprüfungen bleiben vor Schreibbeginn verpflichtend. Bei vorhandenem passendem Rohling nicht öffnen.
4. Native/Core/WPF-Regressionsprüfungen ohne Hardware ausführen. Separate Distribution 0.3.8 bauen und Paket/Verknüpfungen prüfen; bestehende Versionen behalten. Öffentliche Quellen über den bestehenden sauberen Export aktualisieren.

Keine physische Bestätigung einer Schubladenöffnung aus den Simulationstests ableiten.

## Erledigt

Regressionen rot reproduziert und danach bestanden: 105 Core-, 60 native Adapter-/Medienzustands-, 71 DL-Protokoll-, 23 Abschluss- und 182 WPF-Prüfungen; zusätzliche bestehende Node-Regressionen ebenfalls bestanden. Paket 0.3.8 aus geprüftem öffentlichem Quellstand a5262d3 gebaut und Binärhashes abgeglichen. Separates lesendes Claude-Review ohne Blocker; echte Schubladenbewegung bleibt ohne Hardwarezugriff unbeobachtet. Bestehende ISO-/Masterdaten unverändert.
