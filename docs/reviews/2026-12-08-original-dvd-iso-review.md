# Prüfung der wiedergefundenen DVD-ISO

Geprüft wurde die lokale Datei `2026_Der Weihnachtsvagabund DVD.iso` aus dem Tanzmaus-DVD-Archiv, Größe **6.491.156.480 Byte**, geändert am 04.12.2026 um 16:33 Uhr (Europe/Berlin). Die Datei wurde ausschließlich lesend geöffnet, nicht gemountet, nicht verändert und nicht hochgeladen. Kein Brenner- oder Datenträgerzugriff über die Datei hinaus.

## Bestätigter Videofehler

Direkt aus den ISO9660-Verzeichnissen wurden die IFOs und vier kleine Videostichproben gelesen. Der vierte Einsprung wurde anhand der tatsächlichen zweiten Zelle des Hauptfilms bestimmt, nicht über eine geschätzte Zeitposition.

| Stichprobe | Gelesene Bytes | Sequenzheader | GOP-Header | Unabhängige Video-Dekodierung |
| --- | ---: | ---: | ---: | --- |
| Anfang `VTS_01_1.VOB` | 4.194.304 | 1 | 12 | Erfolgreich |
| Anfang `VTS_01_4.VOB` | 4.194.304 | 0 | 10 | Fehlgeschlagen |
| Anfang `VTS_01_6.VOB` | 4.194.304 | 0 | 10 | Fehlgeschlagen |
| Hauptfilm ab Kapitel 2, LBA 130.962 | 4.194.304 | 0 | 16 | Fehlgeschlagen |

Die fehlenden wiederholten Video-Startinformationen sind somit auch in dieser konkreten ISO vorhanden. Ein Decoder, der beim Einsprung seine Sequenzinformationen neu benötigt, kann daraus kein Bild starten. Das passt zu Ton ohne Bild nach Sprüngen oder einer Decoder-Neuinitialisierung. Nicht behauptet wird, dass jeder Player seine Decoderinformationen in derselben Weise verwirft oder dass der konkrete Hardwarefehler jedes Empfängers damit vollständig reproduziert ist.

Die Kontrollversuche vom 07.12. zeigten bereits: Derselbe synthetische QSV-Stream besteht den Wiedereinstieg, sobald die Sequenzheader wiederholt werden. Die hier gespeicherten Nutzer-Videostichproben wurden nicht verändert.

## Wichtige Abgrenzung zum älteren Zwischenstand

Diese ISO enthält **29 Kapitel und 29 Zellen im Hauptfilm**, Laufzeit laut IFO 8.222,8 Sekunden. Im passenden archivierten DVD-Auftrag sind ebenfalls 29 Hauptfilm-Marken und 29 geplante Kapitel vorhanden. Es sind dort keine Menübuttons mit Kapitelaktion für den Hauptfilm definiert. Ein ausführlicher Vergleich sämtlicher Kapitelzeitpunkte wurde damit nicht durchgeführt.

Der Ein-Zellen-Befund vom 07.12. bezog sich auf einen älteren erhaltenen Authoring-Zwischenstand und ist für diese ISO **nicht identisch gültig**. Auch der separat reproduzierte Vier-zu-drei-Kapitelnummerierungsfehler ist mit dem hier vorgenommenen Mengenabgleich für diesen Auftrag nicht nachgewiesen. Er bleibt ein belegter Fehler des Codes für andere Eingaben.

Im beispielhaften DVD+R-DL-Bereich LBA 1.584.768 bis 2.086.912 liegen fünf Zellanfänge: 1.635.516, 1.692.249, 1.851.623, 1.962.638 und 2.052.092. Keiner ist durch 16 teilbar; alle fünf Zellen tragen das Seamless-Flag. Ein unmittelbar passend ausgerichteter Wechselpunkt ist in diesem Bereich daher nicht vorhanden. Die Anforderungen und Einschränkungen beschreibt der [ImgBurn-Entwickler zur Layer-Break-Auswahl](https://forum.imgburn.com/topic/4863-dual-layer-break-selection-error/).

Der tatsächlich auf einen Rohling geschriebene physische Layer-Break ist aus dieser ISO allein nicht messbar. Welche Anpassungen eine fremde Brennsoftware vorgenommen hat, wurde nicht geprüft. Es wurde ausdrücklich kein Rohling untersucht.

## Belege und Grenzen

- Parser und Reproduktion: `artifacts/review-dvd-iso-20261208.cjs`.
- Struktur-/Stichprobenergebnis: `artifacts/review-dvd-iso-20261208/iso-review.json`.
- Abgleich mit dem archivierten Auftrag: `artifacts/review-dvd-iso-20261208/job-comparison.json`.
- Lokale private Videostichproben und Decoderprotokolle liegen ausschließlich im ignorierten Artefaktordner; sie gehören nicht ins öffentliche Repository.
- Die Prüfung ist eine gezielte Struktur- und Wiedereinstiegsprüfung, kein vollständiger Scan aller Filmsektoren und keine physische DVD-Abnahme. Produktionscode und installierte Anwendung blieben während dieser Bestandsaufnahme unverändert. Die anschließende Reparatur ist separat im Prüfstand zu Version 0.3.2 dokumentiert.
