# Prüfstand – 08.12.2026

## Version 0.3.9 – wählbare DVD-DL-Prüfstufen

Schnellprüfung ist Vorgabe; explizite Vollprüfung und keine Datenprüfung werden ohne stille Ersetzung bis zum nativen Brennprozess übergeben. Schichtgrenze, physische Geometrie, Schreibrate, Schreibposition und geschlossener Disc-/Sitzungsstatus bleiben in jeder Stufe Pflicht. Ohne Datenprüfung werden null Filmsektoren verglichen; die notwendigen Metadaten-/Abschlusskontrollen finden weiterhin statt. Eine Stichprobe wird nicht als vollständiger Lesbarkeitsnachweis bezeichnet.

Regression zuerst fehlgeschlagen: None las weiterhin alle Daten und Quick wurde Full. Nach Korrektur bestehen 96 native Protokollprüfungen einschließlich falscher Schichtgrenze/offener Disc/unvollständiger Schreibposition in allen Stufen und eines Lesefehlers nach dem Schichtwechsel in Quick. Hinzu kommen 129 Core-Prüfungen; zwölf zusätzliche Native/Core-Vergleiche bestätigen identische Bereiche und Datenmengen bei vier Geometrien und allen drei Stufen, einschließlich überlappender Proben. Der aktuelle Master benötigt in Quick 1.664 Sektoren / 3.407.872 Bytes, in Full 3.169.776 Sektoren; None vergleicht keine Filmsektoren. Vertrag 4 verlangt gewählte Stufe, exakten Umfang und ausdrückliche Bestätigung geschlossener Disc und verwirft ältere Helfer.

Der zuvor beobachtete physische Vollvergleich eines Prüflings mit 0.3.7 bestand am 08.12. um 18:28:42: L0 1.635.648 in beiden Angaben, Discstatus 2/Sitzungsstatus 3, 6.491.701.248 Bytes vollständig verglichen, Auswurf bestätigt, exit=0. Er benötigte 887,374 Sekunden für die Datenprüfung. Das ist ein getrennter physischer Vollprüfnachweis; die neue Quick-Ausgabe wird in diesem Arbeitslauf ausschließlich gerätefrei geprüft. Zielplayer-Abnahme bleibt separat. Keine Parallelbrennfunktion implementiert.

Das separate Paket 0.3.9 wurde aus dem geprüften Quellstand `779cc03` gebaut. Erneut bestanden: 141 Core-Prüfungen einschließlich der zwölf Native/Core-Abgleiche, 182 WPF-, 96 native Protokoll-, 60 Adapter-/Abbruchgate- und 23 Abschlussprüfungen sowie die bisherigen Fehlercode-/Argument-, DVD-Sicherheits-/Layer-/Menütests. Ausgelieferte Binärhashes stimmen mit den geprüften Release-Ausgaben überein. Das [unabhängige Claude-Review](reviews/2026-12-08-verification-modes-review.md) bestätigt den unveränderten Pflichtablauf vor optionalen Datenvergleichen und findet keinen Blocker. Entwicklung und Pakettests verwendeten kein optisches Gerät und keinen neuen Rohling.
## Version 0.3.8 – Schublade bei fehlendem Rohling

Die vorhandene Einlegevorbereitung konnte bei `CurrentPhysicalMediaType=UNKNOWN` und nicht unterstütztem Medium ohne NO_MEDIA-Ausnahme keinen leeren Zustand erkennen. Der native Auflistungsweg ergänzt in diesem Fall eine lesende TEST-UNIT-READY-Abfrage und nutzt eine gerätefrei geprüfte Klassifizierung: aktuelles NO MEDIUM bestätigt leer; Beschäftigung, zurückgestellte Fehler, ungültige Antworten und Medienwechsel bleiben unbekannt. Die Einlegevorbereitung wirft weiterhin nur das ausgewählte Laufwerk aus.

Die gemeinsamen Brennvorbereitungen ordnen Auswurf/Einlegedialog/erneute Prüfung vor der vollständigen DVD-ISO-Prüfung an. Der tatsächliche Brennstart bleibt hinter allen Master-, Prüfsummen- und festen Schichtgrenzenprüfungen. Nach Einlegen eines Rohlings wird nicht ungeprüft geschrieben. Ein Abbruch im Einlegedialog verhindert die anschließende ISO-Prüfung.

Regression zuerst fehlgeschlagen, danach 105 Core-Prüfungen und 60 native Adapter-/Medienzustands-/Abbruchgate-Prüfungen bestanden. Reproduzierter Ablauf: Geräteabfrage → Auswurf des ausgewählten Laufwerks → Einlegedialog → erneute Geräteabfrage → ISO-Prüfung. Bereitschaft, vorhandener passender Rohling, manueller Auswurf bei Fehler und unveränderte Auswahl bleiben durch die vorhandenen Tests abgesichert. Kein physischer Auswurf oder sonstiger optischer Gerätezugriff in diesem Arbeitslauf.

Das separate Paket 0.3.8 wurde aus Quellstand `a5262d3` gebaut. Erneut bestanden: 105 Core-, 182 WPF-, 60 native Adapter-/Medienzustands-, 71 DVD-DL-Protokoll- und 23 Abschlussprüfungen, außerdem Fehlercode-/Argument-, DVD-Sicherheits-/Layer-/Menüregressionen. Paket-Binärhashes stimmen mit geprüften Release-Ausgaben überein. Claude Opus 5.5 prüfte den neuen Medienabfrage-/Vorbereitungspfad ausschließlich lesend und fand keinen Blocker. Die tatsächliche Schubladenbewegung und die vom konkreten leeren Laufwerk gelieferten Antworten bleiben physisch unbeobachtet.

Hinweise aus dem Review: Medienabfragen während einer fremden Brennung weiterhin vermeiden und den ISO-Start ohne Brennerabfrage nutzen. Kurz nach Einlegen kann ein noch nicht vollständig erkanntes Medium eine erneute Prüfung erfordern. Alte/vermischt installierte Module werden weiter vor Schreibbeginn abgewiesen. Vorhandene ISO-Dateien müssen für diese Änderung nicht neu erzeugt werden.

## Version 0.3.7 – DVD-DL-Kontrollen ohne neuen Rohling

Testgetrieben ergänzt: alte Fähigkeiten/Teilquittungen, fehlender Adapter-Testbefehl und falsche Reihenfolge der Geschwindigkeitssteuerung wurden zuerst als Fehler reproduziert. Danach bestanden 71 native Protokollprüfungen, 50 Prüfungen der tatsächlich verwendeten portablen Adapterfunktionen, 23 Abschluss-/Bereinigungsprüfungen sowie die nativen Fehlercode- und Argumentprüfungen. Zusätzlich: 103 Core- und 182 WPF-Prüfungen sowie DVD-Sicherheits-, Layer- und Menüregressionen.

Eine diagnostische Kopie setzt ausschließlich den SET-STREAMING-Schreibwert auf null: Die neue Testsuite weist diese Mutation mit „Incorrect SET STREAMING payload“ ab; die unveränderte Kopie besteht alle 71 Fälle. Der frühere Teststand hatte denselben Fehler übersehen.

