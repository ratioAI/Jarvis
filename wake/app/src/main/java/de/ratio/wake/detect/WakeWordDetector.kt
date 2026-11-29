package de.ratio.wake.detect

import ai.onnxruntime.OnnxTensor
import ai.onnxruntime.OrtEnvironment
import ai.onnxruntime.OrtSession
import java.nio.FloatBuffer

/**
 * Streaming-Erkennung nach openWakeWord: Audio -> Mel-Spektrogramm -> Sprach-Embedding -> Weckwort.
 *
 * Erwartet 16 kHz, mono, 16 Bit, in Blöcken von genau [CHUNK] Samples (80 ms).
 * Die Klasse ist reine JVM-Logik ohne Android-Abhängigkeit und deshalb ohne Handy testbar.
 * Nicht threadsicher: alle Aufrufe müssen vom selben Thread kommen.
 */
class WakeWordDetector(
    melModel: ByteArray,
    embeddingModel: ByteArray,
    wakeModel: ByteArray,
) : AutoCloseable {

    private val env: OrtEnvironment = OrtEnvironment.getEnvironment()
    private val mel: OrtSession = open(melModel)
    private val embedding: OrtSession = open(embeddingModel)
    private val wake: OrtSession = open(wakeModel)
    private val melInput = mel.inputNames.first()
    private val embeddingInput = embedding.inputNames.first()
    private val wakeInput = wake.inputNames.first()

    // Rohaudio: die letzten 480 Samples des Vorblocks + der aktuelle Block. Mit dieser
    // Überlappung liefert das Mel-Modell pro Block genau 8 lückenlose Zeitschritte.
    private val raw = FloatArray(OVERLAP + CHUNK)
    private val tail = FloatArray(OVERLAP)

    private val melOut = FloatArray(MEL_FRAMES_PER_CHUNK * MEL_BINS)
    private val melWindow = FloatArray(MEL_WINDOW * MEL_BINS)

    private val embeddingOut = FloatArray(EMBEDDING_SIZE)
    private val features = FloatArray(FEATURE_WINDOW * EMBEDDING_SIZE)
    private var featureCount = 0

    private val scoreOut = FloatArray(1)

    init {
        reset()
    }

    /** Verarbeitet einen 80-ms-Block und gibt den Treffer-Wert zwischen 0 und 1 zurück. */
    fun process(chunk: ShortArray): Float {
        require(chunk.size == CHUNK) { "Block muss $CHUNK Samples haben, hat ${chunk.size}" }

        System.arraycopy(tail, 0, raw, 0, OVERLAP)
        for (i in 0 until CHUNK) raw[OVERLAP + i] = chunk[i].toFloat()
        System.arraycopy(raw, raw.size - OVERLAP, tail, 0, OVERLAP)

        run(mel, melInput, raw, longArrayOf(1, raw.size.toLong()), melOut)

        // Fenster um 8 Zeitschritte weiterschieben; Skalierung wie im Original (x / 10 + 2).
        System.arraycopy(melWindow, melOut.size, melWindow, 0, melWindow.size - melOut.size)
        val melStart = melWindow.size - melOut.size
        for (i in melOut.indices) melWindow[melStart + i] = melOut[i] / 10f + 2f

        run(
            embedding,
            embeddingInput,
            melWindow,
            longArrayOf(1, MEL_WINDOW.toLong(), MEL_BINS.toLong(), 1),
            embeddingOut,
        )

        System.arraycopy(features, EMBEDDING_SIZE, features, 0, features.size - EMBEDDING_SIZE)
        System.arraycopy(embeddingOut, 0, features, features.size - EMBEDDING_SIZE, EMBEDDING_SIZE)
        if (featureCount < FEATURE_WINDOW) featureCount++
        if (featureCount < FEATURE_WINDOW) return 0f

        run(
            wake,
            wakeInput,
            features,
            longArrayOf(1, FEATURE_WINDOW.toLong(), EMBEDDING_SIZE.toLong()),
            scoreOut,
        )
        return scoreOut[0]
    }

    /** Vergisst alles bisher Gehörte. */
    fun reset() {
        tail.fill(0f)
        melWindow.fill(1f)
        features.fill(0f)
        featureCount = 0
    }

    override fun close() {
        wake.close()
        embedding.close()
        mel.close()
    }

    private fun open(model: ByteArray): OrtSession {
        val options = OrtSession.SessionOptions()
        // Ein Thread reicht für 80-ms-Blöcke und schont den Akku.
        options.setIntraOpNumThreads(1)
        options.setInterOpNumThreads(1)
        return env.createSession(model, options)
    }

    private fun run(session: OrtSession, input: String, data: FloatArray, shape: LongArray, out: FloatArray) {
        OnnxTensor.createTensor(env, FloatBuffer.wrap(data), shape).use { tensor ->
            session.run(mapOf(input to tensor)).use { result ->
                val buffer = (result.get(0) as OnnxTensor).floatBuffer
                check(buffer.remaining() == out.size) {
                    "Modell lieferte ${buffer.remaining()} Werte, erwartet ${out.size}"
                }
                buffer.get(out)
            }
        }
    }

    companion object {
        const val SAMPLE_RATE = 16_000
        const val CHUNK = 1280
        private const val OVERLAP = 480
        private const val MEL_BINS = 32
        private const val MEL_FRAMES_PER_CHUNK = 8
        private const val MEL_WINDOW = 76
        private const val EMBEDDING_SIZE = 96
        private const val FEATURE_WINDOW = 16
    }
}
