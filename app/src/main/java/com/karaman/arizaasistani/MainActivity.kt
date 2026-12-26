package com.karaman.arizaasistani

import android.annotation.SuppressLint
import android.app.ActivityManager
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.content.ActivityNotFoundException
import android.content.ComponentName
import android.content.Intent
import android.content.ServiceConnection
import android.os.Build
import android.os.Bundle
import android.os.IBinder
import android.os.Looper
import android.os.SystemClock
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import com.karaman.arizaasistani.data.DtcRepository
import com.karaman.arizaasistani.ui.AppTheme
import com.karaman.arizaasistani.ui.ArMessageDialog
import com.karaman.arizaasistani.ui.CodesScreen
import com.karaman.arizaasistani.ui.ConnectionPrefs
import com.karaman.arizaasistani.ui.ConnectionScreen
import com.karaman.arizaasistani.ui.DetailScreen

class MainActivity : ComponentActivity() {

    private lateinit var session: ObdSession
    private val ar = ArLauncher(this, ::startAr)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // Durum çubuğu saydam, simgeleri açık temada koyu, koyu temada açık renk. Android 15'ten beri çubuk zaten saydam;
        // ayarlanmayınca simgeler beyaz kalıyor ve açık temada okunmuyordu.
        enableEdgeToEdge()
        val json = assets.open("dtc_tr.json").bufferedReader(Charsets.UTF_8).use { it.readText() }
        session = ObdSession(DtcRepository(json))
        val prefs = ConnectionPrefs(this)
        setContent {
            AppTheme {
                AppNavigation(
                    session = session,
                    prefs = prefs,
                    loadPairedDevices = ::pairedDevices,
                    onOpen3D = if (unityAvailable) ::open3D else null,
                    onOpenGame = if (unityAvailable) ::openGame else null,
                    onOpenAr = if (unityAvailable && ar.supported) { partId -> ar.start(partId) } else null,
                )
                ar.message?.let { ArMessageDialog(it, onDismiss = ar::dismissMessage, onOpenSettings = ar::openAppSettings) }
            }
        }
        if (savedInstanceState == null) openTest3D(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        openTest3D(intent) // test kapısı: açık uygulamada "3D modelde göster"e basılmış gibi (am start --activity-single-top)
    }

    /**
     * Yalnızca hata ayıklama derlemesinde: `adb shell am start -n <paket>/.MainActivity --es test3d buji_1`
     * 3D ekranını o parçayla doğrudan açar (Redmi'de FPS ölçümü elle gezinmeden yapılsın diye; Xiaomi
     * dışarıdan dokunmaya izin vermiyor). Diğer ekstralar Unity'ye aynen geçer:
     * `--es gorunum patlatilmis` (patlatılmış görünüm), `--es test_dokun buji_1,aku` (sentetik dokunuş),
     * `--es test_konum buji_1` (dokunulacak ekran noktasını günlüğe yazar), `--es test_donme 0` (kamera dönmesin).
     * `--es mod arizayi_bul` ise "Arızayı bul" oyununu açar; oyunun test ekstraları ArizayiBulTest.cs'de.
     * `--es mod ar` AR ekranını açar (izin ve kurulum dahil, düğmeyle aynı yol); test ekstraları ArTest.cs'de.
     * `--es test_hazirlik 0`: Unity önceden hazırlanmaz (hazırlıksız açılışı ölçmek için).
     * Yayın derlemesinde hiçbir şey yapmaz.
     */
    private fun openTest3D(intent: Intent?) {
        val debuggable = applicationInfo.flags and android.content.pm.ApplicationInfo.FLAG_DEBUGGABLE != 0
        if (!debuggable || !unityAvailable || intent == null) return
        val part = intent.getStringExtra("test3d")
        when {
            intent.getStringExtra(EXTRA_MODE) == MODE_GAME -> startGame(intent.extras)
            intent.getStringExtra(EXTRA_MODE) == MODE_AR -> ar.start(part, intent.extras)
            !part.isNullOrEmpty() -> start3D(part, intent.extras)
        }
    }

    override fun onStart() {
        super.onStart()
        // İlk ekran çizilip ana iş parçacığı boşalınca; uygulamanın açılışını yavaşlatmasın.
        if (unityAvailable) Looper.myQueue().addIdleHandler { prepareUnity(); ar.checkSupport(); false }
    }

    override fun onResume() {
        super.onResume()
        ar.onResume()
    }

    override fun onDestroy() {
        session.closeQuietly()
        releaseUnity()
        super.onDestroy()
    }

    /** Unity modülü (unityLibrary) bu derlemeye eklendi mi? */
    private val unityAvailable: Boolean by lazy {
        runCatching { Class.forName(UNITY_ACTIVITY) }.isSuccess
    }

