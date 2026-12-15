package com.karaman.arizaasistani.obd

/**
 * ELM327'den gelen mod 03 (kayıtlı arıza kodları) ve mod 07 (bekleyen arıza kodları)
 * cevaplarını "P0133" gibi okunabilir arıza kodlarına çevirir.
 *
 * Desteklenen cevap biçimleri (başlıklar kapalı, ATH0):
 *  - CAN tek çerçeve:      "43 02 01 33 04 20"           (43'ten sonraki bayt = kod sayısı)
 *  - CAN çok çerçeve:      "00A" / "0: 43 04 01 33 04" / "1: 20 03 00 05 62 ..."
 *  - CAN dışı (K-Line vb): "43 01 33 04 20 00 00"        (kod sayısı baytı yok, 0000 = boş)
 *  - Boşluklu ya da boşluksuz (ATS0) yazım
 *  - Birden fazla ECU'nun ayrı satırlarda cevap vermesi
 *
 * Not: Gerçek CAN ECU'ları 43'ten sonra kod sayısı baytı gönderir. ELM327-emulator ise
 * bu baytı göndermez ("43 01 33 04 20"). İki biçim bayt sayısının tek/çift olmasından
 * ayırt edilir: sayı baytı varsa toplam uzunluk çift, yoksa tektir.
 */
object DtcParser {

    /** Mod 03 isteğinin cevap baytı (0x40 + 0x03). */
    const val MODE_03_RESPONSE = 0x43

    /** Mod 07 isteğinin cevap baytı (0x40 + 0x07). */
    const val MODE_07_RESPONSE = 0x47

    private val FRAME_LINE = Regex("^([0-9A-F]):\\s*(.*)$")
    private val LENGTH_HEADER = Regex("^[0-9A-F]{3}$")

    private class Message(val hex: String, val expectedLength: Int?)

    /**
     * @param lines ELM327'nin temizlenmiş cevap satırları (yankı ve ">" ayıklanmış).
     * @param responseMode beklenen cevap baytı, ör. [MODE_03_RESPONSE].
     * @param isCan araç CAN protokolü kullanıyorsa true (ATDPN = 6..C).
     * @return tekrarsız arıza kodları listesi, ör. ["P0133", "P0420"].
     */
    fun parse(lines: List<String>, responseMode: Int, isCan: Boolean): List<String> {
        val messages = groupIntoMessages(lines)
            .mapNotNull { m -> hexToBytes(m.hex)?.let { bytes -> m.expectedLength?.let { bytes.take(it) } ?: bytes } }
        val codes = mutableListOf<String>()
        var index = 0
        while (index < messages.size) {
            var bytes = messages[index++]
            // ELM327-emulator çok çerçeveli cevapları "0:"/"1:" öneki olmadan, ilk satırın başında
            // toplam uzunluk baytıyla gönderir: "0B 43 01 33 ..." / "00 05 62 ...". Bunu birleştir.
            if (bytes.size >= 2 && bytes[0] != responseMode && bytes[1] == responseMode &&
                bytes[0] > bytes.size - 1
            ) {
                val total = bytes[0]
                val joined = bytes.drop(1).toMutableList()
                while (joined.size < total && index < messages.size && messages[index][0] != responseMode) {
                    joined += messages[index++]
                }
                bytes = joined.take(total)
            }
            if (bytes.isEmpty() || bytes[0] != responseMode) continue
            codes += if (isCan) parseCanPayload(bytes) else parseLegacyPayload(bytes)
        }
        return codes.distinct()
    }

    /** İki bayttan arıza kodu üretir. Ör. (0x01, 0x33) -> "P0133", (0xC1, 0x00) -> "U0100". */
    fun decode(a: Int, b: Int): String {
        val system = "PCBU"[(a shr 6) and 0x03]
        val digit1 = (a shr 4) and 0x03
        val digit2 = a and 0x0F
        return buildString {
            append(system)
            append(digit1)
            append(digit2.toString(16).uppercase())
            append(b.toString(16).uppercase().padStart(2, '0'))
        }
    }

    // CAN: [43, adet, A1, B1, ...] (gerçek araç) ya da [43, A1, B1, ...] (emülatör).
    private fun parseCanPayload(bytes: List<Int>): List<String> {
        if (bytes.size < 2) return emptyList()
        val count = bytes[1]
        val hasCountByte = bytes.size % 2 == 0 && bytes.size >= 2 + 2 * count
        if (!hasCountByte) return parseLegacyPayload(bytes)
        val result = mutableListOf<String>()
        var i = 2
        while (result.size < count && i + 1 < bytes.size) {
            result += decode(bytes[i], bytes[i + 1])
            i += 2
        }
        return result
    }

    // CAN dışı: [43, A1, B1, A2, B2, A3, B3]. 00 00 boş yuva demektir.
    private fun parseLegacyPayload(bytes: List<Int>): List<String> {
        val result = mutableListOf<String>()
        var i = 1
        while (i + 1 < bytes.size) {
            val a = bytes[i]
            val b = bytes[i + 1]
            if (a != 0 || b != 0) result += decode(a, b)
            i += 2
        }
        return result
    }

    /**
     * Satırları mesajlara ayırır. "0:", "1:" önekli satırlar tek bir çok çerçeveli
     * mesajın parçalarıdır (öncesindeki "00A" gibi satır toplam bayt sayısıdır);
     * öneksiz her satır ayrı bir mesajdır (ör. ayrı ECU).
     */
    private fun groupIntoMessages(lines: List<String>): List<Message> {
        val messages = mutableListOf<Message>()
        val multiFrame = StringBuilder()
        var expectedLength: Int? = null

        fun flushMultiFrame() {
            if (multiFrame.isNotEmpty()) {
                messages += Message(multiFrame.toString(), expectedLength)
                multiFrame.clear()
            }
            expectedLength = null
        }

        for (raw in lines) {
            val line = raw.trim().uppercase()
            if (line.isEmpty()) continue
            if (LENGTH_HEADER.matches(line)) {
                flushMultiFrame()
                expectedLength = line.toInt(16)
                continue
            }
            val frame = FRAME_LINE.find(line)
            if (frame != null) {
                multiFrame.append(frame.groupValues[2]).append(' ')
            } else {
                flushMultiFrame()
                messages += Message(line, null)
            }
        }
        flushMultiFrame()
        return messages
    }

    private fun hexToBytes(text: String): List<Int>? {
        val hex = text.filterNot { it.isWhitespace() }
        if (hex.isEmpty() || hex.length % 2 != 0) return null
        if (!hex.all { it in '0'..'9' || it in 'A'..'F' }) return null
        return hex.chunked(2).map { it.toInt(16) }
    }
}
