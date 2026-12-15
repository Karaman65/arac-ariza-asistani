package com.karaman.arizaasistani.obd.transport

import java.io.Closeable
import java.io.InputStream
import java.io.OutputStream

/**
 * ELM327 adaptörüne giden fiziksel bağlantıyı soyutlar.
 *
 * Uygulamanın geri kalanı bağlantının Bluetooth mu (gerçek araç) yoksa
 * TCP mi (bilgisayardaki emülatör) olduğunu bilmez. Böylece aynı kod hem
 * masa başında emülatörle hem de araçta adaptörle test edilebilir.
 */
interface ObdTransport : Closeable {

    /** Kullanıcıya gösterilecek kısa açıklama, ör. "TCP 192.168.1.20:35000". */
    val description: String

    val isConnected: Boolean

    /** Bağlantıyı açar. Bloklayan bir çağrıdır, ana (UI) thread'den çağrılmamalıdır. */
    fun connect()

    val input: InputStream

    val output: OutputStream
}
