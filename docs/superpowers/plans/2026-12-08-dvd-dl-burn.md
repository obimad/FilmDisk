# Verbindliche DVD+R-DL-Schichtgrenze

**Auftrag:** Den geprüften Master mit seiner geplanten nicht nahtlosen Zellgrenze direkt in FilmDisk brennen. Keine automatische Halbierung und kein stiller Rückfall auf einen anderen Brennweg.

**Architektur:** Die bestehende ISO-Prüfung validiert Master-Protokoll, SHA256 und Zellgrenze und liefert die Brennparameter an C#. Für DVD+R DL nutzt der native Helfer den niedrigen Windows-Schreibmotor `IWriteEngine2`; der automatische Formatwriter bleibt für andere Medien bestehen. Ein separat testbarer Ablauf setzt MMC-Struktur 0x20, liest sie vor dem Schreiben zurück, schreibt die ISO, schließt Track/Disc und prüft anschließend physische Geometrie und den Wechselbereich. Erst danach darf ein Erfolg ausgegeben werden. Ein nicht unterstützter oder abweichender Wert führt zum Fehler.

**Grenzen:** Nur leere DVD+R DL/OTP, keine DVD-R DL, keine Wiederbeschreibung oder automatische Löschung. Ein Master ohne gültiges Protokoll wird abgewiesen. Lesefehler dürfen nicht als bestandene Prüfung erscheinen. Der erste reale Brennlauf und die Wohnzimmerplayer-Abnahme bleiben ausdrücklich erforderlich; es wird kein Rohling ohne Brennauftrag beschrieben.

## Umsetzung und Nachweise

- [x] Failing Tests für die Parameterweitergabe und die Reihenfolge Setzen → Rücklesen → Schreiben → Finalisieren → physisch Prüfen; Abbruch bei Abweichung, ungültigem Master, falschem/benutztem Medium und Lesefehlern.
- [x] ISO-Dateiprüfer und Core liefern einen gebundenen DVD-DL-Brennplan; beide App-Brennwege benutzen ihn. Direkte Ausgabe darf erst nach erfolgreicher Masterprüfung brennen.
- [x] Native, unabhängig testbare DVD-DL-Steuerung und IMAPI-Schreibmotor integrieren; keine automatische L0-Berechnung. Schreibquelle während des Vorgangs gegen Änderungen sperren.
- [x] Pflichtprüfung von Schichtgrenze und Wechselbereich; zusätzliche gewählte Schnell-/Vollprüfung mit echter Fortschrittsanzeige und Fehlern.
- [x] Native und C#-Tests, bestehende DVD-/Brennregressionen und App-Build ausführen. Auch die native SHA256-Routine wurde an der vollständigen tatsächlichen Master-ISO geprüft, ohne Recorder-Zugriff.
- [x] Version 0.3.4 separat paketieren, Desktop-Verknüpfungen aktualisieren, geänderten Brennablauf dokumentieren und öffentliche Quellen ohne private Daten synchronisieren.
- [x] Positive Read-only-Geräteprobe mit eingelegtem DVD+R-DL-Medium; kein Schreibbefehl. Nach dem Clientnamen-Hotfix 0.3.5 bestanden auch der echte Acquire-/Release-Aufruf am ausgewählten Brenner und 47 native Prüfungen. Die physische Brennabnahme bleibt davon getrennt.
- [ ] Erster kontrollierter Brennlauf auf frischem DVD+R DL und anschließende Daten-/Wohnzimmerplayer-Abnahme. Kein automatischer Brennstart nur durch die Softwarebereitstellung.

## Technische Quellen

- Microsoft: `IDiscRecorder2Ex`, `IWriteEngine2::WriteSection`, `SendDvdStructure`; installierte Windows-SDK-Header und MMC-Kommandostrukturen.
- Die vorliegende physische DVD wurde bei L0=1.584.896 statt 1.635.648 Sektoren gebrannt. Dieser Unterschied und die Lesefehler dienen als Regression; private Prüfartefakte werden nicht veröffentlicht.
- Fremdcode wurde nur als Protokollreferenz gelesen. Es wird kein GPL-Quelltext in das MIT-Projekt übernommen.
