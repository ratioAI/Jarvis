package de.ratio.jarvis.core

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.update

enum class Status(val label: String) {
    OFF("Aus"),
    IDLE("Wartet auf „Jarvis“"),
    IDLE_NO_WAKE("Aktiv – Weckwort aus"),
    LISTENING("Hört zu …"),
    THINKING("Denkt nach …"),
    SPEAKING("Spricht …"),
}

enum class Role { USER, JARVIS }

data class LogEntry(val id: Long, val role: Role, val text: String)

/** Gemeinsamer Zustand von Dienst und Oberfläche. Lebt nur im Arbeitsspeicher. */
object JarvisState {
    val status = MutableStateFlow(Status.OFF)
    val log = MutableStateFlow<List<LogEntry>>(emptyList())

    /** Hinweis für die Oberfläche, z. B. fehlender Schlüssel. Leer = kein Hinweis. */
    val hint = MutableStateFlow("")

    /** Ist die App gerade sichtbar? Dann darf sie ohne Sonderrecht andere Apps öffnen. */
    @Volatile
    var uiVisible: Boolean = false

    private var nextId = 0L

    @Synchronized
    fun addLog(role: Role, text: String) {
        val entry = LogEntry(nextId++, role, text)
        log.update { (it + entry).takeLast(MAX_LOG) }
    }

    private const val MAX_LOG = 50
}
