package de.ratio.wake

import android.app.Activity
import android.app.KeyguardManager
import android.content.Intent

/** Öffnet Claude – bevorzugt genau so, wie es das lange Drücken der Power-Taste tut. */
object ClaudeLauncher {
    const val CLAUDE_PACKAGE = "com.anthropic.claude"

    /**
     * Muss aus einer sichtbaren Activity aufgerufen werden.
     * Gibt einen kurzen Text zurück, welcher Weg geklappt hat (für die Anzeige in der App).
     */
    fun launch(activity: Activity, mode: Int): String {
        if (mode == Prefs.MODE_ASSIST) {
            // Weg 1: den eingestellten Standard-Assistenten zeigen. Das ist derselbe
            // Systemaufruf wie beim langen Druck auf die Power-Taste.
            val shown = try {
                activity.showAssist(null)
            } catch (e: Exception) {
                false
            }
            if (shown) return "Standard-Assistent ausgelöst"

            // Weg 2: Claude direkt als Assistent ansprechen.
            for (action in listOf(Intent.ACTION_ASSIST, Intent.ACTION_VOICE_COMMAND)) {
                val intent = Intent(action).setPackage(CLAUDE_PACKAGE)
                if (start(activity, intent)) return "Claude als Assistent geöffnet"
            }
        }

        // Weg 3: die Claude-App ganz normal starten.
        val launchIntent = activity.packageManager.getLaunchIntentForPackage(CLAUDE_PACKAGE)
            ?: return "Claude-App nicht gefunden"
        val keyguard = activity.getSystemService(KeyguardManager::class.java)
        if (keyguard != null && keyguard.isKeyguardLocked) {
            // Bei gesperrtem Handy erst entsperren lassen, sonst bleibt Claude dahinter verborgen.
            keyguard.requestDismissKeyguard(activity, null)
        }
        return if (start(activity, launchIntent)) "Claude-App geöffnet" else "Claude ließ sich nicht starten"
    }

    private fun start(activity: Activity, intent: Intent): Boolean {
        intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        if (intent.resolveActivity(activity.packageManager) == null) return false
        return try {
            activity.startActivity(intent)
            true
        } catch (e: Exception) {
            false
        }
    }
}
