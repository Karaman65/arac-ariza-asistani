using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// "Parçaya dokun, adını gör": kısa bir dokunuşla seçilen parçanın Türkçe adı, sistemi ve ilgili arıza kodları sağ
/// üstte bir kartta görünür; parça camgöbeği ışır (arıza vurgusunun kırmızısından ayrı, ikisi birlikte çalışır).
/// Boş yere ya da seçilemeyen bir nesneye (teker, koltuk) dokunmak seçimi kaldırır.
///
/// Dokunuş: tek parmak, en çok maxTapSeconds sürmüş ve tapSlopDp'den az kaymış olmalı. Sürükleme (döndürme),
/// kıstırma (yakınlaştırma) ve uzun basma seçim yapmaz; düğme şeridine ve karta düşen dokunuşlar yok sayılır.
///
/// Işın: parça katmanı + opak gövde katmanı. Kaporta, camlar ve torpido sacı "Rontgen" katmanında, maskeye girmez;
/// ışın içlerinden geçer. Görünen önce gelir: en yakın çarpılan nesne opak gövdeyse (koltuk, teker, taban) seçim olmaz.
/// İki istisna: patlatılmış görünümde gövde hayalet olduğu için maskeden çıkar; arıza vurgulu parça her şeyin üstünde
/// çizildiği için ışın onun içinden geçiyorsa o seçilir. Çarpılan alt ağdan yukarı çıkılır; parcalar.json'daki en
/// yakın üst nesne seçilen parçadır (katalizor_govde → katalizor, enjektor_1_govde → enjektor_1).
/// </summary>
public class ParcaSecici : MonoBehaviour
{
    public Camera cam;
    public PartHighlighter highlighter;
    public PatlatilmisGorunum explode;
    public VurguIsimasi glow;
    /// <summary>Seçilebilir parçaların katmanı.</summary>
    public LayerMask partMask = 1;
    /// <summary>Opak gövde (koltuk, teker, şasi): öndeyse seçimi engeller; patlatılmış görünümde yok sayılır.</summary>
    public LayerMask bodyMask;

    [Header("Dokunuş")]
    public float maxTapSeconds = 0.35f;
    /// <summary>Dokunuşun en çok kayabileceği mesafe (dp; Android'in sürükleme eşiği 8 dp).</summary>
    public float tapSlopDp = 12f;

    /// <summary>
    /// "Arızayı bul" oyunu açıksa (yoksa null): dokunulan parça oyuna bildirilir, ışıma kalır ama bilgi kartı çizilmez
    /// (karttaki ilgili kodlar cevabı ele verir); oyunun kartına ve düğmelerine düşen dokunuşlar seçim sayılmaz.
    /// </summary>
    private ArizayiBul game;

    public const string Note = "Parçanın tam konumu araca göre değişebilir.";

    private readonly RaycastHit[] hits = new RaycastHit[64];
    private string selected;
    private ParcaVerisi.Bilgi info;
    private Rect cardRect;

    private int fingerId = -1;
    private Vector2 downPos;
    private float downTime;
    private bool tapCancelled;

    private bool textWarmPending;
    private GUIStyle titleStyle, textStyle, noteStyle;
    private Texture2D cardTex, accentTex;
    private int styleHeight;
    private string layoutFor;
    private GUIContent titleContent, bodyContent, noteContent;
    private float titleH, bodyH, noteH;

    /// <summary>Seçili parçanın adı (yoksa null).</summary>
    public string SelectedId => selected;

    /// <summary>
    /// Oyun başlıyor. Yanlış dokunuş hak düşürdüğü için küçük parçaların kapalı duran kendi ağları da açılır: büyütülmüş
    /// kutular komşuya taştığından bujinin görünen yüzeyinin ~%30'u "bobin" sayılıyordu (Pick, FirstDrawn).
    /// </summary>
    public void StartGame(ArizayiBul owner)
    {
        game = owner;
        foreach (var c in highlighter.GetComponentsInChildren<MeshCollider>(true)) c.enabled = true;
    }

