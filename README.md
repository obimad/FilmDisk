# FilmDisk für Windows – by Digital Audit

Native deutschsprachige Windows-Anwendung für eigene Filmprojekte, gestaltbare Disc-Menüs und ISO-Dateien.

## Starten

Die Desktop-Verknüpfung **FilmDisk** oder `Start-FilmDisk.cmd` starten. Die aktuelle Distribution liegt getrennt unter `artifacts/releases/FilmDisk-0.3.9`; dieses Verzeichnis zusammenlassen. Dort liegen Programm, lokale Authoring-Engine und Werkzeuge. Für diesen Rechner wird die vorhandene .NET-8-Desktoplaufzeit verwendet; Administratorrechte sind nicht nötig. Ältere Projekte mit der Endung `.brennsuite.json` bleiben lesbar. Eine bereits geöffnete ältere Instanz muss vor dem nächsten Brennauftrag geschlossen und neu gestartet werden.

**DVD+R DL mit verbindlicher Schichtgrenze:** Ab 0.3.4 liest FilmDisk die geplante L0-Sektorzahl aus dem geprüften `.dvd-master.json` neben der ISO. Beide Dateien zusammen aufbewahren. Der eigene DVD-DL-Brennweg setzt diese Grenze am Brenner und liest sie vor dem Schreiben zurück. Nach dem Disc-Abschluss müssen sowohl die gemeldete als auch die physische Grenze stimmen. Zusätzlich wird der Wechselbereich mit dem ISO verglichen. Bei Abweichung, fehlendem Protokoll, ungeeignetem Medium oder Lesefehler erfolgt keine Erfolgsmeldung und kein automatischer Ersatz-Brennweg. Nur leere **DVD+R DL** werden hierfür unterstützt, keine DVD-R DL. Vor einer Serie muss zunächst ein frischer Prüfling auf den betroffenen DVD-Playern bestehen; eine erfolgreiche Softwareprüfung ist keine Player-Abnahme. Der Archivweg verpackt große DVD-Ordner weiterhin nicht ungeprüft. Alte fehlerhafte Abbilder müssen neu authored werden; unverändertes erneutes Brennen repariert sie nicht.

Wenn ein anderes Programm den Brenner benutzt: **FilmDisk ISO – ohne Brennerabfrage** beziehungsweise `Start-FilmDisk-ISO.cmd` verwenden. Dieser Start übergibt `--no-burner-probe`: keine automatische Brennererkennung und kein Laden möglicher Disc-Archivquellen beim Start oder nach dem ISO-Export. Die Encoder werden weiterhin geprüft. „Hardware prüfen“ und „Aktualisieren“ im Disc-Archiv lösen eine ausdrücklich gewählte Geräteabfrage aus und sollten während der fremden Brennung nicht benutzt werden. Dieser Start beendet keinen anderen Auftrag und startet keine Brennung.

## Dein erster Filmabend

