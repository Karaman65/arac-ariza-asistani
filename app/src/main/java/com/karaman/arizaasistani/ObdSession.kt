package com.karaman.arizaasistani

import android.os.Handler
import android.os.Looper
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.karaman.arizaasistani.data.DtcInfo
import com.karaman.arizaasistani.data.DtcRepository
import com.karaman.arizaasistani.obd.Elm327Client
import com.karaman.arizaasistani.obd.transport.ObdTransport
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/**
 * Ekranın durumunu ve adaptör bağlantısını tutar.
 * suspend metotlar ana thread'den çağrılır; adaptörle konuşma Dispatchers.IO'da yapılır.
 */
class ObdSession(private val repository: DtcRepository) {

    var status by mutableStateOf("Bağlı değil")
        private set
    var busy by mutableStateOf(false)
        private set
    var connected by mutableStateOf(false)
        private set
    var storedCodes by mutableStateOf<List<String>>(emptyList())
        private set
    var pendingCodes by mutableStateOf<List<String>>(emptyList())
        private set
    var hasRead by mutableStateOf(false)
        private set
    /** Son durum mesajı bir hata ya da uyarı mı? Ekranda kırmızı gösterilir. */
    var isError by mutableStateOf(false)
        private set
    /** Son başarılı okumanın zamanı (System.currentTimeMillis). */
    var lastReadAt by mutableStateOf<Long?>(null)
        private set

    /** Adaptörle yapılan ham konuşma. Test kaydı için ekran görüntüsü alınabilir. */
    val log = mutableStateListOf<String>()

    private val mainHandler = Handler(Looper.getMainLooper())
    private var transport: ObdTransport? = null
    private var client: Elm327Client? = null

    fun info(code: String): DtcInfo? = repository.find(code)

    fun setMessage(message: String, error: Boolean = true) {
        status = message
        isError = error
    }

    suspend fun connect(newTransport: ObdTransport) {
        if (busy) return
        busy = true
        isError = false
        status = "Bağlanıyor: ${newTransport.description}..."
        try {
            val newClient = withContext(Dispatchers.IO) {
                closeCurrent()
                newTransport.connect()
                Elm327Client(newTransport) { postLog(it) }.also { it.initialize() }
            }
            transport = newTransport
            client = newClient
            connected = true
            hasRead = false
            val voltage = withContext(Dispatchers.IO) { newClient.readBatteryVoltage() }
            status = buildString {
                append("Bağlı: ${newTransport.description}")
                append(" • ${newClient.adapterVersion ?: "ELM327"}")
                append(" • Protokol ${newClient.protocolNumber ?: "?"}")
                voltage?.let { append(" • Akü $it") }
            }
        } catch (e: Exception) {
            withContext(Dispatchers.IO) { runCatching { newTransport.close() } }
            connected = false
            isError = true
            status = "Bağlantı hatası: ${e.message}"
            postLog("! ${e.javaClass.simpleName}: ${e.message}")
        } finally {
            busy = false
        }
    }

    /** Kodları okur; başarılıysa true döner (ekran listeye geçer). */
    suspend fun readCodes(): Boolean {
        val c = client ?: return false
        if (busy) return false
        busy = true
        isError = false
        status = "Arıza kodları okunuyor..."
        try {
            val (stored, pending) = withContext(Dispatchers.IO) {
                c.readStoredDtcs() to c.readPendingDtcs()
            }
            storedCodes = stored
            pendingCodes = pending
            hasRead = true
            lastReadAt = System.currentTimeMillis()
            status = "Okuma tamam: ${stored.size} kayıtlı, ${pending.size} bekleyen kod"
            return true
        } catch (e: Exception) {
            isError = true
            status = "Okuma hatası: ${e.message}"
            postLog("! ${e.javaClass.simpleName}: ${e.message}")
            return false
        } finally {
            busy = false
        }
    }

    suspend fun disconnect() {
        withContext(Dispatchers.IO) { closeCurrent() }
        connected = false
        isError = false
        status = "Bağlantı kesildi"
    }

    /** Activity kapanırken çağrılır. */
    fun closeQuietly() {
        runCatching { transport?.close() }
        transport = null
        client = null
    }

    private fun closeCurrent() {
        runCatching { transport?.close() }
        transport = null
        client = null
    }

    private fun postLog(line: String) {
        mainHandler.post {
            log += line
            while (log.size > 300) log.removeAt(0)
        }
    }
}
