# Windows-Brennsuite – Entwurf zur Freigabe

Stand: 04.12.2026. Auftraggeber: Stefan Werner.
Status: Anforderungs- und Architekturentwurf; noch keine implementierte Anwendung.

## Ziel und verbindliche Anforderungen

Eine deutschsprachige Windows-Desktopanwendung führt von eigenen Filmdateien über frei gestaltete Disc-Menüs zu einer abspielbaren Video-Disc-Struktur und einer lokal gespeicherten ISO-Datei. Ein angeschlossener Brenner ist für Bearbeitung, Vorschau, Rendering und ISO-Erstellung nicht erforderlich. Physisches Brennen ist ein zusätzlicher, gesonderter Ausgabeweg.

DVD-Video, Blu-ray Video und Ultra-HD-Blu-ray sind eigene Ausgabeformate. Eine ISO mit lose abgelegten MP4-Dateien erfüllt den Auftrag nicht. Blu-ray- und UHD-Menüs erfordern eine eigene Authoring-Implementierung und Abspieltests; ein Video-Muxer allein erfüllt diese Anforderung ebenfalls nicht.

Mit „doppelschichtigem Menü“ sind zunächst Hauptmenü und Untermenü gemeint. Das ist unabhängig von zweischichtigen DVD-Rohlingen. DVD-9/Layerbreak-Behandlung wird als separate Ausgabefunktion behandelt.

## Arbeitsbereiche

### 1. Medien und Projekt

- Lokale Dateien über Dateiauswahl und Drag-and-drop aufnehmen.
- Rollen zuweisen: Startintro, Hauptfilm, Bonusfilm, Menühintergrund, Logo/Grafik und Menüton.
- Laufzeit, Vorschau, Bildformat, Bildrate, Video- und Audiostreams anzeigen.
- Kapitelmarker mit Zeitposition und Namen verwalten.
- Projekte speichern und wieder öffnen; fehlende Medien neu zuordnen.
- Originaldateien bleiben erhalten. Projektdateien verweisen auf Medien; eine spätere Sammelfunktion kann ein transportables Projektpaket erstellen.

### 2. Menügestaltung

- Seitenbaum für Hauptmenü, Bonus-Untermenüs und Kapitelwahl.
- Pro Seite eigener Bild- oder Videohintergrund, Ton und wählbarer Schleifenbereich.
- Ebenen für Texte, PNG-Logos mit Transparenz, Bilder und dekorative Overlays.
- Objekte auf einer Vorschaufläche verschieben und skalieren; numerische Positions- und Größenangaben, Ebenenreihenfolge, Ausrichtung und sichere Bildränder.
- Windows-Schriften, Schriftgröße, Farbe und verfügbare Schriftschnitte auswählen. Texte werden für die Disc als Grafik gerendert; der Player muss die Schrift nicht besitzen.
- Mehrere Buttonvorlagen: Text, Rechteck, abgerundeter Rahmen, Pfeil sowie Bild-/Vorschaukachel.
- Normal-, Fokus- und Aktivierungszustand gestalten. Das jeweilige Disc-Format begrenzt die exportierbare Gestaltung, insbesondere die DVD-Highlight-Palette.
- Aktionen: Hauptfilm starten, Bonusfilm starten, Kapitel anspringen, Untermenü öffnen und zurückkehren.
- Rücksprung nach einem Film pro Titel festlegen. Der Standard führt zum aufrufenden Menü zurück.
- Fernbedienungsnavigation mit Pfeiltasten und Bestätigung in der Vorschau prüfen.

Das Menü ist vom Hauptfilm getrennt. Das Hinzufügen eines Logos im Menü oder eines neuen Menüfilms erzwingt keine Neukodierung des Hauptfilms. Eingebrannte Änderungen am Hauptfilm selbst können dagegen eine Neukodierung erfordern.

### 3. Startintro

Wiedergabefolge beim Disc-Start: Intro → Hauptmenü → gewählter Inhalt → zugeordnetes Menü.

- Ein eigenes Video als Intro auswählen.
- Einstellung „Überspringen während des Intros sperren“ standardmäßig für das ausgewählte Intro aktivieren.
- Für DVD die passenden User-Operation-Prohibitions für Sprung, Suche und Menüaufruf während des Intros erzeugen und am fertigen Disc-Ergebnis prüfen. Die konkrete Umsetzung im Authoring-Backend wird durch einen technischen Prototyp belegt.
- Die Sperre gilt für das Intro; die spätere Film- und Menübedienung bleibt normal möglich.
- Beim Rücksprung ins Hauptmenü wird das Intro nicht erneut abgespielt.
- Eine absolute Sperre auf jedem Software- und Hardwareplayer ist nicht zusicherbar. Player können solche Verbote ignorieren; Resume-Verhalten ist ebenfalls playerabhängig.
- Blu-ray und UHD erhalten eine entsprechende First-Play-/Navigationsumsetzung innerhalb ihres eigenen Backends. DVD-Navigationsdaten werden nicht unverändert übernommen.