    void Awake()
    {
        // Fizik yalnızca dokunuş ışını için var (hareket eden cisim yok): her karede çalışmasın; ışından önce
        // Physics.SyncTransforms ile parçaların (patlatma) güncel konumları alınır.
        Physics.simulationMode = SimulationMode.Script;
    }

    IEnumerator Start()
    {
        StartCoroutine(WarmupAfterSplash());

        // Hata ayıklama test kapısı (MainActivity yalnızca debug derlemede bu ekstraları Unity'ye geçirir).
        if (PartHighlighter.ReadIntentExtra("test_donme") == "0" && highlighter != null && highlighter.orbitCamera != null)
            highlighter.orbitCamera.autoRotateDegreesPerSecond = 0f;
        var konum = PartHighlighter.ReadIntentExtra("test_konum");
        var dokun = PartHighlighter.ReadIntentExtra("test_dokun");
        if (string.IsNullOrEmpty(konum) && string.IsNullOrEmpty(dokun)) yield break;

        yield return new WaitForSeconds(3f); // kamera geçişi ve patlatma bitsin
        Debug.Log($"[Secim] test ekran {Screen.width}x{Screen.height}");
        if (!string.IsNullOrEmpty(konum))
        {
            // Gerçek dokunuş testi için (sanal telefonda adb shell input tap): yalnızca noktaları yazar.
            foreach (var id in konum.Split(','))
            {
                if (TryFindTapPoint(id, out var p))
                    Debug.Log($"[Secim] konum {id} {p.x:F0} {Screen.height - p.y:F0} (sol üstten)");
                else
                    Debug.Log($"[Secim] konum {id} yok (ekranda dokunulabilir yeri yok)");
            }
        }
        if (!string.IsNullOrEmpty(dokun))
        {
            // Sentetik dokunuş: gerçek dokunuşla aynı yoldan (Tap) geçer; Xiaomi dışarıdan dokunmaya izin vermiyor.
            foreach (var id in dokun.Split(','))
            {
                // Noktayı bul, bir kare bekle (arama süresi dokunuş karesine karışmasın), sonra dokun ve süreleri yaz.
                if (TryFindTapPoint(id, out var p))
                {
                    yield return null;
                    Debug.Log($"[Secim] test dokunuş {id} ({p.x:F0}, {Screen.height - p.y:F0})");
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    Tap(p);
                    double tapMs = sw.Elapsed.TotalMilliseconds;
                    var frames = new StringBuilder();
                    for (int f = 0; f < 4; f++)
                    {
                        yield return null;
                        frames.Append(Mathf.RoundToInt(Time.unscaledDeltaTime * 1000f)).Append(f < 3 ? " / " : "");
                    }
                    Debug.Log($"[Secim] süre {id}: seçim {tapMs:F1} ms; sonraki 4 kare {frames} ms");
                }
                else Debug.Log($"[Secim] test dokunuş {id}: ekranda dokunulabilir yeri yok");
                yield return new WaitForSeconds(3f);
            }
        }
    }

    /// <summary>
    /// İlk dokunuşta takılmasın: seçim çizimi (VurguIsimasi.Warmup) ve kart yazıları (WarmFont) açılış ekranı bittikten
    /// sonra görünmeden bir kez hazırlanır. Test: "test_isitma"="0" ısıtmayı kapatır (karşılaştırma ölçümü için).
    /// </summary>
    private IEnumerator WarmupAfterSplash()
    {
        bool enabled = PartHighlighter.ReadIntentExtra("test_isitma") != "0";
        // Açılış ekranından sonraki ilk kare sahnenin kendi hazırlığıyla zaten uzun (Redmi'de ~0,75-1 s); ısıtmalar
        // ayrı karelere dağılınca ayrıca ~0,1-0,16 s takılma yapıyordu, o karenin içinde kalınca fark edilmiyor.
        textWarmPending = enabled; // ilk OnGUI'de
        while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
        Debug.Log($"[Secim] açılış ekranı bitti ({Time.realtimeSinceStartup:F1} s); ısıtma {(enabled ? "açık" : "kapalı")}");
        if (!enabled) yield break;
        yield return null;
        if (glow != null && highlighter != null)
            yield return glow.Warmup(ParcaVerisi.All.SelectMany(b => highlighter.RenderersOf(b.Id) ?? new Renderer[0])
                .Where(r => r != null).Distinct().ToArray(), game != null ? highlighter.overlayMaterial : null);
    }

