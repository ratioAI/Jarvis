# Changelog

Wichtige Änderungen an Jarvis. Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach [SemVer](https://semver.org/lang/de/).

## [0.3.0] – 2026-12-27

### Neu

- Intro nach dem Anmelden: Das Katzenzimmer bleibt dunkel, bis alles geladen ist. Dann gehen die Lichterketten im Takt der Musik an und aus. Auf dem großen Einsatz leuchtet alles und das Haustier wacht auf; nach 30 bis 40 Sekunden bleibt das Licht gleichmäßig an, und der Startbildschirm erscheint. Takt und Einsatz erkennt Jarvis in jeder eigenen Musikdatei selbst. Jede Taste außer den Richtungen überspringt. Einstellbar unter Einstellungen → Ton; nach einem Neustart durch den Wächter kommt kein Intro.
- Die Startmusik läuft nach dem Intro in der Konsole leise weiter. Startet ein Spiel, Streaming, der Browser, der Desktop-Modus oder Ein/Aus, blendet sie aus; danach geht sie an derselben Stelle weiter. Abschaltbar unter Einstellungen → Ton.
- Zwei Aussehen unter Einstellungen → Bild: „Dunkel“ und „Hell“. Der Wechsel gilt sofort.
- Haustier auf dem Startbildschirm: Jarvis spielt eigene Bildfolgen aus dem Ordner `pet` ab. Es wacht beim Start mit den Lichtern auf, schaut sich um und legt sich wieder hin, sitzt oder steht später neben dem Titel, schaut mal hierhin und mal dorthin, horcht, blickt manchmal etwas traurig auf den Boden, schaut zu Meldungen hoch, läuft umher und schläft vor „Bildschirm aus“ in fünf Haltungen ein. Für das Zimmer am Abend und am Tag kann es eigene Bilder mit passendem Licht, Schatten und Spiegelung geben; beim Start fällt das Licht der Lichterketten auf sein Fell. Die Grafikkarte rechnet Zwischenbilder, damit es sich so flüssig bewegt, wie der Bildschirm zeigen kann. Schalter unter Einstellungen → System; ohne den Ordner ändert sich nichts.
- Haustier streicheln mit ZR oder F4: Es legt die Ohren an, schließt die Augen, reckt das Kinn und schnurrt. Schläft es, schläft es schnurrend weiter. Dafür braucht der Ordner `pet` die neuen Folgen aus der README.
- Werbeblocker im Browser: Bekannte Werbe- und Popup-Netze werden nicht geladen. Abschaltbar unter Einstellungen → System.
- Updates kommen von selbst: Jarvis sucht nach dem Start und alle zwei Stunden, lädt außerhalb von Spielen und Streaming und startet zum Installieren neu, wenn der Startbildschirm drei Minuten unbenutzt ist. Sonst kommt das Update beim nächsten Anmelden. Abschaltbar unter Einstellungen → System. Eine Version, die der Wächter wegen Abstürzen zurückgeholt hat, kommt nicht von selbst wieder.

### Geändert

- Läuft auch unter Windows 10 ab 22H2. Fehlt dort WebView2 für den Browser, sagen es das Setup-Skript und die Konsole.
- Neuer Hintergrund: ein weihnachtliches Katzenzimmer mit Tannenbaum, Kratzbaum, Fensterbank und Lichterketten, die sich im Holzboden spiegeln. Das dunkle Aussehen zeigt es am Abend, das helle am Tag. Auf Seiten mit viel Text ist es unscharf.
- Warme Farben statt Indigo, auch in den Einstellungen, an den Schaltern und auf der Handy-Tastatur. In der Bedienung steht kräftige Farbe nur noch für Zustände wie „verbunden“ oder „Akku schwach“.
- Neues Programmsymbol.
- Die obere Leiste zeigt CPU- und RAM-Last, Uhrzeit mit Sekundenring und Datum. Der Name „Jarvis“ steht dort nicht mehr.

### Behoben

- Das Setup-Skript findet die Programmdateien neben sich auch, wenn es mit `powershell -File` gestartet wird. Lässt sich Autologon nicht laden, sagt es, wie es weitergeht.

## [0.2.0] – 2026-12-16

### Neu

- Bibliotheksprüfung für den Konsolen-PC: `Jarvis.exe --bibliothek-pruefen` schreibt `bibliothek-pruefung.txt` in den Ordner `logs` und öffnet sie. Je Launcher steht darin, welche Ordner, Dateien und Registry-Werte Jarvis gelesen hat, was fehlte und welche Spiele dabei herauskamen; abgeschaltete Quellen werden mitgeprüft. Aufruf und Konto stehen in der README unter „Bibliotheksquellen“.

## [0.1.0] – 2026-12-15

Erste Version.

### Neu

- Vollbild-Startbildschirm statt Windows-Desktop im Konto „Konsole“, bedient mit Switch-Pro-Controller und Joy-Cons.
- Spiele aus Steam, Epic, GOG, EA app, Ubisoft Connect, Battle.net, Riot, Xbox/Microsoft Store und den Minecraft-Launchern, dazu eigene Einträge. Spielzeit, Favoriten, Party-Reihe und Filter nach Quelle.
- Nach dem Spiel kommt Jarvis von selbst zurück.
- Browser nur über Ratio VPN. Bricht die Verbindung ab, sperrt er in unter 2 Sekunden.
- Bildschirmtastatur mit Umlauten; längere Texte auch vom Handy im Heimnetz.
- Streaming-Kacheln für Netflix, Disney+, Prime Video, Joyn, ARD, ZDF, YouTube und Spotify. YouTube läuft immer über VPN, die anderen wahlweise.
- Home-Taste öffnet über jedem Spiel das Overlay: Lautstärke, Musik, Tastatur, Screenshot und Clip, Spiel beenden, Ein/Aus.
- Einstellungen für Ton mit Lippensynchron-Verzögerung, Bild, Controller mit Bluetooth-Kopplung, WLAN, VPN, Bibliothek und System.
- Wächter: startet Jarvis nach einem Absturz neu und spielt signierte Updates mit Rückfallversion ein.
- `setup-jarvis.ps1` richtet das Konto ein, `undo-jarvis.ps1` stellt den normalen Desktop wieder her.
