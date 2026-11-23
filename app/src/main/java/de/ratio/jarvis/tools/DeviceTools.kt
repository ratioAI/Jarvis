package de.ratio.jarvis.tools

import android.content.Context
import android.content.Intent
import android.hardware.camera2.CameraCharacteristics
import android.hardware.camera2.CameraManager
import android.net.Uri
import org.json.JSONObject

class FlashlightTool : Tool {
    override val name = "flashlight"
    override val description = "Schaltet die Taschenlampe des Handys an oder aus."
    override val inputSchema = schema(
        JSONObject().put("on", prop("boolean", "true = an, false = aus")),
        "on",
    )
    override val allowedWhenLocked = true

    override suspend fun execute(context: Context, input: JSONObject): ToolResult {
        val on = input.optBoolean("on", true)
        val manager = context.getSystemService(CameraManager::class.java)
        val cameraId = manager.cameraIdList.firstOrNull { id ->
            manager.getCameraCharacteristics(id)
                .get(CameraCharacteristics.FLASH_INFO_AVAILABLE) == true
        } ?: return ToolResult(false, "Dieses Gerät hat keine Taschenlampe.")
        manager.setTorchMode(cameraId, on)
        return ToolResult(true, if (on) "Taschenlampe ist an." else "Taschenlampe ist aus.")
    }
}

class OpenAppTool : Tool {
    override val name = "open_app"
    override val description =
        "Öffnet eine installierte App anhand ihres Namens, z. B. „Spotify“ oder „Kamera“."
    override val inputSchema = schema(
        JSONObject().put("app_name", prop("string", "Name der App, wie er auf dem Startbildschirm steht")),
        "app_name",
    )
    override val allowedWhenLocked = false

    override suspend fun execute(context: Context, input: JSONObject): ToolResult {
        val wanted = input.optString("app_name").trim()
        if (wanted.isEmpty()) return ToolResult(false, "Kein App-Name angegeben.")
        val pm = context.packageManager
        val launcherIntent = Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER)
        val apps = pm.queryIntentActivities(launcherIntent, 0)
            .map { it.loadLabel(pm).toString() to it.activityInfo.packageName }
        val match = apps.firstOrNull { it.first.equals(wanted, ignoreCase = true) }
            ?: apps.firstOrNull { it.first.contains(wanted, ignoreCase = true) }
            ?: return ToolResult(false, "Ich finde keine App namens „$wanted“.")
        val intent = pm.getLaunchIntentForPackage(match.second)
            ?: return ToolResult(false, "„${match.first}“ lässt sich nicht starten.")
        val result = context.launchActivity(intent)
        return if (result.ok) ToolResult(true, "${match.first} geöffnet.") else result
    }
}

class ComposeEmailTool : Tool {
    override val name = "compose_email"
    override val description =
        "Öffnet einen fertigen E-Mail-Entwurf in der Mail-App. Gesendet wird nichts: " +
            "Der Nutzer prüft den Entwurf und tippt selbst auf Senden."
    override val inputSchema = schema(
        JSONObject()
            .put("to", prop("string", "E-Mail-Adresse des Empfängers; leer lassen, wenn unbekannt"))
            .put("subject", prop("string", "Betreff"))
            .put("body", prop("string", "Text der Mail")),
        "subject", "body",
    )
    override val allowedWhenLocked = false

    override suspend fun execute(context: Context, input: JSONObject): ToolResult {
        val to = input.optString("to").trim()
        val intent = Intent(Intent.ACTION_SENDTO, Uri.parse("mailto:"))
            .putExtra(Intent.EXTRA_SUBJECT, input.optString("subject"))
            .putExtra(Intent.EXTRA_TEXT, input.optString("body"))
        if (to.isNotEmpty()) intent.putExtra(Intent.EXTRA_EMAIL, arrayOf(to))
        val result = context.launchActivity(intent)
        return if (result.ok) {
            ToolResult(true, "Entwurf ist in der Mail-App geöffnet, noch nicht gesendet.")
        } else {
            result
        }
    }
}