Der reale Windows-IWriteEngine2 wurde ausschließlich mit einem virtuellen IDiscRecorder2Ex verbunden. Quelle war das vollständige gesperrte Master-ISO als lokale Datei: 6.491.701.248 Bytes, 3.169.776 Sektoren, L0 1.635.648. 99.056 WRITE-Aufrufe, keine LBA-Lücken/Überlappungen, falschen Puffergrößen oder Befehle über die Schichtgrenze. SHA256 des zusammengefügten Datenstroms identisch zur Quelle. Keine Geräteaufzählung, Medienabfrage oder physischen Befehle. Wiederholbar mit `backend/build-engine-memory-test.cmd`, danach `artifacts/native-build/engine-memory-test.exe <ISO> <L0> <SHA256>`; dieser Test hat keine Hardware-/Fehlereinspritzungsmodi.

Die Vollprüfung ist für DVD-DL verpflichtend. Erfolg benötigt die exakt vollständige Sektoranzahl, bestätigte NWA, Schreibrate und Schichtgrenze. Abschlusskontrollen und Cacheleeren bleiben strikt; Fehler werden nicht weggewertet. Ein Betriebssystem-/Treiberaufruf kann weiterhin hängen: Der Schreibwatchdog fordert CancelWrite an, beendet während des geschützten Abschlusses aber keinen Prozess gewaltsam.

