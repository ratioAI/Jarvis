# RatioWake – Softwareplan

Stand: 2026-11-29 · Ordner `wake/` in `ratioAI/Jarvis` · App-ID `de.ratio.wake`

## 1. Ziel und Warum

Claude ist auf dem Xiaomi 18 Pro als Assistent eingerichtet und wird bisher über langes
Drücken der Power-Taste geöffnet. RatioWake ersetzt diesen Tastendruck durch das Weckwort
**„Hey Jarvis“**: sagen, Claude geht auf.

**Ziele**
- Z1: Weckwort wird komplett auf dem Gerät erkannt, ohne Konto, Key oder Internet.
- Z2: Nach dem Weckwort öffnet sich Claude so, als wäre die Power-Taste gehalten worden.
- Z3: Läuft dauerhaft im Hintergrund, auch bei ausgeschaltetem Bildschirm (abschaltbar).
- Z4: Empfindlichkeit einstellbar, mit sichtbarem Treffer-Wert zum Einstellen.
- Z5: Installierbare APK über einen festen Download-Link, Updates über die alte Version.

**Nicht-Ziele**
- Kein eigener Assistent, keine Spracherkennung, keine Claude-API (das ist RatioJarvis).
- Kein frei wählbares Weckwort (bräuchte ein eigenes trainiertes Modell).
- Kein Play-Store-Release.

**Anti-Ziele**
- Audio verlässt das Gerät nicht und wird nicht gespeichert.
- RatioJarvis (App und Download-Link) darf nicht kaputtgehen.

## 2. Rahmenbedingungen

- Android 12+ (minSdk 31), Ziel-SDK 36, HyperOS.
- Mikrofon-Vordergrunddienste dürfen nur gestartet werden, während die App sichtbar ist.
  Nach einem Neustart des Handys muss die App deshalb einmal angetippt werden.
- Ein Dienst darf nur dann ein Fenster in den Vordergrund holen, wenn „Über anderen Apps
  einblenden“ erlaubt ist; HyperOS verlangt zusätzlich „Pop-up-Fenster im Hintergrund anzeigen“.
- Die Build-Umgebung hat kein Android-SDK. Gebaut wird ausschließlich über GitHub Actions.
- Modelle von openWakeWord: CC BY-NC-SA 4.0, also nur private, nicht-kommerzielle Nutzung.

## 3. Ansätze

| Ansatz | Vorteil | Nachteil | Entscheidung |
|---|---|---|---|
| Porcupine (Picovoice) | sehr sparsam, „Jarvis“ fertig | Konto mit Firmen-Mail nötig, nur Testphase | verworfen |
| Vosk-Spracherkennung mit Wortliste | beliebiges Wort | ca. 50 MB, mehr Akku, mehr Fehlauslöser | verworfen |
| **openWakeWord „Hey Jarvis“ (ONNX)** | fertiges Modell, offline, 3,7 MB | Wort ist fest, Modell nicht-kommerziell | **gewählt (Alexander, 2026-11-29)** |

Ort: eigene App im Jarvis-Repo, eigener Ordner und eigener Download-Link (gewählt von
Alexander). Meine Entscheidungen: Kotlin ohne Compose und ohne AndroidX (nur Plattform-APIs),
einzige Bibliothek ist ONNX Runtime. Das hält die APK klein und den Build robust.

## 4. Architektur

```
Mikrofon 16 kHz ──► WakeService (Vordergrunddienst, Typ microphone)
                      │  80-ms-Blöcke (1280 Samples)
                      ▼
                 WakeWordDetector          melspectrogram.onnx → embedding_model.onnx → hey_jarvis_v0.1.onnx
                      │  Treffer-Wert 0..1
                      ▼
                 DetectionGate             Schwelle + 4 s Sperrzeit
                      │  Treffer
                      ▼
                 TriggerActivity           unsichtbar, schaltet Bildschirm ein
                      │
                      ▼
                 ClaudeLauncher            1) showAssist() = Standard-Assistent wie Power-Taste
                                           2) ACTION_ASSIST / VOICE_COMMAND an com.anthropic.claude
                                           3) Claude-App normal starten
```

| Baustein | Datei | Aufgabe |
|---|---|---|
| Erkennung | `detect/WakeWordDetector.kt` | Streaming-Pipeline von openWakeWord, reine JVM-Logik |
| Auslöse-Logik | `detect/DetectionGate.kt` | Schwelle, Sperrzeit nach Treffer |
| Dienst | `WakeService.kt` | Mikrofon lesen, Benachrichtigung, Wake-Lock, Vibration |
| Auslöser | `TriggerActivity.kt`, `ClaudeLauncher.kt` | Claude öffnen, mit Rückfallkette |
| Oberfläche | `MainActivity.kt` | Start/Stopp, Berechtigungen, Einstellungen, Test-Knopf |
| Neustart | `BootReceiver.kt` | Hinweis „Tippen zum Wiedereinschalten“ |
| Einstellungen | `Prefs.kt` | SharedPreferences |