    /**
     * Unity'yi (":Unity" süreci) 3D ekranı açılmadan hazırlar ve uygulama açık kaldıkça hazır tutar; yoksa "3D modelde
     * göster" motorun ve sahnenin açılmasını bekler. Karşılığı bellek: bkz. CLAUDE.md.
     */
    private fun prepareUnity() {
        if (unityBound || isDestroyed || !canPrepareUnity() || intent.getStringExtra("test_hazirlik") == "0") return
        unityBound = bindService(Intent().setClassName(this, UNITY_SERVICE), unityConnection, BIND_AUTO_CREATE)
    }

    private fun releaseUnity() {
        if (unityBound) unbindService(unityConnection)
        unityBound = false
    }

    private var unityBound = false

    private val unityConnection = object : ServiceConnection {
        override fun onServiceConnected(name: ComponentName, service: IBinder) = Unit

        // Sistem bellek için Unity sürecini kapattı. Bağ kalırsa hemen yeniden başlatırdı; ekrana dönülünce hazırlanır.
        override fun onServiceDisconnected(name: ComponentName) = releaseUnity()
    }

    /** Belleği az telefonda ve Android 10'dan eskisinde yapılmaz (ModelHost'un görünmeyen yüzeyi API 29 ister). */
    private fun canPrepareUnity(): Boolean {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return false
        val manager = getSystemService(ActivityManager::class.java)
        val memory = ActivityManager.MemoryInfo().also(manager::getMemoryInfo)
        return !manager.isLowRamDevice && !memory.lowMemory && memory.totalMem >= MIN_MEMORY_FOR_UNITY
    }

    /** 3D modeli açar; Unity tarafı Intent'teki "parcaId" ile parçayı vurgular. */
    private fun open3D(partId: String) = start3D(partId, null)

    /** "Arızayı bul" oyununu açar (eğitim modu): parça adı verilmez, Unity "mod" ekstrasına bakar. */
    private fun openGame() = startGame(null)

    private fun start3D(partId: String, testExtras: Bundle?) {
        val pressedAt = SystemClock.elapsedRealtime() // vurgulama süresi (rapor hedefi H3) buradan başlar
        startUnity(testExtras) {
            putExtra(EXTRA_PART_ID, partId)
            putExtra(EXTRA_PRESSED_AT, pressedAt.toString())
        }
    }

    private fun startGame(testExtras: Bundle?) = startUnity(testExtras) {
        putExtra(EXTRA_MODE, MODE_GAME)
        if (testExtras != null) putExtra(EXTRA_TEST_GATE, "1") // bu oyun en iyi skoru değiştirmez
    }

    /** AR ekranını açar; izin ve kurulum tamam olunca [ArLauncher] çağırır. Parça sonraki adımda vurgulanacak. */
    private fun startAr(partId: String?, testExtras: Bundle?) = startUnity(testExtras) {
        putExtra(EXTRA_MODE, MODE_AR)
        if (partId != null) putExtra(EXTRA_PART_ID, partId)
    }

    /** [testExtras] yalnızca hata ayıklama test kapısından gelir; Unity'ye aynen geçirilir. */
    private fun startUnity(testExtras: Bundle?, configure: Intent.() -> Unit) {
        val intent = Intent().setClassName(this, UNITY_ACTIVITY)
        if (testExtras != null) intent.putExtras(testExtras)
        intent.configure()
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
        // unity/AracModel3D/Assets/Plugins/Android; Unity dışa aktarılmadıysa derlemede yoktur.
        const val UNITY_ACTIVITY = "com.karaman.arizaasistani.model3d.ModelActivity"
        const val UNITY_SERVICE = "com.karaman.arizaasistani.model3d.ModelService"
        const val MIN_MEMORY_FOR_UNITY = 3_500_000_000L // 4 GB'lık telefonlar ~3,7-3,9 GB bildirir
        const val EXTRA_PART_ID = "parcaId"
        const val EXTRA_PRESSED_AT = "basma_ms"
        const val EXTRA_MODE = "mod"
        const val MODE_GAME = "arizayi_bul"
        const val MODE_AR = "ar"
        const val EXTRA_TEST_GATE = "test_kapisi"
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
    onOpenGame: (() -> Unit)?,
    /** null: telefon AR'yi desteklemiyor, AR düğmeleri görünmez. */
    onOpenAr: ((partId: String?) -> Unit)?,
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
            onOpenGame = onOpenGame,
            onOpenAr = onOpenAr?.let { open -> { open(null) } },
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
            DetailScreen(code, session.info(code), detailPending, onOpen3D, onOpenAr, onBack = ::back)
        }
    }
}
