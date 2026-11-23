package de.ratio.jarvis.brain

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL

/** Schlanker Client für die Claude Messages API – bewusst ohne zusätzliche Bibliotheken. */
class ClaudeClient(private val apiKey: String, private val model: String) {

    suspend fun send(system: String, messages: JSONArray, tools: JSONArray): JSONObject =
        withContext(Dispatchers.IO) {
            val body = JSONObject()
                .put("model", model)
                .put("max_tokens", 600)
                .put("system", system)
                .put("messages", messages)
                .put("tools", tools)

            val connection = URL(ENDPOINT).openConnection() as HttpURLConnection
            try {
                connection.requestMethod = "POST"
                connection.connectTimeout = 10_000
                connection.readTimeout = 30_000
                connection.doOutput = true
                connection.setRequestProperty("x-api-key", apiKey)
                connection.setRequestProperty("anthropic-version", API_VERSION)
                connection.setRequestProperty("content-type", "application/json")
                connection.outputStream.use { it.write(body.toString().toByteArray(Charsets.UTF_8)) }

                val code = connection.responseCode
                val stream = if (code in 200..299) connection.inputStream else connection.errorStream
                val text = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }.orEmpty()
                if (code !in 200..299) throw IOException(errorMessage(code, text))
                JSONObject(text)
            } finally {
                connection.disconnect()
            }
        }

    private fun errorMessage(code: Int, body: String): String {
        val detail = try {
            JSONObject(body).optJSONObject("error")?.optString("message").orEmpty()
        } catch (e: Exception) {
            ""
        }
        return when (code) {
            401 -> "Der Claude-API-Key wird nicht akzeptiert."
            404 -> "Das Modell „$model“ gibt es nicht. Prüfe die Einstellung."
            429 -> "Zu viele Anfragen oder Guthaben aufgebraucht."
            else -> "Claude API meldet Fehler $code. $detail".trim()
        }
    }

    private companion object {
        const val ENDPOINT = "https://api.anthropic.com/v1/messages"
        const val API_VERSION = "2023-06-01"
    }
}
