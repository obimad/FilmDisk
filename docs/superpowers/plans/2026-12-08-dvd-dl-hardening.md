# DVD-DL-Kontrollen und gerätefreie Abnahme, FilmDisk 0.3.7

Vom Nutzer am 08.12.2026 nach Ursachenanalyse und Claude-Review ausdrücklich zur Umsetzung freigegeben. Keine weitere Freigaberunde für dieselben Korrekturen. Keine physischen Geräteabfragen, Schreib-, Abschluss-, Auswurf- oder Formatierbefehle in diesem Arbeitslauf; ISO nur als lokale Datei lesen.

## Festgelegter Umfang

- Gemeinsamer portabler Sense-Decoder: aktuell/zurückgestellt, festes/Deskriptorformat, rohe Bytes, unvollständige Antworten; keine falsche genaue LBA-Ursache bei zurückgestellter Meldung.
- Tatsächlich vom Windows-Adapter benutzte Bereitschafts-/Resetklassifizierung und READ(10)-Builder gerätefrei testen. Reset/Medienwechsel nach Schreibbeginn verhindert Erfolg; keine unbemerkte Cacheverlust-Freigabe.
- L0 bleibt unverändert bindend. SET STREAMING nach L0-Bestätigung, korrekte Payload byteweise prüfen, aktuelle Schreibrate aus MODE SENSE 2A zurücklesen und prüfen/protokollieren. Kein Schreibbeginn ohne passende Bestätigung.
- Nach WriteSection erwartete NWA/Track prüfen. Erfolgreich geschriebene Daten kontrolliert abschließen: geschützte Phase ohne CancelWrite/pauschalen Kill; danach ist Abbruch der Vollprüfung möglich. NOT READY bei Abschlusssteuerbefehlen begrenzt behandeln; keine Wiederholung von Filmdaten.
- Schreibstillstand überwachen und kontrollierten Abbruch anfordern; keinesfalls automatische Wiederholung oder Erfolg nach ausgelöstem Watchdog. Betriebssystem-/Treiberhänger bleiben eine offen ausgewiesene Grenze.
- DVD-DL immer vollständig gegen ISO vergleichen. Alte Helfer über Vertrag Version 3 abweisen. Beide UI-Brennwege zeigen die tatsächliche Prüfstufe vor dem Start.
- Regressionen, Mutationstest, echte Windows-Engine mit ausschließlich virtuellem Recorder und tatsächlicher ISO; Core/WPF/Build/Packaged-Tests. Kein physischer Brennnachweis behauptet.
- Claude prüft den fertigen neuen Quellstand unabhängig. Befunde prüfen und nötige Korrekturen erneut testen. Erst danach getrennte Distribution 0.3.7, Desktop-/Startverknüpfungen und öffentliche Quellen aktualisieren.

## Prüfliste

- [x] Regressionsprüfungen rot reproduziert
- [x] Native Kontrollen und Adapterfunktionen korrigiert
- [x] Core-Abbruch/Quittung und tatsächliche UI-Prüfstufe korrigiert
- [x] Tests einschließlich Mutation und virtuellem Master-Datenfluss bestanden
- [ ] Unabhängiges Claude-Review abgearbeitet
- [ ] Neue Distribution und Verknüpfungen verifiziert

Die Maßnahmen beheben nachgewiesene Kontroll-/Testlücken, nicht die unbewiesene physische Ursache der alten fehlerhaften Rohlinge. Bereits gebrannte Discs werden nicht verändert.
