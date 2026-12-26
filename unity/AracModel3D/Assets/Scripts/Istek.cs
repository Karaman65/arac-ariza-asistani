using System;
using UnityEngine;

/// <summary>
/// 3D ekranını açan istek: MainActivity'nin Intent ekstraları ("parcaId", "gorunum", "mod" ve test kapısı).
/// Java tarafı: Plugins/Android/com/karaman/arizaasistani/model3d/ModelHost.java. Editor'de istek yoktur.
/// </summary>
public static class Istek
{
#if UNITY_ANDROID && !UNITY_EDITOR
    private static readonly AndroidJavaClass Host = new AndroidJavaClass("com.karaman.arizaasistani.model3d.ModelHost");
    private static readonly IntPtr NoField = AndroidJNI.GetStaticFieldID(Host.GetRawClass(), "requestId", "I");

    /// <summary>Ekrandaki isteğin numarası (her açılışta değişir); 3D ekranı açık değilse 0.</summary>
    public static int No => AndroidJNI.GetStaticIntField(Host.GetRawClass(), NoField);

    /// <summary>İsteğin metin ekstrası; yoksa null.</summary>
    public static string Ekstra(string key) => Host.CallStatic<string>("extra", key);

    /// <summary>Sahne ısıtıldı, istek bekliyor: ekran açık değilse Unity duraklatılır.</summary>
    public static void Hazir() => Host.CallStatic("sceneReady");

    /// <summary>3D ekranını kapatır, uygulamaya döner.</summary>
    public static void Kapat() => Host.CallStatic("close");
#else
    public static int No => 0;
    public static string Ekstra(string key) => null;
    public static void Hazir() { }
    public static void Kapat() => Application.Quit();
#endif
}
