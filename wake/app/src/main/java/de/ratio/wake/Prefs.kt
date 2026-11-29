package de.ratio.wake

import android.content.Context
import android.content.SharedPreferences

/** Einstellungen der App. */
object Prefs {
    const val MODE_ASSIST = 0
    const val MODE_OPEN_APP = 1

    const val THRESHOLD_MIN = 0.30f
    const val THRESHOLD_MAX = 0.90f
    const val THRESHOLD_DEFAULT = 0.50f

    private fun prefs(context: Context): SharedPreferences =
        context.applicationContext.getSharedPreferences("wake", Context.MODE_PRIVATE)

    fun threshold(context: Context): Float =
        prefs(context).getFloat("threshold", THRESHOLD_DEFAULT).coerceIn(THRESHOLD_MIN, THRESHOLD_MAX)

    fun setThreshold(context: Context, value: Float) =
        prefs(context).edit().putFloat("threshold", value.coerceIn(THRESHOLD_MIN, THRESHOLD_MAX)).apply()

    fun mode(context: Context): Int = prefs(context).getInt("mode", MODE_ASSIST)

    fun setMode(context: Context, value: Int) = prefs(context).edit().putInt("mode", value).apply()

    fun screenOff(context: Context): Boolean = prefs(context).getBoolean("screenOff", true)

    fun setScreenOff(context: Context, value: Boolean) =
        prefs(context).edit().putBoolean("screenOff", value).apply()

    fun vibrate(context: Context): Boolean = prefs(context).getBoolean("vibrate", true)

    fun setVibrate(context: Context, value: Boolean) =
        prefs(context).edit().putBoolean("vibrate", value).apply()

    /** Merkt sich, ob der Nutzer das Weckwort eingeschaltet haben will (für den Hinweis nach Neustart). */
    fun wanted(context: Context): Boolean = prefs(context).getBoolean("wanted", false)

    fun setWanted(context: Context, value: Boolean) =
        prefs(context).edit().putBoolean("wanted", value).apply()

    fun lastResult(context: Context): String = prefs(context).getString("lastResult", "") ?: ""

    fun setLastResult(context: Context, value: String) =
        prefs(context).edit().putString("lastResult", value).apply()
}
