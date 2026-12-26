using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// AŞAMA 0 (geçici, AR ekranı gelince silinecek): bulunan yüzeye 10 cm'lik bir küp koyar. Küp ilk yüzey bulununca
/// ekranın ortasına kendiliğinden gelir, dokununca dokunulan yere taşınır. Hız ve takip sayılarını (görüntüyü değil)
/// uygulamanın dosya klasöründeki ar_deneme.txt'ye yazar: elle denenirken telefon kabloya bağlı olmuyor.
/// </summary>
public class ArDeneme : MonoBehaviour
{
    public ArAkisi flow;
    public ARRaycastManager raycasts;
    public ARPlaneManager planes;
    public ARAnchorManager anchors;
    public Transform cube;

    private static readonly List<ARRaycastHit> Hits = new List<ARRaycastHit>();
    private ARAnchor anchor;
    private GUIStyle label, button;
    private Camera cam;
    private int frames, cameraFrames, fps, lost;
    private float windowStart;
    private bool wasTracking;
    private string logPath;

    void Start()
    {
        cam = flow.origin.GetComponentInChildren<Camera>(true);
        cam.GetComponent<ARCameraManager>().frameReceived += _ => cameraFrames++;
        logPath = Path.Combine(Application.persistentDataPath, "ar_deneme.txt");
        Note("--- AR açıldı");
    }

    void OnDestroy() => Note("--- AR kapandı");

    private void Note(string text)
    {
        try { File.AppendAllText(logPath, $"{DateTime.Now:MM-dd HH:mm:ss.f} {text}\n"); }
        catch (Exception e) { Debug.LogWarning("[AR] deneme günlüğü yazılamadı: " + e.Message); }
    }

    /// <summary>2 saniyede bir: hız, takip, bulunan yüzey sayısı, kameranın yeri, küpün uzaklığı.</summary>
    private void Measure()
    {
        frames++;
        bool tracking = ARSession.state == ARSessionState.SessionTracking;
        if (wasTracking && !tracking) { lost++; Note($"takip kayboldu: {ARSession.notTrackingReason}"); }
        wasTracking = tracking;
        float seconds = Time.realtimeSinceStartup - windowStart;
        if (seconds < 2f) return;
        fps = Mathf.RoundToInt(frames / seconds);
        string cubeText = cube.gameObject.activeSelf ? $"{Vector3.Distance(cam.transform.position, cube.position):F2} m" : "yok";
        if (windowStart > 0f)
            Note($"fps={fps} kamera={Mathf.RoundToInt(cameraFrames / seconds)} takip={(tracking ? "var" : "yok")} neden={ARSession.notTrackingReason} " +
                 $"yüzey={planes.trackables.count} konum={cam.transform.localPosition:F2} yerçekimi farkı={ArTest.GravityError(cam):F1}° küp={cubeText}");
        windowStart = Time.realtimeSinceStartup;
        frames = cameraFrames = 0;
    }

    void Update()
    {
        Measure();
        bool tapped = Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Began
                      && Screen.height - Input.GetTouch(0).position.y < EkranDuzeni.BottomBar.y;
        if (cube.gameObject.activeSelf && !tapped) return;
        var point = tapped ? Input.GetTouch(0).position : new Vector2(Screen.width / 2f, Screen.height / 2f);
        if (raycasts.subsystem == null || !raycasts.Raycast(point, Hits, TrackableType.PlaneWithinPolygon)) return;

        var old = anchor;
        anchor = anchors.AttachAnchor(planes.GetPlane(Hits[0].trackableId), Hits[0].pose);
        if (anchor == null) { anchor = old; return; }
        cube.SetParent(anchor.transform, false);
        cube.localPosition = Vector3.up * 0.05f;
        cube.gameObject.SetActive(true);
        if (old != null) Destroy(old.gameObject);
        string text = $"küp kondu: {Hits[0].pose.position:F3}, uzaklık {Hits[0].distance:F2} m";
        Note(text);
        Debug.Log("[AR] " + text);
    }

    void OnGUI()
    {
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.box) { fontSize = Screen.height / 45, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = Color.white;
            button = new GUIStyle(GUI.skin.button) { fontSize = Screen.height / 45 };
        }
        string text = flow.Failed ? "ARCore bu telefonda açılamadı."
            : (cube.gameObject.activeSelf ? "Küp kondu. Etrafında dolaş; başka yere dokun, oraya gelsin." : "Yüzey aranıyor, telefonu yavaşça gezdir.")
              + $"\n{Tracking} · {fps} FPS";
        GUI.Box(new Rect(EkranDuzeni.Margin, Screen.height * 0.06f, Screen.width - 2f * EkranDuzeni.Margin, Screen.height * 0.12f), text, label);
        if (GUI.Button(EkranDuzeni.BottomBar, "Uygulamaya dön", button)) Istek.Kapat();
    }

    private static string Tracking
    {
        get
        {
            if (ARSession.state == ARSessionState.SessionTracking) return "Takip var";
            switch (ARSession.notTrackingReason)
            {
                case NotTrackingReason.InsufficientLight: return "Takip yok: ışık az";
                case NotTrackingReason.InsufficientFeatures: return "Takip yok: yüzeyde desen az";
                case NotTrackingReason.ExcessiveMotion: return "Takip yok: çok hızlı hareket";
                case NotTrackingReason.CameraUnavailable: return "Kamera kullanılamıyor";
                default: return "Takip başlıyor";
            }
        }
    }
}
