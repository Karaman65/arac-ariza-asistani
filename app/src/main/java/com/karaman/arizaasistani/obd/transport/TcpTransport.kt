package com.karaman.arizaasistani.obd.transport

import java.io.InputStream
import java.io.OutputStream
import java.net.InetSocketAddress
import java.net.Socket

/**
 * TCP üzerinden bağlantı. Geliştirme sırasında bilgisayarda çalışan
 * ELM327-emulator'a (python -m elm -n 35000 -i 0.0.0.0) bağlanmak için kullanılır.
 * Wi-Fi'lı ELM327 adaptörleri de aynı şekilde TCP ile çalışır.
 */
class TcpTransport(
    private val host: String,
    private val port: Int,
    private val connectTimeoutMs: Int = 5_000,
) : ObdTransport {

    private var socket: Socket? = null

    override val description: String get() = "TCP $host:$port"

    override val isConnected: Boolean
        get() = socket?.let { it.isConnected && !it.isClosed } ?: false

    override fun connect() {
        val s = Socket()
        s.connect(InetSocketAddress(host, port), connectTimeoutMs)
        s.tcpNoDelay = true
        socket = s
    }

    override val input: InputStream
        get() = socket?.getInputStream() ?: throw IllegalStateException("Bağlantı açık değil")

    override val output: OutputStream
        get() = socket?.getOutputStream() ?: throw IllegalStateException("Bağlantı açık değil")

    override fun close() {
        try {
            socket?.close()
        } finally {
            socket = null
        }
    }
}