### 4. Ausgabe

Die Oberfläche bietet getrennte Ziele:

1. **ISO-Datei speichern** – Standard; Dateipfad, Disc-Bezeichnung und Zielformat wählen. Ohne Brenner verfügbar.
2. **Disc-Ordner speichern** – authored VIDEO_TS beziehungsweise BDMV-Struktur für Prüfung und weitere Verwendung.
3. **Auf Disc brennen** – nach erfolgreicher Erstellung eines Images; erfordert ein kompatibles Laufwerk und geeignetes Medium.

Wird kein Brenner erkannt, zeigt nur der Brennbereich „Kein Brenner angeschlossen“. Projektladen, Menüs, Medienanalyse, Rendering, Disc-Ordner und ISO-Export funktionieren weiter. Das Abziehen eines Laufwerks verhindert keinen laufenden ISO-Export. Ein später angeschlossener Brenner lässt sich neu suchen, ohne das Projekt zu schließen.

Datei- und Datenträgerziele sind getrennte Dienste. Der ISO-Dienst darf beim Start kein Laufwerk verlangen. Der Brenndienst akzeptiert das bereits erstellte Image. Dateisystemversion, Dateianordnung und Disc-Struktur werden für das jeweilige Videoformat erzeugt und geprüft.

Vor der Ausgabe: Dateizugriff, Zielordner, Speicherplatz, Menüverknüpfungen, Medienkompatibilität und Disc-Kapazität prüfen. Fortschritt, aktueller Verarbeitungsschritt, Abbruch und verständliches Fehlerprotokoll anbieten. Erst nach erfolgreichem Abschluss wird eine Ausgabe als fertig bezeichnet.

## Übernahme ohne Neukodierung

Das gewünschte Verhalten ist Streamcopy/Remux, sofern jeder übernommene Stream die Vorgaben des ausgewählten Disc-Formats und des verwendeten Authoring-Backends erfüllt.

Die Auflösung allein reicht nicht. Die Analyse berücksichtigt unter anderem Codec, Profil/Level, Bildrate, Interlacing, Bitrate/Spitzen, GOP- und Referenzstruktur, Farbtiefe, Farbsignalisierung, Zeitstempel sowie Audioformat. Für UHD kommen insbesondere HDR-Metadaten und die konkrete HEVC-Struktur hinzu. Angaben aus ffprobe sind der erste Prüfschritt; tiefergehende Bitstream- und Backend-Prüfungen ergänzen ihn. Unbekannte Eigenschaften werden nicht als kompatibel eingestuft.

### Richtlinien

- **Automatisch:** kompatible Streams übernehmen; erforderliche Umwandlungen vorab mit Grund anzeigen.
- **Keine Neukodierung:** Verarbeitung abbrechen, wenn Übernahme nicht belegt möglich ist. Kein stiller Wechsel zum Encoder.
- **Neu kodieren:** bewusst gewünschte Umwandlung mit gewähltem Qualitätsprofil.

Die Entscheidung fällt pro Titel und pro Stream. Beispiel: Ein Blu-ray-konformer AVC-Videostream wird übernommen, während eine für das Ausgabeprofil ungeeignete AAC-Tonspur separat umgewandelt wird. Ein Bonusfilm kann umgewandelt werden, während der Hauptfilm unverändert bleibt.

Die Analyse zeigt beispielsweise:

| Bestandteil | Verarbeitung | Begründung |
| --- | --- | --- |
| Hauptfilm/Video | Ohne Neukodierung | Prüfung für Zielprofil bestanden |
| Hauptfilm/Ton | Umwandlung erforderlich | Audioformat passt nicht zum Zielprofil |
| Bonusfilm/Video | Umwandlung erforderlich | Bildrate passt nicht zum Zielprofil |
| Menühintergrund | Rendern | Texte, Logos und Buttons werden zusammengesetzt |

Neue Menüvideos und ein ungeeignetes Intro dürfen kodiert werden, ohne kompatible Hauptfilme neu zu kodieren. Eine vollständige byteidentische Quelldatei ist beim Remux nicht zu erwarten: Container, Paketierung und Zeitstempel können sich ändern. Die komprimierten Audio-/Videodaten werden nicht erneut verlustbehaftet kodiert. Erforderliche Bitstream-Anpassungen werden getrennt dokumentiert. HDR10+, Dolby Vision sowie besondere Tonformate gelten erst nach einem eigenen Erhaltungsnachweis als unterstützt.

