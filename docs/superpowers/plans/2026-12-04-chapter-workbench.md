# FilmDisk 0.3.0 – Kapitelvorschau

Beauftragt: eigener Bereich zwischen Medien und Menügestaltung, Film auswählen, Vorschau an die gewünschte Stelle bewegen und wiederholt Kapitelmarken setzen. Der laufende Brennauftrag bleibt vollständig unberührt.

- [x] Bereich 02 Kapitel, folgende Bereiche umnummerieren. Navigation und Exportsperren über benannte Bereiche statt feste Indexzahlen steuern.
- [x] Haupt-/Bonusfilmauswahl, Play/Pause, Zeitleiste, Zeitsprung und Bildschritte. Aktuelle Zeit und Filmlänge anzeigen; fehlende Medien/Codecs verständlich melden.
- [x] Marken bei aktueller Filmposition setzen, Dopplungen vermeiden, sortiert anzeigen und pro Film im vorhandenen Projektformat speichern.
- [x] Markennamen bearbeiten, zur Marke springen und entfernen. Bei verknüpften Menübuttons vor Entfernen die Rücksetzung auf Filmstart bestätigen.
- [x] Vorhandene Kapitelziele im Menüeditor bleiben nutzbar; GOP-Hinweise für Streamcopy übernehmen. Der Medienbereich verweist auf den neuen Editor.
- [x] Core-/STA-Tests, Bildprüfung mit neutralen Dummy-Daten und realer kurzer Videovorschau. Keine Eingriffe in die laufende Brennung oder deren Runtime.
- [x] Separate Version 0.3.0 gebaut, Desktopziel für den nächsten Start aktualisiert und bereinigte öffentliche Quellen veröffentlicht.

Ergänzung während der Umsetzung: Nutzer meldete lang laufende Datenprüfung und anschließend Brennfehler. Laufende Version nur lesend beobachtet, kein Abbruch/Neustart/weiterer Brennversuch. Fehlercode gegen Windows-SDK geprüft: Timeout statt bisher falsch zugeordnetem Buffer underrun. Zuordnung, Prüfanzeige und lokale Diagnoseprotokolle korrigiert und mit Core-/STA-/gerätesfreien nativen Prüfungen belegt. Physische Ursache bleibt offen; kein erfolgreicher Gesamt-Brennlauf behauptet.
