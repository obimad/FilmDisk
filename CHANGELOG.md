# Änderungen

## 0.3.9

- DVD-DL verwendet die tatsächlich gewählte Prüfstufe. Schnellprüfung ist die Vorgabe für Serien; Vollprüfung und keine Datenprüfung sind auswählbar. Ausdrücklich gespeicherte Einstellungen bleiben erhalten. Die bisherige stille Vollprüfungs-Ersetzung in Oberfläche, Core und nativem Modul entfällt.
- Schnellprüfung: Anfang/Ende, acht verteilte Bereiche und 1 MiB beidseits der Schichtgrenze gegen ISO vergleichen. Beim aktuellen Master sind das 3.407.872 Bytes; Seek-/Anlaufzeiten kommen hinzu. Vollprüfung vergleicht alle ISO-Sektoren, keine Datenprüfung null Filmsektoren. Fehler in gelesenen Bereichen werden nicht übergangen.
- In jeder Stufe verpflichtend: SHA256-gebundene gesperrte Masterquelle, feste Schichtgrenze vor und nach Brennen einschließlich physischer Geometrie, Schreibrate, exakte Schreibposition, Cache-/Track-/Disc-Abschluss und vollständig geschlossener Status. Geschützter Abschluss und automatischer Auswurf bleiben erhalten.
- Vertrag 4 verhindert vermischte Helfer und falsche Quittungsstufen/-umfänge. Fortschritt und Erfolgsmeldungen benennen tatsächlichen Prüfumfang. Zusätzlicher gerätefreier Vergleich zwischen nativer und Core-Prüfbereichsberechnung.
- Direkter CLI-Aufruf ohne `--verification` verwendet ebenfalls Quick; vorher war dort None voreingestellt. Explizites `none`, `quick`, `full` und das ältere `--verify` (Full) bleiben unterstützt.
- Gleichzeitiges Brennen mit mehreren Laufwerken ist weiterhin keine Funktion der Oberfläche; pro Auftrag wird ein ausgewählter Brenner verwendet.
## 0.3.8

- Beim bestätigten ISO-Brennstart erfolgt die Rohlingprüfung vor der vollständigen ISO-Prüfung. Bei fehlendem Rohling öffnet FilmDisk das ausgewählte Laufwerk und wartet im Einlegedialog; danach wird erneut geprüft. Alle Master-/Schichtgrenzen-/Prüfsummenkontrollen bleiben vor Schreibbeginn verpflichtend.
- Wenn Windows nur „Medientyp unbekannt“ meldet, wird der Medienzustand mit TEST UNIT READY geklärt. Nur bestätigtes NO MEDIUM gilt als leer. Beschäftigte Laufwerke, Medienwechsel, zurückgestellte Fehler und weiterhin unklare Antworten führen nicht zum automatischen Auswurf.
- Gerätefreie Regressionen für Medienerkennung, Einlege-/ISO-Prüfreihenfolge und Abbruch ergänzt. Kein optisches Gerät wurde für die Entwicklungstests angesprochen.

## 0.3.7

