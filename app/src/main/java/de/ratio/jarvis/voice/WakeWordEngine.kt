package de.ratio.jarvis.voice

import ai.picovoice.porcupine.Porcupine
import ai.picovoice.porcupine.PorcupineManager
import ai.picovoice.porcupine.PorcupineManagerCallback
import android.content.Context

/**
 * Weckwort „Jarvis“ über Porcupine. Läuft komplett auf dem Gerät; bis zum Weckwort
 * verlässt kein Audio das Handy.
 */
class WakeWordEngine(context: Context, accessKey: String, onWake: () -> Unit) {

    private val manager: PorcupineManager = PorcupineManager.Builder()
        .setAccessKey(accessKey)
        .setKeyword(Porcupine.BuiltInKeyword.JARVIS)
        .setSensitivity(SENSITIVITY)
        .build(context.applicationContext, PorcupineManagerCallback { onWake() })

    /** Mikrofon belegen und auf das Weckwort warten. */
    fun start() = manager.start()

    /** Mikrofon freigeben, damit die Spracherkennung es nutzen kann. */
    fun stop() = manager.stop()

    fun release() {
        try {
            manager.stop()
        } catch (e: Exception) {
            // lief nicht mehr – egal
        }
        manager.delete()
    }

    private companion object {
        /** 0 = wenige Fehlauslösungen, 1 = reagiert auf alles. */
        const val SENSITIVITY = 0.6f
    }
}
