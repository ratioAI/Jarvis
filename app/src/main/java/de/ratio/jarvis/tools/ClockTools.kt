package de.ratio.jarvis.tools

import android.content.Context
import android.content.Intent
import android.provider.AlarmClock
import org.json.JSONObject

class SetAlarmTool : Tool {
    override val name = "set_alarm"
    override val description =
        "Stellt einen Wecker in der Uhr-App des Handys auf die nächste passende Uhrzeit (24-Stunden-Format)."
    override val inputSchema = schema(
        JSONObject()
            .put("hour", prop("integer", "Stunde, 0 bis 23"))
            .put("minute", prop("integer", "Minute, 0 bis 59"))
            .put("label", prop("string", "Optionale Bezeichnung des Weckers")),
        "hour", "minute",
    )
    override val allowedWhenLocked = true

    override suspend fun execute(context: Context, input: JSONObject): ToolResult {
        val hour = input.optInt("hour", -1)
        val minute = input.optInt("minute", 0)
        if (hour !in 0..23 || minute !in 0..59) return ToolResult(false, "Ungültige Uhrzeit.")
        val intent = Intent(AlarmClock.ACTION_SET_ALARM)
            .putExtra(AlarmClock.EXTRA_HOUR, hour)
            .putExtra(AlarmClock.EXTRA_MINUTES, minute)
            .putExtra(AlarmClock.EXTRA_SKIP_UI, true)
        input.optString("label").takeIf { it.isNotBlank() }?.let {
            intent.putExtra(AlarmClock.EXTRA_MESSAGE, it)
        }
        val result = context.launchActivity(intent)
        return if (result.ok) {
            ToolResult(true, "Wecker gestellt auf %02d:%02d Uhr.".format(hour, minute))
        } else {
            result
        }
    }
}

class SetTimerTool : Tool {
    override val name = "set_timer"
    override val description = "Startet einen Timer in der Uhr-App des Handys."
    override val inputSchema = schema(
        JSONObject()
            .put("seconds", prop("integer", "Dauer in Sekunden, 1 bis 86400"))
            .put("label", prop("string", "Optionale Bezeichnung des Timers")),
        "seconds",
    )
    override val allowedWhenLocked = true

    override suspend fun execute(context: Context, input: JSONObject): ToolResult {
        val seconds = input.optInt("seconds", 0)
        if (seconds !in 1..86_400) return ToolResult(false, "Ungültige Timer-Dauer.")
        val intent = Intent(AlarmClock.ACTION_SET_TIMER)
            .putExtra(AlarmClock.EXTRA_LENGTH, seconds)
            .putExtra(AlarmClock.EXTRA_SKIP_UI, true)
        input.optString("label").takeIf { it.isNotBlank() }?.let {
            intent.putExtra(AlarmClock.EXTRA_MESSAGE, it)
        }
        val result = context.launchActivity(intent)
        return if (result.ok) ToolResult(true, "Timer läuft: $seconds Sekunden.") else result
    }
}
