package de.ratio.jarvis.core

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * Speichert Schlüssel (Picovoice, Claude) verschlüsselt. Der AES-Schlüssel liegt im
 * Android-Keystore und verlässt das Gerät nie; in den SharedPreferences steht nur Chiffrat.
 */
object SecureStore {
    const val PICOVOICE_KEY = "picovoice_access_key"
    const val CLAUDE_KEY = "claude_api_key"
    const val MODEL = "claude_model"
    const val DEFAULT_MODEL = "claude-haiku-5-5"

    private const val PREFS = "jarvis_secure"
    private const val ALIAS = "ratiojarvis_master"
    private const val TRANSFORMATION = "AES/GCM/NoPadding"

    fun put(context: Context, name: String, value: String) {
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.ENCRYPT_MODE, masterKey())
        val encrypted = cipher.doFinal(value.toByteArray(Charsets.UTF_8))
        val stored = encode(cipher.iv) + ":" + encode(encrypted)
        prefs(context).edit().putString(name, stored).apply()
    }

    fun get(context: Context, name: String): String? {
        val stored = prefs(context).getString(name, null) ?: return null
        val parts = stored.split(":")
        if (parts.size != 2) return null
        return try {
            val cipher = Cipher.getInstance(TRANSFORMATION)
            cipher.init(Cipher.DECRYPT_MODE, masterKey(), GCMParameterSpec(128, decode(parts[0])))
            String(cipher.doFinal(decode(parts[1])), Charsets.UTF_8).ifBlank { null }
        } catch (e: Exception) {
            // Keystore-Schlüssel weg (z. B. nach Zurücksetzen): Eintrag ist unbrauchbar.
            null
        }
    }

    fun has(context: Context, name: String): Boolean = get(context, name) != null

    fun remove(context: Context, name: String) {
        prefs(context).edit().remove(name).apply()
    }

    fun model(context: Context): String = get(context, MODEL) ?: DEFAULT_MODEL

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    private fun masterKey(): SecretKey {
        val keyStore = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (keyStore.getEntry(ALIAS, null) as? KeyStore.SecretKeyEntry)?.let { return it.secretKey }
        val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        generator.init(
            KeyGenParameterSpec.Builder(
                ALIAS,
                KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT,
            )
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build(),
        )
        return generator.generateKey()
    }

    private fun encode(bytes: ByteArray) = Base64.encodeToString(bytes, Base64.NO_WRAP)
    private fun decode(text: String) = Base64.decode(text, Base64.NO_WRAP)
}
