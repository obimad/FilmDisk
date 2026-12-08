# FilmDisk: Prüfung der DVD-Strecke am 07.12.2026

**Nachtrag nach Auffinden der Original-ISO:** Die am 08.12. im Tanzmaus-Archiv gefundene ISO wurde separat geprüft. Darin ist der fehlende Video-Sequenzheader an späteren Einsprungpunkten bestätigt. Diese fertige ISO enthält jedoch 29 Kapitel/Zellen im Hauptfilm; der unten beschriebene Ein-Zellen-Befund betrifft einen älteren Zwischenstand. Auch der reproduzierte Kapitelnummerierungsfehler ist nicht automatisch ein Befund jeder ISO. Den konkreten Vergleich und die verbleibenden Layer-Break-Risiken dokumentiert [die Original-ISO-Prüfung](2026-12-08-original-dvd-iso-review.md).

## Ergebnis

**Request Changes. Die aktuelle DVD-DL-Strecke ist für eine zuverlässige Weitergabe nicht ausreichend abgesichert.** Drei konkrete Fehler beziehungsweise fehlende Voraussetzungen wurden mit Codeprüfung, lokalen Reproduktionen und der erhaltenen DVD-Struktur belegt. Die beobachteten Empfängerprobleme passen dazu; eine vollständige Zuordnung aller Ausfälle zu genau einer Ursache ist ohne betroffene Disc und Player nicht möglich.

Geprüfter veröffentlichter Stand: FilmDisk 0.3.1, Commit `045040c9344414620800508136369b99a910fc24`. Geprüft wurden Kodierung, DVD-Authoring, ISO-Layout, Kapitelnavigation und die zugehörigen Prüfungen. Kein Brenner abgefragt, kein optischer Datenträger gelesen, kein Brennvorgang gestartet. Produktionscode und laufende Anwendungen unverändert; Änderungen dieses Auftrags beschränken sich auf diesen Bericht und lokale Diagnoseskripte/Testartefakte.

## P1: Intel-DVD-Video hat an späteren Einsprungpunkten keine wiederholten Sequenzheader

**Fundstelle:** `backend/encode.cjs:68`, ergänzend `backend/encode.cjs:23` und `backend/encode.cjs:55`. Der Intel-Pfad erzeugt MPEG-2 als Elementarstream; beim nachfolgenden Streamcopy-Multiplexen werden fehlende Decoder-Startinformationen nicht ergänzt. Auch Videomenüs verwenden denselben Pfad (`backend/encode.cjs:85`).

**Reproduktion:** Fünf Sekunden synthetisches PAL-Material mit den tatsächlichen Encoderargumenten der Anwendung kodiert, als DVD-Programstream gemultiplext und mit dem mitgelieferten dvdauthor authored. Anschließend den Start der zweiten DVD-Zelle aus der erzeugten IFO gelesen und ab diesem Sektor einen Video-Decodiertest ausgeführt.

| Variante | GOP-Header | Sequenzheader im fertigen VOB | Video ab Kapitel 2 |
| --- | ---: | ---: | --- |
| Aktueller Intel-/QSV-Pfad | 9 | 1 | Kein dekodierbarer Videostream erkannt; Fehler |
| Derselbe QSV-Stream mit wiederholten Headern als lokale Kontrolle | 9 | 9 | Erfolgreich |
| Aktueller CPU-Pfad | 10 | 10 | Erfolgreich |

Die Kontrollvariante ergänzt im lokalen Test `dump_extra=freq=keyframe` beim Multiplexen; das wurde **nicht** in den Produktionscode übernommen. Es ist ein belegter Reparaturansatz für diesen Testfall, keine vollständige Freigabe sämtlicher DVD-Varianten.

Zusätzlich jeweils 4 MiB der erhaltenen echten VOB-Dateien geprüft: `VTS_01_1.VOB` enthält in der Stichprobe 13 GOP-Header und einen Sequenzheader; `VTS_01_4.VOB` enthält neun GOP-Header und keinen Sequenzheader; `VTS_01_6.VOB` enthält zehn GOP-Header und keinen Sequenzheader. Dies bestätigt die fehlende Wiederholung auch in den gespeicherten echten Ausgabedateien, ohne einen vollständigen Streamscan zu behaupten.

**Auswirkung:** Späteres Einsteigen oder Wiederaufsetzen des Videodecoders kann scheitern, während Audio weiter dekodierbar ist. Das passt zum gemeldeten Verhalten. Ein Decoder-Neustart nach einem physischen Layer-Wechsel wurde hier nicht mit einem Hardwareplayer reproduziert.

