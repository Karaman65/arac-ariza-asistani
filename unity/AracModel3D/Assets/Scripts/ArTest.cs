using System;
using System.Collections;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// AR ekranının test kapısı (yalnızca hata ayıklama derlemesi, `--es test_ar 1`): 2 saniyede bir AR'nin durumunu
/// günlüğe yazar (`adb logcat -s Unity | grep "\[AR\]"`). Kamera görüntüsünden yalnızca parlaklığın ortalaması ve
/// sapması hesaplanır; görüntü kaydedilmez, hiçbir yere gönderilmez.
/// </summary>
public class ArTest : MonoBehaviour
{
    public Camera cam;
    public ARCameraManager cameraManager;
    public ARPlaneManager planes;

    private int frames, cameraFrames;
    private Texture2D sample;

    IEnumerator Start()
    {
        if (Istek.Ekstra("test_ar") != "1") yield break;
        cameraManager.frameReceived += _ => cameraFrames++;
        sample = new Texture2D(128, 128, TextureFormat.RGB24, false);
        bool buffersLogged = false;
        while (true)
        {
            frames = cameraFrames = 0;
            float start = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(2f);
            float seconds = Time.realtimeSinceStartup - start;
            int fps = Mathf.RoundToInt(frames / seconds), cameraFps = Mathf.RoundToInt(cameraFrames / seconds);
            yield return new WaitForEndOfFrame();
            Debug.Log($"[AR] {SystemInfo.graphicsDeviceType} durum={ARSession.state} neden={ARSession.notTrackingReason} " +
                      $"fps={fps} kamera={cameraFps} yüzey={planes.trackables.count} | ekran {ScreenStats()} | kamera {CameraStats()} | " +
                      $"konum={cam.transform.localPosition:F3} yerçekimi farkı={GravityError(cam):F0}° görüş={cam.fieldOfView:F0}°");
            if (!buffersLogged && cam.isActiveAndEnabled)
            {
                buffersLogged = true;
                Debug.Log("[AR] kameradaki komut tamponları: " + string.Join(", ", Enum.GetValues(typeof(CameraEvent)).Cast<CameraEvent>()
                    .SelectMany(e => cam.GetCommandBuffers(e).Select(b => $"{e}:{b.name}"))));
            }
        }
    }

    void Update() => frames++;

    void OnDestroy()
    {
        if (sample != null) Destroy(sample);
    }

    /// <summary>Ekranın ortasındaki 128×128 pikselin parlaklığı: arka plan gerçekten çiziliyor mu?</summary>
    private string ScreenStats()
    {
        sample.ReadPixels(new Rect((Screen.width - 128) / 2f, (Screen.height - 128) / 2f, 128, 128), 0, 0, false);
        var data = sample.GetRawTextureData<byte>();
        return Stats(data, 0, data.Length, 3);
    }

    /// <summary>Kameradan gelen ham görüntünün parlaklığı (ekrandakiyle karşılaştırmak için).</summary>
    private string CameraStats()
    {
        if (!cameraManager.TryAcquireLatestCpuImage(out XRCpuImage image)) return "yok";
        using (image)
        {
            var plane = image.GetPlane(0);
            int middle = image.height / 2 * plane.rowStride;
            return $"{image.width}x{image.height} " + Stats(plane.data, middle, middle + image.width, 1);
        }
    }

    private static string Stats(NativeArray<byte> data, int from, int to, int step)
    {
        double sum = 0, squares = 0;
        int n = 0;
        for (int i = from; i < to; i += step, n++)
        {
            sum += data[i];
            squares += (double)data[i] * data[i];
        }
        double mean = sum / n;
        return $"ort={mean:F0} sapma={Math.Sqrt(Math.Max(0, squares / n - mean * mean)):F0}";
    }

    /// <summary>
    /// Kameranın "aşağı" yönü ile ivmeölçerinki arasındaki açı. Konum sürücüsü çalışıyorsa telefon nasıl durursa dursun
    /// birkaç derecedir; hiç çalışmıyorsa telefonun eğimi kadar çıkar.
    /// </summary>
    public static float GravityError(Camera cam)
    {
        var a = Input.acceleration;
        return Vector3.Angle(cam.transform.InverseTransformDirection(Vector3.down), new Vector3(a.x, a.y, -a.z));
    }
}
