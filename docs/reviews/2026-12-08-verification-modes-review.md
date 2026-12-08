# FilmDisk 0.3.9 – tatsächliche Prüfstufen

Claude Opus 5.5 prüfte am 08.12.2026 den neuen Quellstand `779cc03675ae799289dc5eea1a2cb2c2deba562a` ausschließlich lesend. Ergebnis: kein Blocker. Die vom Nutzer gewünschte Schnellprüfung als Serienvorgabe sowie Full und None sind eine bewusste Änderung gegenüber der vorübergehend erzwungenen DVD-DL-Vollprüfung.

Bestätigte Punkte:

- Alle Stufen durchlaufen vor optionalen Datenvergleichen unverändert Masterbindung, Schichtgrenze, Schreibrate, Schreibposition, Cacheleeren, Track-/Disc-Abschluss, geschlossenen Status, Kapazität sowie aufgezeichnete und physische L0-Kontrolle.
- None besitzt eine leere Datenbereichsliste, Quick die definierten zusammengeführten Proben, Full alle ISO-Sektoren. READ-Aufträge überqueren L0 weiterhin nicht.
- GUI, Core, nativer Aufruf und Quittung verwenden dieselbe Stufe. Die Quittung verlangt exakte Stufe, exakten erwarteten Umfang und alle verpflichtenden Kontrollkennzeichen einschließlich geschlossener Disc.
- Fortschritt und Ergebnis behaupten bei Quick oder None keine Vollprüfung. Abbruch/Wachhund bleiben auch bei None wirksam.
- Vertrag 4 verhindert Vermischung mit alten Helfern. Schnellprüfung ist Standard; gespeicherte ausdrückliche Auswahl bleibt erhalten. Der reine Planaufruf greift auf kein Gerät zu.

Nicht blockierende Hinweise: CLI-Standardänderung auf Quick dokumentieren; beide Bereichsberechnungen bei späteren Änderungen zusammen aktualisieren und gegentesten. Eine bestandene Stichprobe bestätigt keine ungetesteten Filmbereiche oder alle künftigen Rohlinge. Regelmäßige Voll-/Player-Prüfungen innerhalb einer Serie bleiben sinnvoll. Der physische Vollprüflauf mit 0.3.7 bestätigt nicht die neue Quick-Ausgabe.

## Handlungsnotiz

- Auftrag: ausdrücklich freigegebene Prüfstufen umsetzen und unabhängig gegen Pflichtkontrollen prüfen.
- Belegt: Regressionen zunächst fehlgeschlagen; danach 141 Core-Prüfungen inklusive zwölf Native/Core-Vergleichen, 182 WPF-, 96 native Protokoll-, 60 Adapter- und 23 Abschlussprüfungen sowie bestehende weitere Tests bestanden. Paket-Binärhashes abgeglichen; echter lesender Claude-Reviewlauf.
- Nicht getan: kein optisches Gerät angesprochen, kein neuer Rohling, kein neuer physischer Quick-/None-Brennlauf, keine Parallelbrennfunktion.
- Offen: reale Dauer der Schnellprüfung je Gerät; Qualität weiterer Rohlinge und Zielplayer-Kompatibilität.
