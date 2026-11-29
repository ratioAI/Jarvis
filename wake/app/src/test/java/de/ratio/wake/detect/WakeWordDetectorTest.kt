package de.ratio.wake.detect

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder

/**
 * Lässt den echten Detektor über eine echte Aufnahme laufen (ohne Handy, mit der
 * Desktop-Variante von ONNX Runtime). Für „Hey Jarvis“ gibt es keine freie Testaufnahme,
 * deshalb prüft der Test die Pipeline mit dem baugleichen Modell „Hey Mycroft“ und
 * zusätzlich, dass das Jarvis-Modell bei fremden Wörtern still bleibt.
 * Die Sollwerte stammen aus der Original-Implementierung von openWakeWord (Python).
 */
class WakeWordDetectorTest {
    private val assets = File("src/main/assets")

    private fun testResource(name: String): ByteArray =
        checkNotNull(javaClass.classLoader?.getResourceAsStream(name)) { "Testdatei fehlt: $name" }
            .use { it.readBytes() }

    /** 3 s Stille + Aufnahme „Hey Mycroft“ + 3 s Stille, als 16-kHz-Samples. */
    private fun audio(): ShortArray {
        val wav = testResource("hey_mycroft_test.wav")
        val pcm = ByteBuffer.wrap(wav, 44, wav.size - 44).order(ByteOrder.LITTLE_ENDIAN).asShortBuffer()
        val speech = ShortArray(pcm.remaining()).also { pcm.get(it) }
        val silence = ShortArray(3 * WakeWordDetector.SAMPLE_RATE)
        return silence + speech + silence
    }

    private fun scores(wakeModel: ByteArray): List<Float> {
        val samples = audio()
        val result = ArrayList<Float>()
        WakeWordDetector(
            File(assets, "melspectrogram.onnx").readBytes(),
            File(assets, "embedding_model.onnx").readBytes(),
            wakeModel,
        ).use { detector ->
            var offset = 0
            while (offset + WakeWordDetector.CHUNK <= samples.size) {
                result += detector.process(samples.copyOfRange(offset, offset + WakeWordDetector.CHUNK))
                offset += WakeWordDetector.CHUNK
            }
        }
        return result
    }

    @Test
    fun matchingWakeWordIsDetectedExactlyOnce() {
        val scores = scores(testResource("hey_mycroft_v0.1.onnx"))
        assertTrue("Spitze war ${scores.max()}", scores.max() > 0.9f)

        // In der Stille davor darf nichts anschlagen.
        assertTrue(scores.take(30).all { it < 0.1f })

        val gate = DetectionGate(threshold = 0.5f)
        assertEquals(1, scores.count { gate.offer(it) })
    }

    @Test
    fun heyJarvisModelIgnoresOtherWords() {
        val scores = scores(File(assets, "hey_jarvis_v0.1.onnx").readBytes())
        assertTrue("Spitze war ${scores.max()}", scores.max() < 0.1f)
    }

    @Test
    fun resetForgetsPreviousAudio() {
        val samples = audio()
        WakeWordDetector(
            File(assets, "melspectrogram.onnx").readBytes(),
            File(assets, "embedding_model.onnx").readBytes(),
            testResource("hey_mycroft_v0.1.onnx"),
        ).use { detector ->
            repeat(20) { detector.process(samples.copyOfRange(0, WakeWordDetector.CHUNK)) }
            detector.reset()
            // Direkt nach dem Zurücksetzen fehlen die 16 Merkmals-Schritte, also kein Treffer-Wert.
            assertEquals(0f, detector.process(ShortArray(WakeWordDetector.CHUNK)), 0f)
        }
    }
}