- DVD-DL: Sense-Antworten im festen und Deskriptorformat prüfen und roh protokollieren. Zurückgestellte Fehler werden als solche ausgewiesen; der aktuelle Leseauftrag wird dann nicht als sichere Ursprungsadresse bezeichnet. Medienwechsel/Reset nach Schreibbeginn verhindert eine Freigabe.
- Verbindliche Schichtgrenze vor der Geschwindigkeitseinstellung bestätigen. SET STREAMING vollständig testen; aktuelle Schreibrate aus MODE SENSE 2A zurücklesen. Fehlende oder abweichende Bestätigung stoppt vor dem Schreiben. Nach Übertragung muss die nächste Schreibposition exakt dem ISO-Ende entsprechen.
- Geschützter Disc-Abschluss nach erfolgreicher Datenübertragung: Abbruch wird vorgemerkt, Abschlussbefehle werden nicht durch CancelWrite oder einen pauschalen App-Kill unterbrochen. Danach kann die Datenprüfung abgebrochen werden. Ein seit 180 Sekunden stillstehender Schreibfortschritt löst einen kontrollierten Abbruchwunsch aus; ein hängender Windows-Treiber kann trotzdem weitere Wartezeit verursachen.
- DVD+R DL erhält verbindlich den vollständigen bytegenauen ISO-Vergleich. Beide Brennbestätigungen weisen darauf hin. Vertrag Version 3 verhindert alte Helfermodule und unvollständige Erfolgsquittungen. Andere Medien behalten ihre ausgewählte Prüfstufe.
- Neue gerätefreie Adapter-, Protokoll- und Mutationstests sowie ein separater Test mit echtem Windows-Schreibmotor und ausschließlich virtuellem Recorder. Keine optischen Laufwerke werden für diese Prüfungen angesprochen. Ein erfolgreicher Softwaretest bestätigt keine physische Brennqualität.
- Claude-Review nachgearbeitet: gekürzte Sense-Zusatzdaten korrekt behandeln, Rundungsverluste der Schreibrate berücksichtigen, NWA nach dem Cacheleeren prüfen und Watchdog-/Schreibende atomar koordinieren. Fehlerhafte Statuszeilen lassen die Prozessüberwachung weiterlaufen und verhindern Erfolg. Bei fehlender Bereitschaft keine eigenen Entnahme-/MCN-/Freigabebefehle; Grenzen der Windows-Bereinigung bleiben ausgewiesen.

## 0.3.6

- Automatischer Auswurf nach Abschluss und gewählter Datenprüfung in beiden Brennwegen. Die App unterdrückt ihn nicht mehr; auch der eigene DVD-DL-Pfad öffnet die Schublade. Medienerkennung bleibt bis danach deaktiviert, damit AutoPlay nicht zwischen Prüfung und Auswurf startet. Systemweite AutoPlay-Einstellungen bleiben unverändert.
- DVD-DL-Schreibmotor muss vor Abschlussbefehlen beendet sein. Cache asynchron leeren, Bereitschaft abwarten, synchron bestätigen und Track/Disc nacheinander schließen. Nur ein ausdrücklich mit Sense `0B/4E/00` abgebrochener Abschlussbefehl wird nach Bereitschaft einmal erneut versucht; keine Wiederholung von Schreibdaten oder fehlgeschlagenen Leseprüfungen. Geschlossene Disc/Sitzung, Schichtgrenze und Datenvergleich bleiben Pflicht.
- Kontrolliertes Aufräumen auch nach Fehler/Abbruch ab Schreibbeginn: bei bereitem Gerät Auswurf vor erneuter Medienerkennung und Freigabe. Ursprünglicher Fehler bleibt erhalten. Auswurfprobleme werden getrennt protokolliert und nach sonst erfolgreicher Brennung als Hinweis angezeigt. Keine Erfolgsmeldung für fehlgeschlagenen Disc-Abschluss.
- Eigene Fortschrittsphase „Schublade öffnen“, genaue Abschlusskommandos im lokalen Diagnoseprotokoll und aktualisierte native Fähigkeitsprüfung gegen vermischte App-/Helferversionen. Abbruch lässt bis zu zwei Minuten für kontrollierte Bereinigung, bevor ein hängender Helfer beendet wird.
- Gerätefreie Regressionen decken Reihenfolge, Standardauswurf, expliziten CLI-Verzicht, Fehlererhalt, Abbruch, Bereitschaft und begrenzte Wiederholung ab. Die Korrektur benötigt weiterhin einen neuen physischen Prüfbrennlauf; keine automatische Reparatur offener Discs und keine Serienfreigabe.

## 0.3.5

- Startfehler `0xC0AA0211` behoben: Der interne Clientname für `AcquireExclusiveAccess` enthält kein unzulässiges Pluszeichen mehr. Die erlaubte Windows-Zeichenmenge und Namenslänge werden vor Gerätezugriff geprüft.
- Vier zusätzliche native Prüfungen decken den tatsächlich verwendeten Namen, das frühere Pluszeichen, leere/zu lange Namen und zulässige Grenzfälle ab. Insgesamt 47 native Prüfungen bestanden.
- Derselbe Sperraufruf wie beim Brennen wurde am tatsächlich ausgewählten Brenner erfolgreich erworben und wieder freigegeben, ohne Brenn- oder Einstellbefehle zu senden. Dies ist kein Nachweis einer abgeschlossenen physischen Brennung.

