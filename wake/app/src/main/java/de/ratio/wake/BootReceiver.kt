package de.ratio.wake

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent

/**
 * Android erlaubt nach einem Neustart keinen Mikrofon-Dienst aus dem Hintergrund.
 * Deshalb erscheint hier nur ein Hinweis; ein Tipp darauf schaltet das Weckwort wieder ein.
 */
class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val action = intent.action
        if (action != Intent.ACTION_BOOT_COMPLETED && action != Intent.ACTION_MY_PACKAGE_REPLACED) return
        if (Prefs.wanted(context) && !WakeService.running) {
            WakeService.showReactivateNotification(context)
        }
    }
}
