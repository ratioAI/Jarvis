package de.ratio.jarvis.brain

import org.json.JSONObject

/**
 * Schnellweg ohne Internet: Eindeutige Standardbefehle werden direkt auf dem Gerät erkannt.
 * Alles, was hier nicht sicher passt, geht an Claude.
 */
object LocalIntents {
    data class Match(val tool: String, val input: JSONObject, val reply: String)

    private val flashOff = Regex("""\baus(schalten|machen)?\b""")
    private val flashOn = Regex("""\b(an|ein)(schalten|machen)?\b""")
    private val alarm = Regex("""\b(weck\w*)\b.*?\b(\d{1,2})(?:(?::|\.|\s*uhr\s*)(\d{2}))?""")
    private val alarmNotSimple = Regex("""\b(in|minuten?|stunden?|lösch\w*|aus|ab|stopp\w*|jeden|täglich)\b""")
    private val timer = Regex("""\btimer\b.*?(\d{1,3})\s*(sekunden?|minuten?|stunden?)""")
    private val timerNotSimple = Regex("""\b(lösch\w*|stopp\w*|abbrechen|und)\b""")

    fun match(utterance: String): Match? {
        val text = utterance.lowercase().trim()
        return flashlight(text) ?: timer(text) ?: alarm(text)
    }

    private fun flashlight(text: String): Match? {
        if ("taschenlampe" !in text) return null
        return when {
            flashOff.containsMatchIn(text) ->
                Match("flashlight", JSONObject().put("on", false), "Taschenlampe ist aus.")
            flashOn.containsMatchIn(text) ->
                Match("flashlight", JSONObject().put("on", true), "Taschenlampe ist an.")
            else -> null
        }
    }

    private fun timer(text: String): Match? {
        if (timerNotSimple.containsMatchIn(text)) return null
        val m = timer.find(text) ?: return null
        val amount = m.groupValues[1].toInt()
        val unit = m.groupValues[2]
        val seconds = when {
            unit.startsWith("sekunde") -> amount
            unit.startsWith("minute") -> amount * 60
            else -> amount * 3600
        }
        if (seconds !in 1..86_400) return null
        return Match(
            "set_timer",
            JSONObject().put("seconds", seconds),
            "Timer auf $amount ${unit.replaceFirstChar { it.uppercase() }} gestellt.",
        )
    }

    private fun alarm(text: String): Match? {
        if (alarmNotSimple.containsMatchIn(text)) return null
        val m = alarm.find(text) ?: return null
        val hour = m.groupValues[2].toInt()
        val minute = m.groupValues[3].toIntOrNull() ?: 0
        if (hour !in 0..23 || minute !in 0..59) return null
        val spoken = if (minute == 0) "$hour Uhr" else "$hour Uhr $minute"
        return Match(
            "set_alarm",
            JSONObject().put("hour", hour).put("minute", minute),
            "Wecker auf $spoken gestellt.",
        )
    }
}