**Erforderliche Korrektur:** Wiederholte vollständige MPEG-2-Startinformationen an den vorgesehenen Einsprungpunkten sicherstellen und die fertig gemultiplexten VOBs durch echte Sprung-/Decodiertests prüfen. Der erste Verdacht fehlender geschlossener GOPs wurde auf diesem Rechner nicht bestätigt: Alle neun QSV-GOPs des Tests waren bereits geschlossen; bloßes Ergänzen von `+cgop` änderte den Befund nicht.

**Belege:** `artifacts/review-dvd-20261207/gops.json`, `seek.json`, die jeweiligen `*-seek.log` sowie `retained-authoring.json`. Reproduktionen: `artifacts/review-dvd-gops-20261207.cjs`, `review-dvd-chapters-20261207.cjs`, `review-dvd-seek-20261207.cjs`.

## P1: Keine geeignete DVD-Zellgrenze für den Dual-Layer-Wechsel vorbereitet

**Fundstellen:** `backend/bridge.cjs:64` erzeugt Zellen aus den angegebenen Kapitelpunkten, ohne eigene technische Unterteilung für Dual-Layer. `backend/vendor/discforge/src/core/dvdiso.js:224` legt die Daten ohne Layer-Break-Planung oder entsprechende Ausrichtung fortlaufend ab. `backend/vendor/discforge/native/dfburn.cpp:504` übergibt den Rohdatenstrom an IMAPI; eine Übergabe oder Prüfung eines mit den DVD-Zellen abgestimmten Layer-Breaks fehlt.

**Beleg aus der erhaltenen DVD-Struktur:** Das erste PGC des Hauptfilms besitzt ein Programm und eine einzige Zelle von Sektor 0 bis 2.892.297 einschließlich, also 5.923.426.304 Byte. Das neu berechnete ISO-Layout dieser Struktur umfasst 3.166.723 Sektoren beziehungsweise 6.485.448.704 Byte. Im beispielhaft berechneten DVD+R-DL-Bereich von LBA 1.583.376 bis 2.086.912 liegt kein einziger Zellanfang. Der Hauptfilm überspannt somit den erforderlichen Übergangsbereich ohne Unterteilung. Diese LBAs stammen aus dem Layout der lokalen Dateien; sie sind keine Messung des tatsächlich geschriebenen Layer-Breaks eines Rohlings.

**Auswirkung:** Eine allgemeine Daten-Brennfunktion kann einen physischen Schichtwechsel durchführen, während die DVD-Video-Struktur keinen dazu passenden Wechselpunkt vorbereitet. Die Kombination ist für die Weitergabe an unterschiedliche Wohnzimmerplayer nicht ausreichend abgesichert.

**Erforderliche Korrektur:** Technische Zellen unabhängig von sichtbaren Kapiteln vorsehen, einen zulässigen Übergang auswählen, die notwendige Ausrichtung und Navigation konsistent erzeugen und prüfen sowie das Verhalten des Brennwegs an diesem Übergang nachweisen. Nur Kapitel in der Oberfläche anzulegen oder die Schreibgeschwindigkeit zu reduzieren ersetzt diesen Ablauf nicht.

