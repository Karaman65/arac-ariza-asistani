package com.karaman.arizaasistani.obd.transport

import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothSocket
import java.io.IOException
import java.io.InputStream
import java.io.OutputStream
import java.util.UUID

/**
 * Klasik Bluetooth (SPP / RFCOMM) bağlantısı. Vgate iCar Pro BT 3.0 gibi
 * Bluetooth ELM327 adaptörleri seri port gibi bu yolla çalışır.
 *
 * Adaptör önce telefonun Bluetooth ayarlarından eşleştirilmiş olmalıdır
 * (genelde adı "V-LINK" ya da "OBDII", PIN 1234 veya 0000).
 *
 * Android 12+ cihazlarda BLUETOOTH_CONNECT izni MainActivity'de istenir.
 */
@SuppressLint("MissingPermission")
class BluetoothTransport(private val device: BluetoothDevice) : ObdTransport {

    private var socket: BluetoothSocket? = null

    override val description: String
        get() = "Bluetooth ${device.name ?: device.address}"

    override val isConnected: Boolean get() = socket?.isConnected == true

    override fun connect() {
        val primary = device.createRfcommSocketToServiceRecord(SPP_UUID)
        try {
            primary.connect()
            socket = primary
        } catch (e: IOException) {
            try {
                primary.close()
            } catch (_: IOException) {
            }
            // Bazı ucuz adaptörler standart yolla bağlanmaz; kanal 1'e doğrudan bağlanmayı dene.
            val fallback = device.javaClass
                .getMethod("createRfcommSocket", Int::class.javaPrimitiveType)
                .invoke(device, 1) as BluetoothSocket
            fallback.connect()
            socket = fallback
        }
    }

    override val input: InputStream
        get() = socket?.inputStream ?: throw IllegalStateException("Bağlantı açık değil")

    override val output: OutputStream
        get() = socket?.outputStream ?: throw IllegalStateException("Bağlantı açık değil")

    override fun close() {
        try {
            socket?.close()
        } finally {
            socket = null
        }
    }

    companion object {
        /** Seri port profili (SPP) için standart UUID. */
        val SPP_UUID: UUID = UUID.fromString("00001101-0000-1000-8000-00805F9B34FB")
    }
}
