# DVD-DL: unabhängiges Review der Version 0.3.7

Am 08.12.2026 hat Claude Opus 5.5 den neuen Quellstand in einem isolierten Checkout ausschließlich lesend geprüft. Zwei Reviewdurchläufe: zuerst `30e1fd2`, nach Korrekturen `5f26cb87288ca0438107f353d5b6a3b67f1ab50f`. Keine Codeänderungen oder Gerätezugriffe durch Claude. Die Umsetzung und Testausführung lagen beim koordinierenden Codex-Lauf.

## Ergebnis

Der abschließende Reviewer fand im geänderten Code keinen verbleibenden Blocker für die Bereitstellung als korrigierte, **physisch nicht qualifizierte** Software. Keine Serienfreigabe. Die ursprüngliche Ursache physischer L-EC-Lesefehler ist damit nicht bewiesen.

| Befund | Entscheidung und Nachweis |
|---|---|
| Gekürzte Sense-Zusatzdaten wurden zu streng verworfen | Korrigiert: verfügbare Pflichtfelder auswerten, optionale Kürzung getrennt protokollieren; Regressionen für feste/Deskriptorantworten. Reviewer bestätigt behoben. |
| Verlustbehaftete Einheitenumrechnung plus exakter Geschwindigkeitsvergleich | Korrigiert: gemeinsame Umrechnung, höchstens 3 kB/s Quantisierungstoleranz; verschiedene gemeldete Raten und gröbere Abweichungen getestet. Reviewer bestätigt ausreichend behoben. |
| NWA möglicherweise vor Cachebestätigung veraltet | Vorsorglich NWA nach bestätigtem synchronem Cacheleeren prüfen, weiterhin exakt vor CLOSE TRACK. Kein Nachweis, dass dies früher tatsächlich auftrat. |
| Verspäteter Abbruch verwirft bestätigten Erfolg | Korrigiert und mit tatsächlicher Meldungszustandsklasse getestet; nur bestätigter fehlerfreier Prozessabschluss hat Vorrang. |
| Fehlerhafte Statuszeile beendet Prozessüberwachung | Korrigiert: Fehler merken, weiter bis Prozessende lesen, keine Erfolgsmeldung. Regression mit anschließender gültiger Fortschritts-/Fertigmeldung. |
| Watchdog kann nach Schreibende auslösen | Atomarer Zustandswechsel; Abbruchgate zusätzlich mit lokalem IDispatch-Dummy über tatsächliche native Funktionen geprüft. Reviewer bestätigt behoben. |
| Eigene Freigabebefehle nach fehlender Gerätebereitschaft | Unterbunden; Regression zunächst fehlgeschlagen, nach Korrektur bestanden. Grenzen des Windows-Prozessendes ausdrücklich offengelegt. |
| Feste Erfolgsfelder in der Quittung | Nachprüfung: kein falscher Erfolgspfad; Felder bestätigen den ausschließlich nach Pflichtprüfungen erreichbaren Rückkehrpfad. Reviewer zieht die anfängliche Einstufung als Codefehler zurück. Unbenutzter C#-Parameter entfernt. |

## Verbleibende Grenzen und Hinweise

- Ein zurückgestellter Fehler kann die Bereitschaftsprüfung beim Aufräumen beenden. Dann gibt es bewusst keine weiteren eigenen Entnahme-/Freigabebefehle. Ob ein bestimmtes Gerät nach Windows-Bereinigung verriegelt bleibt, ist **nicht geprüft**. Ein erneuter begrenzter Bereitschaftsversuch im reinen Fehler-Aufräumpfad wäre ein weiterer Verbesserungsansatz; keine automatische Wiederholung von Filmdaten oder fehlerhaften Prüflesevorgängen.
- Die reale Kombination von `WindowsDvdDlDevice`, `IDiscRecorder2Ex`, USB-/Gerätetreiber und physischer Disc wurde hier nicht ausgeführt. Tests decken portable Adapterfunktionen, das echte CancelWrite-Gate sowie den realen Windows-Schreibmotor mit virtuellem Recorder ab. Der Watchdog-Thread ist nicht mit einem hängenden physischen Treiber getestet.
- MODE SENSE bestätigt eine gemeldete Rate, keine unabhängig gemessene Laser-/Schreibgeschwindigkeit. Nicht unterstützte Antworten führen vor Datenübertragung zur Abweisung.
- Fehlerhafte Statusmeldungen verhindern auch nach ansonsten erfolgter Brennung einen Prüferfolg; das private Diagnoseprotokoll bleibt dafür maßgeblich.
- Ein nachfolgender physischer Prüfbrennlauf benötigt vollständigen Datenvergleich und Player-Abnahme. Kein solcher Lauf gehört zu dieser gerätefreien Prüfung.

## Gerätefreie Nachweise

71 native Protokollprüfungen, 50 Adapter-/CancelWrite-Gate-Prüfungen, 23 Abschluss-/Bereinigungsprüfungen, 103 Core- und 182 WPF-Prüfungen bestanden; zusätzliche Fehlercode-/Argument-, DVD-Sicherheits-/Layer-/Menütests ebenfalls bestanden. Mutation mit SET-STREAMING-Schreibwert null wird erkannt. Vollständiges 6,49-GB-Master mit realem Windows-IWriteEngine2 ausschließlich virtuell übertragen: 99.056 WRITE-Aufrufe, keine LBA-/Pufferfehler oder schichtübergreifenden Befehle, SHA256 identisch zur Quelle. Siehe [Prüfstand](../VERIFICATION.md).

## Handlungsnotiz

- Auftrag: unabhängige Zweitsicht auf neue DVD-DL-Kontrollen und Nachprüfung der Korrekturen.
- Belegt: zwei echte Claude-CLI-Reviews, danach lokaler Quellvergleich, Testausführung und Binärabgleich durch Codex.
- Nicht getan: kein Gerätezugriff, kein neuer Rohling, keine physische Qualitäts-/Serienfreigabe.
- Offen: physische Fehlerursache, Treiber-/Geräteverhalten in den genannten Fehlerpfaden.
