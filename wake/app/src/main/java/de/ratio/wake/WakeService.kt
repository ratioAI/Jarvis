package de.ratio.wake

import android.Manifest
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.content.pm.ServiceInfo
import android.graphics.drawable.Icon
import android.media.AudioFormat
import android.media.AudioRecord
import android.media.MediaRecorder
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.PowerManager
import android.os.VibrationEffect
import android.os.Vibrator
import de.ratio.wake.detect.DetectionGate
import de.ratio.wake.detect.WakeWordDetector

/**
 * Vordergrunddienst, der das Mikrofon liest und auf „Hey Jarvis“ wartet.
 * Das Audio wird nur im Arbeitsspeicher ausgewertet, nie gespeichert und nie gesendet.
 */
class WakeService : Service() {
    private val main = Handler(Looper.getMainLooper())
    private var worker: Thread? = null

    @Volatile
    private var stopRequested = false

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            Prefs.setWanted(this, false)
            stopSelf()
            return START_NOT_STICKY
        }
        if (checkSelfPermission(Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED) {
            lastError = "Mikrofon ist nicht erlaubt"
            notifyUi()
            stopSelf()
            return START_NOT_STICKY
        }
        try {
            startForeground(NOTIFICATION_ID, listeningNotification(), ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE)
        } catch (e: Exception) {
            // Passiert, wenn Android den Dienst im Hintergrund neu starten will: Mikrofon-Dienste
            // dürfen nur beginnen, während die App sichtbar ist. Dann um einen Tipp bitten.
            showReactivateNotification(this)
            stopSelf()
            return START_NOT_STICKY
        }
        getSystemService(NotificationManager::class.java).cancel(REACTIVATE_ID)
        if (worker == null) {
            stopRequested = false
            worker = Thread({ listenLoop() }, "RatioWake-listen").also { it.start() }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        stopRequested = true
        worker = null
        running = false
        notifyUi()
        super.onDestroy()
    }

    private fun listenLoop() {
        var record: AudioRecord? = null
        var detector: WakeWordDetector? = null
        var wakeLock: PowerManager.WakeLock? = null
        try {
            detector = WakeWordDetector(
                asset("melspectrogram.onnx"),
                asset("embedding_model.onnx"),
                asset("hey_jarvis_v0.1.onnx"),
            )
            val minBuffer = AudioRecord.getMinBufferSize(
                WakeWordDetector.SAMPLE_RATE,
                AudioFormat.CHANNEL_IN_MONO,
                AudioFormat.ENCODING_PCM_16BIT,
            )
            record = AudioRecord(
                MediaRecorder.AudioSource.VOICE_RECOGNITION,
                WakeWordDetector.SAMPLE_RATE,
                AudioFormat.CHANNEL_IN_MONO,
                AudioFormat.ENCODING_PCM_16BIT,
                maxOf(minBuffer, WakeWordDetector.CHUNK * 2 * 8),
            )
            check(record.state == AudioRecord.STATE_INITIALIZED) { "Mikrofon ließ sich nicht öffnen" }
            record.startRecording()

            if (Prefs.screenOff(this)) {
                // Ohne Wake-Lock schläft der Prozessor bei ausgeschaltetem Bildschirm ein
                // und die Erkennung bleibt stehen.
                wakeLock = getSystemService(PowerManager::class.java)
                    .newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "RatioWake:listen")
                wakeLock.acquire()
            }

            val gate = DetectionGate(Prefs.threshold(this))
            val chunk = ShortArray(WakeWordDetector.CHUNK)
            var count = 0
            var peak = 0f
            lastError = null
            running = true
            notifyUi()

            while (!stopRequested) {
                var filled = 0
                while (filled < chunk.size && !stopRequested) {
                    val read = record.read(chunk, filled, chunk.size - filled)
                    check(read >= 0) { "Mikrofon-Fehler $read" }
                    filled += read
                }
                if (stopRequested) break

                val score = detector.process(chunk)
                if (gate.offer(score)) onWakeWord()

                peak = maxOf(peak, score)
                count++
                if (count % UI_EVERY_CHUNKS == 0) {
                    gate.threshold = Prefs.threshold(this)
                    currentScore = score
                    peakScore = peak
                    notifyUi()
                }
                if (count % PEAK_WINDOW_CHUNKS == 0) peak = 0f
            }
        } catch (e: Exception) {
            lastError = e.message ?: e.javaClass.simpleName
        } finally {
            try {
                record?.stop()
            } catch (e: Exception) {
                // Aufnahme lief nicht – nichts zu stoppen.
            }
            record?.release()
            detector?.close()
            if (wakeLock?.isHeld == true) wakeLock.release()
            running = false
            currentScore = 0f
            peakScore = 0f
            notifyUi()
            if (!stopRequested) main.post { stopSelf() }
        }
    }

    private fun onWakeWord() {
        triggerCount++
        if (Prefs.vibrate(this)) {
            try {
                getSystemService(Vibrator::class.java)
                    ?.vibrate(VibrationEffect.createOneShot(60, VibrationEffect.DEFAULT_AMPLITUDE))
            } catch (e: Exception) {
                // Vibration ist nur eine Rückmeldung, kein Grund abzubrechen.
            }
        }
        val intent = Intent(this, TriggerActivity::class.java)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_NO_ANIMATION)
        try {
            startActivity(intent)
        } catch (e: Exception) {
            lastError = "Claude ließ sich nicht öffnen: ${e.message}"
        }
    }

    private fun asset(name: String): ByteArray = assets.open(name).use { it.readBytes() }

    private fun listeningNotification(): Notification {
        ensureChannel(this)
        val open = PendingIntent.getActivity(
            this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE,
        )
        val stop = PendingIntent.getService(
            this, 1, Intent(this, WakeService::class.java).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE,
        )
        return Notification.Builder(this, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_stat_wake)
            .setContentTitle("RatioWake hört zu")
            .setContentText("Sag „Hey Jarvis“, um Claude zu öffnen")
            .setOngoing(true)
            .setContentIntent(open)
            .addAction(Notification.Action.Builder(null as Icon?, "Stopp", stop).build())
            .build()
    }

    companion object {
        const val ACTION_STOP = "de.ratio.wake.STOP"
        const val EXTRA_AUTOSTART = "autostart"

        private const val CHANNEL_ID = "wake"
        private const val NOTIFICATION_ID = 1
        private const val REACTIVATE_ID = 2
        private const val UI_EVERY_CHUNKS = 3
        private const val PEAK_WINDOW_CHUNKS = 36

        @Volatile
        var running = false
            private set

        @Volatile
        var currentScore = 0f
            private set

        /** Höchster Treffer-Wert der letzten rund drei Sekunden. */
        @Volatile
        var peakScore = 0f
            private set

        @Volatile
        var triggerCount = 0
            private set

        @Volatile
        var lastError: String? = null
            private set

        /** Wird auf dem Hauptthread aufgerufen, wenn sich der Zustand ändert. */
        @Volatile
        var listener: (() -> Unit)? = null

        private val uiHandler = Handler(Looper.getMainLooper())

        private fun notifyUi() {
            if (listener != null) uiHandler.post { listener?.invoke() }
        }

        fun start(context: Context) {
            Prefs.setWanted(context, true)
            context.startForegroundService(Intent(context, WakeService::class.java))
        }

        fun stop(context: Context) {
            Prefs.setWanted(context, false)
            context.stopService(Intent(context, WakeService::class.java))
        }

        private fun ensureChannel(context: Context) {
            val channel = NotificationChannel(CHANNEL_ID, "Weckwort", NotificationManager.IMPORTANCE_LOW)
            channel.description = "Zeigt, dass RatioWake auf das Weckwort hört"
            context.getSystemService(NotificationManager::class.java).createNotificationChannel(channel)
        }

        fun showReactivateNotification(context: Context) {
            ensureChannel(context)
            val open = PendingIntent.getActivity(
                context,
                2,
                Intent(context, MainActivity::class.java)
                    .putExtra(EXTRA_AUTOSTART, true)
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP),
                PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
            )
            val notification = Notification.Builder(context, CHANNEL_ID)
                .setSmallIcon(R.drawable.ic_stat_wake)
                .setContentTitle("Weckwort ist aus")
                .setContentText("Tippen, um „Hey Jarvis“ wieder einzuschalten")
                .setAutoCancel(true)
                .setContentIntent(open)
                .build()
            context.getSystemService(NotificationManager::class.java).notify(REACTIVATE_ID, notification)
        }
    }
}