## 0.3.4

- Eigener DVD+R-DL-Brennweg über Windows `IWriteEngine2` statt automatischer Aufteilung im Formatwriter. Master-Protokoll, ISO-Prüfsumme und nicht nahtlose Zellgrenze werden vorab geprüft; die gesperrte Schreibquelle wird vor Gerätezugriff erneut gehasht.
- L0-Sektorzahl verbindlich über MMC setzen, vor Schreibstart zurücklesen und nach dem Disc-Abschluss sowohl Recording Information als auch physische Geometrie gegen den Plan prüfen. Keine automatische Halbierung und kein Fallback bei nicht unterstützten Geräten.
- Pflichtvergleich von Daten rund um den Schichtwechsel, auch bei Prüfstufe Keine. Schnell-/Vollprüfung mit echten gelesenen Datenmengen; unvollständige oder abweichende Daten und Timeouts führen zum Fehler.
- Beide Brennwege der App verwenden denselben geprüften Plan. Alte Helfer werden vor Brennstart erkannt. Nur leere DVD+R DL; keine DVD-R DL, kein automatisches Löschen. Bestehende Master-ISOs mit gültigem Protokoll können ohne Neurendern verwendet werden.
- Automatik verwendet die niedrigste vom Laufwerk für den Rohling gemeldete Rate. Unterstützte explizite Geschwindigkeit bleibt erhalten. Abbruch-Ziel des nativen Schreibmotors mit Referenzschutz gegen gleichzeitige Freigabe abgesichert.
- Automatische Tests und echte ISO-Prüfung sind keine physische Brenn- oder Player-Abnahme. Der erste kontrollierte Prüfbrennlauf bleibt vor Serienkopien erforderlich.

## 0.3.3

- Regulärer DVD-DL-Master-ISO-Export mit DVD+R-DL-OTP-Planung: vorhandenen Zellanfang im zulässigen Layerfenster wählen, gesamte Videozone gemeinsam auf 16-Sektor-Grenze verschieben und die gewählte Zelle im neuen IFO/BUP als nicht nahtlos kennzeichnen.
- Relative VMG-/VTS-/VOB-Adressen, IFO/BUP-Gleichheit, zusammenhängende Titel-VOBs und Layerkapazitäten prüfen. Exakte L0-Sektoranzahl, Masterdaten und SHA256 in `.dvd-master.json` mitliefern.
- DVD-DL-Brennen bleibt bis zur physischen Geräte-/Player-Abnahme gesperrt. Die Dateiprüfung besitzt einen getrennten Master-Testmodus; der Brennweg benutzt weiterhin die Sperre.
- Prüfwerkzeuge für vollständige ISO-Dateigleichheit, unabhängige Kapitel-Dekodierung, vollständiges Video/Ton-Dekodieren und tatsächliche libVLC-Menü-/Kapitelwiedergabe.

## 0.3.2

- Wiederholte MPEG-2-Sequenzheader an DVD-Video-Einsprüngen ergänzen, auch bei Quick Sync sowie Menü- und Introclips. Geschlossene GOPs ausdrücklich anfordern.
- Kapitel und Menübuttons nach dem Multiplexen auf dieselben tatsächlichen Video-Einsprungpunkte abbilden. Zusammenfallende Marken erhalten gemeinsame Ziele; endgültige Kapitelanzahl und Positionen gegen die erzeugte IFO prüfen. Aufgelöste Ziele stehen im lokalen `result.json`.
- DVD-Videostartinformationen vor Ausgabefreigabe und vor dem Brennen vorhandener Images prüfen. Die Prüfung liest lokale Dateien, keine Rohlinge, und zeigt ihren Fortschritt. Fehler verhindern einen vermeintlichen Erfolg.
- DVD-DL für ISO und Brennen vorläufig gesperrt: zuverlässiges Layer-Break-Mastering und physische Player-Abnahme fehlen weiterhin. DVD 4,7 GB bleibt verfügbar; DVD-DL-Ordner sind nur Zwischenmaterial für externes Mastering. Hinweis vor langer Kodierung und auch im Disc-Archiv.
- DVD-Ordner werden im Archiv mit dem DVD-spezifischen ISO9660-/UDF-1.02-Writer verpackt.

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
