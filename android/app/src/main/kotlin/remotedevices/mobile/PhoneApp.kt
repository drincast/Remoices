package remotedevices.mobile

import android.app.Application
import android.os.Build
import android.provider.Settings
import remotedevices.link.identity.PeerName
import remotedevices.link.identity.PeerStore
import remotedevices.mobile.identity.ProtectedIdentity
import remotedevices.pc.PcConnector
import java.io.File

class PhoneApp : Application() {
    /** Los PC con los que se emparejó este móvil. */
    val pcs: PeerStore by lazy { PeerStore(File(filesDir, "pcs")) }

    /** Abre la clave del móvil, y puede tardar: no se pide desde el hilo de la vista. */
    val connector: PcConnector by lazy {
        PcConnector(ProtectedIdentity(File(noBackupFilesDir, "identity")).load(), pcs, PeerName.clean(deviceName()))
    }

    private fun deviceName() = Settings.Global.getString(contentResolver, Settings.Global.DEVICE_NAME) ?: Build.MODEL
}
