package remotedevices.mobile.share

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import java.net.Inet4Address
import java.net.InetAddress
import java.net.NetworkInterface
import java.net.SocketException

/** Las direcciones de este móvil en su red. La de datos no cuenta: por ella no se comparte nada. */
class LocalNetwork(context: Context) {
    private val connectivity = context.getSystemService(ConnectivityManager::class.java)

    /** Las que se pueden escribir en el otro equipo. */
    fun addresses(): List<String> = try {
        val mobileData = mobileData()
        NetworkInterface.getNetworkInterfaces().toList()
            .filter { it.isUp && !it.isLoopback }
            .flatMap { it.inetAddresses.toList() }
            .filter { it is Inet4Address && it.isSiteLocalAddress && it !in mobileData }
            .map { it.hostAddress.orEmpty() }
    } catch (_: SocketException) {
        emptyList()
    }

    /** Si se atiende a quien llega a esa dirección de este móvil. */
    fun admits(address: InetAddress): Boolean = address !in mobileData()

    @Suppress("DEPRECATION") // Lo que lo reemplaza avisa de cada cambio, y aquí basta mirar una vez.
    private fun mobileData(): Set<InetAddress> = connectivity.allNetworks
        .filter { connectivity.getNetworkCapabilities(it)?.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR) == true }
        .flatMap { connectivity.getLinkProperties(it)?.linkAddresses.orEmpty() }
        .mapTo(mutableSetOf()) { it.address }
}
