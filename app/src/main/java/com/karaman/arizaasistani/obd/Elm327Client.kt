package com.karaman.arizaasistani.obd

import com.karaman.arizaasistani.obd.transport.ObdTransport

class ObdException(message: String) : Exception(message)

/**
 * ELM327 komut istemcisi. Bağlantı türünden bağımsızdır (bkz. [ObdTransport]).
 *
 * GÜVENLİK: Bu istemci yalnızca OKUMA yapar. Arıza kodlarını silen mod 04
 * komutu bilinçli olarak eklenmemiştir.
 *
 * Tüm metotlar bloklayan çağrılardır; Android'de Dispatchers.IO üzerinde çağırın.
 */
class Elm327Client(
    private val transport: ObdTransport,
    private val log: (String) -> Unit = {},
) {
    /** ATZ cevabındaki sürüm satırı, ör. "ELM327 v1.5". */
    var adapterVersion: String? = null
        private set

    /** ATDPN ile okunan protokol numarası (1..9, A..C). */
    var protocolNumber: String? = null
        private set

    /** Araç CAN protokolü kullanıyorsa true. DTC cevabının biçimini belirler. */
    var isCan: Boolean = true
        private set

    /** Adaptörü sıfırlar, ayarlar ve araçla protokolü otomatik belirler. */
    fun initialize() {
        val reset = sendCommand("ATZ", timeoutMs = 5_000)
        adapterVersion = reset.lastOrNull { it.contains("ELM", ignoreCase = true) }

        sendSetting("ATE0")  // yankı kapalı
        sendSetting("ATL0")  // satır besleme kapalı
        sendSetting("ATH0")  // başlıklar kapalı
        sendSetting("ATSP0") // protokolü otomatik seç

        // İlk OBD isteği, adaptörün araçla protokol aramasını tetikler.
        val probe = sendCommand("0100", timeoutMs = 15_000)
        checkErrors(probe)

        val dpn = sendCommand("ATDPN").firstOrNull()?.trim()?.uppercase().orEmpty()
        val number = if (dpn.length == 2 && dpn[0] == 'A') dpn.substring(1) else dpn
        if (number.length == 1 && number[0] in "123456789ABC") {
            protocolNumber = number
            isCan = number[0] in "6789ABC"
        } else {
            // 2008 sonrası araçların hemen hepsi CAN kullanır; bilinmiyorsa CAN varsay.
            log("! Protokol numarası okunamadı ('$dpn'), CAN varsayılıyor")
            protocolNumber = null
            isCan = true
        }
        log("i Protokol: ${protocolNumber ?: "?"} (${if (isCan) "CAN" else "CAN dışı"})")
    }

    /** Kayıtlı (onaylanmış) arıza kodları, mod 03. */
    fun readStoredDtcs(): List<String> = readDtcs("03", DtcParser.MODE_03_RESPONSE)

    /** Bekleyen (henüz onaylanmamış) arıza kodları, mod 07. */
    fun readPendingDtcs(): List<String> = readDtcs("07", DtcParser.MODE_07_RESPONSE)

    /** Akü voltajı, ör. "12.6V". Adaptör desteklemiyorsa null. */
    fun readBatteryVoltage(): String? =
        sendCommand("ATRV").firstOrNull()?.takeIf { it.endsWith("V", ignoreCase = true) }

    private fun readDtcs(command: String, responseMode: Int): List<String> {
        val lines = sendCommand(command, timeoutMs = 10_000)
        if (lines.any { it.uppercase().contains("NO DATA") }) return emptyList()
        checkErrors(lines)
        return DtcParser.parse(lines, responseMode, isCan)
    }

    /** Komutu gönderir ve ">" istemine kadar gelen cevabı temizlenmiş satırlar olarak döner. */
    @Synchronized
    fun sendCommand(command: String, timeoutMs: Long = 5_000): List<String> {
        drainInput()
        log("> $command")
        val output = transport.output
        output.write("$command\r".toByteArray(Charsets.US_ASCII))
        output.flush()
        val lines = cleanResponse(readUntilPrompt(timeoutMs), command)
        lines.forEach { log("< $it") }
        return lines
    }

    private fun sendSetting(command: String) {
        val lines = sendCommand(command)
        if (lines.none { it.equals("OK", ignoreCase = true) }) {
            log("! $command beklenen 'OK' cevabını vermedi: $lines")
        }
    }

    private fun checkErrors(lines: List<String>) {
        for (line in lines) {
            val upper = line.uppercase()
            val hint = ERRORS.entries.firstOrNull { upper.contains(it.key) }?.value
            if (hint != null) throw ObdException("$line: $hint")
            if (upper == "?") throw ObdException("Adaptör komutu tanımadı (?)")
        }
    }

    private fun readUntilPrompt(timeoutMs: Long): String {
        val input = transport.input
        val buffer = ByteArray(256)
        val text = StringBuilder()
        val deadline = System.currentTimeMillis() + timeoutMs
        // available() ile yoklama: Bluetooth soketlerinde okuma zaman aşımı olmadığı için
        // hem TCP hem Bluetooth'ta aynı şekilde çalışan bir zaman aşımı sağlar.
        while (System.currentTimeMillis() < deadline) {
            val available = input.available()
            if (available <= 0) {
                Thread.sleep(10)
                continue
            }
            val n = input.read(buffer, 0, minOf(available, buffer.size))
            if (n < 0) throw ObdException("Bağlantı kapandı")
            for (i in 0 until n) {
                val c = (buffer[i].toInt() and 0xFF).toChar()
                if (c == '>') return text.toString()
                text.append(c)
            }
        }
        throw ObdException(
            "Adaptör $timeoutMs ms içinde cevap vermedi (gelen: '${text.toString().trim()}')"
        )
    }

    private fun drainInput() {
        val input = transport.input
        while (input.available() > 0) input.read()
    }

    companion object {
        private val ERRORS = linkedMapOf(
            "UNABLE TO CONNECT" to "Araçla bağlantı kurulamadı. Kontak açık mı?",
            "CAN ERROR" to "CAN hattında hata. Adaptörü çıkarıp tekrar takın.",
            "BUS ERROR" to "Veri yolu hatası.",
            "BUS BUSY" to "Veri yolu meşgul, biraz sonra tekrar deneyin.",
            "FB ERROR" to "Geri besleme hatası, bağlantıyı kontrol edin.",
            "DATA ERROR" to "Bozuk veri alındı.",
            "STOPPED" to "İşlem yarıda kesildi.",
        )

        /** Ham cevabı satırlara böler; yankıyı ve bilgi satırlarını ayıklar. */
        fun cleanResponse(raw: String, command: String): List<String> =
            raw.replace("\u0000", "")
                .split('\r', '\n')
                .map { it.trim() }
                .filter { it.isNotEmpty() }
                .filterNot { it.equals(command, ignoreCase = true) }
                .filterNot { it.startsWith("SEARCHING", ignoreCase = true) }
                .filterNot { it.startsWith("BUS INIT", ignoreCase = true) }
    }
}
