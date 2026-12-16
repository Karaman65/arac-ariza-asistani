package com.karaman.arizaasistani.ui

import android.content.Context
import androidx.core.content.edit

enum class ConnectionMode { EMULATOR, BLUETOOTH }

/** Son kullanılan bağlantı ayarlarını hatırlar; uygulama her açılışta baştan yazdırmaz. */
class ConnectionPrefs(context: Context) {

    private val sp = context.getSharedPreferences("baglanti", Context.MODE_PRIVATE)

    var mode: ConnectionMode
        get() = runCatching { ConnectionMode.valueOf(sp.getString(KEY_MODE, null)!!) }
            .getOrDefault(ConnectionMode.EMULATOR)
        set(value) = sp.edit { putString(KEY_MODE, value.name) }

    var host: String
        get() = sp.getString(KEY_HOST, null) ?: DEFAULT_HOST
        set(value) = sp.edit { putString(KEY_HOST, value) }

    var port: String
        get() = sp.getString(KEY_PORT, null) ?: DEFAULT_PORT
        set(value) = sp.edit { putString(KEY_PORT, value) }

    /** Son bağlanılan Bluetooth cihazının MAC adresi. */
    var bluetoothAddress: String?
        get() = sp.getString(KEY_BT, null)
        set(value) = sp.edit { putString(KEY_BT, value) }

    companion object {
        const val USB_HOST = "127.0.0.1"
        const val AVD_HOST = "10.0.2.2"
        const val DEFAULT_HOST = USB_HOST
        const val DEFAULT_PORT = "35000"

        private const val KEY_MODE = "mod"
        private const val KEY_HOST = "ip"
        private const val KEY_PORT = "port"
        private const val KEY_BT = "bt_adres"
    }
}