## 5. Umsetzungsschritte

1. Pipeline in Python gegen die Original-Implementierung prüfen (Referenz für den Kotlin-Port).
2. Projektgerüst `wake/` (Gradle, Manifest, Ressourcen, Modelle in `assets/`).
3. `WakeWordDetector` und `DetectionGate` portieren.
4. `WakeService`, `TriggerActivity`, `ClaudeLauncher`, `BootReceiver`, `Prefs`.
5. `MainActivity` mit Berechtigungs-Checkliste und Einstellungen.
6. Tests: `DetectionGateTest`; `WakeWordDetectorTest` lässt den Kotlin-Detektor im CI über eine
   echte Aufnahme laufen (Modell „hey mycroft“ muss anschlagen, „hey jarvis“ darf nicht).
7. Workflow `wake.yml`: Tests, APK bauen, als Release `wake` veröffentlichen (nicht als
   „latest“, damit der RatioJarvis-Link bleibt). `build.yml` ignoriert `wake/**` und `docs/**`.
8. Lokale Typprüfung, Push, Build abwarten, Download-Link prüfen.
9. Abgleich mit diesem Plan (Abschnitt 7).

## 6. Risiken

| Risiko | Umgang |
|---|---|
| Claude reagiert nicht auf `showAssist()` | Rückfallkette, Modus umschaltbar, Test-Knopf in der App |
| HyperOS beendet den Dienst | Checkliste: Autostart, Akku „Keine Beschränkungen“, Pop-up im Hintergrund |
| Fehlauslöser oder zu taub | Regler für die Empfindlichkeit, Live-Anzeige des Treffer-Werts |
| Akku bei Bildschirm aus | Schalter „Auch bei ausgeschaltetem Bildschirm“, Verbrauch erst am Gerät messbar |
| Mikrofon belegt, während Claude zuhört | Android liefert dem Dienst dann Stille; 4 s Sperrzeit nach Treffer |

## 7. Abgleich nach der Umsetzung (2026-11-29)

Build: GitHub-Actions-Lauf 46213402957, erfolgreich im ersten Anlauf. APK 24 MB,
`de.ratio.wake` 0.1.0, nur arm64, signiert mit dem RatioJarvis-Testschlüssel.

| Planpunkt | Stand | Beleg |
|---|---|---|
| Z1 Erkennung auf dem Gerät | erfüllt | Kotlin-Detektor läuft im CI über eine echte Aufnahme; Python-Vergleich mit dem Original: Abweichung 0,0000 |
| Z2 Claude wie per Power-Taste | gebaut, am Gerät ungeprüft | `showAssist()` mit Rückfallkette; ob Claude darauf reagiert, zeigt erst „Jetzt testen“ am Handy |
| Z3 Hintergrund und Bildschirm aus | gebaut, am Gerät ungeprüft | Vordergrunddienst Typ microphone, Wake-Lock, Hinweis nach Neustart |
| Z4 Empfindlichkeit mit Live-Wert | erfüllt (Code), am Gerät ungeprüft | Regler 0,30–0,90, Anzeige „jetzt / Spitze / ausgelöst“ |
| Z5 APK über festen Link | erfüllt | `releases/download/wake/RatioWake.apk`, Release nicht „latest“ |
| Anti-Ziel: Audio bleibt lokal | erfüllt | keine INTERNET-Berechtigung im Manifest der APK |
| Anti-Ziel: RatioJarvis bleibt heil | erfüllt | `latest` zeigt weiter auf Release `test`, App-Code unverändert |
| Schritt 6 Tests | erfüllt | 5 Tests Auslöse-Logik, 3 Tests Detektor, im CI gelaufen |
| Schritt 8 lokale Typprüfung | erfüllt | kotlinc gegen android.jar (API 36), ohne Fehler |

**Abweichungen vom Plan**
- Der Detektor-Test liegt im CI statt lokal, weil es hier keine ONNX-Runtime für die JVM gibt.
- `build.yml` lief beim ersten Push einmal mit, weil die Datei selbst geändert wurde. Ab jetzt
  ignoriert sie `wake/**` und `docs/**`.

**Offen (nur am Gerät prüfbar)**
- Erkennt das Modell Alexanders „Hey Jarvis“ zuverlässig? Für das Wort gab es keine Testaufnahme;
  geprüft ist nur, dass die Pipeline stimmt und das Modell bei fremden Wörtern still bleibt.
- Reagiert Claude auf den Assistenten-Aufruf, auch bei gesperrtem Bildschirm?
- Hält HyperOS den Dienst am Leben, und wie hoch ist der Akkuverbrauch?
