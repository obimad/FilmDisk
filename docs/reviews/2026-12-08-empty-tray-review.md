# FilmDisk 0.3.8 – Schubladenöffnung

Claude Opus 5.5 hat den separaten neuen Quellstand `a5262d3d5d5bba2209ba2f8407344e74a38b79de` am 08.12.2026 ausschließlich lesend geprüft. Ergebnis: kein Blocker in der Änderung. Die tatsächliche Schubladenbewegung an einem realen Laufwerk ist dadurch nicht bestätigt.

Bestätigt: lesendes TEST UNIT READY mit 6-Byte-CDB, 18-Byte-Sense-Puffer und fünf Sekunden Frist; keine Exklusivsperre oder Schreib-/Einstellbefehle in diesem Abfragepfad. Fallback nur bei unbekanntem Zustand; aktuelle eindeutige NO-MEDIUM-Antworten bestätigen leer, Beschäftigung/Medienwechsel/zurückgestellte oder ungültige Antworten führen nicht zum Auswurf. Nur das ausgewählte Gerät wird geöffnet. Einlegen/erneute Prüfung kommen vor der langen ISO-Prüfung; alle verbindlichen Master-/Schichtgrenzen-/Prüfsummenkontrollen bleiben vor tatsächlichem Schreibbeginn.

Nicht blockierende Hinweise: Bei einer fremden laufenden Brennung Medienabfragen vermeiden, wie bisher über den ISO-Start ohne Brennerabfrage. Ein frisch eingelegtes Medium kann eine weitere Erkennungsrunde benötigen. Ein veraltetes Modul kann erst nach dem Einlegen auffallen, wird aber weiterhin vor dem Schreiben abgewiesen.

Gerätefreie Pakettests: 105 Core-, 182 WPF-, 60 native Adapter-/Medienzustands-/Abbruchgate-, 71 DL-Protokoll- und 23 Abschlussprüfungen bestanden; zusätzliche Fehlercode-/Argument- und DVD-Sicherheits-/Layer-/Menütests ebenfalls bestanden. Binärhashes gegen den geprüften Release-Build abgeglichen.

## Handlungsnotiz

- Auftrag: bestehende Schubladenfunktion bei bestätigtem Brennstart ohne Rohling zuverlässig erreichen.
- Belegt: Regressionen vor Korrektur fehlgeschlagen; nach Korrektur Code- und Pakettests bestanden; separater echter Claude-Reviewlauf.
- Nicht getan: kein optisches Gerät abgefragt, keine Schublade physisch geöffnet, kein Rohling beschrieben.
- Offen: tatsächliche Antworten/Schubladenbewegung der konkreten Laufwerke.