1. **Medien:** Hauptfilm und Bonusclips hinzufügen oder hineinziehen. Rolle, Namen und gewünschte Tonspuren auswählen. Bei Bedarf ein Video als Intro festlegen. „Aufrufendes Menü“ führt nach einem Film automatisch zurück zur zuletzt benutzten Menüseite.
2. **Kapitel:** Hauptfilm oder Bonusclip links auswählen. Film abspielen, pausieren und mit Zeitleiste, Zeitansprung oder Bildschritten zur gewünschten Stelle gehen. **„Kapitelmarke setzen“** speichert die Position pro Film. Rechts Marken anklicken, benennen oder entfernen. Die Liste ist zeitlich sortiert; doppelte Marken im selben Bild werden vermieden. Bei Entfernen einer verknüpften Marke kündigt die Bestätigung an, welche Menübuttons auf Filmstart umgestellt werden. Die Vorschau benötigt einen passenden Windows-Codec. Bei Streamcopy können Einsprungpunkte auf vorherige Schlüsselbilder rücken.
3. **Menü gestalten:** Haupt- und Bonusmenü sind vorbereitet. Texte, Buttons und Bilder hinzufügen; PNG-Transparenz bleibt erhalten. Auf der Fläche verschieben, an der türkisen Ecke skalieren oder die Werte rechts eingeben. Im Objektinspektor Aktion und Zielfilm/Zielmenü zuweisen. Unter **Aktion → Kapitel starten → Zielfilm → Vorhandenes Kapitel** eine gespeicherte Marke auswählen. Jeder Menüseite lassen sich ein eigener Bild-/Videohintergrund, Musik und eine Dauer zuordnen.
4. **Vorschau:** „Disc starten“ spielt zuerst das Intro. Menübuttons mit Maus oder Pfeiltasten/Enter bedienen. Die Menüvorschau und die erzeugten Menübilder verwenden denselben Renderer. Die Videovorschau nutzt Windows-Codecs; falls ein Codec fehlt, steht „Im Systemplayer öffnen“ zur Verfügung. Der Export arbeitet unabhängig davon mit FFmpeg.
5. **Ausgabe:** DVD-Video, Blu-ray oder UHD wählen, dann **ISO-Image** und einen Dateipfad. Hierfür ist kein Brenner erforderlich. Format/Kapazität und Videonorm/Kodierung stehen jeweils nebeneinander; erweiterte Kodieroptionen sind eingeklappt. Ausgabeordner und Ordner für die dauerhaft erhaltenen Disc-Dateien lassen sich getrennt auswählen und als Vorgabe speichern. Alternativ einen Disc-Ordner ausgeben oder nach Image-Erstellung auf einen Rohling brennen. Das eigene Brennmodul nutzt Windows IMAPI2; Nero wird nicht benötigt.
6. **Disc-Archiv & Brennen:** Bestehende ISO-Abbilder und fertige VIDEO_TS-/BDMV-Ordner aufnehmen. Einen Disc-Ordner ohne Neukodierung in eine ISO verpacken oder ein ISO direkt brennen. Brenner, Schreibgeschwindigkeit und Prüfstufe auswählen. **Schnellprüfung (Stichprobe)** ist die Vorgabe. Alternativ „Vollständige Datenprüfung“ oder „Keine Datenprüfung“. Dieselbe gespeicherte Auswahl gilt auch beim direkten Export auf Rohling. Brennen erfolgt nach Bestätigung auf einen leeren Rohling; vorhandene Discs werden nicht automatisch gelöscht.

Vor dem Export zeigt die Software fehlende Dateien und ungültige Verknüpfungen. Beim Löschen einer Menüseite oder eines Films müssen betroffene Buttonziele neu zugeordnet werden. Projekte werden als `.brennsuite.json` gespeichert; Originalmedien bleiben an ihrem Speicherort. Für einen anderen Rechner müssen diese ebenfalls mitgenommen und gegebenenfalls neu zugeordnet werden.

Das Zahnrad **Einstellungen** oben rechts neben „Speichern unter…“ öffnet die globale Oberflächenwahl: gebürstetes Nachtblau, Silber oder Schwarz. Sie gilt sofort und wird unabhängig vom Projekt gespeichert.

Ist beim bestätigten Brennstart kein Rohling eingelegt, öffnet FilmDisk die Schublade. Im Dialog einen leeren Rohling einlegen, die Schublade schließen und **„Erneut prüfen“** wählen. Derselbe Auftrag läuft nach erfolgreicher Prüfung weiter. **„Abbrechen“** beendet die Vorbereitung, ohne etwas zu schreiben. Noch nicht bereite Laufwerke, beschriebene Medien und zu kleine Rohlinge führen ebenfalls zur erneuten Prüfung. ISO-Ausgaben bleiben unabhängig davon ohne angeschlossenen Brenner möglich.

Ab 0.3.6 öffnet FilmDisk die Schublade nach Disc-Abschluss und gewählter Leseprüfung automatisch. Bis dahin bleibt die Windows-Medienerkennung unterdrückt; die systemweiten AutoPlay-Vorgaben werden nicht verändert. Nach Fehler oder Abbruch ab Schreibbeginn wird bei bereitem Laufwerk ebenfalls ausgeworfen. Ein nicht bereites oder nicht antwortendes Gerät kann den Auswurf verhindern; dann erscheint ein gesonderter Hinweis und die Schublade muss manuell geöffnet werden. Ein erfolgreicher Auswurf ist kein Ersatz für die Datenprüfung. Offene oder fehlerhaft geschriebene Discs werden nicht automatisch repariert. Der CLI-Schalter `--no-eject` ist weiterhin für bewusst gewählte Aufrufe verfügbar; die App verwendet ihn nicht.

