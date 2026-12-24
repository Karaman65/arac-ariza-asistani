using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Android uygulamasından gelen parça adını (parcaId) 3D modelde vurgular.
///
/// Parça adı iki yoldan gelir:
///  1) Unity açılırken Intent içindeki "parcaId" ekstrası (Android uygulaması koyar).
///  2) Çalışırken UnitySendMessage("AracModeli", "Highlight", "katalizor").
///
/// Modeldeki parçaların çoğu birden fazla alt ağdan oluşan bir gruptur (ör. katalizor, aku, buji_1).
/// Bu yüzden sözlük "ad → altındaki bütün Renderer'lar" olarak kurulur; grup adı da tek ağ adı da çalışır.
/// Nesne adları dtc_tr.json'daki parcaId ile birebir aynıdır (bkz. 3d/README.md).
/// </summary>
public class PartHighlighter : MonoBehaviour
{
    public Color highlightColor = new Color(0.95f, 0.15f, 0.1f);

    /// <summary>Vurgulanan parçanın üstüne çizilen katman (ZTest Always): başka parçaların arkasında kalsa da görünür.</summary>
    public Material overlayMaterial;

    public OrbitCamera orbitCamera;

    /// <summary>Vurgulanan parçanın çevresindeki yumuşak ışıma (kamerada).</summary>
    public VurguIsimasi glow;

    /// <summary>Patlatılmış görünüm (düğmeyle ayır / topla).</summary>
    public PatlatilmisGorunum explode;

    /// <summary>Üstteki "Vurgulanan parça" yazısı; "Arızayı bul" oyununda kapalı (yerinde soru kartı var).</summary>
    [System.NonSerialized] public bool showMessage = true;

    private static readonly int PulseId = Shader.PropertyToID("_VurguNabiz");

    private readonly Dictionary<string, Renderer[]> parts = new Dictionary<string, Renderer[]>();
    private readonly Dictionary<string, Transform> roots = new Dictionary<string, Transform>();
    private readonly Dictionary<Renderer, Color> originalColors = new Dictionary<Renderer, Color>();
    private Renderer[] current;
    private string currentId;
    private string message = "";
    private GUIStyle labelStyle, buttonStyle;
    private int styleHeight;

    /// <summary>Arıza vurgulu parçanın adı (yoksa null).</summary>
    public string CurrentPartId => currentId;

    /// <summary>Arıza vurgulu parçanın kök nesnesi (yoksa null); alt ağları da onun altında.</summary>
    public Transform CurrentRoot => currentId != null && roots.TryGetValue(currentId, out var t) ? t : null;

    /// <summary>Ad → altındaki bütün Renderer'lar (grup parçalar dahil); yoksa null.</summary>
    public Renderer[] RenderersOf(string id) => id != null && parts.TryGetValue(id, out var rs) ? rs : null;

    /// <summary>İlk parça ikincinin kendisi ya da altındaki bir parça mı (enjektor_2, yakit_enjektorleri)?</summary>
    public bool IsSameOrBelow(string id, string ancestor) =>
        id != null && ancestor != null && roots.TryGetValue(id, out var t) && roots.TryGetValue(ancestor, out var a) && t.IsChildOf(a);

