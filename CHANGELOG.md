# Änderungen

## 0.3.1

- Drei Brennprüfstufen: Schnellprüfung (Stichprobe) als Vorgabe, vollständige Datenprüfung und keine Datenprüfung. Auswahl in beiden Brennwegen, lokal gespeichert und im Ergebnis eindeutig benannt.
- Native Prüfstufe vor Gerätezugriff validieren und ausdrücklich an IMAPI übergeben. Keine automatische Rückstufung oder Wiederholung.
- Zeitüberlauf beim ersten Fortschrittsbericht der Video-Vollanalyse behoben. Parserfehler schließen jetzt ihren Kindprozess, statt dessen Ausgabe blockieren zu lassen.
- Getrennter ISO-Start ohne automatische Brenner-/Archivabfrage für parallele Arbeit mit anderer Brennsoftware. Kein automatischer Eingriff in laufende Aufträge.

## 0.3.0

- Eigener Bereich „02 Kapitel“ zwischen Medien und Menügestaltung: Filmvorschau, Play/Pause, Zeitleiste, Zeitansprung, Bildschritte und Kapitelmarken direkt am Bild.
- Marken pro Hauptfilm/Bonusclip speichern, benennen, anspringen und entfernen; Dopplungen vermeiden und im Menüeditor als Buttonziel auswählen.
- Sichere Exportsperren auch für den neuen Bereich; Kapitelplayer wird bei Tabwechsel und Export geschlossen.
- Vollständige Brennprüfung als Aktivität mit verstrichener Prüfzeit statt eingefrorenen 96 Prozent und übernommenen Schreibbytes anzeigen.
- Native IMAPI-Fehlertexte gegen Windows-SDK-Konstanten korrigiert: `0xC0AA020D` ist ein Laufwerks-Timeout; Buffer underrun ist `0xC0AA0300`.
- Lokale Brennprotokolle mit Rohereignissen und letzter Phase für spätere Fehlerdiagnose. Kein automatischer Wiederholungsversuch.

## 0.2.2

- Ein bestätigter Brennauftrag öffnet bei leerem Laufwerk die Schublade und wartet im Einlegedialog auf einen Rohling.
- Erneute Medienprüfung führt denselben Auftrag fort; Abbruch bleibt vor jedem Schreibzugriff möglich. Beschriebene und zu kleine Datenträger werden nicht beschrieben oder gelöscht.
- Noch nicht bereite Laufwerke werden von sicher leeren Laufwerken unterschieden. Schublade kann bei Bedarf auch im Dialog geöffnet werden.
- Gilt für vorhandene ISO-Abbilder und den direkten Export auf Rohling.

## 0.2.1

- Oberflächenwahl im Zahnrad-Dialog neben „Speichern unter…“.
- Kompakte Ausgabeoptionen: Format/Kapazität und Norm/Kodierung jeweils nebeneinander; erweiterte Optionen standardmäßig eingeklappt.
- Kurzer aktueller Arbeitsschritt und Prozentbalken statt einer laufenden Detail-Liste.
- Technische Befehle ausschließlich im unteren, standardmäßig geschlossenen Protokoll; keine Kommandozeilen im Encodertext.

## 0.2.0

- FilmDisk-Branding und drei gebürstete Oberflächen.
- Automatische Encoderwahl, selektive Vollprüfung, Analyse-Cache, Gesamt- und Phasenfortschritt.
- Raster, magnetisches Einrasten, Mehrfachauswahl, Ausrichten/Verteilen, Formatübernahme und getrennte Schrift-/Grafiktransparenz.
- Disc-Archiv, frei wählbare Ausgabe-/Arbeitsordner und eigenes Windows-IMAPI2-Brennmodul.
- Native DVD-Schriftrasterung, transparente Auswahlkonturen und Prüfung der fertigen DVD-Buttonnavigation.