    void Update()
    {
        int n = Input.touchCount;
        if (n == 0) return;
        if (n > 1)
        {
            tapCancelled = true; // kıstırma
            return;
        }
        var t = Input.GetTouch(0);
        switch (t.phase)
        {
            case TouchPhase.Began:
                fingerId = t.fingerId;
                downPos = t.position;
                downTime = Time.unscaledTime;
                tapCancelled = false;
                break;
            case TouchPhase.Moved:
            case TouchPhase.Stationary:
                if (t.fingerId != fingerId || (t.position - downPos).magnitude > SlopPx) tapCancelled = true;
                break;
            case TouchPhase.Ended:
                bool tap = t.fingerId == fingerId && !tapCancelled
                           && (t.position - downPos).magnitude <= SlopPx
                           && Time.unscaledTime - downTime <= maxTapSeconds;
                fingerId = -1;
                // İlk değilen nokta: parmak kalkarken birkaç piksel kayınca yandaki küçük parçaya geçmesin.
                if (tap) Tap(downPos);
                break;
            case TouchPhase.Canceled:
                fingerId = -1;
                break;
        }
    }

    private float SlopPx
    {
        get
        {
            float dpi = Screen.dpi > 0f ? Screen.dpi : 160f * Screen.width / 360f;
            return tapSlopDp * dpi / 160f;
        }
    }

    /// <summary>Ekran noktasına (piksel, sol alt köşe 0,0) dokunuş: parçayı seçer ya da seçimi kaldırır.</summary>
    public void Tap(Vector2 screen)
    {
        if (OverUi(screen)) return;
        var id = Pick(screen);
        if (id == null) Deselect();
        else Select(id);
        if (game != null) game.OnPartTapped(id);
    }

    /// <summary>Ekran noktasının altındaki seçilebilir parça (yoksa null).</summary>
    public string Pick(Vector2 screen)
    {
        if (cam == null) return null;
        int n = Cast(cam.ScreenPointToRay(screen));
        if (n == 0) return null;

        var fault = highlighter != null ? highlighter.CurrentRoot : null;
        int nearest = -1, nearestFault = -1;
        for (int i = 0; i < n; i++)
        {
            if (nearest < 0 || hits[i].distance < hits[nearest].distance) nearest = i;
            if (fault != null && hits[i].collider.transform.IsChildOf(fault)
                && (nearestFault < 0 || hits[i].distance < hits[nearestFault].distance)) nearestFault = i;
        }
        // Arıza vurgulu parça üstten çizilir: ışın onun içinden geçiyorsa kullanıcının gördüğü odur.
        if (nearestFault >= 0) return PartOf(hits[nearestFault].collider.transform);
        if (game != null)
        {
            // Oyunda çizilen küçük parça, önündeki komşunun büyütülmüş kutusundan önce gelir.
            var drawn = FirstDrawn(n);
            if (drawn != null && drawn.GetComponent<BoxCollider>() != null) return PartOf(drawn);
        }
        return PartOf(hits[nearest].collider.transform);
    }

