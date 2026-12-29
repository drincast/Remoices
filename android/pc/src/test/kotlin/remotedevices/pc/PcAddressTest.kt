package remotedevices.pc

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.params.ParameterizedTest
import org.junit.jupiter.params.provider.CsvSource
import org.junit.jupiter.params.provider.ValueSource

class PcAddressTest {
    @ParameterizedTest
    @CsvSource(
        "192.168.1.5, 192.168.1.5, 47821, 192.168.1.5",
        "' pc-ana.local ', pc-ana.local, 47821, pc-ana.local",
        "pc:5000, pc, 5000, pc:5000",
        "fe80::1%wlan0, fe80::1%wlan0, 47821, fe80::1%wlan0",
        "[::1]:5000, ::1, 5000, [::1]:5000",
        "[::1], ::1, 47821, ::1",
        "192.168.1.5:47821, 192.168.1.5, 47821, 192.168.1.5",
    )
    fun `reads what people type`(typed: String, host: String, port: Int, shown: String) {
        val address = PcAddress.parse(typed)!!
        assertEquals(PcAddress(host, port), address)
        assertEquals(shown, address.toString())
        assertEquals(address, PcAddress.parse(shown))
    }

    @ParameterizedTest
    @ValueSource(strings = ["", " ", "a b", "pc:0", "pc:65536", "pc:", "pc:x", "192.168.1", "192.168.1.256", "1.2.3.4.5", "http://pc", "-pc", "a..b/"])
    fun `rejects what is not an address`(typed: String) = assertNull(PcAddress.parse(typed))
}
