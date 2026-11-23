# RatioJarvis

Sprachassistent für Android, aktiviert per Weckwort „Jarvis“. Dies ist Meilenstein 1: das lauffähige Grundgerüst mit der kompletten Kette Weckwort → Sprache zu Text → Entscheidung → Funktion → Sprachausgabe.

> Stand: Der Code wurde geschrieben und gegengelesen, aber noch nie gebaut. Der erste Build in Android Studio kann Fehler zeigen – die behebe ich dann.

## Was Meilenstein 1 kann

| Befehl | Weg | Internet nötig |
| --- | --- | --- |
| „Taschenlampe an / aus“ | Schnellweg auf dem Gerät | nein |
| „Weck mich um 7 Uhr 30“ | Schnellweg auf dem Gerät | nein |
| „Timer auf 5 Minuten“ | Schnellweg auf dem Gerät | nein |
| „Öffne Spotify“ | Claude wählt die Funktion `open_app` | ja |
| „Schreib eine Mail an … dass …“ | Claude füllt `compose_email`, es öffnet sich ein Entwurf | ja |
| Freie Fragen | Claude antwortet in zwei Sätzen | ja |

Die Spracherkennung selbst nutzt den Android-Spracherkenner und bevorzugt das Offline-Modell (Deutsch-Sprachpaket in den Systemeinstellungen laden).

## Einrichten

1. Ordner in Android Studio öffnen (`File > Open`) und den Gradle-Sync abwarten.
2. App auf einem Emulator oder Handy mit Android 12 oder neuer starten.
3. In der App unter „Einstellungen“ eintragen:
   - **Picovoice-AccessKey** – kostenlos unter <https://console.picovoice.ai/>. Ohne ihn läuft alles außer dem Weckwort.
   - **Claude-API-Key** – unter <https://platform.claude.com/>. Ohne ihn laufen nur die Schnellweg-Befehle.
4. „Jarvis starten“ tippen und Mikrofon sowie Benachrichtigungen erlauben.
5. „Über anderen Apps einblenden“ erlauben (Karte in der App). Ohne das blockt Android das Öffnen von Wecker oder Apps, sobald RatioJarvis nicht sichtbar ist.

Testen ohne Stimme: Befehl ins Textfeld tippen. Testen ohne Weckwort: „Zuhören“ tippen und sprechen.

### Xiaomi / HyperOS

HyperOS beendet Hintergrund-Apps sehr schnell. Für RatioJarvis einstellen:

- Autostart: an
- Akku: keine Einschränkungen
- Weitere Berechtigungen: „Pop-up-Fenster im Hintergrund anzeigen“ erlauben

## Aufbau

```
app/src/main/java/de/ratio/jarvis/
  MainActivity.kt          Oberfläche (Compose): Status, Verlauf, Einstellungen
  service/JarvisService    Vordergrunddienst, steuert den Ablauf
  voice/WakeWordEngine     Porcupine, Weckwort „Jarvis“ auf dem Gerät
  voice/SpeechToText       Android-Spracherkenner, de-DE
  voice/Speaker            Sprachausgabe
  brain/LocalIntents       Schnellweg ohne Internet
  brain/Orchestrator       Tool-Schleife mit der Claude API
  brain/ClaudeClient       HTTP-Client für die Messages API
  tools/                   Funktionen: Wecker, Timer, Taschenlampe, App öffnen, Mail-Entwurf
  core/SecureStore         Schlüssel, verschlüsselt über den Android-Keystore
  core/JarvisState         Gemeinsamer Zustand von Dienst und Oberfläche
```

Eine neue Funktion ist eine Klasse, die `Tool` implementiert und in `ToolRegistry` eingetragen wird. Claude sieht sie dann automatisch.

## Sicherheit

- Bis zum Weckwort verlässt kein Audio das Gerät. Porcupine läuft lokal.
- Bei gesperrtem Handy laufen nur Wecker, Timer und Taschenlampe (`allowedWhenLocked`).
- Mails werden nie gesendet, nur als Entwurf geöffnet.
- API-Keys liegen AES-256-GCM-verschlüsselt vor; der Schlüssel dazu steckt im Android-Keystore. Backups sind abgeschaltet.
- Ergebnisse von Funktionen gelten für das Modell als Daten, nicht als Befehle.

## Bekannte Grenzen von Meilenstein 1

- Kein Start nach dem Booten: Android erlaubt Mikrofon-Dienste nur aus dem Vordergrund. Das löst Meilenstein 2.
- Während Jarvis spricht, hört er nicht auf das Weckwort (kein Unterbrechen).
- Der Claude-API-Key liegt auf dem Gerät. Für eine App nur für dich ist das vertretbar, ein eigener Proxy wäre sicherer.
- Mails gehen nur an eine genannte Adresse, Kontakte werden noch nicht nachgeschlagen.

## Nächste Meilensteine

1. **M2 – Standard-Assistent:** `VoiceInteractionService`, damit Jarvis in HyperOS als Assistent eingetragen wird, nach dem Booten startet und auf dem Sperrbildschirm reagiert.
2. **M3 – Mehr Funktionen:** Anrufe, Kalender, Musiksteuerung, WLAN, Kontakte für Mails, Rückfrage „Ja/Nein“ vor heiklen Aktionen.
3. **M4 – Bildersuche:** Galerie nachts beim Laden mit ML Kit verschlagworten, Suche offline.
4. **M5 – Feinschliff:** Akku-Messung auf dem Xiaomi 18 Pro, whisper.cpp als Alternative zur Spracherkennung, Gesprächsgedächtnis für Rückfragen.
