package de.ratio.wake.detect

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class DetectionGateTest {
    @Test
    fun staysQuietBelowThreshold() {
        val gate = DetectionGate(threshold = 0.5f)
        repeat(100) { assertFalse(gate.offer(0.49f)) }
    }

    @Test
    fun firesAtThreshold() {
        val gate = DetectionGate(threshold = 0.5f)
        assertTrue(gate.offer(0.5f))
    }

    @Test
    fun oneSpokenWakeWordFiresOnlyOnce() {
        // Ein Weckwort hält den Wert etwa 13 Blöcke lang hoch.
        val gate = DetectionGate(threshold = 0.5f, cooldownChunks = 50)
        val fired = (1..13).count { gate.offer(1.0f) }
        assertEquals(1, fired)
        assertTrue(gate.inCooldown)
    }

    @Test
    fun firesAgainAfterCooldown() {
        val gate = DetectionGate(threshold = 0.5f, cooldownChunks = 3)
        assertTrue(gate.offer(0.9f))
        assertFalse(gate.offer(0.9f))
        assertFalse(gate.offer(0.9f))
        assertFalse(gate.offer(0.9f))
        assertFalse(gate.inCooldown)
        assertTrue(gate.offer(0.9f))
    }

    @Test
    fun thresholdCanBeChangedWhileRunning() {
        val gate = DetectionGate(threshold = 0.9f)
        assertFalse(gate.offer(0.6f))
        gate.threshold = 0.5f
        assertTrue(gate.offer(0.6f))
    }
}