    private int Cast(Ray ray)
    {
        Physics.SyncTransforms();
        int mask = partMask | (explode != null && explode.Exploded ? 0 : (int)bodyMask);
        return Physics.RaycastNonAlloc(ray, hits, 200f, mask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// Son ışının çizilen bir ağa ilk değdiği nesne (büyütülmüş dokunma kutuları sayılmaz); yoksa null. Yalnızca oyunda
    /// doğru: küçük parçaların kendi ağları StartGame'e kadar kapalıdır.
    /// </summary>
    private Transform FirstDrawn(int hitCount)
    {
        int nearest = -1;
        for (int i = 0; i < hitCount; i++)
        {
            if (hits[i].collider is MeshCollider && (nearest < 0 || hits[i].distance < hits[nearest].distance)) nearest = i;
        }
        return nearest >= 0 ? hits[nearest].collider.transform : null;
    }

    private bool IsDrawnAt(Vector2 screen, string id) =>
        highlighter.IsSameOrBelow(PartOf(FirstDrawn(Cast(cam.ScreenPointToRay(screen)))), id);

    private string PartOf(Transform t)
    {
        var root = highlighter != null ? highlighter.transform : null;
        for (; t != null && t != root; t = t.parent)
        {
            if (ParcaVerisi.IsPart(t.name)) return t.name;
        }
        return null;
    }

    private bool OverUi(Vector2 screen)
    {
        var gui = new Vector2(screen.x, Screen.height - screen.y);
        return EkranDuzeni.BottomBar.Contains(gui) || (info != null && cardRect.Contains(gui))
               || (game != null && game.OverUi(gui));
    }

    private void Select(string id)
    {
        if (id == selected) return;
        selected = id;
        info = ParcaVerisi.Get(id);
        layoutFor = null;
        if (glow != null) glow.SetSelection(highlighter != null ? highlighter.RenderersOf(id) : null);
        Debug.Log("[Secim] " + info.Id + " | " + info.Ad + " | " + info.Sistem + " | " +
                  (info.Kodlar.Length == 0 ? "kod yok" : string.Join("; ", info.Kodlar.Select(k => k.kod + " " + k.baslik))));
    }

    public void Deselect()
    {
        if (selected == null) return;
        selected = null;
        info = null;
        if (glow != null) glow.SetSelection(null);
        Debug.Log("[Secim] seçim kaldırıldı");
    }

    /// <summary>
    /// Parçanın, şu anki görünümde dokunulunca gerçekten o parçayı seçtiren bir ekran noktası (yoksa false). Test kapısı
    /// ve oyunun ipucu ("bu açıdan görünmüyor") kullanır. <paramref name="orBelow"/>: altındaki bir parçayı seçtiren
    /// nokta da sayılır (yakit_enjektorleri için enjektor_2). <paramref name="visible"/> (yalnızca oyunda): parça o noktada
    /// görünmeli de; kapağın içindeki triger dişlilerinin dokunma kutusu kapaktan birkaç mm taşıyor.
    /// </summary>
    public bool TryFindTapPoint(string id, out Vector2 point, bool orBelow = false, bool visible = false)
    {
        point = default;
        var rs = highlighter != null ? highlighter.RenderersOf(id) : null;
        if (rs == null || cam == null) return false;
        foreach (var r in rs.OrderByDescending(r => r.bounds.size.sqrMagnitude))
        {
            var col = r.GetComponent<Collider>();
            if (col == null) continue;
            var b = col.bounds;
            for (int i = 0; i < 27; i++)
            {
                // Sınır kutusunun merkezi önce, sonra içinden 3×3×3 ızgara noktaları.
                int k = (i + 13) % 27;
                var f = new Vector3(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1) * 0.6f;
                var sp = cam.WorldToScreenPoint(b.center + Vector3.Scale(b.extents, f));
                var s = new Vector2(sp.x, sp.y);
                if (sp.z <= 0f || s.x < 0f || s.y < 0f || s.x >= Screen.width || s.y >= Screen.height || OverUi(s)) continue;
                var hit = Pick(s);
                if (hit != id && !(orBelow && highlighter.IsSameOrBelow(hit, id))) continue;
                if (visible && !IsDrawnAt(s, id)) continue;
                point = s;
                return true;
            }
        }
        return false;
    }

    void OnGUI()
    {
        EnsureStyles();
        if (textWarmPending && Event.current.type == EventType.Layout)
        {
            textWarmPending = false;
            if (game == null) WarmFont(); // oyunda kart çizilmez; oyun kendi yazılarını ısıtır
        }
        if (info == null || game != null)
        {
            cardRect = Rect.zero;
            return;
        }

        float w = Mathf.Round(Screen.width * 0.62f);
        float pad = Mathf.Round(Screen.height / 110f);
        float accent = Mathf.Max(4f, Mathf.Round(Screen.width / 180f));
        float inner = w - accent - 2f * pad;
        if (layoutFor != selected)
        {
            layoutFor = selected;
            titleContent = new GUIContent(info.Ad);
            bodyContent = new GUIContent(Body(info));
            noteContent = new GUIContent(Note);
            titleH = titleStyle.CalcHeight(titleContent, inner);
            bodyH = textStyle.CalcHeight(bodyContent, inner);
            noteH = noteStyle.CalcHeight(noteContent, inner);
        }
        float h = pad + titleH + pad * 0.6f + bodyH + pad + noteH + pad;
        cardRect = new Rect(Screen.width - EkranDuzeni.Margin - w, EkranDuzeni.CardTop, w, h);

        GUI.DrawTexture(cardRect, cardTex);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, accent, h), accentTex);
        float x = cardRect.x + accent + pad, y = cardRect.y + pad;
        GUI.Label(new Rect(x, y, inner, titleH), titleContent, titleStyle);
        y += titleH + pad * 0.6f;
        GUI.Label(new Rect(x, y, inner, bodyH), bodyContent, textStyle);
        y += bodyH + pad;
        GUI.Label(new Rect(x, y, inner, noteH), noteContent, noteStyle);
    }

