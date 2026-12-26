using System.Collections;
using UnityEngine;

/// <summary>
/// Rapor hedefi H3'ün ölçümü: "3D modelde göster"e basıldığı andan (MainActivity, Intent "basma_ms") vurgulu parçanın
/// ekrana çizildiği ilk kareye kadar geçen süre. İki süreç de SystemClock.elapsedRealtime kullanır.
/// Günlük: adb logcat -s Unity | grep Vurgu. Basıştan önce olan adımlar eksi yazılır (Unity önceden hazırdı).
/// </summary>
public static class VurguSuresi
{
    private static long engineAt, readyAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OnEngineStart() => engineAt = Now;

    /// <summary>Sahne ekran açılmadan hazırlandı, istek bekliyor.</summary>
    public static void OnReady()
    {
        readyAt = Now;
        Debug.Log($"[Vurgu] hazır: süreç başladıktan {readyAt - ProcessStart} ms, motor açıldıktan {readyAt - engineAt} ms sonra");
    }

    /// <summary>Vurgu uygulandıktan sonra başlatılır; vurgulu ilk kare ekrana gönderilince süreleri yazar.</summary>
    public static IEnumerator Report(string partId)
    {
        if (!long.TryParse(Istek.Ekstra("basma_ms"), out long pressed)) yield break;
        long applied = Now;
        string ready = readyAt > 0 ? (readyAt - pressed).ToString() : "yok";
        readyAt = 0;
        yield return new WaitForEndOfFrame(); // vurgulu ilk karenin çizim komutları verildi
        long issued = Now;
        // Çizim iş parçacığı en çok bir kare geriden gelir: iki kare sonra vurgulu kare ekrana gönderilmiştir.
        yield return null;
        yield return null;
        long shown = Now;
        Debug.Log($"[Vurgu] {partId} sure={shown - pressed} ms | basıştan sonra: süreç {ProcessStart - pressed}, motor " +
                  $"{engineAt - pressed}, hazır {ready}, vurgu {applied - pressed}, çizim komutları {issued - pressed}, " +
                  $"ekranda {shown - pressed} | saat elapsed={Now} mono={MonotonicMs} cizim={issued}");
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static readonly AndroidJavaClass Clock = new AndroidJavaClass("android.os.SystemClock");

    /// <summary>Açılıştan beri geçen süre (ms), bütün süreçlerde aynı saat.</summary>
    public static long Now => Clock.CallStatic<long>("elapsedRealtime");

    private static long MonotonicMs => Clock.CallStatic<long>("uptimeMillis");

    private static long ProcessStart
    {
        get
        {
            using var process = new AndroidJavaClass("android.os.Process");
            return process.CallStatic<long>("getStartElapsedRealtime");
        }
    }
#else
    public static long Now => (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
    private static long MonotonicMs => Now;
    private static long ProcessStart => 0;
#endif
}