Die vollständige Datenprüfung liest die geschriebene Sitzung zurück und vergleicht die Daten. Beim eigenen DVD-DL-Brennweg zeigt FilmDisk tatsächlich gelesene Datenmengen und einen Prozentfortschritt. Beim bisherigen Windows-Formatwriter für andere Medien liefert Windows keinen verlässlichen Lesefortschritt; dort werden eine Aktivitätsanzeige und die verstrichene Prüfzeit angezeigt. Ein Erfolg wird erst nach erfolgreichem Abschluss des Brennhelpers gemeldet. Lokale Diagnoseprotokolle liegen unter `%LocalAppData%/FilmDisk/BurnLogs`; sie enthalten lokale Pfade und Gerätekennungen und gehören nicht ins öffentliche Repository. Fehler `0xC0AA020D` bedeutet eine Zeitüberschreitung beim Brenner, `0xC0AA0300` einen verlorenen Schreibdatenstrom. Die Ursache eines Timeouts ist damit noch nicht festgestellt.

Die Schnellprüfung kontrolliert Disc-/Track-Informationen und vergleicht Prüfsummen einer kleinen Sektorauswahl. Sie prüft nicht alle Filmdateien vollständig. „Keine Datenprüfung“ überspringt das anschließende Rücklesen; Schreibfehler werden weiterhin gemeldet. Die Ergebnisse benennen die tatsächlich gewählte Stufe. Es erfolgt keine automatische Rückstufung nach einem Fehler. Umfang und Grenzen entsprechen den [Windows-IMAPI-Prüfstufen](https://learn.microsoft.com/en-us/windows/win32/api/imapi2/ne-imapi2-imapi_burn_verification_level). Ab 0.3.9 gilt auch für DVD+R DL die tatsächlich ausgewählte Prüfstufe: Schnellprüfung als Serienvorgabe, Vollprüfung oder keine Datenprüfung. Die Schnellprüfung vergleicht Anfang, Ende, verteilte Bereiche und beide Seiten der Schichtgrenze mit dem ISO; sie bestätigt keine vollständige Lesbarkeit. Die Vollprüfung vergleicht alle ISO-Sektoren. Ohne Datenprüfung werden keine Filmsektoren zurückgelesen. In jeder Stufe bleiben geschlossener Disc-/Sitzungsstatus, Schreibposition und beide Schichtgrenzen-Angaben verpflichtend. Ein Lesefehler beendet die Prüfung mit Fehler. In der DVD-DL-Automatik wird die niedrigste vom Brenner für den Rohling gemeldete Geschwindigkeit verwendet; eine ausdrücklich gewählte unterstützte Rate bleibt erhalten.

Version 0.3.1 korrigiert außerdem einen Stillstand bei der Video-Vollanalyse: Ein Zeitüberlauf im ersten Fortschrittsbericht konnte den Ausgabekanal des Analyseprozesses blockieren. Fehler in der Auswertung beenden nun den zugehörigen Kindprozess und werden sofort gemeldet. Ein mit einer älteren Version bereits festhängender Auftrag benötigt einen neuen Start.

## Auf diesem Rechner

Getestete Encoderfamilien: Intel Quick Sync und NVIDIA NVENC unter Windows.

- **Automatisch:** H.264/HEVC bevorzugt über NVIDIA NVENC, MPEG-2 über Intel Quick Sync, jeweils nach echter Probekodierung. Wenn NVENC nicht verfügbar ist, wird für AVC/HEVC auch Intel geprüft; anschließend steht der CPU-Encoder bereit. Der Fortschritt nennt den tatsächlich verwendeten Encoder pro Titel.
- **NVIDIA:** H.264-/HEVC-Kodierung mit NVENC. MPEG-2 benötigt Quick Sync oder CPU.
- **Intel:** Quick Sync für MPEG-2, H.264 und HEVC, soweit die Funktionstests erfolgreich sind.
- **CPU:** MPEG-2, libx264 beziehungsweise libx265.
- **Qualität:** Schnell, Ausgewogen oder Hoch; bei NVENC entspricht dies den Presets p4, p5 und p6. Standard ist Hoch.

Bei einer notwendigen HDR10-Neukodierung wird libx265 verwendet, damit die expliziten Mastering-Display-/MaxCLL-Daten erhalten bleiben. Das wird im Protokoll genannt. Es ist eine gezielte Ausnahme von NVENC. Dolby Vision und HDR10+ sind in dieser Version gesperrt, weil deren vollständiger Erhalt noch nicht nachgewiesen ist.

## Ohne Neukodierung

„Automatisch“ prüft jeden Videostream und jede ausgewählte Tonspur getrennt. Geeignetes Video wird übernommen, während beispielsweise AAC-Ton separat nach AC-3 umgewandelt wird. „Nie neu kodieren“ stoppt bei ungeeigneten oder nicht ausreichend geprüften Haupt-/Bonusfilmen. Ein neues Menü und ein erforderlichenfalls umgewandeltes Intro sind davon unabhängig.

Eine passende Auflösung allein genügt nicht. Die vollständige Prüfung liest den Film und prüft unter anderem Bildrate, GOPs, Profile, HRD-/Puffergrenzen und Metadaten. Sie kann bei langen Dateien dauern. Diese Prüfung ist bewusst vorsichtig; Material, das ein Computerplayer abspielt, ist dadurch nicht automatisch für eine Video-Disc geeignet.

Vor einer ohnehin nötigen SDR-Umwandlung, etwa Full-HD-AVC nach DVD, entfällt die aufwendige Vollprüfung. Kandidaten für unveränderte Videoübernahme und erforderliche HDR-Prüfungen werden weiter vollständig untersucht. Analysen liegen formatunabhängig im lokalen Cache unter `%LocalAppData%/Brennsuite/media-cache-v2`. Pfad, Dateigröße, Änderungszeit sowie Stichproben am Anfang und Ende identifizieren das Quellmaterial. Eine normale Änderung der Quelldatei verwirft den Cache. Tonspurabwahlen bleiben projektspezifisch.

Der Fortschritt zeigt Gesamtauftrag und aktuellen Arbeitsschritt getrennt. Im normalen Fenster stehen nur eine knappe Meldung wie „Hauptfilm wird gerendert“ und die Prozentbalken. Detaillierte Zeitposition, Geschwindigkeit, Restzeit und technische Befehle stehen im unteren, standardmäßig geschlossenen Bereich „Verlauf und technische Details“ und in der Logdatei. Die Filmphasen sind nach Laufzeiten gewichtet. Die Gesamtanzeige gewichtet Arbeitsschritte näherungsweise; sie ist keine genaue Zeitprognose für den gesamten Auftrag.

## Menüeditor

Buttons und andere Objekte mit Strg-Klick oder über die Ebenenliste mehrfach auswählen. Raster und magnetisches Einrasten lassen sich einschalten; Hilfslinien zeigen gemeinsame Kanten und Mittelpunkte. Ausrichten arbeitet auf der Auswahl. Beim gleichmäßigen Verteilen bleiben erster und letzter Button stehen, die freien Zwischenräume werden gleich groß. Der Inspector trennt Position, Button, Schrift und Aktion. Schrift- oder Buttonformat gezielt auf Auswahl, Seite oder alle Menüseiten übertragen. Ziele und Positionen bleiben dabei erhalten. Buttonfläche und Schrift besitzen getrennte Transparenzwerte.

Bei kopiertem Video werden Kapitel auf den vorherigen geeigneten Einsprungpunkt gelegt. Der Editor zeigt verfügbare Abweichungen nach einer vollständigen Analyse, das Ausgabeprotokoll nennt die tatsächliche Anpassung.

Bei DVD wird zusätzlich das fertig gemultiplexte Video geprüft, auch nach Neukodierung oder Bildratenwechsel. Kapitel und Menübuttons verwenden dessen gemeinsame Einsprungpunkte; zusammenfallende Marken werden zusammengeführt. `result.json` protokolliert die aufgelösten Ziele. Die ursprünglichen Projektmarken bleiben gespeichert. Wiederholte Sequenzheader ermöglichen den Decoderstart an späteren GOPs. Vor erfolgreicher Ausgabe werden Kapitelpositionen gegen die IFO und die Startinformationen aller Video-GOPs geprüft. Beim Brennen vorhandener DVD-Images erfolgt die Dateiprüfung vor jeder Brennerabfrage; sie ist unabhängig von der anschließenden wählbaren Rohlingprüfung und verändert diese nicht.

## Menü- und Formatgrenzen

- DVD ist Standardauflösung: PAL 720×576 oder NTSC 720×480, 16:9. Hochauflösende Quellen werden entsprechend verkleinert. Für DVD sind höchstens 18 Buttons pro Menüseite vorgesehen. DVD-Fokus-/Aktivgrafiken werden auf die begrenzte Subpicture-Palette reduziert; je Zustand sind drei deckende Farben plus Transparenz verfügbar.
- Blu-ray wird in Full HD, UHD in 3840×2160 erzeugt. Die Blu-ray-Interactive-Graphics-Ebene bleibt auch bei UHD 1920×1080. Höchstens 32 Buttons pro Seite.
- Blu-ray-/UHD-Images verwenden hier UDF 2.50. DVD-Images erhalten DVD-gerechte ISO9660-/UDF-1.02-Anordnung. Eine bloße Sammlung von MP4-Dateien wird nicht als Video-Disc ausgegeben.
- Das Startintro bekommt echte DVD-PGC-/NAV-Sperren beziehungsweise Blu-ray-Playlist-/PlayItem-Sperren. Die Einhaltung hängt vom Player ab; Programme können diese Vorgaben ignorieren.
- Für nicht passende Bildraten erfolgt eine Konvertierung ins jeweilige Ausgabeprofil. Die Anwendung ist ein Disc-Authoring-Editor; eine Filmschnitt-Timeline ist nicht enthalten.

## Dateien und Protokolle

Am Ausgabeziel entsteht ein `.brennsuite.log`. Im gewählten Arbeitsordner entsteht ein sichtbarer Unterordner `Brennsuite-Datum-Uhrzeit-Kennung` mit `job.json`, `result.json` und den fertigen Disc-Dateien unter `authored`. ISO und Disc-Ordner werden im Archiv registriert. Die Dateien bleiben erhalten und können für weitere Kopien wiederverwendet werden. Frühere Versionen nutzten versteckte `.brennsuite-...`-Ordner; auch deren `authored`-Verzeichnis lässt sich importieren. Bei Abbruch/Fehler bleibt ein unvollständiges Image unter `.partial` erhalten; es wird nicht als fertige ISO gemeldet. Eine existierende ISO wird nur nach bestätigtem Ersetzen ausgetauscht.

Die Software lädt während des Authorings keine Programme nach und lädt keine Filme hoch. FFmpeg-Eingaben sind auf lokale Datei-/Pipe-Protokolle beschränkt.

## Entwicklung und Lizenz

Der eigene Programmcode steht unter der MIT-Lizenz, Copyright 2026 Digital Audit, Stefan Werner. Für enthaltene Drittanbieterkomponenten gelten deren mitgelieferte Lizenzen. Insbesondere werden die separat ausgeführten FFmpeg-/DVD-Werkzeuge durch MIT nicht umlizenziert; die Herkunft steht in `backend/README.md`.

Voraussetzungen für einen eigenen Build: Windows, .NET 8 Desktop SDK, Node.js und die Werkzeuge FFmpeg/ffprobe, dvdauthor/spumux sowie tsMuxeR. Die JavaScript-Abhängigkeiten mit `npm ci --prefix backend` installieren. Die Werkzeuge gehören nach `tools/bin/ffmpeg`, `tools/bin/dvd`, `tools/bin/tsmuxer`; Node kann unter `tools/bin/node.exe` liegen oder über PATH erreichbar sein. Den eigenen IMAPI-Helper mit `backend/build-native.cmd` und installiertem MSVC/Windows SDK bauen. Anschließend `dotnet build src/Brennsuite.App -c Release`. Binärwerkzeuge, private Medien, Projekte und Testausgaben sind bewusst nicht im öffentlichen Quellcode-Repository enthalten.

DVD-Buttons werden ab Version 0.2 mit einer transparenten farbigen Auswahlkontur markiert. Schrift bleibt im Videobild und wird direkt auf das DVD-Raster gezeichnet. Dadurch vermeidet sie die harte, auf wenige Farben begrenzte Subpicture-Quantisierung. Feine Schreibschriften unterliegen weiterhin der DVD-Auflösung; die Software ersetzt gewählte Schriften nicht automatisch.

## Prüfstand und Entwicklung

Details zu ausgeführten Tests und verbleibenden Grenzen stehen in `docs/VERIFICATION.md`. Physische Prüflinge lieferten unterschiedliche negative Befunde; für 0.3.6 ist ein neuer Prüfbrennlauf mit anschließendem Wohnzimmerplayer-Test offen. Es besteht keine Serienfreigabe. Die synthetischen ISO- und Softwareplayerprüfungen sind keine Zusicherung für jeden Player oder jedes beliebige Quellformat.

Quellcode: `src`, Backend: `backend`. Build: `dotnet build src/Brennsuite.App -c Release`; Regeln: `dotnet run --project tests/Brennsuite.Tests`; WPF-Prüfung: `dotnet run --project src/Brennsuite.App/Verification`.

Open-Source-Komponenten und Herkunft stehen in `backend/README.md`, mit Original-Lizenz in `backend/vendor/discforge/LICENSE`. Die Distribution enthält zusätzliche `licenses`-Dateien für die separat gestarteten Werkzeuge.
