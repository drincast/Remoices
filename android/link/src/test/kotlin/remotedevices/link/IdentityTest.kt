package remotedevices.link

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNotEquals
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import remotedevices.link.identity.MachineIdentity
import remotedevices.link.identity.PeerId
import remotedevices.link.identity.PeerName
import remotedevices.link.identity.PeerStore
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.pairing.PairingCode
import java.io.File

class IdentityTest {
    @TempDir
    lateinit var folder: File

    private val ana = TrustedPeer(MachineIdentity.create().id, "Ana", "192.168.1.5", 10)
    private val luis = TrustedPeer(MachineIdentity.create().id, "Luis", "luis.local:5000", 20)

    @Test
    fun `the same secret is the same machine`() {
        val identity = MachineIdentity.create()
        assertEquals(identity.id, MachineIdentity.fromSecret(identity.secret()).id)
        assertNotEquals(identity.id, MachineIdentity.create().id)
        assertEquals("MachineIdentity(${identity.id})", identity.toString())
    }

    @Test
    fun `only a whole fingerprint counts`() {
        assertEquals(ana.id, PeerId.parse(ana.id.value))
        assertNull(PeerId.parse(""))
        assertNull(PeerId.parse(ana.id.value.uppercase().replace('0', 'A')))
        assertNull(PeerId.parse(ana.id.value + "0"))
    }

    @Test
    fun `remembers whom it trusts`() {
        val file = File(folder, "sub/peers")
        val store = PeerStore(file)
        store.trust(ana)
        store.trust(luis)
        store.trust(ana.copy(name = "Ana 2"))
        assertEquals(listOf(luis, ana.copy(name = "Ana 2")), PeerStore(file).all)
        store.forget(luis.id)
        assertNull(PeerStore(file).find(luis.id))
        assertEquals("Ana 2", PeerStore(file).find(ana.id)?.name)
        assertFalse(PeerStore(file).isDamaged)
    }

    @Test
    fun `a damaged file trusts nobody`() {
        val file = File(folder, "peers")
        PeerStore(file).trust(ana)
        val good = file.readBytes()
        for (bad in listOf(ByteArray(0), good.copyOf(good.size - 1), good + 1, "[]".toByteArray())) {
            file.writeBytes(bad)
            val store = PeerStore(file)
            assertTrue(store.isDamaged)
            assertEquals(emptyList<TrustedPeer>(), store.all)
        }
    }

    @Test
    fun `names cannot hide anything`() {
        assertEquals("PC de Ñandú 😀", PeerName.clean(" PC de Ñandú 😀\u202E\n"))
        assertEquals("ab", PeerName.clean("a\u0000\u2028\uFFFDb"))
        assertEquals("Equipo sin nombre", PeerName.clean("\u200B \t"))
        assertEquals(48, PeerName.clean("x".repeat(500)).length)
        assertEquals("x".repeat(47), PeerName.clean("x".repeat(47) + "😀"))
    }

    @Test
    fun `reads the code as people type it`() {
        assertEquals("12345678", PairingCode.parse(" 1234 5678\n"))
        assertEquals("12345678", PairingCode.parse("1234-5678"))
        for (bad in listOf("", "1234567", "123456789", "1234567a", "１２３４５６７８")) assertNull(PairingCode.parse(bad))
        assertEquals("1234 5678", PairingCode.display("12345678"))
        val codes = List(20) { PairingCode.create() }
        assertTrue(codes.all { PairingCode.parse(it) == it })
        assertTrue(codes.distinct().size > 1)
    }
}
