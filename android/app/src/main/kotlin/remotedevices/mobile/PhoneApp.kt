package remotedevices.mobile

import android.app.Application
import android.os.Build
import android.provider.Settings
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerName
import remotedevices.link.identity.PeerStore
import remotedevices.mobile.identity.ProtectedIdentity
import remotedevices.mobile.share.Sharing
import remotedevices.pc.PcConnector
import java.io.File

class PhoneApp : Application() {
    /** Los PC con los que se emparejó este móvil para manejarlos. */
    val pcs: PeerStore by lazy { PeerStore(File(filesDir, "pcs")) }

    /** Los equipos que pueden ver este móvil. Van aparte: manejar un PC no le da permiso a él. */
    val viewers: PeerStore by lazy { PeerStore(File(filesDir, "viewers")) }

    /** Abre la clave del móvil, y puede tardar: no se pide desde el hilo de la vista. */
    val identity: MachineIdentity by lazy { ProtectedIdentity(File(noBackupFilesDir, "identity")).load() }

    val connector: PcConnector by lazy { PcConnector(identity, pcs, deviceName) }

    val sharing = Sharing()

    val deviceName: String
        get() = PeerName.clean(Settings.Global.getString(contentResolver, Settings.Global.DEVICE_NAME) ?: Build.MODEL)
}
