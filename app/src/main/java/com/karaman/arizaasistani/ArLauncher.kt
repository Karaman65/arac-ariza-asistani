package com.karaman.arizaasistani

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Bundle
import android.provider.Settings
import android.util.Log
import androidx.activity.ComponentActivity
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.app.ActivityCompat
import androidx.core.content.ContextCompat
import com.google.ar.core.ArCoreApk
import com.google.ar.core.exceptions.FatalException
import com.google.ar.core.exceptions.UnavailableDeviceNotCompatibleException
import com.google.ar.core.exceptions.UnavailableUserDeclinedInstallationException
import dalvik.system.BaseDexClassLoader

/**
 * AR düğmelerinin arkası: telefon ARCore'u destekliyor mu, "Google Play Services for AR" kurulu ve güncel mi, kamera
 * izni var mı? Hepsi tamamsa [open] çağrılır. Hiçbiri uygulama açılırken istenmez, yalnızca düğmeye basınca.
 *
 * MainActivity'nin alanı olarak kurulmalı (izin sonucunu alan kayıt, ekran başlamadan yapılır).
 */
class ArLauncher(
    private val activity: ComponentActivity,
    private val open: (partId: String?, testExtras: Bundle?) -> Unit,
) {
    /** Telefon AR'yi destekliyor mu? Düğmeler yalnızca o zaman görünür. */
    var supported by mutableStateOf(false)
        private set

    /** Kullanıcıya gösterilecek açıklama (izin reddedildi, kurulum yapılmadı); yoksa null. */
    var message by mutableStateOf<ArMessage?>(null)
        private set

    private class Request(val partId: String?, val testExtras: Bundle?)

    /** Kurulum ya da izin ekranından dönünce sürdürülecek istek. */
    private var pending: Request? = null
    private var installShown = false

    private val cameraPermission =
        activity.registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) proceed() else cameraDenied()
        }

    /** Desteği denetler (MainActivity.onStart). ARCore'un tanımadığı telefonda internete sorar; yanıt sonradan gelir. */
    fun checkSupport() {
        if (supported || !hasUnityPlugin()) return
        ArCoreApk.getInstance().checkAvailabilityAsync(activity.applicationContext) { availability ->
            Log.i(TAG, "ARCore: $availability")
            supported = availability.isSupported
        }
    }

    /** "AR'de göster" / "Arabayı AR'de gör". */
    fun start(partId: String?, testExtras: Bundle? = null) {
        pending = Request(partId, testExtras)
        installShown = false
        message = null
        proceed()
    }

    /** ARCore kurulum ekranından (ya da Play Store'dan) dönüldü: kaldığı yerden sürdür. */
    fun onResume() {
        if (installShown) proceed()
    }

    fun dismissMessage() {
        message = null
    }

    fun openAppSettings() {
        message = null
        activity.startActivity(
            Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", activity.packageName, null)),
        )
    }

    private fun proceed() {
        val request = pending ?: return
        try {
            val status = ArCoreApk.getInstance().requestInstall(activity, !installShown)
            if (status == ArCoreApk.InstallStatus.INSTALL_REQUESTED) {
                installShown = true
                return
            }
        } catch (e: UnavailableUserDeclinedInstallationException) {
            return stop(ArMessage.INSTALL_DECLINED)
        } catch (e: UnavailableDeviceNotCompatibleException) {
            return stop(ArMessage.NOT_SUPPORTED)
        } catch (e: FatalException) { // ör. Play Store kapatılmış: kurulum ekranı açılamaz
            Log.w(TAG, "ARCore kurulumu başlatılamadı", e)
            return stop(ArMessage.INSTALL_DECLINED)
        }
        installShown = false
        if (ContextCompat.checkSelfPermission(activity, Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED) {
            cameraPermission.launch(Manifest.permission.CAMERA)
            return
        }
        pending = null
        open(request.partId, request.testExtras)
    }

    private fun cameraDenied() {
        // Bir daha sorulmayacaksa ("sorma" seçildi, iki kez reddedildi) tek yol telefonun ayarları.
        val canAskAgain = ActivityCompat.shouldShowRequestPermissionRationale(activity, Manifest.permission.CAMERA)
        stop(if (canAskAgain) ArMessage.CAMERA_DENIED else ArMessage.CAMERA_BLOCKED)
    }

    private fun stop(reason: ArMessage) {
        pending = null
        installShown = false
        message = reason
    }

    /** Unity'nin ARCore eklentisi yalnızca ARM için var: Android Studio sanal telefonunda (x86_64) AR çalışmaz. */
    private fun hasUnityPlugin() =
        (activity.classLoader as? BaseDexClassLoader)?.findLibrary("UnityARCore") != null

    private companion object {
        const val TAG = "ArLauncher"
    }
}

enum class ArMessage(val title: String, val text: String) {
    CAMERA_DENIED(
        "Kamera izni gerekiyor",
        "AR, arabayı masanın üstünde göstermek için kamerayı kullanır. Görüntü kaydedilmez, hiçbir yere gönderilmez. " +
            "İzin vermek istersen AR düğmesine yeniden bas.",
    ),
    CAMERA_BLOCKED(
        "Kamera izni kapalı",
        "AR, arabayı masanın üstünde göstermek için kamerayı kullanır. Görüntü kaydedilmez, hiçbir yere gönderilmez. " +
            "İzni telefonun ayarlarından açabilirsin: İzinler → Kamera.",
    ),
    INSTALL_DECLINED(
        "AR hizmeti kurulmadı",
        "AR için \"Google Play Services for AR\" kurulu ve güncel olmalı. Kurmak istersen AR düğmesine yeniden bas.",
    ),
    NOT_SUPPORTED(
        "Bu telefon AR'yi desteklemiyor",
        "Parçaları \"3D modelde göster\" ile inceleyebilirsin.",
    ),
}