Im unabhängigen Claude-Review wurden zwei weitere Abweisungsfehler bestätigt und mit neuen Regressionen korrigiert: Der feste IMAPI-Sense-Puffer hat [18 Bytes](https://learn.microsoft.com/en-us/windows/win32/api/imapi2/nf-imapi2-idiscrecorder2ex-sendcommandnodata); verfügbare Pflichtfelder bleiben bei gekürzten optionalen Zusatzdaten gültig und die Kürzung wird protokolliert. Die Geschwindigkeitsprüfung berücksichtigt die Quantisierung zwischen ganzzahligen Sektoren/s und kB/s mit maximal 3 kB/s; gröbere Abweichungen und fehlende Werte bleiben Fehler vor Schreibbeginn. Weitere Korrekturen: NWA nach Cachebestätigung, atomarer Schreib-/Watchdog-Zustandswechsel, Tests des echten nativen CancelWrite-Gates mit ausschließlich lokalem IDispatch-Dummy, robuste Weiterverfolgung nach kaputten Statuszeilen und korrekte Behandlung eines Abbruchwunsches nach bestätigtem Erfolg.

Bei fehlender Bereitschaft in der Bereinigung sendet FilmDisk keine eigenen Entnahme-, MCN-Aktivierungs- oder Freigabebefehle mehr. **Grenze:** Windows kann Sperre/MCN beim Prozessende selbst freigeben. Eine über das Prozessende hinaus gehaltene Sperre oder das Verhalten eines noch beschäftigten Treibers ist damit nicht garantiert. Die tatsächliche Adapter-/COM-/Treiberkombination mit einem physischen Laufwerk bleibt ungetestet; die 50 Adapterprüfungen decken reine Funktionen und das echte CancelWrite-Gate ohne Gerät ab.

**Physische Bestätigung offen:** Dieser Arbeitslauf verbraucht keinen Rohling und greift auf kein optisches Gerät zu. Er schließt bestätigte Software-/Testlücken, beweist aber weder die Ursache alter L-EC-Lesefehler noch die Qualität einer künftigen Brennung. Keine Serienfreigabe aus der Simulation ableiten.

Das [abschließende unabhängige Claude-Review](reviews/2026-12-08-dvd-dl-hardening-review.md) bestätigt die Korrekturen und nennt verbleibende Grenzen, einschließlich des seltenen Fehler-Aufräumpfads nach zurückgestellter Sense-Meldung. Der ausgelieferte App-/Core-Stand wurde aus dem geprüften öffentlichen Quellstand `5f26cb8` neu gebaut und zusammen mit dem dort gebauten nativen Helfer erneut geprüft. Desktop-Verknüpfung und Startskripte verweisen auf die separate Distribution 0.3.7; laufende ältere Instanzen werden nicht beendet.

## Version 0.3.6 – Abschlusssteuerung und automatischer Auswurf

Beim physischen Brennversuch mit 0.3.5 endete der Auftrag nach Übertragung aller ISO-Sektoren, vor der Leseprüfung, mit Sense `0B/4E/00` beim Abschluss. Die anschließend ausdrücklich erlaubte lesende Prüfung meldete Discstatus 1 und Sitzungsstatus 1 statt geschlossenem Status 2/3. READ CAPACITY lieferte nur einen Sektor; die Prüfung stoppte deshalb vor einem irreführenden Datenvergleich. Diese Disc ist nicht freigegeben. Keine Reparatur-/Abschlussbefehle wurden durch die Nachprüfung gesendet. Frühere Prüflinge mit Lesefehlern bzw. auf einem zweiten Laufwerk bestandener Stichprobe sind davon getrennt dokumentiert.

Zwei eindeutige Auswurffehler wurden behoben: Die App übergab immer `--no-eject`; der eigene DVD-DL-Pfad kehrte vor dem bisherigen Eject-Code zurück. Beide Wege verwenden jetzt denselben Auswurfstandard und dieselbe gerätefrei getestete Aufräumreihenfolge. MCN bleibt während Abschluss, Prüfung und Auswurf deaktiviert. Bei Fehler/Abbruch bleibt der Ursprungsfehler erhalten; Auswurf-/Freigabefehler erscheinen getrennt. Bei nicht bereitem Gerät werden keine unkontrollierten Auswurf-/Entnahmebefehle geschickt. Keine fremden Player werden beendet und keine Systemvorgaben geändert. Laut [Microsoft DisableMcn](https://learn.microsoft.com/en-us/windows/win32/api/imapi2/nf-imapi2-idiscrecorder2-disablemcn) unterbindet diese Gerätefunktion auch Benachrichtigungen, die AutoPlay auslösen. Ein bereits gestarteter Player ist damit noch nicht als Ursache eines vorangegangenen Abschlussfehlers nachgewiesen.

Der DVD-DL-Schreibmotor bestätigt nun `WriteInProgress=false` nach Rückkehr aus `WriteSection`. Anschließend: Bereitschaft, asynchrones Cacheleeren/Bereitschaft, synchrones Cacheleeren/Bereitschaft, Trackabschluss/Bereitschaft, Discabschluss/Bereitschaft. Nur ein mit `0B/4E/00` abgebrochener Steuerbefehl wird nach Bereitschaft einmal erneut versucht. Keine Wiederholung von Videodaten, keine Wiederholung fehlgeschlagener Leseprüfung und keine Aufweichung der Abschluss-, L0- oder Vergleichsbedingungen. Exakte Befehle und Sense-Antworten stehen im privaten Brennprotokoll. Die Bedeutung „Overlapped commands attempted“ ist im [T10-Dokument zu zusätzlichen Sense-Codes](https://www.t10.org/ftp/t10/document.02/02-067r0.pdf#page=1) beschrieben; sie benennt kein bestimmtes verursachendes Programm.

Regression zuerst fehlgeschlagen: tatsächlicher App-Aufruf verhinderte Auswurf in beiden Formaten; nativer Auswurfvertrag fehlte; bisherige Abschlusssequenz entsprach nicht der neuen sequenziellen Vorgabe. Nach Korrektur bestehen 58 native DVD-DL-Prüfungen und 23 Bereinigungsprüfungen sowie die Argument-/Fehlercode-Prüfungen. Dazu gehören Originalfehler trotz Auswurffehler, identisches Aufräumen bei Abbruch, einmalige Freigabe, kein Gerätezugriff bei reiner Inspektion und kein Erfolg bei offener Disc. `completion-option`, `completion-self-test` und `dvd-dl-self-test` greifen auf kein optisches Gerät zu. Der aktualisierte Helfervertrag verhindert die Mischung einer neuen App mit einem alten DL-Helfer.

Zusätzlich bestanden: 91 Core-Prüfungen, 182 WPF-Prüfungen und die bestehenden DVD-Sicherheits-/Layer-/Menütests. App-Release-Build und Publish ohne Warnungen/Fehler. Die nativen Vertragstests wurden nochmals direkt gegen den ausgelieferten Helfer ausgeführt; dessen SHA256 stimmt mit dem neu gebauten Modul überein. Desktop-Verknüpfung und Startskripte verweisen auf die separate Distribution 0.3.6. Eine noch laufende ältere Instanz wird nicht beendet oder im Speicher aktualisiert.

**Physische Bestätigung offen:** Für 0.3.6 wurde noch kein neuer Rohling beschrieben. Die Softwaretests bestätigen den geänderten Ablauf, keine physische Brennqualität und keine erfolgreiche Reparatur des vorhandenen Prüflings. Erneuter einzelner Brennversuch mit Datenvergleich und Player-Test ist erforderlich. Das Öffnen der Schublade allein ist keine Fehlerbehebung für alle bisherigen Brenn-/Lesefehler.

## Version 0.3.5 – Windows-Clientname und echte Laufwerkssperre

Der erste physische Startversuch mit 0.3.4 endete vor dem Schreiben bei `AcquireExclusiveAccess` mit `0xC0AA0211`. Der eigene Name `FilmDisk DVD+R DL` enthielt ein Pluszeichen, das `CDROM_EXCLUSIVE_LOCK` nicht erlaubt. Korrigierter Name: `FilmDisk DVD DL`; die erlaubte ASCII-Zeichenmenge und maximale Namenslänge einschließlich Abschlusszeichen werden jetzt vor dem Sperraufruf und im gerätefreien Fähigkeitsaufruf geprüft. Referenz: [Microsoft CDROM_EXCLUSIVE_LOCK](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/ntddcdrm/ns-ntddcdrm-_cdrom_exclusive_lock).

Regression zuerst mit dem tatsächlich verwendeten alten Namen reproduziert, anschließend mit korrigiertem Namen bestanden: 47 native Prüfungen einschließlich vier Namensprüfungen. Zusätzlich wurde der **gleiche echte Acquire-/Release-Aufruf** am im fehlgeschlagenen Auftrag ausgewählten Brenner erfolgreich ausgeführt. Kein Schreib-, Lösch-, Kalibrier- oder Schichtgrenzen-Setzbefehl wurde dabei gesendet. Auch das lesende Auslesen der DVD-DL-Metadaten bestand. Das bestätigt die Behebung dieses Startfehlers; eine vollständige physische Brennung und die Player-Abnahme stehen weiterhin aus.

## Version 0.3.4 – verbindlicher DVD+R-DL-Brennweg

Der bisherige automatische Windows-Formatwriter konnte keine projektspezifische Schichtgrenze garantieren. Der neue DVD-DL-Pfad benutzt den niedrigen Windows-Schreibmotor `IWriteEngine2` und eine eigene MMC-Steuerung. Die tatsächliche ISO wird einschließlich GOP-Headern, Master-SHA256 und geplanter nicht nahtloser Zellgrenze geprüft. C# übergibt die L0-Sektorzahl und Prüfsumme ohne Neuberechnung. Die Quelle bleibt gegen Änderungen gesperrt; der native Helfer prüft die gesperrte Datei vor Recorder-Zugriff erneut gegen die SHA256.

Der Ablauf prüft leere DVD+R DL mit Schreibbeginn 0, setzt Struktur 0x20, liest die Grenze vor Schreibstart zurück, schreibt die ISO, schließt Track und Disc und verlangt danach passende Recording Information **und** physische Layer-Geometrie. Andere Werte, fehlende Fähigkeiten, ungültige Antworten, Abbruch oder Lesefehler dürfen keinen Erfolg liefern. Ein altes Brennmodul wird über einen gerätefreien Fähigkeitsaufruf vor dem Start erkannt. Kein Fallback auf automatische Aufteilung. DVD-R DL wird nicht beschrieben.

Die DVD-DL-Pflichtprüfung vergleicht 1 MiB vor bis 1 MiB nach der Grenze bytegenau mit dem Master, auch bei Prüfstufe Keine. Schnellprüfung ergänzt Anfang, Ende und acht weitere Stichproben. Vollprüfung vergleicht sämtliche ISO-Sektoren. Gelesen wird in maximal 16-Sektor-Blöcken, ohne einen Leseauftrag über die physische Grenze; Lese- und Vergleichsfehler werden mit LBA gemeldet. Fortschritt basiert auf tatsächlich verglichenen Sektoren. Automatik wählt die niedrigste gemeldete unterstützte Schreibrate, explizite unterstützte Auswahl bleibt erhalten.

Bestanden: 43 native Protokoll-/Fehlerprüfungen mit einem geräteunabhängigen Testtransport, 84 Core-Prüfungen, bestehende native Prüfmodus-/Fehlercode-Regressionsprüfungen, DVD-Sicherheits-/Layer-/Menütests und die vollständige WPF-Verifikation mit 182 Einzelprüfungen. Die echte Master-ISO durchlief den tatsächlichen Node→Core-Prüfweg; L0 und SHA256 entsprechen unverändert dem Master-Protokoll. Zusätzlich bestätigte `dvd-dl-source-check` die native Windows-SHA256-Routine an der gesamten tatsächlichen ISO, ohne Gerätezugriff. Windows kann den niedrigen Schreibmotor erzeugen; der Fähigkeitsaufruf und die Selbsttests greifen auf kein Gerät zu. App und natives Modul sind neu gebaut.

**Abnahmegrenze:** Automatische Tests simulieren keine physische Brennqualität. Ein frischer Prüfbrennlauf mit dem neuen Modul, vollständiger bzw. ausgewählter Datenprüfung und Wiedergabe auf einem betroffenen Wohnzimmerplayer ist vor einer Serie weiterhin erforderlich. Die bisherigen negativen physischen Befunde werden dadurch nicht aufgehoben. Geräteprobe/Brennnachweis werden separat dokumentiert; ohne eingelegtes Medium wird keine positive Geräteprüfung behauptet.

Reproduktion ohne Brennen: `node backend/dvd-dl-burn-test.cjs`, `dotnet run --project tests/Brennsuite.Tests`, `dotnet run --project src/Brennsuite.App/Verification`. Die WPF-Hauptinstanz der Verifikation startet ohne automatische Brennerabfrage. `dotnet run --project tests/Brennsuite.Tests -- --dvd-dl-plan <Master.iso>` prüft die echte ISO und Parameterweitergabe. `dfburn dvd-dl-inspect <Recorder-ID|Index|Laufwerksbuchstabe>` ist ein gesonderter **lesender** Geräteaufruf. Kein Test startet einen Brennvorgang.

## Blu-ray-Master – regulärer FilmDisk-0.3.3-Export

Auch der Blu-ray-Master wurde über die echte FilmDisk-Oberfläche erstellt: getrennte Projektkopie des passenden archivierten Blu-ray-Auftrags geladen und „Disc erstellen“ mit ISO-Ziel und 25 GB gestartet. Automatik nutzte NVIDIA NVENC für die sieben neu kodierten Film-/Bonusvideos; das bereits passende Intro wurde einschließlich Ton ohne Neukodierung übernommen. Menübilder, HDMV-Grafiken/-Navigation, Playlists, Multiplexen und UDF-2.50-ISO liefen durch die reguläre Anwendung. Original-ISO, Originalprojekt, Quelldateien und Brenner wurden nicht verändert; kein Image gemountet.

Die neue ISO hat 23.103.471.616 Byte. Hauptfilm: AVC/H.264 in 1920×1080, 29 Kapitelmarken und 197.150 vollständig dekodierte Bilder. Bestanden:

- Alle 54 Dateien des tatsächlichen UDF-Abbilds über 7-Zip gelesen und bytegenau mit dem neu erzeugten Authoring-Ordner verglichen, einschließlich Index, MovieObject, sämtlichen Haupt-/Backup-Playlists, Clipinformationen und Videodateien.
- Alle zehn M2TS-Dateien einschließlich Menüs vollständig auf Bild-/Tondekodierung geprüft, mit Fehlerabbruch bei Dekodierfehlern. Bildanzahlen stimmen mit Playlistdauer und deklarierter Bildrate überein. Alle Clipverweise, Kapitelanzahlen/-zeiten, Haupt-/Backup-Playlists und Intro-UOP-Masken geprüft.
- Aus der tatsächlichen ISO über eine zweite Blu-ray-Lesebibliothek alle 38 Kapitel-/Menüeinstiege unabhängig als Bild dekodiert. Für jede Playlist außerdem tatsächliche Audiopakete und Stream-Eigenschaften nachgewiesen.
- libVLC: Intro vor Hauptmenü, Hauptmenü → Bonus → Zurück, sämtliche fünf vorhandenen Bonusbuttons einschließlich Rückkehr nach echtem Clipende, Hauptfilmstart und alle 29 Kapitelsprünge mit neuer Bildausgabe, Kapitelnummer und Zeitposition bestanden. Menüseiten werden über die tatsächliche gerenderte Hintergrundgrafik erkannt. Kapitelzeit-Toleranz im Player: 1,5 Sekunden wegen Video-Einsprungbereich und Abfragezeitpunkt; die MPLS-Zeitmarken werden zusätzlich mit 2-ms-Toleranz gegen den Exportplan geprüft. Keine Behauptung bildgenauer Player-Sprünge.
- SHA256 über die gesamte ISO berechnet. Größe und Änderungszeit der ursprünglichen Blu-ray-ISO blieben identisch.

Prüfwerkzeuge zunächst an einem kleinen echten Blu-ray-Testimage verifiziert. Eine getrennte beschädigte Metadatenkopie wird als Byteabweichung zurückgewiesen. Vor dem neuen Exportabschluss bestand derselbe Navigationstest auch an der bisherigen Blu-ray-ISO; die abschließende Abnahme wurde ausdrücklich an der neuen Datei wiederholt.

**Physische Abnahme weiterhin offen:** Kein Brennversuch und keine Freigabe auf Wohnzimmer-Blu-ray-Playern. Dateitests sind keine formale Blu-ray-Zertifizierung und ersetzen den einzelnen Prüfling auf einem betroffenen Player vor erneuter Serienverteilung nicht. Die zusätzliche Bonusdatei ohne Menübutton wurde wie im Originalprojekt beibehalten; alle vorhandenen Menübuttons sind geprüft.

Reproduktion unter Windows mit vorhandenen 7-Zip-/FFmpeg-/VLC-/Pillow-Werkzeugen und einer libbluray-DLL: `node backend/bluray-master-verify.cjs <Master.iso> <FilmDisk-Arbeitsordner> <Prüfordner> <ffmpeg.exe> [7z.exe]`; `python tests/bluray-title-entries.py <Master.iso> <Prüfordner> <ffmpeg.exe> [libbluray.dll]`; `python tests/bluray-master-playback.py <Master.iso> <FilmDisk-Arbeitsordner> <Prüfordner>`. Ausschließlich lokale Dateien, kein optischer Zugriff. Im Arbeitsordner müssen `job.json`, `authored`, Menübilder, IG-SUP-Dateien und tsMuxeR-Metadaten des regulären Exports erhalten sein.

## Version 0.3.3 – tatsächlicher vollständiger DVD-DL-Masterexport

Der neue Master wurde ausdrücklich über die laufende FilmDisk-Oberfläche erstellt: separate Version 0.3.3 mit `--no-burner-probe` gestartet, eine getrennte Kopie des ursprünglichen Projekts geladen und im Reiter Ausgabe die echte Schaltfläche „Disc erstellen“ betätigt. Regulärer WPF-Menürenderer, SuiteService, automatische Hardwarewahl, Neukodierung aller acht Videos, DVD-Authoring, Kapitelabgleich, Masterplanung und ISO-Writer liefen durch. Geeignete Tonspuren können dabei unverändert übernommen werden. Kein separater Reparatur-/Remux-Sonderweg, keine Veränderung der Original-ISO, kein Brennerzugriff.

Der erzeugte DVD+R-DL-OTP-Master hat 6.491.701.248 Byte, 3.169.776 Sektoren, L0 1.635.648 und L1 1.534.128 Sektoren. Ein Vorlaufsektor verschiebt die gesamte Videozone gemeinsam auf den gewählten ECC-ausgerichteten Zellanfang: VTS 1, PGC 1, Zelle 17 bei 4.598,4 Sekunden. IFO und BUP markieren diese Zelle als nicht nahtlos. Relative VMG-/VTS-/VOB-Adressen stimmen mit dem tatsächlichen ISO-Layout überein. Das Master-Protokoll enthält SHA256 und die maßgebliche `l0Sectors`-Angabe; `lba` ist die Position vor dem Vorlaufpadding.

Prüfungen der tatsächlichen Datei bestanden:

- Alle 15.380 GOP-Startinformationen, IFO/BUP, zusammenhängende VOBs, relative Sektoradressen, Layerfenster, ECC und Master-SHA256 geprüft. Alle 17 Disc-Dateien stimmen bytegenau zwischen Authoring-Ordner und ISO überein.
- Tatsächliche Kapiteltabellen: 29 Hauptfilmkapitel und jeweils ein Kapitel pro Bonusfilm. Jeder Kapiteleinstieg einschließlich Intro wurde unabhängig aus ISO-Sektoren als Bild dekodiert.
- Alle Video- und Audioströme vollständig mit FFmpeg dekodiert, mit Fehlerabbruch bei Dekodierfehlern: Titelset 1 enthält 229.418 Bilder, das Intro 387 Bilder. Auch sämtliche Menügruppen wurden vollständig dekodiert.
- Intro-UOP-Sperren im tatsächlichen IFO und allen 26 Intro-NAV-Paketen vorhanden. libVLC startet das Intro und erreicht anschließend das Hauptmenü.
- Tatsächliche libVLC-Navigation: Hauptmenü → Bonus → Zurück → Hauptfilm; alle fünf vorhandenen Bonusbuttons starten den richtigen Titel und kehren nach dem tatsächlichen Clipende zurück. Eine zusätzliche Bonusdatei bleibt wie im Originalprojekt ohne eigenen Menübutton.
- Alle 29 Hauptfilmkapitel im Player direkt angesprungen; dabei tatsächliche Kapitelnummer, Zeitposition und neu dekodierte Bilder geprüft. Rund um den geplanten Layer-Break läuft das Bild kontinuierlich weiter, mit 141 zusätzlichen ausgegebenen Bildern im Testfenster.

Der Player-Test sprang zunächst in das letzte Sekundenfragment eines Clips. libdvdnav meldete `idx out of bounds idx=201 201` und setzte den Clip an den Anfang zurück. Die protokollierte Fehlerursache lag in diesem Test-Zeitsprung. Der endgültige Test spielt die letzten fünf Sekunden bis zum tatsächlichen Ende ab und prüft dann die DVD-Post-Kommandos. Für die Menünavigation normalisiert eine aus dem Authoring-Navigationsgraphen abgeleitete Tastenfolge alle möglichen Anfangsauswahlen auf eine bekannte Auswahl; die Video-Memory-Callbacks wurden nicht als Beleg für die DVD-Highlight-Ebene verwendet.

Zusätzlich bestehen die PAL-/NTSC-/CPU-/QSV-Pipelines, Core-/WPF-Regeln und die neuen Layer-Break-Regressionen. Eine isolierte Metadatenkopie in tatsächlicher Disc-Größe bestätigt gültige Planung und Ablehnung falscher L0-Werte bzw. nahtloser Wechselzellen; Original-IFO/BUP bleiben dabei identisch.

**Keine physische Freigabe:** DVD-DL-Brennen bleibt gesperrt. Weder der Laser-Schichtwechsel auf einem Rohling noch die Wiedergabe auf einem Wohnzimmerplayer wurde geprüft. Die Dateiprüfungen ersetzen diese noch erforderliche Abnahme vor einer erneuten Serienverteilung nicht. Die Brennsoftware muss später die ausgewiesenen 1.635.648 L0-Sektoren unverändert anwenden.

Reproduktion: `node backend/dvd-layer-break-test.cjs`; `node backend/dvd-layer-break-integration.cjs <DVD-Ordner> <frischer-Fixtureordner>`; `node backend/dvd-master-verify.cjs <Master.iso> <FilmDisk-Arbeitsordner> <Prüfordner> [ffmpeg.exe]`; `python tests/dvd-master-playback.py <Master.iso> <FilmDisk-Arbeitsordner> <Prüfordner>`. Die letzten Prüfungen benötigen eine vorhandene VLC-/Pillow-Installation und greifen ausschließlich auf die angegebenen lokalen Dateien zu.

## Version 0.3.2 – DVD-Video und Kapitel

Die Prüfung der wiedergefundenen Original-DVD-ISO bestätigte fehlende Sequenzheader an späteren Video-Einstiegen. Ihr Hauptfilm besitzt 29 Kapitel und 29 Zellen; der Ein-Zellen-Befund eines älteren Zwischenstands gilt dafür nicht. Details: [Original-ISO](reviews/2026-12-08-original-dvd-iso-review.md), [Codeprüfung und Reproduktionen](reviews/2026-12-07-dvd-dual-layer-review.md). Die Originaldatei blieb unverändert. Kein optisches Gerät wurde abgefragt, kein Image gemountet, keine Brennung gestartet.

Korrektur: `dump_extra=freq=keyframe` beim DVD-Multiplexen von Titeln und Menüs, geschlossene GOPs bei Neukodierung. FFprobe liest die tatsächlichen Schlüsselbildzeiten des gemultiplexten Videos. Projektmarken und Buttonzeiten werden im isolierten Backend-Auftrag gemeinsam aufgelöst, zusammenfallende Ziele zusammengeführt und der Menüplan neu aufgebaut. Die endgültige IFO muss mit Anzahl und Zeitpositionen der geplanten Kapitel übereinstimmen. Ein Paketparser prüft anschließend die MPEG-Videonutzdaten aller VOB-Gruppen auf wiederholte Sequenzheader vor jedem GOP. Dies ist keine vollständige DVD-Spezifikationszertifizierung und keine vollständige Dekodierung aller Bilder.

Gerätefreie Regressionen:

- `node backend/dvd-safety-test.cjs`: GOP-/Fließkomma-Aliase, ungültige Zeiten, Header über Paketgrenzen, fehlende Header und DL-Grenze.
- `node backend/dvd-safety-integration.cjs <ffmpeg.exe>`: echte Backend-Pipeline mit PAL/NTSC und jeweils CPU/Quick Sync; nahe Kapitel werden korrekt zusammengeführt. PAL-QSV enthält außerdem Intro, Bonus und zwei Menüs. Endgültige IFO, unabhängige Bilddekodierung ab Kapitel 2 und direkte ISO-Dateiprüfung bestehen. Falsch geplante vier Kapitel werden vom IFO-Abgleich zurückgewiesen.
- `python tests/chapter-playback.py <neutrale-pal-cpu-Test.iso> 3`: libVLC meldet drei Kapitel; der Menübutton startet tatsächlich Titel 1, Kapitel 3.
- Core-Regeln und WPF-STA-Tests ohne geladenes Hauptfenster: DL-Sperre für ISO/Brennen, erlaubter Ordnerzwischenstand, DVD 4,7 GB und Blu-ray unverändert erlaubt; Kapazitätsauswahl zeigt den Sperrhinweis unmittelbar.
- Die Original-DVD-ISO mit 6.491.156.480 Byte wird vom neuen Dateiprüfer bereits an der DL-Grenze zurückgewiesen. Das ist eine Ausgabesperre, keine nachträgliche Reparatur dieser Datei.
- Der alte synthetische QSV-DVD-Ordner scheitert gezielt am fehlenden Sequenzheader; der korrigierte Ordner wird über `disc-tools.cjs` erneut als DVD-ISO verpackt und besteht die Dateiprüfung. Der Core ruft den Dateiprüfer mit der gebündelten Node-Runtime auf und bestätigt sowohl Erfolg als auch saubere Fehlerrückgabe. Die vorherigen Analyse-/Parser-Abbruchregressionen bestehen mit der neuen Distribution ebenfalls.

Release-Publish 0.3.2 erfolgreich. Backend-Dateien der Distribution stimmen per SHA256 mit der geprüften Quelle überein. Beide Desktop-Verknüpfungen zeigen auf den getrennten neuen Ordner; die ISO-Verknüpfung behält `--no-burner-probe`. Kein Start der normalen Anwendung oder Austausch einer laufenden Runtime.

DVD-DL bleibt für ISO und physisches Brennen absichtlich gesperrt. Die Sperre gilt im Export vor der Analyse, beim Verpacken vorhandener DVD-Ordner und beim Brennen bestehender DVD-Abbilder vor einer Geräteabfrage. Große DVD-Ordner sind nur für externes Layer-Break-Mastering zugelassen. Kein Nachweis eines korrigierten physischen Schichtwechsels und keine Freigabe auf Wohnzimmerplayern. Eine neue vollständige Nutzerfilm-ISO wurde nicht erzeugt.

## Version 0.3.1 – Prüfstufen und Intro-Analyse

Während dieser Umsetzung war der Brenner laut Nutzer mit Nero belegt. Es erfolgte keinerlei Enumeration, Abfrage, optischer Lesezugriff, Brennung oder sonstige Gerätebedienung. Tests nutzten ausschließlich lokale Quelldateien, simulierte Medienzustände und reine Optionsdiagnose des nativen Helpers.

Core-Tests: Schnellprüfung als Vorgabe auch bei alten Einstellungen ohne neues Feld, Serialisierung aller drei Stufen, ausdrückliche Helper-Argumente, Ablehnung ungültiger Stufen und unterschiedliche Ergebnis-/Fortschrittstexte. STA-Tests ohne Anzeigen/Laden von MainWindow prüfen die gemeinsame Auswahl in ISO-Brennmodul und direktem Export, Speicherung über einen simulierten Speicherpfad, Hilfetexte und ISO-Ausgabe ohne Prüfauswahl. Native Optionsdiagnose prüft IMAPI-Werte 0/1/2, das alte --verify als Vollprüfung und Ablehnung fehlender, doppelter sowie widersprüchlicher Optionen. Diese Diagnose erzeugt keinen Recorder. Die Zuweisung an IBurnVerification wurde kompiliert und im Quellcode geprüft; keine physische Abnahme während Nero läuft.

Zusätzlich meldete der Nutzer eine bei 8,8 % stehende Blu-ray-ISO-Analyse. Nur Prozessmetadaten und lokale Quelldatei untersucht: ffprobe blieb in der Frame-Analyse mit unveränderten Lesezählern stehen. Reproduktion mit kurzer synthetischer Datei zeigte einen TimeSpan-Überlauf im ersten Fortschrittsbericht. Die ausgelöste Ausnahme stoppte das Lesen von stdout, während Task.WhenAll weiter auf den dadurch blockierten Kindprozess wartete. Korrigiert durch begrenzten anfänglichen Zeitwert und Abbruch des zugehörigen Prozesses bei einem Parserfehler. Vorher scheiterten beide Regressionstests; danach bestehen sie einschließlich Nachweis, dass kein verwaister Testprozess bleibt. Die tatsächlich betroffene kurze M2TS-Introdatei wurde separat mit dem korrigierten Analysator vollständig innerhalb weniger Sekunden geprüft. Der laufende Nutzerauftrag und dessen Runtime blieben unverändert.

Der zusätzliche Startparameter --no-burner-probe überspringt automatische Brennererkennung sowie Archiv-Laden beim Start und nach ISO-Export. Encoderprüfung bleibt möglich. Steuerung im Code geprüft, STA-Test hält das entsprechende Fenster absichtlich ungeladen. Kein normaler App-Start mit Geräteerkennung zur Verifikation ausgeführt.

Reproduktion ohne Gerätezugriff: `dotnet run --project tests/Brennsuite.Tests -c Release -- --analysis-regression <lokale-kurze-Testdatei.mp4>`, `dotnet run --project src/Brennsuite.App/Verification -c Release`, `node backend/burn-verification-test.cjs` und `node backend/burn-errors-test.cjs`. Keine --archive-/Brennerparameter an die Core-Tests übergeben. Die ISO-Start-Variante ist für weitere lokale Abnahme vorbereitet; weder erfolgreicher physischer Brennlauf noch behobener Hardware-Timeout werden behauptet.

## Version 0.3.0 – Kapitelvorschau

Core- und WPF-STA-Tests prüfen Filmwechsel, getrennte Kapitellisten, Sortierung, Bildrundung, Duplikatvermeidung, ungültige Medien, Persistenz, Namen, Menübuttonziele und Exportsperren. Beim Entfernen einer verknüpften Marke wird nach Bestätigung nur deren Filmziel auf Filmstart zurückgesetzt.

Reale kurze H.264-Vorschau mit Windows-MediaElement geöffnet: Bild 30 bei 24 fps über Zeitansprung erreicht, Marke über die echte Schaltfläche gesetzt, Einzelbildschritt sowie Play/Pause und Markensprung ausgeführt. Neutraler Screenshot bei 1250×800 ohne Formularscrollleiste geprüft. Daraus eine DVD-ISO über WPF-Renderer/SuiteService/Authoring erzeugt: libVLC meldet zwei Kapitel und startet über den Kapitel-Menübutton Titel 1, Kapitel 2. Die bestehende Blu-ray-/UHD-Kapitelstrecke ist unverändert; für diese Änderung wurde keine neue physische Disc gebrannt.

## Brennprüfung und Fehlerdiagnose

Ein vom Nutzer gestarteter physischer DVD-DL-Lauf der Version 0.2.2 meldete abgeschlossene Schreibphase und Disc-Abschluss, anschließend wiederholt Vollprüfung und schließlich `0xC0AA020D`. Das ist laut Windows-SDK `E_IMAPI_RECORDER_COMMAND_TIMEOUT`. Der zuvor ausgegebene Text „Buffer underrun“ war falsch. Ein erfolgreicher physischer Gesamt-Brennlauf bleibt unbestätigt; Rohling, Laufwerk und Verbindung sind als Ursache nicht gegeneinander abgegrenzt. Es wurde kein weiterer Brennversuch gestartet und kein belegter Rohling gelöscht.

Nach Ende des Brennhelpers ließ sich das DVD-Verzeichnis sofort lesen. Eine separate, ausschließlich lesende 64-KB-Stichprobe am Ende einer großen Filmdatei lieferte nach knapp einer Minute noch kein Ergebnis; nur dieser eigene Prüfprozess wurde beendet. Die Verzeichnislesbarkeit bestätigt deshalb keine vollständige Lesbarkeit der DVD. Das grenzt den Befund auf einen realen Zugriffsstillstand im Lesepfad ein, beweist aber weder einen Medienfehler noch einen USB-/Laufwerksdefekt.

Version 0.3.0 verwendet die benannten SDK-Konstanten. Gerätefreie native Tests prüfen Timeout, verlorenen Datenstrom, fehlgeschlagene Prüfung, Geschwindigkeits- und Medienfehler. Core-/STA-Tests prüfen Vollprüfung ohne alte Schreibbytes und ohne scheinbaren Prozentfortschritt, verstrichene Prüfzeit sowie Rückkehr zum messbaren Fortschritt. Der native Helper wurde neu kompiliert. Das behebt die Diagnose und Darstellung, nicht nachgewiesenermaßen den Laufwerks-Timeout. Neue vollständige Helfer-Ereignisse werden ausschließlich lokal protokolliert.

Reproduktion zusätzlich: `node backend/burn-errors-test.cjs`, `dotnet run --project src/Brennsuite.App/Verification -- --chapter-preview <synthetische-3s-Datei-mit-24fps.mp4>` und `python tests/chapter-playback.py <neutrale-Test-DVD.iso>`. Die beiden letzten Prüfungen benötigen Windows-Videocodecs beziehungsweise eine vorhandene VLC-Installation und greifen ausschließlich auf lokale Testdateien zu.

## Version 0.2.2 – Rohling einlegen

Core- und WPF-STA-Prüfungen bestanden: sicher leeres Laufwerk → gezielter Auswurf → Einlegedialog → erneute Prüfung desselben Brenners; nicht bereites Laufwerk ohne Auswurf, beschriebenes/zu kleines Medium, abgezogenes Gerät und Abbruch vor dem Schreibzugriff. Wenn automatischer Auswurf fehlschlägt, bleibt manuelles Einlegen möglich. Der Dialog bietet Schublade öffnen, Erneut prüfen und Abbrechen und ist in beide Brennwege eingebunden.

Der neu gebaute IMAPI-Helper hat das reale leere Laufwerk erkannt und dessen Schublade erfolgreich geöffnet. Kein Brenn- oder Löschvorgang wurde dabei gestartet. Die anschließende Fortsetzung nach Einlegen ist mit simulierten Medienzuständen geprüft; ein vollständiger physischer Brennlauf dieser Version bleibt ungetestet.

## Version 0.2.1 – kompakte Ausgabe

Release-Build und WPF-STA-Verifikation erfolgreich. Lange technische FFmpeg-Befehle bleiben ausschließlich im optionalen Protokoll und verändern weder Encodertext noch Phasen-/Fußstatus. Die normale Anzeige enthält nur eine kurze aktuelle Aufgabe und echte Prozentwerte. Das Detailprotokoll ist standardmäßig geschlossen. Oberflächenwahl liegt im separaten Zahnrad-Dialog und wird mit einem Test-Persistenzdelegaten für alle drei Themes geprüft.

Format/Kapazität sowie Videonorm/Kodierung stehen in zwei Spalten, Pfad und Auswahlknopf jeweils in einer Zeile; erweiterte Kodieroptionen sind eingeklappt. Eine Layoutprüfung bestätigt, dass die normale ISO-Ausgabe bei einem 1250×800-Fenster keine vertikale Bildlaufstrecke benötigt. Neutrale Screenshots wurden visuell geprüft: `docs/screenshots/output-0.2.1.png`, `docs/screenshots/settings-0.2.1.png`.

## Version 0.2 – FilmDisk

Release-Build und Publish ohne Warnungen/Fehler. Core-Regeln, WPF-STA-Verifikation, FFmpeg-Prozessfortschritt einschließlich getrennter Datenpakete/N/A, native PAL-/NTSC-Menügrafiken und DVD-Highlight-Regression sind ausgeführt. Der separate Phasenbalken zeigt echte Werte oder ausdrücklich unbestimmte Aktivität; Tests prüfen auch Abbruch und verspätete Meldungen. Drei gebürstete Oberflächen sind gerendert und visuell geprüft; ihre Wahl verändert keine Pixel der Disc-Gestaltung.

Analyse-Cache: Treffer, Dateiveränderung, formatunabhängige Wiederverwendung und unabhängige Tonspurabwahlen geprüft. Offensichtliche SDR-Umwandlungen überspringen Vollscans; Copy-Kandidaten/HDR behalten ihre Prüfung. Automatische Encoderwahl einschließlich Intel-Fallback getestet.

Menüeditor: Mehrfachauswahl, Raster/Magneten, beide Verteilungsachsen mit ungleichen Größen/festen Endpunkten, Platzmangel ohne Teiländerungen, Ausrichten und Schrift-/Buttonformatübernahme geprüft. Text-/Grafikdeckkraft bleiben in Normal-/Fokus-/Aktivzuständen getrennt. 100.000 Fortschrittsmeldungen werden vor dem Dispatcher verdichtet.

Archiv: vorhandener DVD-Ordner ohne Encoder als ISO verpackt, unter Windows lesend gemountet; alle elf Disc-Dateien per SHA256 identisch. Native IMAPI-Brennerauflistung funktioniert ohne Nero. Kein neuer Rohling während der Entwicklung beschrieben; physisches Brennen/Verifizieren bleibt ungetestet.

Ein reales Sechs-Button-Bonusmenü reproduzierte einen Fehler, bei dem spumux trotz verworfener Auswahlgrafik Exitcode 0 meldete. Die alte DVD enthielt dadurch leere Trefferbereiche/Befehle. Neue DVD-Highlights sind textfreie Konturen; Fehler und übersprungene Subpictures stoppen den Export. Eine zusätzliche Prüfung liest die fertigen NAV-Pakete und weist leere Buttonbefehle/Trefferbereiche zurück. Der vollständige Durchlauf mit dieser Anordnung besteht jetzt. libVLC-Test: Hauptmenü → Bonus → zurück und Start des richtigen Bonusfilms erfolgreich. Schrift wird direkt auf das DVD-Raster gezeichnet; die gewählte Schrift bleibt erhalten.

Zusätzlich wurde eine korrigierte Ausgabe mit neuem Startintro und wiederverwendeten fertigen Filmstreams erstellt. libVLC startet das Intro als separaten Titel, wechselt nach dessen Ende ins Hauptmenü und besteht anschließend denselben Bonus-/Zurück-/Filmstarttest. Die Prüfung deaktiviert ausdrücklich VLCs standardmäßigen direkten Menüsprung (`--no-dvdnav-menu`), damit der echte First-Play-Pfad untersucht wird. Intro-UOPs sind in IFO/BUP und NAV-Paketen gesetzt; Player können solche Bedienbeschränkungen grundsätzlich ignorieren.

Die folgenden Abschnitte dokumentieren ergänzend die ursprünglichen Formatprüfungen der Version 0.1.

## Gelieferter Stand

Startbare native WPF-Anwendung unter `Brennsuite/Brennsuite.exe`, Startdatei `Start-Brennsuite.cmd`, Quellcode und lokales Authoring-Backend. Die veröffentlichte Anwendung wurde gestartet: Prozess reagiert, Fenstertitel „Mein Filmabend – Brennsuite“. Das komplette Programmverzeichnis enthält Node, FFmpeg/ffprobe, dvdauthor/spumux, tsMuxeR und die JavaScript-Laufzeitpakete. Für die GUI wird die auf diesem Rechner vorhandene .NET-8-Desktoplaufzeit genutzt.

## Windows-Oberfläche

Release-Build und Publish erfolgreich, keine Compilerwarnungen oder -fehler. Ausführbare STA-Prüfung unter `src/Brennsuite.App/Verification`:

- Texteigenschaften schreiben unmittelbar ins Projekt; Dirty-Tracking und Speichern/Laden vorhanden.
- Mausauswahl, Verschieben und Skalieren sowie Pfeiltasten/Enter in der echten Oberfläche geprüft.
- Projektwechsel und Bearbeitung während Export/Exportvorbereitung gesperrt.
- Rückkehr zum aufrufenden Menü und räumliche Navigationsnachbarn entsprechen dem Ausgabeplan.
- PNG-Ausgabe 1920×1080, transparente Overlays und separate Fokus-/Aktivzustände pro Button mit geprüften Farben/Abmessungen.
- Fünf Buttonformen, Grafik-/Video-Hintergründe, Schriftgröße, Fett/Kursiv, Textausrichtung und Sicherheitsrand.
- Vorschau-Schleifen berücksichtigen Start und Menüdauer; Stoppen/Pause/Filmwechsel kontrollieren den Timer.

Screenshot: `docs/screenshots/editor.png`.

## Hardware und Encoder

Referenzumgebung: Windows mit Intel Quick Sync und NVIDIA NVENC. Tatsächliche kurze Probekodierungen erfolgreich für `h264_nvenc`, `hevc_nvenc` Main10, `mpeg2_qsv`, `h264_qsv`, `hevc_qsv`. Die automatische Auswahl bevorzugt NVIDIA für H.264/HEVC und Intel für MPEG-2. CPU-Encoder stehen als eigene Auswahl bereit; Qualitätsstufen verändern deren Parameter ebenfalls.

## DVD-Ausgabe

Vollständiger Durchlauf WPF-Menürenderer → SuiteService → Video-/Audioverarbeitung → dvdauthor/spumux → VIDEO_TS → DVD-gerecht angeordnete ISO9660-/UDF-1.02-ISO erfolgreich. Testprojekt: Hauptfilm, Bonusclip, Startintro, Haupt- und Bonusmenü. Eigenständiger DVD-ISO-Writer benötigt keine Laufwerkserkennung.

Windows konnte das Image mounten; UDF-Dateisystem, AUDIO_TS und VIDEO_TS sichtbar. Mit lokalem libVLC wurden Menübilder, Fokuswechsel, Bonus-Untermenü, Filmwiedergabe und Rückkehr dargestellt. Beispielbilder und Laufdaten unter `artifacts/tests/playback-Dvd`.

DVD-Intro liegt in einem eigenen VTS. Die PGC-UOPs werden in IFO und BUP und die PCI-UOPs in den Intro-NAV-Packs gesetzt. Binäre Offsets sind durch Unitprüfung und unabhängige Codeprüfung abgesichert. Das ist keine Garantie gegen Player, die UOPs ignorieren.

Zusätzlicher ausführbarer Geometrietest: Ein weißes 400×400-Referenzquadrat wird nach DVD-Titel- und bewegtem Menüexport sowie Rückskalierung mit 398×400 Pixeln wiedergegeben. Der zuvor erkannte Anamorphfehler wurde damit reproduziert und behoben. MPEG-2-Headerprüfung fand außerdem eine QSV-Pufferabweichung; das gewählte QSV-Budget ergibt nun genau den DVD-VBV-Wert 112. Videopeak plus alle gewählten Tonspuren wird konservativ auf 9,5 Mbit/s begrenzt.

## Blu-ray-Ausgabe

Vollständiger Durchlauf WPF-Menübilder → AVC/Audio → echte HDMV-Interactive-Graphics-Befehle/Grafiken → BDMV-Playlists/Clipinformationen/Navigation → UDF-2.50-ISO erfolgreich.

Windows-Mount zeigt BDMV und CERTIFICATE. Lokales libVLC stellt Menüs und Zustandsgrafiken dar; Pfeiltasten/Bestätigung öffnen das Bonusmenü, starten den Bonusfilm und führen zurück. Bilder unter `artifacts/tests/playback-BluRay`. HDMV-Logs bestätigen die Abarbeitung von Buttonbefehlen und Playlistwechseln. Die kurzen Testclips führen im Softwareplayer zu sichtbaren Pufferverzögerungen; sie belegen keinen Compiler-Wartepfad.

## UHD-Ausgabe

Vollständiger WPF-/Service-Durchlauf mit HEVC Main10 3840×2160 und interaktiven Menüs bis UDF-2.50-ISO erfolgreich. Windows-Mount zeigt BDMV und CERTIFICATE. Lokales libVLC dekodiert die Test-ISO und stellt Menü, Bonusfilm und Rückkehr dar; Bilder unter `artifacts/tests/playback-Uhd`.

Separater HDR10-Test: 1080p-HDR10-Quelle wurde für UHD auf 3840×2160 mit libx265 umgewandelt. Mastering-Display-Werte und MaxCLL/MaxFALL wurden aus Quelle und Ergebnis mit FFprobe ausgelesen und als rationale Werte verglichen; sie stimmen überein. PQ-Farbtransfer `smpte2084` blieb erhalten. NVENC wird für solche notwendigen HDR-Neukodierungen bewusst nicht verwendet.

## Übernahme ohne Neukodierung

- Echte AVC- und HEVC-Testdateien bestehen vollständige GOP-/Header-/HRD-Prüfung; unbekannte Eigenschaften werden nicht als sichere Copy freigegeben.
- Blu-ray: Extrahierter Videonutzdatenstrom vor und nach Ausgabe per SHA256 bytegleich. Deutsche AC-3-Spur erhält Copy, englische AAC-Spur wird separat nach AC-3 umgewandelt; beide bleiben im Projekt erhalten.
- UHD: Ausgabe im Modus „Nie neu kodieren“ erfolgreich; extrahierter HEVC-Videonutzdatenstrom per SHA256 bytegleich.
- DVD: MPEG-2-Header, Profil, DAR, geschlossene GOPs, VBV und Spitzen geprüft; strikter Copy-Ausgabeweg ebenfalls ausgeführt.
- Audioentscheidungen prüfen Codec, Abtastrate, Kanäle und Bitrate pro ausgewählter Spur. DVD-AC3 mit 640 kbit/s wird zurückgewiesen, 448 kbit/s ist im passenden Profil zulässig.
- Kapitel werden bei Copy auf vorherige vorhandene Einsprungpunkte gelegt; Abweichungen werden angezeigt/protokolliert.

Die Prüfregeln sind konservative Implementierungsregeln, keine formale Zertifizierung nach sämtlichen Disc-Spezifikationen.

## ISO ohne Brenner

Regeltest mit leerer Laufwerksliste bestanden. Im ISO-Servicepfad wird die Brennerabfrage nicht aufgerufen. Alle drei Imagearten entstanden über diesen getrennten Pfad und wurden von Windows gemountet. Der physische Brenner war bei den Tests angeschlossen; ein tatsächliches Abziehen wurde nicht vorgenommen. Ein nicht angeschlossenes Laufwerk ist für diesen Codepfad keine Voraussetzung.

## Abbruch und Fehlerfälle

Automatisierter Abbruchtest startet einen Prozess mit eigenem Kindprozess: Abbruch beendet beide. Verwaiste Menüziele, fehlende Dateien, ungültige Kapitel, überlappende Buttons und ungeeignete Copy-Streams blockieren die Ausgabe. Fertige ISOs werden erst nach erfolgreichem Abschluss aus einer `.partial`-Datei umbenannt. Quelldateien dürfen nicht als Ausgabe überschrieben werden.

## Natives physisches Brennen

Die Version 0.2 nutzt das eigene Windows-IMAPI2-Modul. Native Brennerauflistung und identische Auswahleinträge im Export sind geprüft. Vollständige IMAPI-Datenüberprüfung ist im Helper implementiert und erfolgreich kompiliert; ein echter Brenn-/Verifikationslauf wurde nicht ausgeführt. Die Brennanbindung schreibt erst nach Auswahl eines Brenners und bestätigtem Start. Schreibgeschwindigkeit, Rohlingqualität, Layerbreak und physische Leseprüfung bleiben offene Abnahmen.

## MAGIX

MAGIX wurde als fachliche Referenz betrachtet. Keine proprietären Programmteile übernommen, keine MAGIX-Dateien verändert, keine nicht belegte externe Authoring-API behauptet. Die gelieferte Authoring-Strecke funktioniert eigenständig mit lokalen Open-Source-Werkzeugen.

## Verbleibende Grenzen

- Keine Abnahme auf physischen Wohnzimmer-DVD-/Blu-ray-/UHD-Playern. UOP-Einhaltung, BD-R/BD-RE-/BD-XL-Medien und DVD-DL-Layerwechsel sind geräteabhängig und ungetestet.
- Dolby Vision und HDR10+ sind gesperrt, statt Metadaten still zu verlieren.
- Kein Nachweis beliebiger Filmdateien, ungewöhnlicher Mehrkanalformate oder sämtlicher Interlace-/Telecine-Varianten. Die Software kann deshalb neu kodieren oder einen konkreten Fehler ausgeben.
- Software-Vorschau hängt für Videos von Windows-Codecs ab; der FFmpeg-Export ist davon unabhängig.
- Blu-ray-/UHD-Images sind hier UDF 2.50; es wird keine formale UHD-Normzertifizierung behauptet.

## Reproduktion

`dotnet run --project tests/Brennsuite.Tests -- --cancel`

`dotnet run --project src/Brennsuite.App/Verification`

`node backend/test.cjs`

`node backend/geometry-test.cjs`

Die Integrationsprogramme und Logs liegen unter `tests/Brennsuite.Integration`, `backend/demo.cjs` und `artifacts/tests`. Letztere sind lokale Testartefakte und nicht Bestandteil des Quellcode-Repositories.

## Handlungsnotiz

- Auftrag: Windows-Brennsuite aus dem freigegebenen Entwurf erstellen – belegt durch Quellcode, Build und startbare Distribution.
- Gewählt: eigene WPF-Oberfläche und geprüfte/adaptierte Open-Source-Authoring-Bausteine; MAGIX bleibt unverändert – belegt.
- Ausgeführt: Hardwarekodierung, Core-/WPF-Tests, DVD-/BD-/UHD-ISO-Erzeugung, Mount, Softwareplayer-Wiedergabe, Streamcopy- und HDR-Metadatenvergleich – belegt.
- Nicht getan: physische Discs brennen und Hardwareplayer-Abnahme; kein geeigneter Testrohling wurde benutzt.
- Offen: diese externen Abnahmen sowie ausdrücklich gesperrte Sonderformate; keine verdeckte Fertigbehauptung für sie.
