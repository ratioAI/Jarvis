package de.ratio.wake

import android.app.Activity
import android.os.Bundle
import android.os.Handler
import android.os.Looper

/**
 * Unsichtbares Fenster, das nach dem Weckwort kurz in den Vordergrund kommt, den Bildschirm
 * einschaltet und Claude öffnet. Der Umweg ist nötig, weil Android den Assistenten nur aus
 * einer sichtbaren Activity heraus auslösen lässt.
 */
class TriggerActivity : Activity() {
    private val handler = Handler(Looper.getMainLooper())
    private var fired = false

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setShowWhenLocked(true)
        setTurnScreenOn(true)
    }

    override fun onResume() {
        super.onResume()
        // Normalerweise löst onWindowFocusChanged aus. Falls der Fokus ausbleibt, hier als Reserve.
        handler.postDelayed({ fire() }, 700)
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) handler.post { fire() }
    }

    override fun onDestroy() {
        handler.removeCallbacksAndMessages(null)
        super.onDestroy()
    }

    private fun fire() {
        if (fired || isFinishing) return
        fired = true
        val result = ClaudeLauncher.launch(this, Prefs.mode(this))
        Prefs.setLastResult(this, result)
        handler.postDelayed({ finish() }, 400)
    }
}
