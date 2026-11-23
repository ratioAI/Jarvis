package de.ratio.jarvis.voice

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import kotlinx.coroutines.CancellableContinuation
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.suspendCancellableCoroutine
import java.util.Locale
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import kotlin.coroutines.resume

/** Sprachausgabe über die TTS-Engine des Geräts. */
class Speaker(context: Context) {
    private val ready = CompletableDeferred<Boolean>()
    private val pending = ConcurrentHashMap<String, CancellableContinuation<Unit>>()
    private var configured = false

    private val tts = TextToSpeech(context.applicationContext) { status ->
        ready.complete(status == TextToSpeech.SUCCESS)
    }

    init {
        tts.setOnUtteranceProgressListener(object : UtteranceProgressListener() {
            override fun onStart(utteranceId: String?) {}

            override fun onDone(utteranceId: String?) = finish(utteranceId)

            @Deprecated("Deprecated in Java")
            override fun onError(utteranceId: String?) = finish(utteranceId)

            override fun onError(utteranceId: String?, errorCode: Int) = finish(utteranceId)

            override fun onStop(utteranceId: String?, interrupted: Boolean) = finish(utteranceId)
        })
    }

    /** Spricht den Text und kehrt zurück, sobald die Ausgabe fertig ist. */
    suspend fun speak(text: String) {
        if (text.isBlank() || !ready.await()) return
        if (!configured) {
            tts.setLanguage(Locale.GERMANY)
            configured = true
        }
        val id = UUID.randomUUID().toString()
        suspendCancellableCoroutine<Unit> { continuation ->
            pending[id] = continuation
            continuation.invokeOnCancellation {
                pending.remove(id)
                tts.stop()
            }
            if (tts.speak(text, TextToSpeech.QUEUE_FLUSH, null, id) != TextToSpeech.SUCCESS) {
                finish(id)
            }
        }
    }

    fun shutdown() {
        tts.stop()
        tts.shutdown()
    }

    private fun finish(utteranceId: String?) {
        val continuation = pending.remove(utteranceId ?: return) ?: return
        if (continuation.isActive) continuation.resume(Unit)
    }
}
