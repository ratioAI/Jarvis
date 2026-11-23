package de.ratio.jarvis

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import de.ratio.jarvis.core.JarvisState
import de.ratio.jarvis.core.LogEntry
import de.ratio.jarvis.core.Role
import de.ratio.jarvis.core.SecureStore
import de.ratio.jarvis.core.Status
import de.ratio.jarvis.service.JarvisService

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // Die App ist immer dunkel, also helle Symbole in Status- und Navigationsleiste.
        val bars = SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
        enableEdgeToEdge(statusBarStyle = bars, navigationBarStyle = bars)
        setContent {
            MaterialTheme(colorScheme = JarvisColors) {
                JarvisScreen()
            }
        }
    }

    override fun onStart() {
        super.onStart()
        JarvisState.uiVisible = true
    }

    override fun onStop() {
        JarvisState.uiVisible = false
        super.onStop()
    }
}

private val JarvisColors = darkColorScheme(
    primary = Color(0xFF35D0E6),
    onPrimary = Color(0xFF00363E),
    background = Color(0xFF0B1118),
    surface = Color(0xFF0B1118),
    surfaceVariant = Color(0xFF16202B),
)

@Composable
private fun JarvisScreen() {
    val context = LocalContext.current
    val status by JarvisState.status.collectAsStateWithLifecycle()
    val log by JarvisState.log.collectAsStateWithLifecycle()
    val hint by JarvisState.hint.collectAsStateWithLifecycle()
    val running = status != Status.OFF
    val busy = status == Status.LISTENING || status == Status.THINKING || status == Status.SPEAKING

    var command by remember { mutableStateOf("") }
    var overlayAllowed by remember { mutableStateOf(Settings.canDrawOverlays(context)) }
    // Nach der Rückkehr aus den Systemeinstellungen neu prüfen.
    LifecycleResumeEffect(Unit) {
        overlayAllowed = Settings.canDrawOverlays(context)
        onPauseOrDispose { }
    }

    val permissionLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestMultiplePermissions(),
    ) { granted ->
        if (granted[Manifest.permission.RECORD_AUDIO] == true) {
            startJarvis(context)
        } else {
            JarvisState.hint.value = "Ohne Mikrofon-Berechtigung kann Jarvis nicht zuhören."
        }
    }

    fun sendCommand() {
        val text = command.trim()
        if (text.isEmpty() || !running) return
        context.startService(
            Intent(context, JarvisService::class.java)
                .setAction(JarvisService.ACTION_COMMAND)
                .putExtra(JarvisService.EXTRA_TEXT, text),
        )
        command = ""
    }

    Scaffold { innerPadding ->
        LazyColumn(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
                .imePadding(),
            contentPadding = PaddingValues(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            item {
                Text("RatioJarvis", style = MaterialTheme.typography.headlineMedium)
                Text(
                    status.label,
                    style = MaterialTheme.typography.titleMedium,
                    color = MaterialTheme.colorScheme.primary,
                )
            }

            item {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    if (running) {
                        OutlinedButton(onClick = { stopJarvis(context) }) { Text("Stoppen") }
                        Button(
                            enabled = !busy,
                            onClick = {
                                context.startService(
                                    Intent(context, JarvisService::class.java)
                                        .setAction(JarvisService.ACTION_LISTEN),
                                )
                            },
                        ) { Text("Zuhören") }
                    } else {
                        Button(
                            onClick = {
                                if (hasPermission(context, Manifest.permission.RECORD_AUDIO)) {
                                    startJarvis(context)
                                } else {
                                    permissionLauncher.launch(
                                        arrayOf(
                                            Manifest.permission.RECORD_AUDIO,
                                            Manifest.permission.POST_NOTIFICATIONS,
                                        ),
                                    )
                                }
                            },
                        ) { Text("Jarvis starten") }
                    }
                }
            }

            if (hint.isNotEmpty()) {
                item { Text(hint, color = MaterialTheme.colorScheme.error) }
            }

            if (!overlayAllowed) {
                item {
                    Card(modifier = Modifier.fillMaxWidth()) {
                        Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                            Text(
                                "Damit Jarvis bei ausgeschaltetem Bildschirm Wecker stellen oder Apps " +
                                    "öffnen kann, braucht er „Über anderen Apps einblenden“.",
                            )
                            OutlinedButton(
                                onClick = {
                                    context.startActivity(
                                        Intent(
                                            Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                                            Uri.parse("package:${context.packageName}"),
                                        ),
                                    )
                                },
                            ) { Text("Berechtigung öffnen") }
                        }
                    }
                }
            }

            item {
                OutlinedTextField(
                    value = command,
                    onValueChange = { command = it },
                    modifier = Modifier.fillMaxWidth(),
                    enabled = running && !busy,
                    singleLine = true,
                    label = { Text(if (running) "Befehl tippen (Test ohne Stimme)" else "Erst Jarvis starten") },
                    keyboardOptions = KeyboardOptions(imeAction = ImeAction.Send),
                    keyboardActions = KeyboardActions(onSend = { sendCommand() }),
                )
            }

            items(log.asReversed(), key = { it.id }) { entry -> LogRow(entry) }

            item { SettingsCard(context) }
        }
    }
}

