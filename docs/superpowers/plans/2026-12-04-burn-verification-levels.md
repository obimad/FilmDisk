# FilmDisk 0.3.1 – Prüfstufen nach dem Brennen

Auftrag: Lange Vollprüfung nach bereits abgeschlossener Schreibphase reduzieren. Nutzer brennt parallel mit Nero: keinerlei Abfrage, Enumeration, Lesezugriff, Start oder Test auf dem Brenner; keine App mit automatischer Hardwareerkennung starten.

Entwurf: Windows-IMAPI-Stufen Keine / Schnell / Vollständig verwenden. Schnell als neue Vorgabe; Disc-/Track-Informationen und wenige Stichprobensektoren statt gesamter geschriebener Sitzung. Die Auswahl gilt für ISO-Brennen und direkten Disc-Export und wird lokal als Vorgabe gespeichert. Im Bestätigungsdialog, Protokoll und Ergebnis die tatsächliche Prüfstufe nennen. Keine automatische Rückstufung oder Wiederholung bei Fehlern. Schnellprüfung ist kein Nachweis vollständiger Fehlerfreiheit und beseitigt einen Geräte-Timeout nicht nachweislich.

- [x] Core-Prüfstufen, Argumente, Persistenz und eindeutige Ergebnis-/Fortschrittstexte.
- [x] Gleiche Auswahl in beiden Brennwegen; ISO/Ordner-Ausgabe bleibt unabhängig.
- [x] Native Zuordnung über IMAPI-Konstanten und vor Gerätezugriff validierte Optionen; bisheriges --verify bleibt Vollprüfung.
- [x] Core-/WPF-Tests ohne Loaded-Ereignis/Hardwareerkennung; reine native Optionsdiagnose. Keine physische Abnahme während Nero läuft.
- [x] Separate Version 0.3.1 gebaut, beide Desktopziele aktualisiert und bereinigte öffentliche Quellen zur Veröffentlichung vorbereitet.

Ergänzung: Nutzer meldete festhängende Intro-Analyse beim Blu-ray-ISO-Export. Reproduzierbaren Zeitüberlauf und blockierenden Ausgabeparser korrigiert, synthetische und echte kurze Intro-Datei geprüft. Nutzerauftrag unangetastet. Zusätzlichen ISO-Start ohne automatische Geräte-/Archivabfrage bereitstellen, damit ein Neustart nicht in Neros Brennerzugriff eingreift.
