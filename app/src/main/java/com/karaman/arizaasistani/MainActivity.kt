package com.karaman.arizaasistani

import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import com.karaman.arizaasistani.data.DtcRepository
import com.karaman.arizaasistani.ui.AppTheme
import com.karaman.arizaasistani.ui.CodesScreen
import com.karaman.arizaasistani.ui.ConnectionPrefs
import com.karaman.arizaasistani.ui.ConnectionScreen
import com.karaman.arizaasistani.ui.DetailScreen

class MainActivity : ComponentActivity() {

    private lateinit var session: ObdSession

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val json = assets.open("dtc_tr.json").bufferedReader(Charsets.UTF_8).use { it.readText() }
        session = ObdSession(DtcRepository(json))
        val prefs = ConnectionPrefs(this)
        setContent {
            AppTheme {
                AppNavigation(session, prefs, ::pairedDevices)
            }
        }
    }

    override fun onDestroy() {
        session.closeQuietly()
        super.onDestroy()
    }

    @SuppressLint("MissingPermission")
    private fun pairedDevices(): List<BluetoothDevice> {
        val adapter = getSystemService(BluetoothManager::class.java)?.adapter ?: return emptyList()
        return adapter.bondedDevices?.toList().orEmpty()
    }
}

private enum class Screen { CONNECTION, CODES, DETAIL }

/** Üç ekran: bağlantı → kod listesi → kod ayrıntısı. Geri tuşu bir önceki ekrana döner. */
@Composable
private fun AppNavigation(
    session: ObdSession,
    prefs: ConnectionPrefs,
    loadPairedDevices: () -> List<BluetoothDevice>,
) {
    var screen by rememberSaveable { mutableStateOf(Screen.CONNECTION) }
    var detailCode by rememberSaveable { mutableStateOf<String?>(null) }
    var detailPending by rememberSaveable { mutableStateOf(false) }

    // Kodlar okunmadan liste/ayrıntı ekranı gösterilmez (ör. süreç yeniden başlatıldıysa).
    val current = if (session.hasRead) screen else Screen.CONNECTION

    fun back() {
        screen = if (current == Screen.DETAIL) Screen.CODES else Screen.CONNECTION
    }
    BackHandler(enabled = current != Screen.CONNECTION, onBack = ::back)

    when (current) {
        Screen.CONNECTION -> ConnectionScreen(
            session = session,
            prefs = prefs,
            loadPairedDevices = loadPairedDevices,
            onCodesRead = { screen = Screen.CODES },
        )

        Screen.CODES -> CodesScreen(
            session = session,
            onBack = ::back,
            onOpenCode = { code, pending ->
                detailCode = code
                detailPending = pending
                screen = Screen.DETAIL
            },
        )

        Screen.DETAIL -> {
            val code = detailCode ?: return
            DetailScreen(code, session.info(code), detailPending, onBack = ::back)
        }
    }
}
