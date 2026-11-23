package de.ratio.jarvis.voice

import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.speech.RecognitionListener
import android.speech.RecognizerIntent
import android.speech.SpeechRecognizer
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withContext
import kotlin.coroutines.resume

/** Ein Satz Sprache zu Text mit dem Android-Spracherkenner, bevorzugt offline. */
class SpeechToText(context: Context) {
    private val context = context.applicationContext

    /** Gibt den erkannten Satz zurück oder null, wenn nichts verstanden wurde. */
    suspend fun listen(): String? = withContext(Dispatchers.Main) {
        check(SpeechRecognizer.isRecognitionAvailable(context)) {
            "Auf dem Gerät ist keine Spracherkennung installiert."
        }
        // SpeechRecognizer darf nur auf dem Main-Thread erzeugt und benutzt werden.
        val recognizer = SpeechRecognizer.createSpeechRecognizer(context)
        try {
            suspendCancellableCoroutine<String?> { continuation ->
                recognizer.setRecognitionListener(object : RecognitionListener {
                    override fun onResults(results: Bundle?) {
                        val text = results
                            ?.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)
                            ?.firstOrNull()
                        if (continuation.isActive) continuation.resume(text)
                    }

                    override fun onError(error: Int) {
                        if (continuation.isActive) continuation.resume(null)
                    }

                    override fun onReadyForSpeech(params: Bundle?) {}
                    override fun onBeginningOfSpeech() {}
                    override fun onRmsChanged(rmsdB: Float) {}
                    override fun onBufferReceived(buffer: ByteArray?) {}
                    override fun onEndOfSpeech() {}
                    override fun onPartialResults(partialResults: Bundle?) {}
                    override fun onEvent(eventType: Int, params: Bundle?) {}
                })
                val intent = Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                    .putExtra(
                        RecognizerIntent.EXTRA_LANGUAGE_MODEL,
                        RecognizerIntent.LANGUAGE_MODEL_FREE_FORM,
                    )
                    .putExtra(RecognizerIntent.EXTRA_LANGUAGE, LANGUAGE)
                    .putExtra(RecognizerIntent.EXTRA_PREFER_OFFLINE, true)
                    .putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 1)
                recognizer.startListening(intent)
            }
        } finally {
            recognizer.destroy()
        }
    }

    private companion object {
        const val LANGUAGE = "de-DE"
    }
}
