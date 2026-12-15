package com.karaman.arizaasistani.obd

import org.junit.Assert.assertEquals
import org.junit.Test

class DtcParserTest {

    private fun parse03(vararg lines: String, isCan: Boolean = true) =
        DtcParser.parse(lines.toList(), DtcParser.MODE_03_RESPONSE, isCan)

    @Test
    fun decode_tumSistemHarfleri() {
        assertEquals("P0133", DtcParser.decode(0x01, 0x33))
        assertEquals("P0420", DtcParser.decode(0x04, 0x20))
        assertEquals("C0035", DtcParser.decode(0x40, 0x35))
        assertEquals("B1234", DtcParser.decode(0x92, 0x34))
        assertEquals("U0100", DtcParser.decode(0xC1, 0x00))
        assertEquals("P2A00", DtcParser.decode(0x2A, 0x00))
    }

    @Test
    fun can_tekCerceve_bosluklu() {
        assertEquals(listOf("P0133", "P0420"), parse03("43 02 01 33 04 20"))
    }

    @Test
    fun can_tekCerceve_bosluksuz() {
        assertEquals(listOf("P0133"), parse03("43010133"))
    }

    @Test
    fun can_kodYok() {
        assertEquals(emptyList<String>(), parse03("43 00"))
    }

    @Test
    fun can_cokCerceve() {
        // 4 kod: P0133, P0420, P0300, P0562 (toplam 10 bayt = 0x00A)
        val result = parse03(
            "00A",
            "0: 43 04 01 33 04 20",
            "1: 03 00 05 62 00 00 00",
        )
        assertEquals(listOf("P0133", "P0420", "P0300", "P0562"), result)
    }

    @Test
    fun can_ikiEcuAyriSatir_tekrarlarAyiklanir() {
        val result = parse03("43 01 01 33", "43 02 01 33 05 00")
        assertEquals(listOf("P0133", "P0500"), result)
    }

    @Test
    fun emulatorBicimi_sayiBaytiYok() {
        // ELM327-emulator, gerçek araçtan farklı olarak kod sayısı baytını göndermez.
        assertEquals(listOf("P0133", "P0420"), parse03("43 01 33 04 20"))
        assertEquals(listOf("P0133"), parse03("43 01 33"))
    }

    @Test
    fun emulatorBicimi_cokCerceve() {
        // 5 kod, sayı baytı yok: 1 + 10 = 11 bayt (0x00B), son çerçevede dolgu var.
        val result = parse03(
            "00B",
            "0: 43 01 33 04 20 03",
            "1: 00 05 62 01 71 00 00",
        )
        assertEquals(listOf("P0133", "P0420", "P0300", "P0562", "P0171"), result)
    }

    @Test
    fun emulatorBicimi_oneksizCokCerceve() {
        // ELM327-emulator'ın gerçek çıktısı (5 kayıtlı kod): ilk bayt toplam uzunluk (0x0B).
        val result = parse03(
            "0B 43 01 33 04 20 03",
            "00 05 62 01 71 00 00",
        )
        assertEquals(listOf("P0133", "P0420", "P0300", "P0562", "P0171"), result)
    }

    @Test
    fun canDisi_dolguSifirlariAtlanir() {
        val result = parse03("43 01 33 04 20 00 00", isCan = false)
        assertEquals(listOf("P0133", "P0420"), result)
    }

    @Test
    fun canDisi_ucKoddanFazla_cokSatir() {
        val result = parse03(
            "43 01 01 01 13 01 28",
            "43 01 33 00 00 00 00",
            isCan = false,
        )
        assertEquals(listOf("P0101", "P0113", "P0128", "P0133"), result)
    }

    @Test
    fun yanlisModVeBozukSatirlarYokSayilir() {
        val result = parse03("41 00 BE 3E B8 11", "XYZ", "43 01 03 00")
        assertEquals(listOf("P0300"), result)
    }

    @Test
    fun mod07_bekleyenKodlar() {
        val result = DtcParser.parse(listOf("47 01 01 71"), DtcParser.MODE_07_RESPONSE, true)
        assertEquals(listOf("P0171"), result)
    }

    @Test
    fun cleanResponse_yankiVeBilgiSatirlariAyiklanir() {
        val raw = "03\r\rSEARCHING...\r43 01 01 33\r\r"
        assertEquals(listOf("43 01 01 33"), Elm327Client.cleanResponse(raw, "03"))
    }
}
