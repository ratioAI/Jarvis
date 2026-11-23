package de.ratio.jarvis.tools

import android.app.KeyguardManager
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.provider.Settings
import de.ratio.jarvis.core.JarvisState
import kotlinx.coroutines.CancellationException
import org.json.JSONArray
import org.json.JSONObject

data class ToolResult(val ok: Boolean, val message: String)

/** Eine Funktion, die Jarvis auf dem Handy ausführen kann. */
interface Tool {
    val name: String
    val description: String

    /** JSON-Schema der Eingabe, so wie die Claude API es erwartet. */
    val inputSchema: JSONObject

    /** Harmlose Funktionen dürfen auch bei gesperrtem Gerät laufen. */
    val allowedWhenLocked: Boolean

    suspend fun execute(context: Context, input: JSONObject): ToolResult
}

class ToolRegistry(context: Context) {
    private val context = context.applicationContext

    private val tools: List<Tool> = listOf(
        SetAlarmTool(),
        SetTimerTool(),
        FlashlightTool(),
        OpenAppTool(),
        ComposeEmailTool(),
    )

    fun isDeviceLocked(): Boolean =
        context.getSystemService(KeyguardManager::class.java).isDeviceLocked

    /** Tool-Liste im Format der Claude API. */
    fun toApiJson(): JSONArray = JSONArray().apply {
        tools.forEach { tool ->
            put(
                JSONObject()
                    .put("name", tool.name)
                    .put("description", tool.description)
                    .put("input_schema", tool.inputSchema),
            )
        }
    }

    suspend fun run(name: String, input: JSONObject): ToolResult {
        val tool = tools.firstOrNull { it.name == name }
            ?: return ToolResult(false, "Unbekannte Funktion: $name")
        if (!tool.allowedWhenLocked && isDeviceLocked()) {
            return ToolResult(false, "Das Gerät ist gesperrt. Das geht erst nach dem Entsperren.")
        }
        return try {
            tool.execute(context, input)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            ToolResult(false, "Fehler bei $name: ${e.message}")
        }
    }
}

/**
 * Öffnet eine andere App. Aus dem Hintergrund blockt Android das stillschweigend, solange
 * „Über anderen Apps einblenden“ nicht erlaubt ist – deshalb vorher prüfen und ehrlich melden.
 */
internal fun Context.launchActivity(intent: Intent): ToolResult {
    if (!JarvisState.uiVisible && !Settings.canDrawOverlays(this)) {
        return ToolResult(
            false,
            "Mir fehlt die Berechtigung „Über anderen Apps einblenden“. Erlaube sie in der RatioJarvis-App.",
        )
    }
    return try {
        startActivity(intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        ToolResult(true, "ok")
    } catch (e: ActivityNotFoundException) {
        ToolResult(false, "Dafür ist keine passende App installiert.")
    } catch (e: SecurityException) {
        ToolResult(false, "Android hat das Öffnen der App verweigert.")
    }
}

internal fun schema(properties: JSONObject, vararg required: String): JSONObject =
    JSONObject()
        .put("type", "object")
        .put("properties", properties)
        .put("required", JSONArray(required.toList()))

internal fun prop(type: String, description: String): JSONObject =
    JSONObject().put("type", type).put("description", description)
