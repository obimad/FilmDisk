# Authoring-Backend

Die WPF-Anwendung startet `bridge.cjs` mit einer lokalen Jobdatei. Protokoll und Fortschritt kommen als JSON-Zeilen. Projektpfade werden als Argumente übergeben, niemals als Shellcode.

`vendor/discforge` enthält MIT-lizenzierte Core-Bausteine aus https://github.com/holdenitdown/Disc-Forge-Studio, Commit `0e67f7b132be099181612bd231e037f7bc3bd1a3`. Original-Lizenz liegt bei. Verwendet werden insbesondere HDMV-Befehle, IG-Grafikkompilierung, Blu-ray-Strukturpatches sowie DVD-ISO-Layout. Eigene Ergänzungen: freie Menüpläne, vorgerenderte/hardwarekodierte Menüclips, titelbezogene Rücksprünge und gesperrtes DVD-Intro. Die ursprüngliche Electron-Oberfläche wird nicht verwendet.

Abhängigkeit: @napi-rs/canvas 1.1.0, siehe package-lock.json. Die externen dvdauthor/spumux-Programme unter tools/bin/dvd stammen aus dem offiziellen DiscForge-v1.0.0-Release (Installer nur als Archiv entpackt, SHA256 191753c45cd3bf1624d0a63565f41a86800525687766cdb7a74ec710d454301d). Diese Programme sind GPL-lizenziert und werden als separate Prozesse angesprochen. Quellen: https://github.com/ldo/dvdauthor und https://sourceforge.net/projects/dvdstyler/files/dvdstyler/. tsMuxeR 2.7.0: https://github.com/justdan96/tsMuxer, Apache-2.0.

Das native Brennmodul basiert auf dem MIT-lizenzierten `native/dfburn/dfburn.cpp` desselben DiscForge-Commits. Die angepasste Quelle liegt unter `vendor/discforge/native/dfburn.cpp`; `build-native.cmd` baut sie mit dem vorhandenen MSVC und Windows SDK nach `tools/bin/dfburn.exe`. Ergänzt wurden vollständige IMAPI-Datenüberprüfung, FilmDisk-Clientname und korrigierter UTF-8-Puffer. Die Oberfläche verwendet ausschließlich Auflisten und ISO-Brennen; sie bietet kein automatisches Löschen von Rohlingen. Nero wird nicht aufgerufen.

`progress.cjs` verarbeitet FFmpeg-Protokollblöcke aus `-progress pipe:1`. `progress-test.cjs` prüft auch über Datenpaketgrenzen geteilte Ausgabezeilen und optional einen echten FFmpeg-Lauf. `disc-tools.cjs` verpackt vorhandene Disc-Verzeichnisse ohne Encoderaufruf in eine ISO.
