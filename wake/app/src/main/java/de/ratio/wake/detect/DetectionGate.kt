package de.ratio.wake.detect

/**
 * Entscheidet aus den Treffer-Werten, wann ausgelöst wird: Schwelle überschritten und nicht
 * in der Sperrzeit. Ein gesprochenes Weckwort hält den Wert etwa eine Sekunde lang hoch;
 * ohne Sperrzeit würde es mehrfach auslösen.
 */
class DetectionGate(
    @Volatile var threshold: Float,
    private val cooldownChunks: Int = DEFAULT_COOLDOWN_CHUNKS,
) {
    private var remaining = 0

    val inCooldown: Boolean get() = remaining > 0

    /** Nimmt den Wert eines Blocks entgegen. Gibt true zurück, wenn jetzt ausgelöst werden soll. */
    fun offer(score: Float): Boolean {
        if (remaining > 0) {
            remaining--
            return false
        }
        if (score >= threshold) {
            remaining = cooldownChunks
            return true
        }
        return false
    }

    companion object {
        /** 50 Blöcke zu je 80 ms = 4 Sekunden. */
        const val DEFAULT_COOLDOWN_CHUNKS = 50
    }
}
