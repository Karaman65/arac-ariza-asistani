using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

/// <summary>
/// ARCore'u elle açıp kapatır. Unity'nin "Initialize XR on Startup" ayarı kapalıdır (Editor/ArSahnesi): XR uygulamayla
/// birlikte değil, AR ekranı açılınca başlar, kapanınca bütünüyle kapanır.
///
/// Açmadan önce 3D ekranı (ModelActivity) ekranda olmalı. ARCore eklentisi yerel kütüphanesini motorla birlikte
/// yükletiyor (boot.config: xrsdk-pre-init-library) ve UnityPlayer.currentActivity'yi yalnızca o an, JNI_OnLoad'da
/// okuyor. Unity ise ekran açılmadan hazırlanıyor (Java: ModelHost): etkinlik henüz yok, günlükte "Could not access the
/// activity." yazar ve ArPresto kurulmaz. İki koşul da gerekli olduğu için ön yükleme kalır (kamera dokusunu kuran
/// XRSDKPreInit yalnızca orada çağrılıyor), JNI_OnLoad ise ilk AR isteğinde, etkinlik ekrandayken yeniden çağrılır.
/// </summary>
public static class ArOturumu
{
    private static bool activityKnown;

    [DllImport("UnityARCore", EntryPoint = "JNI_OnLoad")]
    private static extern int ReadActivity(IntPtr javaVM, IntPtr reserved);

    /// <summary>ARCore alt sistemlerini kurar. Kamera, ARSession bileşeni açılınca başlar.</summary>
    public static bool Baslat()
    {
        var manager = Manager;
        if (manager == null) return false;
        if (manager.activeLoader != null) return true;
        try
        {
            if (!activityKnown && !Application.isEditor)
            {
                ReadActivity(AndroidJNI.GetJavaVM(), IntPtr.Zero); // süreç boyunca bir kez: her çağrı ArPresto'yu yeniden kurar
                activityKnown = true;
            }
            manager.InitializeLoaderSync();
            // Önceki AR ekranı kapanırken ARCore'a "etkinlik durakladı" denir, oturumla birlikte yok edildiği için "sürdü"
            // haberi gitmez; söylenmezse yeni oturum duraklatılmış başlar ve kamera hiç açılmaz.
            if (manager.activeLoader != null) manager.activeLoader.GetLoadedSubsystem<XRSessionSubsystem>()?.OnApplicationResume();
        }
        catch (Exception e) // sanal telefonda (x86_64) eklentinin yerel kütüphanesi yok: DllNotFoundException
        {
            Debug.LogWarning("[AR] ARCore açılamadı: " + e.Message);
        }
        return manager.activeLoader != null;
    }

    /// <summary>Oturumu ve alt sistemleri yok eder: kamera kapanır, ARCore'un belleği bırakılır.</summary>
    public static void Kapat()
    {
        var manager = Manager;
        if (manager != null && manager.activeLoader != null) manager.DeinitializeLoader();
    }

    private static XRManagerSettings Manager => XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
}
