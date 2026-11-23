package de.ratio.jarvis.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
import android.media.AudioManager
import android.media.ToneGenerator
import android.os.IBinder
import androidx.core.app.NotificationCompat
import androidx.core.app.ServiceCompat
import de.ratio.jarvis.MainActivity
import de.ratio.jarvis.R
import de.ratio.jarvis.brain.Orchestrator
import de.ratio.jarvis.core.JarvisState
import de.ratio.jarvis.core.Role
import de.ratio.jarvis.core.SecureStore
import de.ratio.jarvis.core.Status
import de.ratio.jarvis.tools.ToolRegistry
import de.ratio.jarvis.voice.Speaker
import de.ratio.jarvis.voice.SpeechToText
import de.ratio.jarvis.voice.WakeWordEngine
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull

/**
 * Vordergrunddienst: wartet auf „Jarvis“, hört einen Satz, lässt ihn ausführen und antwortet.
 * Android verlangt für dauerhaften Mikrofonzugriff die sichtbare Benachrichtigung.
 */
class JarvisService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private var running = false
    private var wake: WakeWordEngine? = null
    private var currentJob: Job? = null

    private lateinit var speaker: Speaker
    private lateinit var speechToText: SpeechToText
    private lateinit var orchestrator: Orchestrator

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        speaker = Speaker(this)
        speechToText = SpeechToText(this)
        orchestrator = Orchestrator(this, ToolRegistry(this))
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_START -> start()
            ACTION_STOP -> stopSelf()
            ACTION_LISTEN -> if (running) trigger { listenAndAnswer() }
            ACTION_COMMAND -> {
                val text = intent.getStringExtra(EXTRA_TEXT)
                if (running && !text.isNullOrBlank()) trigger { answer(text) }
            }
        }
        if (!running && intent?.action != ACTION_STOP) stopSelf()
        // Nicht automatisch neu starten: Mikrofon-Dienste dürfen nur aus dem Vordergrund starten.
        return START_NOT_STICKY
    }

    override fun onDestroy() {
        running = false
        scope.cancel()
        wake?.release()
        wake = null
        speaker.shutdown()
        JarvisState.status.value = Status.OFF
        super.onDestroy()
    }

    private fun start() {
        if (running) return
        createChannel()
        try {
            ServiceCompat.startForeground(
                this,
                NOTIFICATION_ID,
                buildNotification(),
                ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE,
            )
        } catch (e: Exception) {
            JarvisState.hint.value = "Dienst konnte nicht starten: ${e.message}"
            return
        }
        running = true
        startWakeWord()
        getSystemService(NotificationManager::class.java)
            .notify(NOTIFICATION_ID, buildNotification())
        setIdle()
    }

    private fun startWakeWord() {
        val accessKey = SecureStore.get(this, SecureStore.PICOVOICE_KEY)
        if (accessKey == null) {
            JarvisState.hint.value =
                "Ohne Picovoice-AccessKey gibt es kein Weckwort. Befehle gehen per Knopf oder Text."
            return
        }
        try {
            val engine = WakeWordEngine(this, accessKey) {
                // Der Rückruf kann von einem Audio-Thread kommen – auf den Main-Thread wechseln.
                scope.launch { trigger { listenAndAnswer() } }
            }
            engine.start()
            wake = engine
            JarvisState.hint.value = ""
        } catch (e: Exception) {
            wake = null
            JarvisState.hint.value = "Weckwort konnte nicht starten: ${e.message}"
        }
    }

    /** Startet einen Durchlauf. Läuft schon einer, wird der neue Auslöser ignoriert. */
    private fun trigger(block: suspend () -> Unit) {
        if (currentJob?.isActive == true) return
        currentJob = scope.launch {
            pauseWakeWord()
            try {
                block()
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                JarvisState.addLog(Role.JARVIS, "Fehler: ${e.message}")
            } finally {
                if (running) {
                    resumeWakeWord()
                    setIdle()
                }
            }
        }
    }

    private suspend fun listenAndAnswer() {
        JarvisState.status.value = Status.LISTENING
        beep()
        val text = withTimeoutOrNull(LISTEN_TIMEOUT_MS) { speechToText.listen() }
        if (text.isNullOrBlank()) {
            JarvisState.addLog(Role.JARVIS, "(nichts verstanden)")
            return
        }
        answer(text)
    }

    private suspend fun answer(text: String) {
        JarvisState.addLog(Role.USER, text)
        JarvisState.status.value = Status.THINKING
        val reply = try {
            orchestrator.handle(text)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            "Das hat nicht geklappt. ${e.message.orEmpty()}".trim()
        }
        JarvisState.addLog(Role.JARVIS, reply)
        JarvisState.status.value = Status.SPEAKING
        speaker.speak(reply)
    }

    private fun pauseWakeWord() {
        try {
            wake?.stop()
        } catch (e: Exception) {
            // war schon gestoppt
        }
    }

    private fun resumeWakeWord() {
        try {
            wake?.start()
        } catch (e: Exception) {
            JarvisState.hint.value = "Weckwort ist ausgefallen: ${e.message}"
            wake = null
        }
    }

    private fun setIdle() {
        JarvisState.status.value = if (wake != null) Status.IDLE else Status.IDLE_NO_WAKE
    }

    private fun beep() {
        try {
            val tone = ToneGenerator(AudioManager.STREAM_NOTIFICATION, 60)
            tone.startTone(ToneGenerator.TONE_PROP_BEEP, 120)
            scope.launch {
                kotlinx.coroutines.delay(400)
                tone.release()
            }
        } catch (e: Exception) {
            // Ton ist nur Komfort
        }
    }

    private fun createChannel() {
        val channel = NotificationChannel(
            CHANNEL_ID,
            getString(R.string.channel_name),
            NotificationManager.IMPORTANCE_LOW,
        )
        getSystemService(NotificationManager::class.java).createNotificationChannel(channel)
    }

    private fun buildNotification(): Notification {
        val open = PendingIntent.getActivity(
            this,
            0,
            Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE,
        )
        val stop = PendingIntent.getService(
            this,
            1,
            Intent(this, JarvisService::class.java).setAction(ACTION_STOP),
            PendingIntent.FLAG_IMMUTABLE,
        )
        val text = getString(
            if (wake != null) R.string.notification_idle else R.string.notification_no_wake,
        )
        return NotificationCompat.Builder(this, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_jarvis)
            .setContentTitle(getString(R.string.app_name))
            .setContentText(text)
            .setContentIntent(open)
            .setOngoing(true)
            .addAction(0, getString(R.string.notification_stop), stop)
            .build()
    }

    companion object {
        const val ACTION_START = "de.ratio.jarvis.START"
        const val ACTION_STOP = "de.ratio.jarvis.STOP"
        const val ACTION_LISTEN = "de.ratio.jarvis.LISTEN"
        const val ACTION_COMMAND = "de.ratio.jarvis.COMMAND"
        const val EXTRA_TEXT = "text"

        private const val CHANNEL_ID = "jarvis_listening"
        private const val NOTIFICATION_ID = 1
        private const val LISTEN_TIMEOUT_MS = 15_000L
    }
}