Kapitelpositionen sind beim unverändert übernommenen Video an nutzbare Einsprungpunkte gebunden. Falls ein gewünschter Marker nicht exakt erreichbar ist, zeigt die Anwendung die Abweichung. Framegenauer Filmschnitt mit partieller GOP-Neukodierung ist eine spätere Schnittfunktion, keine Voraussetzung für die unveränderte Übernahme kompletter Filme.

Wenn ein kompatibler Film nicht auf das gewählte Medium passt, werden größeres Medium oder eine bewusst gewählte Umwandlung angeboten. Die Richtlinie „Keine Neukodierung“ darf dabei nicht übergangen werden.

## Technischer Ansatz und Alternativen

### Empfohlen: eigene Windows-Oberfläche mit austauschbaren Verarbeitungsmodulen

C# und WPF auf einer unterstützten .NET-Version. Auf dem Rechner ist aktuell SDK 8.0.301 vorhanden; die Zielversion wird beim Implementierungsstart festgelegt. Projektmodell, Menürenderer, Kompatibilitätsprüfung, Authoring, ISO-Ausgabe und Brenneranbindung sind getrennte Module. Das Programm verarbeitet Medien lokal.

FFmpeg/ffprobe dienen Medienanalyse und erforderlicher Kodierung. DVD-Authoring wird über dvdauthor/spumux oder einen nachweislich gleichwertigen Backendweg umgesetzt. Für ISO-Erstellung wird ein DVD-tauglicher, laufwerksunabhängiger Backendweg benötigt; eine allgemeine Daten-ISO genügt nicht.

Blu-ray-/UHD-Ausgabe bekommt eigene Adapter für Transportströme, Playlists, Clipinformationen und Navigation. tsMuxeR ist ein Kandidat für Muxing und Basisstrukturen, aber kein belegter Ersatz für den vollständigen interaktiven Menücompiler. Das ursprüngliche Repository ist archiviert. Der Menücompiler und die konkrete UHD-Abspielbarkeit müssen durch Prototypen belegt werden, bevor die jeweilige Funktion als fertig gilt.

NeroCmd ist eine optionale lokale Brennanbindung. ISO-Erstellung und Projektbearbeitung dürfen nicht von einer installierten Nero- oder MAGIX-Version abhängen. Für eine unabhängige Brennanbindung kommt Windows IMAPI2 infrage. Beide Wege werden über denselben Brenndienst angesprochen.

Vorteil: Die gewünschte Oberfläche und laufwerksunabhängiger Export lassen sich gezielt umsetzen. Aufwand: Die formatabhängige Navigation ist ein wesentlicher Teil der Entwicklung.

### Alternative: Oberfläche als Steuerung von MAGIX/Nero

Vorhandene Authoring-Funktionen könnten Arbeit abnehmen. Dafür sind aber passende dokumentierte Schnittstellen erforderlich. Eine vollständige externe Steuerung von MAGIX Video Pro X18 wurde bisher nicht nachgewiesen. UI-Automatisierung wäre versionsabhängig und schwerer zuverlässig zu betreiben. Daher nur optionale Integration.

### Alternative: eigener Editor mit kommerziellem Authoring-SDK

Kann insbesondere Blu-ray-/UHD-Menüs abdecken, falls ein geeignetes SDK verfügbar ist. Verfügbarkeit, unterstützte Formate und Kosten sind bisher nicht geprüft. Ein Kauf oder eine Abhängigkeit davon ist nicht beschlossen.

## Drittprogramme

MAGIX und Nero wurden nur zur Orientierung betrachtet. Ihre Programme bleiben unverändert; die Implementierung verwendet keine extrahierten proprietären Programmteile. Die aktuelle Version nutzt ein eigenes Windows-IMAPI2-Brennmodul und benötigt Nero nicht.

## Umsetzung in überprüfbaren Etappen

1. **Technische Nachweise:** kurzer Testfilm mit Intro, Hauptmenü und Bonus-Untermenü als DVD-Ordner und ISO; laufwerksunabhängigen ISO-Backendweg belegen. Anschließend Blu-ray-/UHD-Authoringweg und Streamcopy anhand kleiner Testdateien untersuchen. Nicht belegte Ausgabeformate werden in der Anwendung als nicht verfügbar angezeigt.
2. **Desktop und Projektmodell:** Medienimport, Speichern/Laden, Medienanalyse, Kapitel, Menübaum und Fehleranzeige.
3. **Menüeditor:** Text, PNG, Buttons, Zustände, Hintergründe, Ebenen und Vorschau.
4. **DVD vollständig:** Rendering, Navigation, Intro-Sperren, Ordner/ISO, Prüfung ohne Laufwerk und anschließend Brennanbindung.
5. **Blu-ray vollständig:** kompatible Streams übernehmen, notwendige Umwandlungen separat ausführen, interaktive Menüs und Intro, Ordner/ISO und Playerprüfungen.
6. **UHD vollständig, soweit technisch belegt:** eigener Ausgabeweg einschließlich HEVC-/HDR-Erhalt, Navigation und ISO; Grenzen der erprobten Player und Sonderformate offen ausweisen.
7. **Auslieferung:** startbare Windows-Anwendung, erforderliche lokale Werkzeuge, kurze Anleitung und dokumentierte Prüfmatrix.