    private static string Body(ParcaVerisi.Bilgi b)
    {
        var sb = new StringBuilder();
        sb.Append("Sistem: <b>").Append(b.Sistem).Append("</b>\n\n");
        sb.Append("<color=#8fdcff>İlgili arıza kodları</color>");
        if (b.Kodlar.Length == 0) sb.Append("\nBilgi tabanında bu parçayla ilgili kod yok.");
        foreach (var k in b.Kodlar) sb.Append("\n<b>").Append(k.kod).Append("</b> – ").Append(k.baslik);
        return sb.ToString();
    }

    private void EnsureStyles()
    {
        if (titleStyle != null && styleHeight == Screen.height) return;
        styleHeight = Screen.height;
        layoutFor = null;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 46, fontStyle = FontStyle.Bold, wordWrap = true };
        titleStyle.normal.textColor = Color.white;
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 62, wordWrap = true, richText = true };
        textStyle.normal.textColor = new Color(0.86f, 0.91f, 1f);
        noteStyle = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 76, fontStyle = FontStyle.Italic, wordWrap = true };
        noteStyle.normal.textColor = new Color(0.6f, 0.67f, 0.78f);
        if (cardTex == null) cardTex = Solid(new Color(0.03f, 0.06f, 0.12f, 0.88f));
        if (accentTex == null) accentTex = Solid(new Color(0.45f, 0.9f, 1f, 1f));
    }

    /// <summary>
    /// Unity 6'da IMGUI yazıları TextCore ile çiziliyor: bir harf ilk kullanıldığında dokuya işleniyor (Redmi'de ilk
    /// kartın düzeni bu yüzden ~80 ms sürüp kareyi takıltıyordu). Kartta geçebilecek bütün karakterler (parça adları,
    /// sistemler, kod başlıkları, sabit metinler) açılışta kartın stilleriyle bir kez ölçülür; sonra kart ~1 ms.
    /// </summary>
    private void WarmFont()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var chars = new HashSet<char>(Note + "Sistem: İlgili arıza kodları Bilgi tabanında bu parçayla ilgili kod yok. – 0123456789");
        foreach (var b in ParcaVerisi.All)
        {
            chars.UnionWith(b.Ad);
            chars.UnionWith(b.Sistem);
            foreach (var k in b.Kodlar)
            {
                chars.UnionWith(k.kod);
                chars.UnionWith(k.baslik);
            }
        }
        chars.Remove('<'); // zengin metin etiketi sanılmasın
        var text = new string(chars.ToArray());
        titleStyle.CalcHeight(new GUIContent(text), 4096f);
        textStyle.CalcHeight(new GUIContent(text + "\n<b>" + text + "</b>"), 4096f);
        noteStyle.CalcHeight(new GUIContent(text), 4096f);
        Debug.Log($"[Secim] yazı ısıtma: {text.Length} karakter, {sw.Elapsed.TotalMilliseconds:F0} ms");
    }

    public static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
