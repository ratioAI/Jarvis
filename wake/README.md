# RatioWake

Kleine Android-App: hört im Hintergrund auf **„Hey Jarvis“** und öffnet dann Claude so,
als wäre die Power-Taste gehalten worden. Eigene App neben RatioJarvis, App-ID `de.ratio.wake`.

- Download: `https://github.com/ratioAI/Jarvis/releases/download/wake/RatioWake.apk`
- Plan: [`docs/superpowers/specs/2026-11-29-ratiowake-design.md`](../docs/superpowers/specs/2026-11-29-ratiowake-design.md)
- Bauen: `./gradlew -p wake assembleDebug` (im Repo-Hauptordner), Tests: `./gradlew -p wake testDebugUnitTest`

Die Erkennung läuft komplett auf dem Gerät (ONNX Runtime). Audio wird nicht gespeichert und
nicht gesendet.

## Lizenzen

- Code der Erkennung nach [openWakeWord](https://github.com/dscripka/openWakeWord) (Apache 2.0).
- Modelle in `app/src/main/assets/` und `app/src/test/resources/` stammen aus openWakeWord v0.5.1
  und stehen unter CC BY-NC-SA 4.0: nur private, nicht-kommerzielle Nutzung.