Der ImgBurn-Entwickler beschreibt die Auswahl anhand von Zellanfängen, 16-Sektor-/ECC-Grenzen, ausreichender erster Layergröße und dem Seamless-Flag in der [technischen Erläuterung zur Layer-Break-Auswahl](https://forum.imgburn.com/topic/4863-dual-layer-break-selection-error/). Das ist eine praktische Primärquelle des Werkzeugentwicklers, keine hier vorliegende kostenpflichtige DVD-Normfassung.

**Belege:** `artifacts/review-dvd-20261207/retained-authoring.json` und `artifacts/review-dvd-real-20261207.cjs`.

## P1: Kapitelnummern werden vor dem Authoring bestimmt und danach nicht abgeglichen

**Fundstellen:** `backend/plans.cjs:6` sammelt exakte Fließkommawerte mit `Set`; `backend/plans.cjs:16` berechnet daraus den Kapitelindex. `backend/bridge.cjs:64` formatiert die Zeitpunkte anschließend auf Millisekunden und übergibt sie an dvdauthor. Die tatsächliche Kapitel-/Programmtabelle der fertigen DVD wird nicht zurückgelesen, bevor die Menüziele als fertig akzeptiert werden.

**Reproduktion mit gültigen Bildpositionen:** Angefordert werden die vier Punkte 0, 1,20, 1,24 und 2,40 Sekunden. Bei 25 fps liegen 1,20 und 1,24 Sekunden auf unterschiedlichen Quellbildern. Die fertige DVD enthält dennoch nur drei Programme/Kapitel, weil beide Punkte in denselben DVD-Einsprungsbereich fallen. Zusätzlich wurde die endgültige PTT-Tabelle gelesen: drei Einträge auf Programme 1, 2 und 3. Der echte `buildPlan` der Anwendung liefert für den letzten Menübutton weiterhin Kapitel 4. Das Menüziel existiert somit in der fertigen DVD nicht.

**Zusätzliche Fließkomma-Reproduktion:** 1,4 und 1,4000000000000001 sind für `Set` verschiedene Werte. Beide werden als `00:00:01.400` ausgegeben. Aus vier geplanten Einträgen entstehen auch hier nur drei tatsächliche Programme/Kapitel. Solche Werte können durch Bildrundung und manuelle Eingabe zusammenkommen.

**Auswirkung:** Menübuttons können auf das falsche oder ein nicht vorhandenes Kapitel zeigen. Die Vorschau arbeitet direkt mit Zeitpositionen und bildet diesen Nummerierungsfehler deshalb nicht verlässlich ab.

**Erforderliche Korrektur:** Zeiten auf eine gemeinsame Zielzeitbasis normalisieren, die für die Ziel-DVD verwendeten Einsprungpunkte bestimmen, zusammenfallende Punkte gezielt behandeln und jede Menü-Kapitelnummer gegen die endgültige IFO/PTT-/Programmtabelle validieren. Dabei Bildratenwechsel und Streamcopy getrennt berücksichtigen.

**Belege:** `artifacts/review-dvd-20261207/chapters.json`, `cpu-close.xml`, `cpu-float.xml` und die dazugehörigen `*-author.log`.

## P2: Die bisherigen Abnahmen decken diese Fehler nicht ab

`backend/bridge.cjs:70` prüft nur die grundsätzliche Menü-Buttonnavigation. `backend/dvd-navigation.cjs:5` prüft Trefferflächen und nichtleere Befehle, aber weder Kapitelzielgültigkeit noch Layer-Break oder Video-Wiedereinstieg. `tests/chapter-playback.py` verwendet einen kurzen, einfachen Kapitelfall. Solche Tests bilden einen physischen DVD-DL-Wechsel nicht ab.

Die vorhandenen `node backend/test.cjs`- und `node backend/dvd-menu-test.cjs`-Prüfungen bestehen weiterhin, obwohl die hier dokumentierten Fehler reproduzierbar sind. Ein erfolgreicher Dateivergleich nach dem Brennen kann diese Authoring-Fehler ebenfalls nicht erkennen: Er bestätigt die Übereinstimmung der geschriebenen Daten, nicht deren DVD-Video-Tauglichkeit.

Nötig sind negative Regressionstests für die drei Befunde und eine ausdrückliche Ausgabesperre, wenn diese Prüfungen scheitern. Die abschließende Abnahme muss längere DVD-DL-Ausgaben auf mehreren realen Playern einschließlich Schichtwechsel und direkter Kapitelanwahl abdecken.

## Positiv bestätigte Teile und Grenzen

- Der CPU-Testpfad erzeugte wiederholte Sequenzheader und bestand den unabhängigen Kapitel-Wiedereinstieg. Das allein behebt die beiden anderen P1-Befunde nicht.
- Die ursprünglichen IFO-Dateien wurden nur gelesen; keine DVD-Struktur des Nutzers wurde verändert. Reproduktionen liegen in einem gesonderten lokalen Artefaktordner.
- Die getrennten ISO-/Ordner-/Brennwege und die Erfolgskennung erst nach Prozessabschluss sind sinnvolle Grundlagen; sie ersetzen die fehlenden inhaltlichen DVD-Prüfungen nicht.
- Kein Nachweis, welche konkrete Empfänger-Disc mit welchem Player ausfiel. Die archivierte ISO ist am alten Pfad nicht mehr vorhanden; geprüft wurden stattdessen die erhaltenen Authoring-Dateien und reproduzierbare synthetische Ausgaben.
- Kein pauschales Urteil über Blu-ray/UHD und kein behaupteter physischer Brenn-/Player-Test.

## Konsequenz

Die aktuelle DVD-DL-Ausgabe sollte bis zur Korrektur und erneuten Abnahme nicht für weitere verlässliche Verteilungen verwendet werden. Bereits fehlerhaft erzeugte Abbilder müssen nach der Korrektur neu authored und geprüft werden; dieselben Daten erneut zu brennen beseitigt die Struktur- und Videofehler nicht.
