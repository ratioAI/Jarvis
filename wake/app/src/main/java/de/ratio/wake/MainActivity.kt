package de.ratio.wake

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Typeface
import android.net.Uri
import android.os.Bundle
import android.os.PowerManager
import android.provider.Settings
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.LinearLayout
import android.widget.RadioButton
import android.widget.RadioGroup
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.Switch
import android.widget.TextView
import android.widget.Toast
import java.util.Locale
import kotlin.math.roundToInt

/** Einzige Oberfläche: Start/Stopp, Berechtigungen, Auslöser und Empfindlichkeit. */
class MainActivity : Activity() {
    private lateinit var status: TextView
    private lateinit var toggle: Button
    private lateinit var micButton: Button
    private lateinit var notifyButton: Button
    private lateinit var overlayButton: Button
    private lateinit var batteryButton: Button
    private lateinit var resultText: TextView
    private lateinit var thresholdLabel: TextView
    private lateinit var scoreText: TextView

    private var autostartPending = false

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(buildUi())
        autostartPending = intent?.getBooleanExtra(WakeService.EXTRA_AUTOSTART, false) == true
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        if (intent.getBooleanExtra(WakeService.EXTRA_AUTOSTART, false)) autostartPending = true
    }

    override fun onResume() {
        super.onResume()
        WakeService.listener = { refresh() }
        if (autostartPending) {
            autostartPending = false
            if (!WakeService.running) startListening()
        }
        refresh()
    }

    override fun onPause() {
        WakeService.listener = null
        super.onPause()
    }

    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        if (requestCode == REQUEST_START && granted(Manifest.permission.RECORD_AUDIO)) {
            WakeService.start(this)
        }
        refresh()
    }

    // ---------------------------------------------------------------- Aktionen

    private fun startListening() {
        val missing = listOf(Manifest.permission.RECORD_AUDIO, Manifest.permission.POST_NOTIFICATIONS)
            .filterNot { granted(it) }
        if (missing.isNotEmpty()) {
            requestPermissions(missing.toTypedArray(), REQUEST_START)
            return
        }
        WakeService.start(this)
    }

    private fun granted(permission: String) =
        checkSelfPermission(permission) == PackageManager.PERMISSION_GRANTED

    private fun open(intent: Intent) {
        try {
            startActivity(intent)
        } catch (e: Exception) {
            Toast.makeText(this, "Diese Einstellung gibt es auf dem Gerät nicht", Toast.LENGTH_SHORT).show()
        }
    }

    private fun packageUri() = Uri.parse("package:$packageName")

    // ---------------------------------------------------------------- Anzeige

    private fun refresh() {
        val running = WakeService.running
        val error = WakeService.lastError
        status.text = when {
            running -> "Aktiv – hört auf „Hey Jarvis“"
            error != null -> "Aus – Fehler: $error"
            else -> "Aus"
        }
        toggle.text = if (running) "Stoppen" else "Starten"

        mark(micButton, granted(Manifest.permission.RECORD_AUDIO), "Mikrofon")
        mark(notifyButton, granted(Manifest.permission.POST_NOTIFICATIONS), "Benachrichtigungen")
        mark(overlayButton, Settings.canDrawOverlays(this), "Über anderen Apps einblenden")
        val power = getSystemService(PowerManager::class.java)
        mark(batteryButton, power.isIgnoringBatteryOptimizations(packageName), "Akku-Optimierung ausnehmen")

        val last = Prefs.lastResult(this)
        resultText.text = if (last.isEmpty()) "Noch nicht ausgelöst" else "Letztes Ergebnis: $last"

        val threshold = Prefs.threshold(this)
        thresholdLabel.text = String.format(Locale.GERMANY, "Empfindlichkeit (Schwelle %.2f)", threshold)
        scoreText.text = if (running) {
            String.format(
                Locale.GERMANY,
                "Treffer-Wert jetzt %.2f · Spitze %.2f · ausgelöst %d×",
                WakeService.currentScore,
                WakeService.peakScore,
                WakeService.triggerCount,
            )
        } else {
            "Starte die Erkennung, dann siehst du hier, wie gut dein „Hey Jarvis“ erkannt wird."
        }
    }

    private fun mark(button: Button, ok: Boolean, label: String) {
        button.text = if (ok) "✓ $label" else "$label erlauben"
        button.alpha = if (ok) 0.6f else 1f
    }

    // ---------------------------------------------------------------- Aufbau

    private fun buildUi(): View {
        val column = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            val pad = dp(20)
            setPadding(pad, pad, pad, pad)
        }

        column.addView(text("RatioWake", 28f, bold = true))
        column.addView(text("Sag „Hey Jarvis“ und Claude geht auf – ohne Power-Taste.", 15f))

        status = text("", 17f, bold = true)
        column.addView(status, spaced(16))
        toggle = button("Starten") {
            if (WakeService.running) WakeService.stop(this) else startListening()
            refresh()
        }
        column.addView(toggle)

        column.addView(heading("Berechtigungen"))
        micButton = button("") { requestPermissions(arrayOf(Manifest.permission.RECORD_AUDIO), REQUEST_OTHER) }
        notifyButton = button("") {
            requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), REQUEST_OTHER)
        }
        overlayButton = button("") { open(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, packageUri())) }
        batteryButton = button("") {
            open(Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, packageUri()))
        }
        column.addView(micButton)
        column.addView(notifyButton)
        column.addView(overlayButton)
        column.addView(batteryButton)
        column.addView(
            text(
                "Xiaomi: In den App-Infos zusätzlich „Autostart“ einschalten, Energiesparen auf " +
                    "„Keine Beschränkungen“ stellen und unter „Weitere Berechtigungen“ die Option " +
                    "„Pop-up-Fenster im Hintergrund anzeigen“ erlauben.",
                13f,
            ),
            spaced(8),
        )
        column.addView(
            button("App-Infos öffnen") {
                open(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, packageUri()))
            },
        )

        column.addView(heading("Was beim Weckwort passiert"))
        val assist = RadioButton(this).apply {
            id = View.generateViewId()
            text = "Wie Power-Taste halten (Standard-Assistent)"
        }
        val openApp = RadioButton(this).apply {
            id = View.generateViewId()
            text = "Claude-App normal öffnen"
        }
        val group = RadioGroup(this).apply {
            addView(assist)
            addView(openApp)
            check(if (Prefs.mode(this@MainActivity) == Prefs.MODE_OPEN_APP) openApp.id else assist.id)
            setOnCheckedChangeListener { _, checkedId ->
                val mode = if (checkedId == openApp.id) Prefs.MODE_OPEN_APP else Prefs.MODE_ASSIST
                Prefs.setMode(this@MainActivity, mode)
            }
        }
        column.addView(group)
        column.addView(button("Jetzt testen") { startActivity(Intent(this, TriggerActivity::class.java)) })
        resultText = text("", 13f)
        column.addView(resultText)
        column.addView(
            button("Standard-Assistent prüfen") { open(Intent(Settings.ACTION_MANAGE_DEFAULT_APPS_SETTINGS)) },
        )

        column.addView(heading("Erkennung"))
        thresholdLabel = text("", 15f)
        column.addView(thresholdLabel)
        val span = ((Prefs.THRESHOLD_MAX - Prefs.THRESHOLD_MIN) * 100).roundToInt()
        val seek = SeekBar(this).apply {
            max = span
            progress = ((Prefs.THRESHOLD_MAX - Prefs.threshold(this@MainActivity)) * 100).roundToInt()
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(seekBar: SeekBar, value: Int, fromUser: Boolean) {
                    if (!fromUser) return
                    Prefs.setThreshold(this@MainActivity, Prefs.THRESHOLD_MAX - value / 100f)
                    refresh()
                }

                override fun onStartTrackingTouch(seekBar: SeekBar) = Unit

                override fun onStopTrackingTouch(seekBar: SeekBar) = Unit
            })
        }
        column.addView(seek, spaced(4))
        column.addView(text("Links: weniger Fehlauslöser · Rechts: reagiert leichter", 13f))
        scoreText = text("", 13f)
        column.addView(scoreText, spaced(8))

        column.addView(
            Switch(this).apply {
                text = "Auch bei ausgeschaltetem Bildschirm (mehr Akku, gilt ab dem nächsten Start)"
                isChecked = Prefs.screenOff(this@MainActivity)
                setOnCheckedChangeListener { _, on -> Prefs.setScreenOff(this@MainActivity, on) }
            },
            spaced(12),
        )
        column.addView(
            Switch(this).apply {
                text = "Kurz vibrieren, wenn das Weckwort erkannt wurde"
                isChecked = Prefs.vibrate(this@MainActivity)
                setOnCheckedChangeListener { _, on -> Prefs.setVibrate(this@MainActivity, on) }
            },
            spaced(8),
        )

        column.addView(
            text(
                "Die Erkennung läuft nur auf dem Gerät. Audio wird weder gespeichert noch gesendet. " +
                    "Weckwort-Modelle: openWakeWord (CC BY-NC-SA 4.0), nur für private Nutzung.",
                12f,
            ),
            spaced(24),
        )

        return ScrollView(this).apply {
            fitsSystemWindows = true
            addView(column)
        }
    }

    private fun text(value: String, size: Float, bold: Boolean = false) = TextView(this).apply {
        text = value
        textSize = size
        if (bold) setTypeface(typeface, Typeface.BOLD)
    }

    private fun heading(value: String): View = text(value, 18f, bold = true).apply {
        layoutParams = spaced(28)
    }

    private fun button(label: String, onClick: () -> Unit) = Button(this).apply {
        text = label
        isAllCaps = false
        setOnClickListener { onClick() }
    }

    private fun spaced(topDp: Int) = LinearLayout.LayoutParams(
        ViewGroup.LayoutParams.MATCH_PARENT,
        ViewGroup.LayoutParams.WRAP_CONTENT,
    ).apply { topMargin = dp(topDp) }

    private fun dp(value: Int) = (value * resources.displayMetrics.density).roundToInt()

    private companion object {
        const val REQUEST_START = 1
        const val REQUEST_OTHER = 2
    }
}
