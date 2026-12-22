package com.karaman.arizaasistani

import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.content.ActivityNotFoundException
import android.content.Intent
import android.os.Bundle
import android.widget.Toast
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
                AppNavigation(session, prefs, ::pairedDevices, if (unityAvailable) ::open3D else null)
            }
        }
        if (savedInstanceState == null) openTest3D(intent)
    }

    /**
     * Yalnızca hata ayıklama derlemesinde: `adb shell am start -n <paket>/.MainActivity --es test3d buji_1`
     * 3D ekranını o parçayla doğrudan açar (Redmi'de FPS ölçümü elle gezinmeden yapılsın diye; Xiaomi
     * dışarıdan dokunmaya izin vermiyor). Diğer ekstralar Unity'ye aynen geçer:
     * `--es gorunum patlatilmis` (patlatılmış görünüm), `--es test_dokun buji_1,aku` (sentetik dokunuş),
     * `--es test_konum buji_1` (dokunulacak ekran noktasını günlüğe yazar), `--es test_donme 0` (kamera dönmesin).
     * Yayın derlemesinde hiçbir şey yapmaz.
     */
    private fun openTest3D(intent: Intent?) {
        val debuggable = applicationInfo.flags and android.content.pm.ApplicationInfo.FLAG_DEBUGGABLE != 0
        val part = intent?.getStringExtra("test3d")
        if (debuggable && unityAvailable && !part.isNullOrEmpty()) start3D(part, intent.extras)
    }

    override fun onDestroy() {
        session.closeQuietly()
        super.onDestroy()
    }

    /** Unity modülü (unityLibrary) bu derlemeye eklendi mi? */
    private val unityAvailable: Boolean by lazy {
        runCatching { Class.forName(UNITY_ACTIVITY) }.isSuccess
    }

    /** 3D modeli açar; Unity tarafı Intent'teki "parcaId" ile parçayı vurgular. */
    private fun open3D(partId: String) = start3D(partId, null)

    /** [testExtras] yalnızca hata ayıklama test kapısından gelir; Unity'ye aynen geçirilir. */
    private fun start3D(partId: String, testExtras: Bundle?) {
        val intent = Intent().setClassName(this, UNITY_ACTIVITY)
        if (testExtras != null) intent.putExtras(testExtras)
        intent.putExtra(EXTRA_PART_ID, partId)
        try {
            startActivity(intent)
        } catch (e: ActivityNotFoundException) {
            Toast.makeText(this, "3D modül açılamadı", Toast.LENGTH_SHORT).show()
        }
    }

    @SuppressLint("MissingPermission")
    private fun pairedDevices(): List<BluetoothDevice> {
        val adapter = getSystemService(BluetoothManager::class.java)?.adapter ?: return emptyList()
        return adapter.bondedDevices?.toList().orEmpty()
    }

    private companion object {
        const val UNITY_ACTIVITY = "com.unity3d.player.UnityPlayerActivity"
        const val EXTRA_PART_ID = "parcaId"
    }
}

private enum class Screen { CONNECTION, CODES, DETAIL }

/** Üç ekran: bağlantı → kod listesi → kod ayrıntısı. Geri tuşu bir önceki ekrana döner. */
@Composable
private fun AppNavigation(
    session: ObdSession,
    prefs: ConnectionPrefs,
    loadPairedDevices: () -> List<BluetoothDevice>,
    onOpen3D: ((String) -> Unit)?,
) {
    var screen by rememberSaveable { mutableStateOf(Screen.CONNECTION) }
    var detailCode by rememberSaveable { mutableStateOf<String?>(null) }
    var detailPending by rememberSaveable { mutableStateOf(false) }

    // Kodlar okunmadan liste/ayrıntı ekranı gösterilmez (ör. süreç yeniden başlatıldıysa).
    val current = if (session.hasRead) screen else Screen.CONNECTION

    // Ekranı çağrı anında durumdan oku: Compose ::back referansını hatırlayıp sonraki
    // kompozisyonlarda yenilemediği için yukarıdaki `current` burada eski kalabiliyordu
    // (geri tuşu ayrıntıdan listeye değil bağlantı ekranına atlıyordu).
    fun back() {
        val now = if (session.hasRead) screen else Screen.CONNECTION
        screen = if (now == Screen.DETAIL) Screen.CODES else Screen.CONNECTION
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
            DetailScreen(code, session.info(code), detailPending, onOpen3D, onBack = ::back)
        }
    }
}