    void Awake()
    {
        // Unity Android'de varsayılan olarak 30 FPS'e kilitler; ekranın yenileme hızına (çoğu telefonda 60) izin ver.
        Application.targetFrameRate = 60;

        // Ebeveyn önce gelir (derinlik öncelikli sıra); aynı ad iki kez varsa üstteki (grup) kalır.
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0 || parts.ContainsKey(t.name)) continue;
            parts[t.name] = rs;
            roots[t.name] = t;
            foreach (var r in rs)
            {
                if (!originalColors.ContainsKey(r)) originalColors[r] = r.material.color;
            }
        }
    }

    void Start()
    {
        if (orbitCamera != null) orbitCamera.Frame(BoundsOf(GetComponentsInChildren<Renderer>()), whole: true);

        var fromIntent = ReadIntentExtra("parcaId");
        if (!string.IsNullOrEmpty(fromIntent)) Highlight(fromIntent);
        else message = "Parça seçilmedi";

        // İsteğe bağlı: Intent "gorunum" = "patlatilmis" → doğrudan patlatılmış görünümle aç.
        if (explode != null && ReadIntentExtra("gorunum") == "patlatilmis") explode.Toggle(current);
    }

    void Update()
    {
        // Android geri tuşu Escape olarak gelir: Unity ekranını kapat, uygulamaya dön.
        if (Input.GetKeyDown(KeyCode.Escape)) CloseUnity();

        // Vurgulanan parça hafifçe yanıp sönsün; dikkat çeksin.
        if (current == null) return;
        float t = 0.65f + 0.35f * Mathf.Sin(Time.time * 4f);
        Shader.SetGlobalFloat(PulseId, t); // ışıma da aynı ritimde
        foreach (var r in current)
        {
            var original = originalColors[r];
            var c = Color.Lerp(original, highlightColor, t);
            c.a = original.a;
            r.material.color = c;
        }
    }

    /// <summary>UnitySendMessage ile de çağrılabilir.</summary>
    public void Highlight(string partId)
    {
        ClearHighlight();

        if (!parts.TryGetValue(partId, out var renderers))
        {
            message = "Modelde bu parça yok: " + partId;
            return;
        }

        current = renderers;
        currentId = partId;
        foreach (var r in current)
        {
            if (overlayMaterial != null) r.materials = r.materials.Append(overlayMaterial).ToArray();
        }
        if (glow != null) glow.SetTargets(current);
        if (orbitCamera != null) orbitCamera.Frame(BoundsOf(current), whole: false);
        message = "Vurgulanan parça: " + partId;
    }

    public void ClearHighlight()
    {
        if (current == null) return;
        foreach (var r in current)
        {
            // Eklenen üst katmanı çıkar, rengi geri al.
            var mats = r.materials;
            if (overlayMaterial != null && mats.Length > 1) r.materials = mats.Take(mats.Length - 1).ToArray();
            r.material.color = originalColors[r];
        }
        current = null;
        currentId = null;
        if (glow != null) glow.SetTargets(null);
    }

    private static Bounds BoundsOf(IEnumerable<Renderer> renderers)
    {
        Bounds? b = null;
        foreach (var r in renderers)
        {
            if (b == null) b = r.bounds;
            else
            {
                var bb = b.Value;
                bb.Encapsulate(r.bounds);
                b = bb;
            }
        }
        return b ?? new Bounds(Vector3.zero, Vector3.one);
    }

    void OnGUI()
    {
        // Stiller bir kez kurulur (her karede yeniden oluşturmak gereksiz bellek ayırır); ekran boyu değişirse yenilenir.
        if (labelStyle == null || styleHeight != Screen.height)
        {
            styleHeight = Screen.height;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 40, wordWrap = true };
            labelStyle.normal.textColor = Color.white;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Screen.height / 45 };
        }
        if (showMessage)
            GUI.Label(new Rect(EkranDuzeni.Margin, 40, Screen.width - 2 * EkranDuzeni.Margin, Screen.height / 8f), message, labelStyle);

        var bar = EkranDuzeni.BottomBar;
        float w = explode != null ? (bar.width - EkranDuzeni.Margin) / 2f : bar.width;
        if (explode != null &&
            GUI.Button(new Rect(bar.x, bar.y, w, bar.height), explode.Exploded ? "Parçaları topla" : "Parçaları ayır", buttonStyle))
        {
            explode.Toggle(current);
        }
        if (GUI.Button(new Rect(bar.xMax - w, bar.y, w, bar.height), "Uygulamaya dön", buttonStyle))
        {
            CloseUnity();
        }
    }

    /// <summary>Unity'yi açan Intent'teki metin ekstrası (Editor'de null).</summary>
    public static string ReadIntentExtra(string key)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            return intent.Call<string>("getStringExtra", key);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Intent okunamadı: " + e.Message);
            return null;
        }
#else
        return null;
#endif
    }

    private static void CloseUnity()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        activity.Call("finish");
#else
        Application.Quit();
#endif
    }
}
