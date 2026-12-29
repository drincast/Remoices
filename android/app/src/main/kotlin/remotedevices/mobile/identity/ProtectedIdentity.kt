package remotedevices.mobile.identity

import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import remotedevices.link.identity.AtomicFile
import remotedevices.link.identity.MachineIdentity
import java.io.File
import java.security.KeyStore
import javax.crypto.AEADBadTagException
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * La clave de este móvil, cifrada con otra que vive en el almacén de claves de Android y que ninguna app puede sacar de allí.
 * Android no sabe usar una Ed25519 dentro del almacén en los móviles más viejos, y por eso no se guarda allí directamente.
 */
class ProtectedIdentity(private val file: File) {
    /** @throws java.security.GeneralSecurityException El almacén no respondió. La clave no se pierde: se puede reintentar. */
    @Synchronized
    fun load(): MachineIdentity = read() ?: MachineIdentity.create().also(::write)

    /** Nada si no hay clave guardada, o si ya no hay con qué abrirla. Entonces hace falta una nueva y volver a emparejar. */
    private fun read(): MachineIdentity? {
        if (!file.exists()) return null
        val stored = file.readBytes()
        val key = find() ?: return null
        if (stored.size <= NONCE_LENGTH) return null
        val cipher = Cipher.getInstance(CIPHER)
        cipher.init(Cipher.DECRYPT_MODE, key, GCMParameterSpec(TAG_BITS, stored, 0, NONCE_LENGTH))
        val secret = try {
            cipher.doFinal(stored, NONCE_LENGTH, stored.size - NONCE_LENGTH)
        } catch (_: AEADBadTagException) {
            return null
        }
        return try {
            MachineIdentity.fromSecret(secret)
        } finally {
            secret.fill(0)
        }
    }

    private fun write(identity: MachineIdentity) {
        val cipher = Cipher.getInstance(CIPHER)
        cipher.init(Cipher.ENCRYPT_MODE, find() ?: create())
        val secret = identity.secret()
        try {
            AtomicFile.write(file, cipher.iv + cipher.doFinal(secret))
        } finally {
            secret.fill(0)
        }
    }

    private fun find(): SecretKey? = KeyStore.getInstance(STORE).run {
        load(null)
        getKey(ALIAS, null) as SecretKey?
    }

    private fun create(): SecretKey = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, STORE).run {
        init(
            KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build(),
        )
        generateKey()
    }

    private companion object {
        const val STORE = "AndroidKeyStore"
        const val ALIAS = "identity"
        const val CIPHER = "AES/GCM/NoPadding"

        // Los que pone el almacén al cifrar.
        const val NONCE_LENGTH = 12
        const val TAG_BITS = 128
    }
}
