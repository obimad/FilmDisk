# FilmDisk 0.2.2 – Rohling einlegen

Beauftragtes Verhalten: Ein bestätigter Brennauftrag öffnet bei leerem Laufwerk die Schublade und bittet um einen Rohling. „Erneut prüfen“ setzt denselben Auftrag nach geschlossener Schublade fort. Abbrechen beendet die Vorbereitung vor jedem Schreibzugriff. Auch der direkte Export auf Rohling verwendet diesen Ablauf.

- [x] Leeres Medium, noch nicht bereites Laufwerk und eingelegtes ungeeignetes/beschriebenes Medium unterscheiden. Nur bei sicher leerem Laufwerk automatisch auswerfen.
- [x] Vorbereitung mit wiederholbarer Medienprüfung und abbrechbarem Einlegedialog. Brenner und ISO bleiben fest ausgewählt. Keine Rohlinge löschen, keine neue Kodierung.
- [x] Native Eject-Funktion; beide Brennwege anbinden.
- [x] Simulierte Tests: leer → öffnen → einlegen → bereit; nicht bereit → ohne Auswurf warten; falsches/zu kleines Medium → erneut prüfen; Abbruch → kein Schreiben; getrenntes Laufwerk bleibt unberührt.
- [x] Build/STA-Prüfung, separater Versionsordner und Desktopziel. Kein echter Brennversuch während der Umsetzung.