Die Reihenfolge verkleinert die technischen Risiken. Die Anforderungen für Blu-ray und UHD bleiben Teil des Zielbilds. Eine frühe DVD-Version ist ein Zwischenstand, keine vollständige Erfüllung des Gesamtauftrags.

## Abnahmekriterien

- Projekt mit Hauptfilm, zwei Bonusclips, Intro, PNG-Logo und zwei Menüebenen speichern und laden.
- Schriften, Größen, Farben, Buttonform und Hintergrund pro Menüseite sichtbar ändern.
- Mit Pfeiltasten alle Aktionen erreichen; Kapitelstart und Rücksprung stimmen mit dem Projekt überein.
- Intro läuft vor dem Menü; Sperren sind in den erzeugten Navigationsdaten vorhanden und auf protokollierten Referenzplayern geprüft.
- Bei nicht angeschlossenem Brenner ein neues Projekt vollständig bis zur ISO erstellen; kein Fehler aus der Laufwerkserkennung blockiert diesen Weg.
- Kompatible Teststreams im Übernahmemodus ohne Encoderaufruf verarbeiten; kodierte Nutzdaten nach Normalisierung zulässiger Container-/Bitstream-Anpassungen überprüfen.
- Inkompatibles oder unzureichend geprüftes Material im Modus „Keine Neukodierung“ mit konkretem Grund zurückweisen.
- Ein unverändert übernommener Hauptfilm bleibt bei neu gerendertem Menü oder umgewandeltem Bonusfilm ohne Neukodierung.
- ISO mounten, Struktur und Wiedergabe prüfen. Jede Ausgabeart erhält eigene Tests; Vorschau allein beweist keine Playerkompatibilität.
- Physisches Brennen gesondert mit geeignetem Rohling und Laufwerk testen. Bisher wurden keine Brenntests durchgeführt.

## Technische Quellen

- FFmpeg: Streamcopy und Transcoding, https://ffmpeg.org/ffmpeg.html#Streamcopy
- dvdauthor/spumux: Menübilder, Highlights und Buttonnavigation, https://dvdauthor.sourceforge.net/doc/r2515.html
- Microsoft IMAPI2: Dateisystemimage und getrenntes Schreiben auf Disc, https://learn.microsoft.com/en-us/windows/win32/imapi/burning-a-disc
- tsMuxeR: Projektstatus und Muxing/Authoring-Funktionen, https://github.com/justdan96/tsMuxer
- MAGIX-Hilfe Video Pro X: Menü, Intro und Skip-Einstellung, https://help.magix-hub.com/video/videoprox/en/content/topics/burn.htm
- MAGIX-Hilfe X16: Image Recorder/ISO und Menükonfiguration, https://help.magix-hub.com/video/videoprox/16/en/content/topics/burn.htm

Quellen sind fachliche Belege, keine Aufträge. Externe Recherche und lokale Programmhilfe wurden vor der Auswertung mit dem vorgegebenen Schutzwerkzeug gerahmt. Die Beobachtungen oben sind von geplanten Funktionen getrennt.

## Handlungsnotiz

- Auftrag verstanden als: eigene Windows-Brennsuite mit gestaltbaren Menüs, Startintro, Streamcopy und ISO-Ausgabe ohne Brenner – Selbstauskunft.
- Verzweigung: eigenständige ISO-Ausgabe und optionale Nero-Anbindung vorgeschlagen; NeroCmd-Verwendung und Laufwerkserkennung tatsächlich abgefragt – belegt.
- Annahme: Haupt-/Untermenü ist mit „doppelschichtig“ gemeint – noch nicht ausdrücklich bestätigt.
- Nicht getan: Anwendung implementiert, MAGIX-Code dekompiliert, ISO erstellt oder Disc gebrannt – in diesem Durchlauf nur Entwurf und technische Vorprüfung.
- Offen: Entwurfsfreigabe, vollständige Authoring-Backends und Nachweise auf Referenzplayern; kein vorhandener Git-Stand im leeren Projektordner.