@Composable
private fun LogRow(entry: LogEntry) {
    val isUser = entry.role == Role.USER
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = if (isUser) Arrangement.End else Arrangement.Start,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Card {
            Text(
                text = entry.text,
                modifier = Modifier.padding(horizontal = 12.dp, vertical = 8.dp),
                color = if (isUser) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.onSurface,
            )
        }
    }
}

@Composable
private fun SettingsCard(context: Context) {
    var picovoice by remember { mutableStateOf("") }
    var claude by remember { mutableStateOf("") }
    var model by remember { mutableStateOf(SecureStore.model(context)) }
    var hasPicovoice by remember { mutableStateOf(SecureStore.has(context, SecureStore.PICOVOICE_KEY)) }
    var hasClaude by remember { mutableStateOf(SecureStore.has(context, SecureStore.CLAUDE_KEY)) }
    var saved by remember { mutableStateOf(false) }

    Card(modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Einstellungen", style = MaterialTheme.typography.titleMedium)
            Text(
                "Schlüssel werden verschlüsselt im Android-Keystore abgelegt und nie angezeigt.",
                style = MaterialTheme.typography.bodySmall,
            )
            OutlinedTextField(
                value = picovoice,
                onValueChange = { picovoice = it; saved = false },
                modifier = Modifier.fillMaxWidth(),
                singleLine = true,
                visualTransformation = PasswordVisualTransformation(),
                label = { Text(if (hasPicovoice) "Picovoice-AccessKey (gespeichert)" else "Picovoice-AccessKey") },
            )
            OutlinedTextField(
                value = claude,
                onValueChange = { claude = it; saved = false },
                modifier = Modifier.fillMaxWidth(),
                singleLine = true,
                visualTransformation = PasswordVisualTransformation(),
                label = { Text(if (hasClaude) "Claude-API-Key (gespeichert)" else "Claude-API-Key") },
            )
            OutlinedTextField(
                value = model,
                onValueChange = { model = it; saved = false },
                modifier = Modifier.fillMaxWidth(),
                singleLine = true,
                label = { Text("Claude-Modell") },
            )
            Button(
                onClick = {
                    if (picovoice.isNotBlank()) {
                        SecureStore.put(context, SecureStore.PICOVOICE_KEY, picovoice.trim())
                        hasPicovoice = true
                        picovoice = ""
                    }
                    if (claude.isNotBlank()) {
                        SecureStore.put(context, SecureStore.CLAUDE_KEY, claude.trim())
                        hasClaude = true
                        claude = ""
                    }
                    if (model.isBlank()) {
                        SecureStore.remove(context, SecureStore.MODEL)
                        model = SecureStore.DEFAULT_MODEL
                    } else {
                        SecureStore.put(context, SecureStore.MODEL, model.trim())
                    }
                    saved = true
                },
            ) { Text("Speichern") }
            if (saved) {
                Text(
                    "Gespeichert. Ein neuer Picovoice-Key gilt nach „Stoppen“ und „Jarvis starten“.",
                    style = MaterialTheme.typography.bodySmall,
                )
            }
        }
    }
}

private fun hasPermission(context: Context, permission: String): Boolean =
    ContextCompat.checkSelfPermission(context, permission) == PackageManager.PERMISSION_GRANTED

private fun startJarvis(context: Context) {
    ContextCompat.startForegroundService(
        context,
        Intent(context, JarvisService::class.java).setAction(JarvisService.ACTION_START),
    )
}

private fun stopJarvis(context: Context) {
    context.stopService(Intent(context, JarvisService::class.java))
}
