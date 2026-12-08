# FilmDisk 0.3.2 – DVD-Reparatur

Beauftragt aus der DVD-Codeprüfung und der anschließenden Prüfung der wiedergefundenen Original-ISO: belegte Fehler korrigieren. Originalmedien und Original-ISO unverändert lassen. Kein Brennerzugriff und kein automatischer App-Start mit Geräteerkennung.

- [x] Sequenzheader beim DVD-Multiplexen an Video-Keyframes ergänzen, bei Titeln und Menüs.
- [x] Kapitel anhand der tatsächlichen Keyframes des fertig gemultiplexten Videos auflösen; identische Ziele zusammenführen und Buttonziele neu bestimmen.
- [x] Endgültige IFO/PTT-Ziele und MPEG-2-Wiedereinstieg prüfen, bevor eine Ausgabe als erfolgreich gilt.
- [x] DVD-DL bis zu einem nachgewiesenen Layer-Break-/Brennweg für ISO/Brennen sperren; Disc-Ordner als Mastering-Zwischenformat erlauben. Die Sperre vor langer Kodierung erklären. Auch Archiv-ISO-Erstellung und Brennen bereits vorhandener DVD-DL-Images absichern.
- [x] Gerätelose PAL-/NTSC-/QSV-/CPU-Regressionen, Softwareplayer-Kapitelsprünge und Original-ISO-Negativtest.
- [x] Separate Version, Desktopziele, Dokumentation und bereinigten öffentlichen Quellcode ausliefern; keine physische Freigabe behaupten.

Die DVD-DL-Sperre ist eine vorläufige Absicherung und keine Reparatur des physischen Schichtwechsels. Eine Freigabe bleibt einer gesonderten Implementierung und Hardwareabnahme vorbehalten.
