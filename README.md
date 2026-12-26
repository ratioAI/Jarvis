# Jarvis

**Eine Konsolen-Oberfläche für einen Windows-PC am Fernseher oder Beamer: Spiele, Browser und Streaming, bedient mit Switch-Controllern.**

Jarvis ersetzt im Konto „Konsole“ den Windows-Desktop. Nach der Anmeldung erscheint der Startbildschirm, ohne Explorer und Taskleiste dazwischen. Alles ist mit dem Controller erreichbar, Maus und Tastatur sind nur für Notfälle nötig. Der eingebaute Browser geht ausschließlich über [Ratio VPN](https://github.com/ratioAI/ratioVPN) ins Netz.

## Voraussetzungen

- Windows 10 ab 22H2 (Build 19045) oder Windows 11, 64 Bit. Ältere Versionen meldet das Setup-Skript. Getestet ist Windows 11 25H2.
- [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) für den Browser. In Windows 11 ist es enthalten; fehlt es unter Windows 10, nennt es das Setup-Skript am Ende.
- Ein eigenes Standardkonto für die Konsole (legt das Setup-Skript an). Es bekommt keine Adminrechte.
- [Ratio VPN](https://github.com/ratioAI/ratioVPN) ab 3.1 mit „Jarvis erlauben“ für den Browser. Ohne Ratio VPN bleibt der Browser gesperrt, alles andere geht.
- Optional: Steam, [Equalizer APO](https://sourceforge.net/projects/equalizerapo/) für die Lippensynchron-Verzögerung, Microsoft Edge für Netflix und andere DRM-Dienste.

## Bauen

Voraussetzung: [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) oder neuer, Windows.

```
build.bat
```

Danach liegt alles in `publish\`: `Jarvis.exe`, `Jarvis.Watchdog.exe`, die .NET-Laufzeit und die beiden Setup-Skripte. Die Dateien müssen zusammenbleiben.

Zum Ausprobieren ohne Einrichtung: `Jarvis.exe --demo` zeigt erfundene Spiele und fasst weder Registry noch Bildschirm an, `--fenster` startet im Fenster statt im Vollbild.

## Einrichten

`publish\setup-jarvis.ps1` in einer PowerShell als Administrator starten (64 Bit, wie sie Windows öffnet). Das Skript läuft nur aus einem Ordner, den allein Administratoren ändern dürfen, etwa dem eigenen `publish\` oder einem entpackten Release im eigenen Profil. Aus dem Programmordner der Konsole startet es nicht, weil das Konto dort Dateien ändern darf; deshalb kopiert es sich auch nicht dorthin.

```
powershell -ExecutionPolicy Bypass -File .\setup-jarvis.ps1
```

| Parameter | Bedeutung |
|---|---|
| `-UserName` | Name des Kontos, Standard `Konsole` |
| `-PublishDir` | Ordner mit den gebauten Dateien, Standard: Ordner des Skripts |
| `-SkipAutologon` | keine automatische Anmeldung einrichten |
| `-WhatIf` | nur anzeigen, was passieren würde |

Das Skript lässt sich wiederholen; was schon eingerichtet ist, bleibt. Es fragt einmal nach dem Passwort des Kontos und schreibt ein Protokoll nach `%ProgramData%\Jarvis\setup.log`. Die Schritte:

1. Windows-Version prüfen.
2. Konto „Konsole“ als Standardbenutzer anlegen.
3. Profil des Kontos erzeugen.
4. Dateien nach `C:\Users\Konsole\AppData\Local\Programs\Jarvis` kopieren, ohne Setup-Skripte und `Autologon64.exe`, und die Download-Markierung eines heruntergeladenen Releases entfernen. Das Konto darf die Dateien ändern, damit Updates ohne Adminrechte gehen.
5. Im Benutzer-Hive des Kontos den Wächter als Shell eintragen, Benachrichtigungen aus-, den Spielmodus und die Hintergrundaufnahme der Game Bar (für „Clip“) einschalten.
6. Verknüpfung „Jarvis“ auf den Desktop des Kontos legen (für den Desktop-Modus).
7. Autologon mit Sysinternals Autologon. Liegt `Autologon64.exe` nicht neben dem Skript, lädt es die Datei von live.sysinternals.com und startet sie nur mit gültiger Signatur von Microsoft. Das Passwort liegt danach verschlüsselt als LSA-Geheimnis, nicht im Klartext in der Registry. Autologon bekommt es kurz auf der Befehlszeile; ein Passwort mit Leerzeichen darf deshalb nicht auf `\` enden.
8. Handy-Tastatur: URL-Freigabe für Port 47800 und eine Firewall-Regel, die nur das lokale Subnetz im privaten Profil zulässt.
9. Equalizer APO (falls installiert): die in der Konsole gespeicherte Lippensynchron-Verzögerung nach `config\jarvis.txt` schreiben und die Datei einbinden. Das Konto darf sie nicht ändern, weil Equalizer APO jede Zeile darin im Audiodienst ausführt, auch das Laden von Plugins.
10. Bluetooth-Adapter: Windows darf sie nicht mehr zum Energiesparen abschalten.
11. Energieplan im Netzbetrieb: kein Ruhezustand und kein Bildschirm-aus durch Windows. Windows zählt Controller nicht als Eingabe; den Bildschirm schaltet die Konsole nach der Zeit unter Einstellungen → System aus.
12. Windows Update: Nutzungszeit 17 bis 24 Uhr, damit kein Neustart den Abend unterbricht.
13. Ratio VPN (falls installiert): `RatioVPN.exe --hintergrund-einrichten`, damit Ratio VPN ohne Adminkonto im Hintergrund läuft.
14. Liste der Dinge, die von Hand bleiben (siehe unten).

Von Hand bleibt danach:

- Steam: Steam Input für Switch-Pro-Controller einschalten. Die Guide-Taste darf Steam nicht nach vorn holen, sonst konkurriert Steam mit dem Overlay der Konsole.
- Im Konto „Konsole“ über den Desktop-Modus jeden Launcher (Epic, EA app, Ubisoft Connect, Battle.net, Riot) einmal öffnen und anmelden.
- Ausgabegerät auf 48 kHz stellen, am Freestyle den Bildmodus mit niedriger Latenz wählen.
- Lippensynchronität messen, in der Konsole unter Einstellungen → Ton eintragen und `setup-jarvis.ps1` erneut ausführen; erst dann bekommt Equalizer APO den Wert.
- Das Heimnetz in Windows als privat einstufen, sonst erreicht das Handy die Tastatur nicht.

**Rückgängig machen:** `undo-jarvis.ps1` als Administrator, aus demselben Ordner wie das Setup. Es entfernt Shell-Wert, Verknüpfung, Hintergrundaufnahme, Autologon samt gespeichertem Passwort, die URL-Freigabe des Kontos, die Firewall-Regel, die Einbindung in Equalizer APO und den Hintergrundmodus von Ratio VPN (`--hintergrund-entfernen`). Energieplan und Bluetooth-Energiesparen stellt es so her, wie das Setup sie vorfand; das Setup merkt sich beides unter `HKLM\SOFTWARE\Jarvis`. Die Nutzungszeit von Windows Update bleibt. Das Konto bleibt bestehen; mit `-KontoLoeschen` werden Konto und Profil gelöscht. Andere Konten fasst das Skript nicht an.

## Bedienung

| Taste | Menü | Browser | Tastatur |
|---|---|---|---|
| Steuerkreuz / linker Stick | Fokus bewegen | Stick: Mauszeiger | Taste wählen |
| A | OK / Starten | Klick | Taste drücken |
| B | Zurück | Browser schließen (Tabs bleiben) | Tastatur schließen |
| X | Kontextblatt | Tastatur ein/aus | ⌫ |
| Y | Suchen | Suchfeld | Leertaste |
| + | Menü (Ein/Aus) | Tab-Liste | ↵ |
| − | ⓘ Infotext | neuer Tab | Ebene `?123` |
| L / R | Seite links/rechts | zurück / vor | Cursor |
| ZL / ZR | – / Haustier streicheln | Rechtsklick / Klick | Umschalten / – |
| rechter Stick | – | scrollen | – |
| Home | Overlay | Overlay | Overlay |

- Die Tasten zählen nach Position, wie auf einem Switch-Controller: A rechts, B unten. „A/B tauschen“ in den Einstellungen nimmt die Xbox-Belegung.
- Mehrere Controller gehen gleichzeitig. Zwei Joy-Cons sind wahlweise ein Controller oder zwei Spieler.
- Läuft ein Spiel, reagiert die Konsole nur auf Home.
- Ohne Controller: Pfeiltasten, Enter oder Leertaste (A), Esc oder Rücktaste (B), F1 (−), F2 (X), F3 (Y), F4 (ZR), F10 (+), F11 (Home), Bild auf/ab (L/R).

## Einstellungen

Links stehen die Bereiche Ton, Bild, Controller, Netzwerk, VPN, Bibliothek und System, rechts ihre Zeilen. Rechts oder A wechselt in die Zeilen, B zurück zu den Bereichen, L/R springen zum vorigen oder nächsten Bereich. Bei `◀ Wert ▶` ändern links/rechts den Wert, ein Schalter wechselt mit A, `›` öffnet oder startet etwas. Steht ein ⓘ hinter der Bezeichnung, zeigt − die Erklärung.

- **Ton:** Ausgabegerät (wird Windows-Standard für alle Rollen), Lautstärke (A schaltet stumm), Lippensynchron-Verzögerung über Equalizer APO, Klänge der Oberfläche, Intro, Startmusik und ob das Lied danach leise weiterläuft.
- **Bild:** „Aussehen“ wechselt sofort zwischen „Dunkel“ (das Katzenzimmer am Abend) und „Hell“ (dasselbe Zimmer am Tag). Das Intro spielt immer am Abend. Auflösung und Bildrate werden erst mit A angewendet. Danach fragt die Konsole „Behalten?“; ohne Antwort ist nach 15 Sekunden der alte Modus zurück. Gespeichert wird der neue Modus erst mit „Ja“.
- **Controller:** A/B tauschen, Joy-Cons zusammen oder getrennt, verbundene Controller mit Akkustand, neue Controller per Bluetooth koppeln (Y sucht neu).
- **Netzwerk:** WLANs in Reichweite; A verbindet, bei gesicherten Netzen nach dem Passwort. Ein leeres Passwort nimmt ein gespeichertes Profil.
- **VPN:** Land für Browser und obere Leiste, Status, Tunnel, IP und der Kill-Switch von Ratio VPN (Ausschalten nur nach Rückfrage).
- **Bibliothek:** Quellen an/aus, neu scannen, Spiel hinzufügen, SteamGridDB-Schlüssel, Pfade zu Ratio Launcher und Medienordner.
- **System:** Version und Updates, Desktop-Modus, Handy-Tastatur, Bildschirm aus nach 5 bis 60 Minuten oder nie, Steam beim Start, Haustier.

## Intro und Startmusik

Nach dem Anmelden ist das Katzenzimmer dunkel, und das Haustier schläft eingerollt auf dem Teppich. So bleibt es, bis Lied, Lichter und Haustier ganz geladen sind. Mit der Musik springt das Licht im Takt von einer Lichterkette zur nächsten, davor ist das Haustier nur ein dunkler Umriss. Auf dem großen Einsatz leuchtet alles: Das Haustier schreckt hoch, steht auf, schaut sich um und dann dem Zuschauer in die Augen, während sich die Lichter weiter im Takt abwechseln. Dann wird das Lied leise, das Weihnachtslicht bleibt gleichmäßig an, das Haustier legt sich wieder hin und die Spiele erscheinen. Ein Lied bringt Jarvis nicht mit; die Musik ist eine eigene Datei.

- **Takt:** Jarvis sucht in den ersten 45 Sekunden der Datei alle Schläge, den großen Einsatz und das Tempo. Vor dem Einsatz schaltet jeder Schlag ein anderes Licht, danach folgen die Lichter dem Tempo, auch wenn die Band kurz aussetzt. Liegt der Einsatz weniger als 5 oder mehr als 15 Sekunden hinter dem ersten Schlag, nimmt Jarvis den Schlag, der 8 Sekunden danach am nächsten liegt. Stille am Anfang der Datei überspringt es.
- **Laden:** Das dunkle Zimmer steht mindestens zwei Sekunden. Von einer SSD ist bis dahin alles da, von einer Festplatte dauert es nach dem Hochfahren etwa zehn Sekunden. Nach einer Minute beginnt der Start auch ohne das, was noch fehlt.
- **Dauer:** Gut 21 Sekunden nach dem Einsatz wird das Lied leiser, gut 3 Sekunden später ist der Startbildschirm bedienbar. Je nach Lied dauert das 30 bis 40 Sekunden, ohne Musik 16. Jede Taste springt sofort zum Startbildschirm, nur Richtungen nicht.
- **Musik danach:** Innerhalb von sieben Sekunden sinkt das Lied auf ein Fünftel der eingestellten Lautstärke und läuft so weiter, am Ende wieder von vorn. Nach dem Überspringen dauert das eine halbe Sekunde. Startet ein Spiel, Streaming, der Browser, der Desktop-Modus oder Ein/Aus, ist es nach anderthalb Sekunden still. Zurück auf der Konsole geht es nach einigen Sekunden an derselben Stelle weiter, aber erst, wenn auch im Hintergrund kein Spiel, kein Streaming und kein Tab mit Ton mehr läuft. Fehlt das Audiogerät, versucht Jarvis es nach 30 Sekunden erneut und dann in immer größeren Abständen.
- **Einstellungen → Ton:**
  - „Intro beim Start“ schaltet das Intro ab oder an.
  - „Startmusik“ nimmt MP3, M4A, WAV, WMA, AAC oder FLAC. Wer den Dateidialog ohne Auswahl verlässt (B in der Laufwerksliste), wird gefragt, ob die bisherige Musik entfernt werden soll.
  - „Musiklautstärke“ gilt für das Intro und, sofort hörbar, für das leise Weiterspielen.
  - „Leise weiterspielen“ lässt das Lied in der Konsole weiterlaufen, auch wenn das Intro ausgeschaltet ist oder nach einem Neustart entfällt. Ausgeschaltet klingt es nach dem Intro aus.
- Startet der Wächter die Konsole neu, kommt kein Intro.
- Fehlt die Datei, ist sie beschädigt oder kopiergeschützt oder gibt es kein Audiogerät, läuft eine kürzere Fassung ohne Ton. Auf ein Audiogerät, das Windows noch nicht erkannt hat, wartet Jarvis bis zu zehn Sekunden. Der Grund steht in `logs\konsole.log`.

## Haustier

Jarvis kann auf dem Startbildschirm ein Haustier zeigen, das rechts neben dem Titel auf dem Teppich sitzt. Das Zimmer gehört zu Jarvis, die Bilder des Tiers nicht: Jarvis spielt vorgerenderte Bildfolgen aus dem Ordner `%LocalAppData%\Jarvis\pet\` ab. Den Ordner legt man von Hand an. Jarvis schreibt nie hinein, und Updates lassen ihn stehen.

- **Aufbau:** `pet.json` beschreibt die Folgen. Neben der Datei liegt je Aussehen ein Ordner, darin je Folge ein Ordner mit `0001.png`, `0002.png` und so weiter (PNG mit Alpha, alle gleich groß).

  ```json
  { "version": 1, "fps": 12, "width": 1040, "height": 1120, "feet_y": 723, "height_px": 599,
    "looks": ["evening", "day"], "light": { "width": 260, "height": 280 }, "motion": { "width": 130, "height": 140 },
    "clips": [ { "name": "blink", "frames": 5, "loop": false, "hold": null, "start": "sit", "end": "sit", "lit": true,
                 "motion": [1.5, 2.5, 3, 1.2, 0] } ] }
  ```

  `feet_y` ist die Bildzeile der Pfotenunterkante, `height_px` die Höhe des Tiers im Ruhebild; daraus rechnet Jarvis Größe und Lage. `hold` nennt das Bild, auf dem eine Folge wartet, solange ihr Anlass andauert. Bei `look_up`, `look_up_stand` und `look_at_you` läuft so lange die Schleife `looking_up`, `looking_up_stand` oder `looking_at_you`, damit das Tier weiteratmet; fehlt sie, steht das Bild still. `start` und `end` sagen, in welcher Haltung eine Folge beginnt und endet. Zu jeder Haltung gehört eine Schleife mit demselben Namen.

  Läuft das Tier in einer Folge umher, nennt `x` je Bild, um wie viele Bildpunkte es neben seinem Platz ist. Kommt ein Ball vor, steht in `ball` je Bild `[Spalte, Zeile, Ballbild]` oder `null`. Der Ball hat eigene quadratische Bilder im Ordner `ball_frames`; ganz oben in `pet.json` steht dafür zum Beispiel `"ball": { "frames": 24, "size": 72 }`.
- **Flüssige Bewegung:** Aus zwölf Bildern je Sekunde rechnet die Grafikkarte so viele Zwischenbilder, wie der Bildschirm zeigen kann. Dafür liegt neben `0001.png` die Karte `0001-motion.png` in der Größe aus `motion`. Sie gilt für die Mitte des Wegs zum nächsten Bild: Rot und Grün sagen, wie weit sich diese Stelle nach rechts und nach unten bewegt (128 heißt gar nicht), Blau, ob sie nur im ersten Bild (0) oder nur im zweiten (255) zu sehen ist. Wie viele Bildpunkte der volle Ausschlag ist, steht je Bild in `motion` der Folge; bei 0 bewegt sich nichts, und die Karte entfällt. Ohne Karten springt das Tier von Bild zu Bild.
- **Licht:** Jarvis zeichnet weder Schatten noch Spiegelung, beides gehört mit in die Bilder. Unter der Pfotenlinie ist deshalb Platz für den Boden.
  - `looks` nennt die Ordner für die beiden Zimmer: `evening` für das Aussehen „Dunkel“, `day` für „Hell“. Nennt es nur einen, gelten seine Bilder für beide. Ohne `looks` liegen die Folgen direkt neben `pet.json`.
  - Für den Start kann eine Folge Lichtkarten mitbringen, damit jede Lichterkette aus ihrer Richtung auf das Fell fällt. Dann steht `lit` auf `true`, neben `0001.png` liegt `0001-light.png` in der Größe aus `light`. Rot sagt, wie viel des Lichts an dieser Stelle von hinten kommt, Grün von links, Blau aus der Nähe; der Rest kommt von vorn. Ohne Karte wird das ganze Bild gleichmäßig heller und dunkler.
- **Folgen:** Nur `sit` muss da sein. Fehlt eine andere, wird sie nie gewählt; fehlt eine, ohne die es aus einer Haltung nicht mehr herauskäme, nimmt es diese Haltung gar nicht erst ein.

  | Haltung | Folgen darin | Wege hinaus |
  |---|---|---|
  | `sit`: sitzt | `blink`, `slow_blink`, `lick_nose`, `tail_twitch`, `look_at_you`, `turn_left`, `turn_right`, `look_up`, `gaze_left`, `gaze_right`, `gaze_down`, `listen`, `stroll`, `ball` | `pet_begin` nach `petted`, `lie_down` nach `lie`, `stand_up` nach `stand` |
  | `stand`: steht | `look_around`, `circle`, `arch`, `bow`, `look_up_stand`, `gaze_left_stand`, `gaze_right_stand`, `gaze_down_stand` | `pet_begin_stand` nach `petted_stand`, `lower` nach `lie`, `sit_down` nach `sit` |
  | `lie`: liegt wach auf den Pfoten | `stretch_lie`, `ball_lie`, `gaze_left_lie`, `gaze_right_lie`, `gaze_down_lie`, `listen_lie` | `pet_begin_lie` nach `petted_lie`, `sit_up` nach `sit`, `fall_asleep` nach `sleep`, `tuck_paws` nach `loaf`, `curl_up` nach `curl`, `roll_over` und `flop_over` nach `side_up` |
  | `sleep`: schläft auf den Pfoten | `sleep_ear`, `pet_sleep` | `wake` und `startle_lying` nach `lie` |
  | `loaf`: döst mit untergeschlagenen Pfoten | `loaf_ear`, `pet_loaf` | `untuck_paws` und `startle_loaf` nach `lie` |
  | `curl`: schläft eingerollt | `curl_ear`, `pet_curl` | `uncurl` und `startle_curl` nach `lie` |
  | `side_up`: liegt auf der Seite, Kopf oben | `pet_side_up`, `gaze_side_up` | `settle_side` nach `side`, `roll_back` nach `back`, `rise_side` nach `lie` |
  | `side`: schläft auf der Seite | `side_ear`, `pet_side` | `wake_side` und `startle_side` nach `side_up` |
  | `back`: schläft auf dem Rücken | `back_ear`, `pet_back` | `wake_back` und `startle_back` nach `side_up` |
  | `petted`: sitzt und wird gestreichelt | | `pet_end` nach `sit` |
  | `petted_lie`: liegt und wird gestreichelt | | `pet_end_lie` nach `lie` |
  | `petted_stand`: steht und wird gestreichelt | | `pet_end_stand` nach `stand` |

- **Beim Start:** Es schläft eingerollt, bis die Lichter angehen, und schreckt dann hoch. Dafür braucht es `curl`, `startle_curl` und `sit_up`; fehlt eine davon, sitzt es einfach da. Danach steht es mit `stand_up` auf, schaut sich mit `look_around` um und blickt am Ende dieser Folge in die Kamera; ist noch Zeit, macht es einen Buckel (`arch`). Wird das Lied leise, legt es sich mit `circle` und `lower` wieder hin. Kann es nicht aufstehen, schaut es im Sitzen zu (`look_up`, `turn_left`, `turn_right`) und legt sich mit `lie_down` hin.
- **Verhalten:** Das Haustier sitzt und macht alle paar Sekunden eine kleine Bewegung: Es blinzelt, schaut in eine Richtung oder horcht. Ein paar Mal in der Stunde schaut es etwas traurig vor sich auf den Boden, aber nie in der Minute nach Streicheln, Spiel, Schreck oder Meldung. Manchmal steht es auf, bleibt bis zu 40 Sekunden stehen, sieht sich um und setzt sich wieder. Nach 20 Sekunden ohne Eingabe dreht der nächste Tastendruck seinen Kopf. Sitzt oder steht es, schaut es bei einer Meldung hoch, bis sie weg ist. Alle paar Minuten legt es sich für etwa eine Minute wach hin; vorher tretelt es oder steht auf und dreht sich im Kreis. Manchmal geht es stattdessen spazieren oder läuft einem Ball nach, dabei kommt es am Titel vorbei. Liegt es, angelt es ab und zu nach dem Ball.
- **Streicheln:** ZR oder F4 auf dem Startbildschirm. Es legt die Ohren an, schließt die Augen, reckt das Kinn und schnurrt einmal, gut drei Sekunden lang. Wer weiter streichelt, hält es dabei; wenige Sekunden nach dem letzten Druck hört es auf. Schläft es, schläft es schnurrend weiter. Ist es gerade unterwegs, schnurrt es nur und lässt sich streicheln, sobald es wieder an seinem Platz ist. Das Schnurren erzeugt Jarvis selbst; die Musik wird so lange leiser. „Klänge“ unter Einstellungen → Ton schaltet auch das Schnurren ab. Ohne die Folgen `pet_…` und `petted…` fehlt der Tastenhinweis.
- **Schlaf:** Eine Minute vor „Bildschirm aus“ legt es sich schlafen: auf den Pfoten, mit untergeschlagenen Pfoten, eingerollt, auf der Seite oder auf dem Rücken, alles gleich oft. Ein Tastendruck schreckt es auf, ebenso das zurückkehrende Bild; danach steht es auf oder schläft weiter. Eine Meldung weckt es sanft, und nach einigen Minuten wacht es von selbst auf. Danach streckt es sich manchmal.
- **Nur auf dem Startbildschirm:** Dort bleibt es immer zu sehen, auch hinter dem Home-Overlay. Auf anderen Seiten und hinter Spielen und Streaming ist es weg, und es wird nichts abgespielt.
- **Schalter:** Einstellungen → System → „Haustier“. Die Zeile erscheint nur, wenn der Ordner `pet\` existiert.
- **Fehler:** Fehlt der Ordner oder ein Bild, bleibt das Haustier weg. Ist ein Bild beschädigt, verschwindet es, sobald dieses Bild geladen wird. Der Grund steht in `logs\konsole.log`.
- **Ausprobieren ohne eigene Bilder:** `Jarvis.Preview.exe --platzhalter <Ordner>` schreibt eine einfache Figur mit allen Folgen in einen leeren Ordner. Dessen Inhalt nach `pet\` kopieren.

## Bibliotheksquellen

Jede Quelle lässt sich in den Einstellungen abschalten. Die Konsole liest nur, sie ändert nichts an den Launchern.

| Quelle | Gelesen aus | Start |
|---|---|---|
| Steam | `HKCU\Software\Valve\Steam\SteamPath`, `steamapps\libraryfolders.vdf`, `appmanifest_*.acf` | `steam://rungameid/<id>` |
| Epic | `%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests\*.item` | `com.epicgames.launcher://apps/…?action=launch&silent=true` |
| GOG | `HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\<id>` | Programmdatei |
| EA app | Deinstallationseinträge von Electronic Arts, `__Installer\installerdata.xml` | `origin2://game/launch?offerIds=<id>`, sonst Programmdatei |
| Ubisoft Connect | `HKLM\SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\<id>` | `uplay://launch/<id>/0` |
| Battle.net | Deinstallationseinträge von Blizzard Entertainment | `battlenet://<Code>` |
| Riot | `%ProgramData%\Riot Games\RiotClientInstalls.json`, `Metadata\*.live\*.product_settings.yaml` | `RiotClientServices.exe --launch-product=<produkt> --launch-patchline=live` |
| Xbox / Microsoft Store | installierte Pakete mit `MicrosoftGame.config`, App-ID aus `AppxManifest.xml` | `shell:AppsFolder\<Paketfamilie>!<AppId>` |
| Minecraft | Minecraft Launcher, Bedrock, Lunar Client, Ratio Launcher (Pfad in den Einstellungen) | Programmdatei |
| Moonlight | `Moonlight.exe`, falls installiert | Programmdatei |
| Manuell | `.exe` oder `.lnk` über die Dateiauswahl | Programmdatei |

**Bibliothek prüfen:** Im Konto „Konsole“ (Desktop-Modus, Win+R) `%LocalAppData%\Programs\Jarvis\Jarvis.exe --bibliothek-pruefen` ausführen, nicht als Administrator: Einstellungen, Store-Pakete, AppData-Pfade und der Steam-Pfad gelten pro Konto. Jarvis schreibt dann `%LocalAppData%\Jarvis\logs\bibliothek-pruefung.txt` und öffnet die Datei. Sie zeigt je Quelle, welche Ordner, Dateien und Registry-Werte gelesen wurden (✓ vorhanden, ✗ fehlt oder kein Zugriff, ! Lesefehler), welche Spiele dabei herauskamen und was übersprungen wurde; abgeschaltete Quellen werden mitgeprüft. Von „Installierte Apps“ steht nur die Anzahl der Einträge drin. Die Konsole selbst startet dabei nicht und darf nebenher laufen.

Cover: eigenes Cover, sonst der Bild-Cache von Steam, sonst SteamGridDB (nur mit eigenem Schlüssel), sonst ein erzeugtes Cover. Die Pfade stammen aus öffentlichen Beschreibungen der Launcher; vor dem ersten Einsatz prüfen, ob alle Spiele auftauchen.

Nach dem Start sucht die Konsole Prozesse im Installationsordner des Spiels. Launcher bekommen 60 Sekunden Zeit, das Spiel zu starten. Läuft 5 Sekunden lang kein Prozess mehr, endet die Sitzung, die Spielzeit wird gespeichert und die Konsole kommt nach vorn.

## Browser und VPN

Der Browser (WebView2) geht nur über Ratio VPN ins Netz:

- In Ratio VPN muss **„Jarvis erlauben“** eingeschaltet sein (`--hintergrund-einrichten` schaltet es ein). Die Konsole spricht über die Named Pipe `ratiovpn-control` mit Ratio VPN.
- Ratio VPN öffnet auf `127.0.0.1` einen SOCKS5-Proxy, der an ein Land gebunden ist. Der Browser startet mit `--proxy-server=socks5://127.0.0.1:<port>`, `--host-resolver-rules="MAP * ~NOTFOUND , EXCLUDE 127.0.0.1"` und `--force-webrtc-ip-handling-policy=disable_non_proxied_udp`.
- Namen löst der Proxy über den DNS-Server des Tunnels auf. Der Browser selbst fragt keinen DNS-Server.
- Ohne bestätigte Verbindung bleibt die Seite verborgen und die Sperre erscheint. Bricht die Verbindung ab, sperrt die Konsole in unter 2 Sekunden.
- **Werbeblocker:** Anfragen an bekannte Werbe- und Popup-Netze ([Liste](src/Jarvis.Core/Browser/AdDomains.txt)) beantwortet die Konsole selbst mit einer leeren Antwort, auch in eingebetteten Rahmen. Neue Tabs zu diesen Adressen öffnet sie nicht. Werbung, die von der Seite selbst kommt, etwa bei YouTube, bleibt; die Edge-Kacheln der Streaming-Reihe sind nicht betroffen. Schalter unter Einstellungen → System.
- Den Kill-Switch von Ratio VPN schaltet die Konsole nur nach einer Bestätigung.
- Solange „Jarvis erlauben“ an ist, kann jedes Programm auf dem PC den Proxy nutzen. Auf dem Konsolen-PC ist das gewollt.

Die Update-Prüfung der Konsole fragt GitHub direkt, nicht über das VPN.

## Streaming

Kacheln für Netflix, Disney+, Prime Video, Joyn, ARD Mediathek, ZDFmediathek, YouTube und Spotify. Netflix und andere Dienste mit Kopierschutz laufen in Microsoft Edge im App-Modus mit eigenem Profil (`%LocalAppData%\Jarvis\edge-profile`). Endet Edge, kommt die Konsole zurück. YouTube läuft als `youtube.com/tv` im eingebauten Browser; dort sendet das Steuerkreuz Pfeiltasten.

YouTube läuft im eingebauten Browser und damit immer über VPN. Für die anderen Kacheln lässt sich VPN einzeln einschalten; Standard ist aus, weil die Dienste VPN-Adressen oft sperren.

## Handy-Tastatur

Längere Texte lassen sich auf dem Handy tippen. In den Einstellungen einschalten; die Konsole zeigt dann einen QR-Code mit Adresse und sechsstelligem Einmal-Code.

- Die Konsole hört auf Port 47800 und nimmt nur Anfragen aus privaten Adressbereichen an. Ausgeschaltet läuft kein Port.
- Nach der Kopplung gilt ein zufälliges Sitzungs-Token für 12 Stunden.
- Höchstens 2000 Zeichen pro Nachricht und 20 Anfragen pro Sekunde.

## Updates

- Releases tragen das Tag `v<Version>`. Jarvis liest die Release-Liste dieses Repos und nimmt das neueste `v…`; Entwürfe und Vorabversionen zählen nicht.
- Ein Release enthält `Jarvis-win-x64.zip` (Inhalt von `publish\`), `latest.json` mit Version, Dateiname und SHA-256 des Zips, `latest.json.sig` und `SHA256SUMS.txt`. Signiert wird mit dem Update-Schlüssel, den auch Ratio VPN nutzt (ECDSA P-256).
- Die Konsole sucht 30 Sekunden nach dem Start und dann alle zwei Stunden. Antwortet GitHub nicht, versucht sie es nach fünf Minuten wieder.
- Ein neues Update lädt sie von selbst, aber nicht beim Spielen und Streaming, und nur mit gültiger Signatur. Ohne Signatur meldet sie nur „Update verfügbar“.
- Installiert wird, sobald drei Minuten lang niemand etwas gedrückt hat und der Startbildschirm zu sehen ist. Die Konsole beendet sich dafür, der Wächter spielt das Update ein und startet sie ohne Intro wieder. War seit dem Start der Browser offen, ist der Bildschirm aus oder gab es in dieser Windows-Sitzung schon einen Neustart, kommt das Update beim nächsten Anmelden.
- Abschalten: Einstellungen → System → „Updates automatisch installieren“. Suchen und Laden gehen dort auch von Hand; eingespielt wird dann beim nächsten Anmelden.
- Geladene Updates liegen in `updates\<Version>\`. Der Wächter prüft den SHA-256 vor dem Einspielen erneut, entpackt neben den Programmordner und tauscht die Dateien. Geht dabei etwas schief, baut er alles zurück und die alte Version startet. Setup-Skripte und `Autologon64.exe` aus dem Paket übernimmt er nicht.
- Die alte Version bleibt in `Programs\Jarvis.old`, bis die neue einmal zwei Minuten am Stück lief. Endet die neue dreimal kurz nach dem Start, holt der Wächter die alte zurück. Diese Version lädt die Konsole danach nicht mehr von selbst, nur noch auf Knopfdruck.
- Lässt sich beim Zurückbauen ein Eintrag nicht verschieben, tauscht der Wächter nichts mehr und schreibt „Rückbau unvollständig“ ins Protokoll. Dann `setup-jarvis.ps1` erneut ausführen.
- Ohne Netz oder bei einem Ratenlimit von GitHub bleibt es still; der Grund steht in `logs\konsole.log`.
- Repo und Tag-Präfix stehen in `settings.json` (`system.updateRepository`, `system.updateTagPrefix`).

### Release veröffentlichen

Ein Tag `v<Version>` startet `.github/workflows/release.yml`. Der erste Job testet, baut wie `build.bat` und packt `Jarvis-win-x64.zip` mit `latest.json`. Der zweite signiert, prüft gegen, schreibt `SHA256SUMS.txt` und legt das GitHub-Release an; nur er sieht den Update-Schlüssel.

Ein Branch `release/v<Version>` durchläuft den ersten Job als Probe und lädt das Paket als Artefakt `Jarvis-win-x64-probe` hoch, ohne Signatur und ohne Release. Die Probe trägt die Version `X.Y.Z-probe.<Lauf>`, damit eine Konsole, auf der sie läuft, das echte Release trotzdem als Update bekommt.

Einmalig: unter Settings → Environments die Umgebung `release` anlegen, bei „Deployment branches and tags“ nur Tags mit dem Muster `v*` zulassen und dort das Secret `UPDATE_SIGNING_KEY` anlegen, mit dem privaten Update-Schlüssel (derselbe wie bei Ratio VPN). Ohne Secret bricht das Release beim Signieren ab.

Für jede Version:

1. Branch `release/vX.Y.Z`: Version in `Directory.Build.props` setzen und in `CHANGELOG.md` den Abschnitt `## [X.Y.Z] – Datum` schreiben. Daraus entstehen die Release Notes. Fehlen Version oder Abschnitt, bricht der Workflow ab.
2. Probe abwarten, das Artefakt nach Wunsch am Konsolen-PC ausprobieren, Pull Request mergen.
3. Auf `main` taggen:

   ```
   git checkout main
   git pull
   git tag -a vX.Y.Z -m "vX.Y.Z"
   git push origin vX.Y.Z
   ```

Ohne Workflow, unter Windows im Wurzelordner des Repos:

```
build.bat X.Y.Z
dotnet run --project tools\Jarvis.ReleaseTool -- package publish dist X.Y.Z
$env:UPDATE_SIGNING_KEY = Read-Host 'Privater Update-Schlüssel'
dotnet run --project tools\Jarvis.ReleaseTool -- sign dist\latest.json
Remove-Item Env:UPDATE_SIGNING_KEY
dotnet run --project tools\Jarvis.ReleaseTool -- verify dist X.Y.Z
```

Danach auf GitHub ein Release mit dem Tag `vX.Y.Z` anlegen, nicht als Vorabversion, und die Dateien aus `dist\` anhängen.

## Wächter

`Jarvis.Watchdog.exe` ist die Shell des Kontos und hat kein Fenster.

- Beim Anmelden und vor jedem Neustart der Konsole spielt er ein geladenes Update ein, höchstens eines je Anmeldung.
- Er startet Steam mit `-silent` (abschaltbar) und die Autostart-Programme aus den Einstellungen, weil es ohne Explorer keinen Autostart gibt.
- Er startet die Konsole und nach jedem Ende eine Sekunde später neu, dann ohne Intro. Endet sie mehr als fünfmal in zwei Minuten, wartet er 30 Sekunden.
- Läuft schon eine Konsole, etwa über die Verknüpfung im Desktop-Modus gestartet, übernimmt er sie, statt eine zweite zu starten.
- Lässt sich die Konsole dreimal in Folge nicht starten oder endet sie dreimal in den ersten zehn Sekunden, holt er nach einem Update die alte Version zurück. Sonst öffnet er einmal den Explorer mit Taskleiste und Startmenü, damit der PC bedienbar bleibt.
- Endet die Konsole mitten im Wechsel in den Desktop-Modus, stellt er den Shell-Wert wieder auf sich.
- Beim Abmelden und Herunterfahren startet er nichts mehr neu.
- Protokoll: `logs\waechter.log`.

## Dateien

| Ort | Inhalt |
|---|---|
| `%LocalAppData%\Programs\Jarvis` | Programm (Konto „Konsole“) |
| `%LocalAppData%\Jarvis\settings.json` | Einstellungen |
| `%LocalAppData%\Jarvis\library.json` | Favoriten, Spielzeit, zuletzt gespielt, ausgeblendet, Party, eigene Cover |
| `%LocalAppData%\Jarvis\secrets.json` | SteamGridDB-Schlüssel |
| `%LocalAppData%\Jarvis\covers\` | geladene Cover |
| `%LocalAppData%\Jarvis\logs\` | `konsole.log`, `waechter.log` (je ab 1 MB rotiert) |
| `%LocalAppData%\Jarvis\webview\`, `edge-profile\` | Profile von Browser und Edge |
| `%LocalAppData%\Jarvis\updates\` | geladene Updates |
| `%LocalAppData%\Jarvis\pet\` | Bildfolgen des Haustiers, von Hand befüllt |
| `%ProgramData%\Jarvis\setup.log` | Protokoll von Setup und Undo |
| `HKLM\SOFTWARE\Jarvis` | Was das Setup an Energieplan und Bluetooth vorfand, für Undo |

Ist eine JSON-Datei beschädigt, startet die Konsole mit Standardwerten und hebt die Datei als `.bad` auf.

## Grenzen

- **Adminabfragen (UAC)** erscheinen auf dem sicheren Desktop. Dort hilft keine Bildschirmtastatur und kein Controller. Launcher-Updates, Spielinstallationen und Anti-Cheat-Dienste können eine auslösen; dann eine echte Tastatur nehmen oder im Admin-Konto installieren. Die Konsole zeigt einen Hinweis, solange eine Abfrage offen ist.
- **Launcher-Anmeldungen** gelten pro Windows-Konto. Jeden Launcher einmal im Konto „Konsole“ über den Desktop-Modus anmelden.
- **Exklusives Vollbild:** Home holt die Konsole nach vorn, das Spiel geht dafür kurz in den Hintergrund.
- **Hintergrundmodus von Ratio VPN:** Er läuft als SYSTEM und sieht die Fenster des Kontos „Konsole“ nicht. Programmregeln, Automatik-Regeln ohne Fenstertitel, Länderwahl, DNS und IP-Prüfung gelten; Regeln mit Fenstertitel und Fenster-Regeln nicht.
- **Controller in Spielen** laufen über Steam Input oder das Spiel selbst. Die Konsole emuliert keinen Controller.
- **Equalizer APO:** Darf ein Standardkonto den Config-Ordner von Equalizer APO ändern (das Setup warnt dann), kann jedes Programm dort Befehle eintragen, die der Audiodienst ausführt, auch Plugins. Das liegt an der Installation von Equalizer APO, nicht an der Konsole.
- **Bildschirm im Spiel:** Windows schaltet den Bildschirm im Netzbetrieb nicht mehr selbst ab. Bleibt ein Spiel oder Video pausiert stehen, bleibt der Bildschirm an.

## Fehlerbehebung

| Problem | Lösung |
|---|---|
| Nach der Anmeldung bleibt der Bildschirm schwarz | Strg+Alt+Entf → Task-Manager → „Neuen Task ausführen“ → `explorer.exe`. Das öffnet nur ein Ordnerfenster ohne Taskleiste, reicht aber für `logs\waechter.log`. Steht dort „Rückbau unvollständig“, `setup-jarvis.ps1` erneut ausführen. |
| Die Konsole startet immer wieder neu | `logs\konsole.log` nennt den Absturz, `logs\waechter.log` den Exit-Code. |
| Windows startet im Desktop statt in der Konsole | `setup-jarvis.ps1` erneut ausführen; es trägt den Wächter wieder als Shell ein. |
| Browser bleibt gesperrt | Läuft Ratio VPN? Ist „Jarvis erlauben“ an? Gibt es eine Verbindung im gewählten Land? |
| Handy erreicht die Tastatur nicht | Handy im selben Netz? Netzwerk in Windows als privat eingestuft? Handy-Tastatur in den Einstellungen an? |
| „Update ist nicht signiert“ | Dem Release fehlt eine gültige Signatur. Die Konsole installiert es nicht. |
| Ton läuft dem Bild hinterher | Equalizer APO installieren, Verzögerung unter Einstellungen → Ton setzen, dann `setup-jarvis.ps1` erneut ausführen. |
| „Kein Zugriff auf WLAN“ | Windows lässt Desktop-Apps nur mit Standortzugriff nach WLANs suchen: im Desktop-Modus unter Datenschutz und Sicherheit → Standort den Standortdienst und den Zugriff für Desktop-Apps einschalten. |
| Nach einem neuen Bildmodus bleibt der Beamer schwarz | Nichts drücken: nach 15 Sekunden kommt der alte Modus zurück. |
| Ein Spiel fehlt in der Bibliothek | Quelle in den Einstellungen an? Sonst über „Spiel hinzufügen“ manuell eintragen. |

## Projektaufbau

```
build.bat                    veröffentlicht nach publish\
src/Jarvis.Core/             plattformunabhängiger Kern, unter Linux testbar
  Input/  Navigation/        Tastenbelegung, Wiederholung, räumliche Navigation
  Audio/  Display/  Power/   Lautstärke, Equalizer-APO-Datei, Bildschirmmodi, Bildschirm aus
  Library/  Settings/        Spiele, Einstellungen, atomares Speichern
  Updates/  Watchdog/        Release-Liste, Signatur, Update einspielen, Neustart-Regel
  Intro/                     Start: Anschläge und Takt erkennen, Lichter schalten, Bild zu jeder Zeit
  Pet/                       Haustier: Beschreibung lesen, Ablauf, Bildspeicher
src/Jarvis.App/              WPF-Oberfläche und Windows-Anbindung
  Shell/  Pages/  Controls/  Fenster, Seiten, Steuerelemente
  Overlay/  Services/        Home-Overlay, Dienste mit Demo-Varianten
  Pet/                       Haustier: Ebene auf der Bühne, Abspieler
  Theme/  Assets/            Farben für Dunkel und Hell, Schriften, Zimmerbilder, Symbol
  Windows/                   Win32-Aufrufe
src/Jarvis.Watchdog/         Wächter und Shell, ohne Fenster
tests/Jarvis.Tests/          xUnit, Beispieldateien unter Samples/
tools/Jarvis.Preview/        rendert die Bildschirme mit Demo-Daten als PNG
tools/Jarvis.ReleaseTool/    schreibt, signiert und prüft latest.json
setup/                       setup-jarvis.ps1, undo-jarvis.ps1
```

## Tests

```
dotnet test tests/Jarvis.Tests
```

Die Tests laufen auch unter Linux. Die Vorschau rendert alle Bildschirme mit Demo-Daten:

```
Jarvis.Preview.exe [--hell] <Ausgabeordner> [Szene]
```

Mit `--hell` zeichnet sie das helle Aussehen, sonst das dunkle.

Die CI baut unter Linux und Windows, prüft die Setup-Skripte mit dem Parser von Windows PowerShell und lädt die Vorschaubilder als Artefakt `vorschau` hoch.
