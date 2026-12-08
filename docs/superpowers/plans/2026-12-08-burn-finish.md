# Brennabschluss, Prüfzugriff und Auswerfen

**Auftrag:** Aktuellen DVD-Prüfling lesend untersuchen; nach einem Brennlauf Schublade öffnen, damit die frisch beschriebene Disc nicht automatisch im Player startet. Fehlgeschlagene Prüfungen bleiben Fehler.

**Befund:** Der letzte Auftrag endet vor der Leseprüfung mit Sense 0B/4E/00 beim Abschluss. Der aktuelle Prüfling meldet Disc-/Sitzungsstatus 1/1 (offen), keine abgeschlossene DVD. AutoPlay nach Fehlerfreigabe beweist keine Verursachung des vorangegangenen Fehlers. Core übergibt immer --no-eject; der DL-Sonderpfad kehrt vor dem allgemeinen Eject-Code zurück.

**Umsetzung:** Einheitliche Auswurfvorgabe für App und Helfer. Beim DL-Brennweg MCN und exklusiven Zugriff bis zum Ende von Abschluss und Prüfung halten; Medienentnahme erlauben und Auswurf vor erneuter Aktivierung der Medienerkennung veranlassen. Auch beim Abbruch nach Schreibbeginn kontrolliert aufräumen und Auswurffehler getrennt protokollieren, ohne den ursprünglichen Fehler zu verdecken oder Erfolg auszugeben. Nach einem nicht bereiten Laufwerk keine unkontrollierten Abschlussbefehle senden.

**Abschlussdiagnose:** Eindeutige Kommandonamen und Sense-Bedeutungen protokollieren. Schreibmotor vor Abschlussbefehlen als beendet bestätigen. Abschlusskommandos sequenziell mit Bereitschaftsprüfung; nur ausdrücklich als überlappend abgebrochene Nicht-Daten-Kommandos begrenzt erneut versuchen, ohne Schreibdaten erneut zu senden und ohne unvollständige Disc als abgeschlossen zu akzeptieren. Tatsächlicher Abschlussstatus, Schichtgrenze und Datenprüfung bleiben zwingend.

- [x] Regressionsprüfungen zuerst: Auswurfstandard, Erfolg/Fehler/Cancellation, Freigabereihenfolge, Originalfehler bleibt erhalten, kein Erfolg bei offener Disc.
- [x] Native Abschluss-/Bereinigungssteuerung integrieren; keine Player-Prozesse pauschal beenden, AutoPlay-Einstellungen des Systems nicht ändern.
- [x] Core-Aufruf und Abschlussmeldungen auf Auswurf umstellen; beide App-Brennwege benutzen dieselbe Vorgabe.
- [x] Native/Core-Tests und App-Build ausführen, getrennte Version 0.3.6 bereitstellen, Verknüpfungen und öffentliche Quellen aktualisieren.
- [x] Ergebnis der aktuellen lesenden Disc-Prüfung gesondert dokumentieren. Keinen weiteren Rohling oder die offene Sitzung ohne Brenn-/Reparaturauftrag beschreiben.

Prüfstand: 58 native DVD-DL-, 23 Bereinigungs-, 91 Core- und 182 WPF-Prüfungen bestanden; Vertragstests gegen das ausgelieferte Modul wiederholt. Neuer Helfervertrag Version 2. Schubladenprobleme werden in beiden Oberflächenwegen getrennt von erfolgreichem Schreiben/Prüfen angezeigt. Die aktuelle offene Disc wurde nicht verändert.

Der Auswurffix beweist für sich keine Behebung sämtlicher Geräte-/Medienfehler. Ein erfolgreicher physischer Brennabschluss mit Datenprüfung bleibt erforderlich.
