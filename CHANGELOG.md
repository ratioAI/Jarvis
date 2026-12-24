# Changelog

Wichtige Änderungen an Jarvis. Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach [SemVer](https://semver.org/lang/de/).

## [Unreleased]

### Neu

- Intro nach dem Anmelden: Ringe, Raster, Systemzeilen, Schriftzug und Begrüßung nach Tageszeit. Mit eigener Musikdatei zündet es auf dem ersten lauten Schlag, die leisen Schläge davor laufen als Einzähler mit. A, B oder Home überspringen. Einstellbar unter Einstellungen → Ton; nach einem Neustart durch den Wächter kommt kein Intro.
- Die Startmusik läuft auf dem Startbildschirm weiter und blendet beim Start eines Spiels, von Streaming, Browser, Desktop-Modus oder Ein/Aus aus.
- Haustier auf dem Startbildschirm: Jarvis spielt eigene Bildfolgen aus dem Ordner `pet` ab. Es sitzt neben dem Titel, schaut zu Meldungen hoch, läuft umher, spielt mit einem Ball und schläft vor „Bildschirm aus“ in fünf Haltungen ein. Schalter unter Einstellungen → System; ohne den Ordner ändert sich nichts.
- Updates kommen von selbst: Jarvis sucht nach dem Start und alle zwei Stunden, lädt außerhalb von Spielen und Streaming und startet zum Installieren neu, wenn der Startbildschirm drei Minuten unbenutzt ist. Sonst kommt das Update beim nächsten Anmelden. Abschaltbar unter Einstellungen → System. Eine Version, die der Wächter wegen Abstürzen zurückgeholt hat, kommt nicht von selbst wieder.

### Geändert

- Akzentfarbe überall Cyan statt Indigo, auch in den Einstellungen, an den Schaltern und auf der Handy-Tastatur.
- Startbildschirm und obere Leiste im HUD-Look: feines Raster mit Scanlinie im Hintergrund, Reihentitel mit Linie, Ecken an den Kacheln. Die Leiste zeigt CPU- und RAM-Last, Uhrzeit mit Sekundenring und Datum.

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
