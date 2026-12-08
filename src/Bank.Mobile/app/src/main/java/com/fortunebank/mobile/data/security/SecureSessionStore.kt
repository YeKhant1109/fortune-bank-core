package com.fortunebank.mobile.data.security

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import kotlinx.coroutines.flow.first
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

private val Context.fortuneDataStore by preferencesDataStore(name = "fortune_bank_secure_prefs")

class SecureSessionStore(private val context: Context) {

    companion object {
        private const val KEY_ALIAS = "FortuneBankSessionAesKey"
        private const val TRANSFORMATION = "AES/GCM/NoPadding"
        private val KEY_TOKEN_ENC = stringPreferencesKey("enc_retail_jwt")
        private val KEY_BASE_URL = stringPreferencesKey("api_base_url")
    }

    private fun getOrCreateKey(): SecretKey {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val existing = ks.getEntry(KEY_ALIAS, null) as? KeyStore.SecretKeyEntry
        if (existing != null) return existing.secretKey

        val keyGen = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        val spec = KeyGenParameterSpec.Builder(
            KEY_ALIAS,
            KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
        )
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
            .setKeySize(256)
            .build()
        keyGen.init(spec)
        return keyGen.generateKey()
    }

    private fun encrypt(plainText: String): String {
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.ENCRYPT_MODE, getOrCreateKey())
        val iv = cipher.iv
        val cipherBytes = cipher.doFinal(plainText.toByteArray(Charsets.UTF_8))
        val combined = ByteArray(iv.size + cipherBytes.size)
        System.arraycopy(iv, 0, combined, 0, iv.size)
        System.arraycopy(cipherBytes, 0, combined, iv.size, cipherBytes.size)
        return Base64.encodeToString(combined, Base64.NO_WRAP)
    }

    private fun decrypt(encoded: String): String? = runCatching {
        val combined = Base64.decode(encoded, Base64.NO_WRAP)
        val iv = combined.copyOfRange(0, 12)
        val cipherBytes = combined.copyOfRange(12, combined.size)
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.DECRYPT_MODE, getOrCreateKey(), GCMParameterSpec(128, iv))
        String(cipher.doFinal(cipherBytes), Charsets.UTF_8)
    }.getOrNull()

    suspend fun saveToken(jwt: String) {
        val encrypted = encrypt(jwt)
        context.fortuneDataStore.edit { it[KEY_TOKEN_ENC] = encrypted }
    }

    suspend fun loadToken(): String? {
        val prefs = context.fortuneDataStore.data.first()
        val encrypted = prefs[KEY_TOKEN_ENC] ?: return null
        return decrypt(encrypted)
    }

    suspend fun clearToken() {
        context.fortuneDataStore.edit { it.remove(KEY_TOKEN_ENC) }
    }

    suspend fun saveBaseUrl(url: String) {
        context.fortuneDataStore.edit { it[KEY_BASE_URL] = url.trim().trimEnd('/') }
    }

    suspend fun loadBaseUrl(): String {
        val prefs = context.fortuneDataStore.data.first()
        // Default to 10.0.2.2 for Android Emulator (switch to 127.0.0.1 with adb reverse on USB phone)
        return prefs[KEY_BASE_URL] ?: "https://fortune-bank-api.onrender.com/"
    }
}