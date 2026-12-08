# FilmDisk 0.3.9 – tatsächliche DVD-DL-Prüfstufen

Vom Nutzer ausdrücklich freigegeben: Schnellprüfung als Serienvorgabe, Vollprüfung und keine Datenprüfung tatsächlich wählbar. Kein Laufwerkszugriff oder neuer Rohling während Umsetzung/Tests. Mehrere Brenner wurden separat erfragt; bestehender Code bietet einen Auftrag auf einem ausgewählten Gerät, keine parallele Brennsteuerung. Diese wird hier nicht hinzugefügt.

## Vertrag

- Alle Stufen: ISO-Sperre/SHA256-Bindung, feste Schichtgrenze vor und nach Brennen einschließlich physischer Geometrie, Schreibrate, exakte Schreibposition, Cache-/Track-/Disc-Abschluss und geschlossener Status bleiben Pflicht.
- Keine Datenprüfung: null Filmsektoren vergleichen. Erfolgstext bestätigt ausschließlich Brennen/Abschluss und weist auf fehlenden Datenvergleich hin.
- Schnellprüfung: Anfang/Ende je 256 Sektoren, 512 Sektoren beidseits L0, acht verteilte ECC-ausgerichtete Bereiche zu 16 Sektoren; Überlappungen zusammenführen. Aktueller Master: 1.664 Sektoren / 3.407.872 Bytes. Jeder Lesefehler/Byteunterschied beendet die Prüfung mit Fehler.
- Vollprüfung: alle ISO-Sektoren wie bisher vergleichen. Alle READ-Aufträge bleiben innerhalb der jeweiligen Schicht.
- Vertrag 4: native Quittung enthält tatsächliche Prüfstufe, exakte Anzahl verglichener Sektoren und ausdrückliche Bestätigung geschlossener Disc. Core prüft Stufe/Umfang gegen Auswahl; keine Vermischung mit alten Helfern.
- GUI, Core, nativer Aufruf, Fortschritt, Ergebnis und gespeicherte Auswahl verwenden dieselbe Stufe. Die bisherige stille Vollprüfungs-Ersetzung entfällt. Standard Quick; ausdrücklich gespeicherte andere Auswahl bleibt erhalten.

## Abnahme

Regression zuerst fehlgeschlagen: None liest bisher trotzdem alles, Quick wird über mehrere Ebenen Full, UI verspricht weiterhin Pflicht-Vollprüfung. Tests für alle Stufen, schlechte L0/offene Disc/unvollständige Schreibposition auch bei None, Fehler am Schichtwechsel bei Quick, Umfangsüberschneidungen und Quittungen falscher Stufe. Nativer reiner Planaufruf erlaubt zusätzlich gerätefreien Native/Core-Vergleich der ausgewählten Bereiche.

Danach native/Core/WPF/Pakettests, getrennte Version 0.3.9 aus sauberem öffentlichen Quellstand bauen, unabhängiges Claude-Review und Desktop-/Startverknüpfungen aktualisieren. Vorhandenes ISO unverändert; der erfolgreiche physische Vollvergleich von 0.3.7 ist ein separater Nachweis, kein Test der neuen Quick-Ausgabe oder einer Parallelbrennfunktion.

## Erledigt

Gerätefreie Pakettests bestanden: 141 Core inklusive zwölf Native/Core-Abgleichen, 182 WPF, 96 native Protokoll, 60 Adapter und 23 Abschluss, zusätzliche bestehende Node-Tests. Release-Binärhashes gegen den geprüften Quellstand 779cc03 abgeglichen. Separates lesendes Claude-Review ohne Blocker; Hinweise zur CLI-Vorgabe und Grenzen der Stichprobe dokumentiert. Separate Distribution 0.3.9; keine Änderung vorhandener Master-ISOs und keine Laufwerkszugriffe.
