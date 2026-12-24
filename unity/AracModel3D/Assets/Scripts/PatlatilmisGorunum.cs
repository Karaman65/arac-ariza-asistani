using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Patlatılmış görünüm: parçalar FBX'teki "patlatma" vektörü yönünde yumuşakça ayrılır, tekrar basınca geri toplanır.
/// Blender önizlemesiyle (3d/onizleme_render.py, patlatilmis) aynı kurallar: vektör × 1,35, radyatör ve fan ayrıca
/// × 1,25; aşağı inen parçalar (karter, katalizör) zemine gömülmesin diye araç 0,42 m yükselir. Yalnızca en üstteki
/// parçalar hareket eder (sistem grubunun doğrudan altındakiler); alt ağları onlarla birlikte gider.
/// Gövde (şasi, koltuklar, tekerler) röntgen malzemesine geçip soluklaşır: aracın silüeti bağlam olarak kalır,
/// alttaki parçaları kapatmaz.
/// </summary>
public class PatlatilmisGorunum : MonoBehaviour
{
    [Header("Eksen (sahne kurulurken tekerlerden ölçülür)")]
    /// <summary>Blender +X (aracın önü) Unity dünyasında.</summary>
    public Vector3 blenderX = Vector3.left;
    /// <summary>Blender +Y (aracın solu) Unity dünyasında.</summary>
    public Vector3 blenderY = Vector3.back;

    [Header("Blender önizlemesiyle aynı")]
    public float scale = 1.35f;
    public string[] extraScaledParts = { "radyator", "fan" };
    public float extraScale = 1.25f;
    public float lift = 0.42f;

    public float seconds = 1.2f;
    /// <summary>Patlatılmış görünümde vurgulanan parçanın çevresinde gösterilecek en küçük alan (m).</summary>
    public float focusContext = 1.2f;

    [Header("Gövde ve zemin")]
    /// <summary>Patlatılmış görünümde opak gövde parçalarının geçtiği röntgen malzemesi.</summary>
    public Material ghostMaterial;
    [Range(0f, 1f)] public float bodyOpacity = 0.35f;
    /// <summary>"govde" grubundaki bütün Renderer'lar (kaporta ve camlar zaten röntgen).</summary>
    public Renderer[] bodyRenderers = new Renderer[0];
    /// <summary>Sahte gölgeler: araç yükselince soluklaşır.</summary>
    public Renderer[] groundShadows = new Renderer[0];
    [Range(0f, 1f)] public float shadowOpacity = 0.35f;

    public OrbitCamera orbitCamera;

    /// <summary>Patlatılmış görünüme gidiyor ya da orada mı (düğme yazısı buna göre).</summary>
    public bool Exploded => goal > 0.5f;

    /// <summary>Parçalar şu anda ayrılıyor ya da toplanıyor mu?</summary>
    public bool Moving => items != null && progress != goal;

    private class Item
    {
        public Transform t;
        public Vector3 baseLocal;
        public Vector3 offsetLocal;
        public Vector3 offsetWorld;
    }

    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private List<Item> items;
    private readonly Dictionary<Renderer, Item> itemOf = new Dictionary<Renderer, Item>();
    private Renderer[] itemRenderers;
    private Renderer[] allRenderers;
    private Vector3 rootBase;
    private Material[][] savedBody;
    private Color[] shadowColors;
    private MaterialPropertyBlock mpb;
    private float progress; // doğrusal 0..1; görünen değer bunun yumuşatılmışı
    private float goal;
    private bool ghosted;

    private void Init()
    {
        if (items != null) return;
        mpb = new MaterialPropertyBlock();
        rootBase = transform.localPosition;
        items = new List<Item>();
        foreach (var p in GetComponentsInChildren<Patlatma>(true))
        {
            var parent = p.transform.parent;
            if (parent != null && parent.GetComponentInParent<Patlatma>(true) != null) continue; // alt ağ
            var k = p.blender * scale;
            if (extraScaledParts.Contains(p.name)) k *= extraScale;
            var world = blenderX * k.x + blenderY * k.y + Vector3.up * k.z;
            var item = new Item
            {
                t = p.transform,
                baseLocal = p.transform.localPosition,
                offsetWorld = world,
                offsetLocal = parent != null ? parent.InverseTransformVector(world) : world,
            };
            items.Add(item);
            foreach (var r in p.GetComponentsInChildren<Renderer>(true)) itemOf[r] = item;
        }
        itemRenderers = itemOf.Keys.ToArray();
        allRenderers = GetComponentsInChildren<Renderer>(true);
        shadowColors = groundShadows.Select(r => r ? r.sharedMaterial.color : Color.clear).ToArray();
    }

    /// <summary>Ayır / topla. Kamera son duruma (ayrılmış parçalar ya da vurgulanan parça) birlikte geçer.</summary>
    public void Toggle(Renderer[] focus)
    {
        Init();
        goal = Exploded ? 0f : 1f;
        if (orbitCamera == null) return;
        bool hasFocus = focus != null && focus.Length > 0;
        if (Exploded && hasFocus)
        {
            // Bütün ayrılmış parçalar dikey ekranda çok küçük kalıyor: vurgulanan parçanın çevresini göster
            // (komşu parçalar da görünsün diye en az focusContext metrelik alan).
            var b = FinalBounds(focus);
            b.size = Vector3.Max(b.size, Vector3.one * focusContext);
            orbitCamera.FlyTo(b, true, seconds);
        }
        else if (Exploded) orbitCamera.FlyTo(FinalBounds(itemRenderers), true, seconds);
        else if (hasFocus) orbitCamera.FlyTo(FinalBounds(focus), false, seconds);
        else orbitCamera.FlyTo(FinalBounds(allRenderers), true, seconds);
    }

    /// <summary>Geçişsiz (Editor önizlemesi için).</summary>
    public void SetInstant(bool exploded)
    {
        Init();
        goal = progress = exploded ? 1f : 0f;
        Apply(goal);
    }

    void Update()
    {
        if (items == null || progress == goal) return;
        progress = Mathf.MoveTowards(progress, goal, Time.deltaTime / Mathf.Max(seconds, 0.01f));
        Apply(Smooth(progress));
    }

    private static float Smooth(float t) => t * t * t * (t * (6f * t - 15f) + 10f);

    private void Apply(float s)
    {
        transform.localPosition = rootBase + Vector3.up * (lift * s);
        foreach (var it in items) it.t.localPosition = it.baseLocal + it.offsetLocal * s;

        SetGhost(s > 0f);
        float body = Mathf.Lerp(1f, bodyOpacity, s);
        foreach (var r in bodyRenderers)
        {
            if (!r) continue;
            if (s <= 0f) { r.SetPropertyBlock(null); continue; }
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(OpacityId, body);
            r.SetPropertyBlock(mpb);
        }
        float shadow = Mathf.Lerp(1f, shadowOpacity, s);
        for (int i = 0; i < groundShadows.Length; i++)
        {
            var r = groundShadows[i];
            if (!r) continue;
            if (s <= 0f) { r.SetPropertyBlock(null); continue; }
            var c = shadowColors[i];
            c.a *= shadow;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }

    /// <summary>Opak gövde parçalarını röntgen malzemesine geçirir ya da eski malzemelerini geri verir.</summary>
    private void SetGhost(bool on)
    {
        if (on == ghosted || ghostMaterial == null) return;
        ghosted = on;
        if (on)
        {
            savedBody = new Material[bodyRenderers.Length][];
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (!r) continue;
                var mats = r.sharedMaterials;
                savedBody[i] = mats;
                if (mats.All(m => m != null && m.shader == ghostMaterial.shader)) continue; // kaporta, camlar
                r.sharedMaterials = Enumerable.Repeat(ghostMaterial, mats.Length).ToArray();
            }
        }
        else if (savedBody != null)
        {
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] && savedBody[i] != null) bodyRenderers[i].sharedMaterials = savedBody[i];
            }
        }
    }

    /// <summary>Verilen Renderer'ların geçiş bittiğindeki sınırları (kamera oraya gider).</summary>
    public Bounds FinalBounds(IEnumerable<Renderer> renderers)
    {
        Init();
        float ds = goal - Smooth(progress);
        Bounds? b = null;
        foreach (var r in renderers)
        {
            if (!r) continue;
            var move = (itemOf.TryGetValue(r, out var it) ? it.offsetWorld : Vector3.zero) + Vector3.up * lift;
            var rb = r.bounds;
            rb.center += move * ds;
            if (b == null) b = rb;
            else { var bb = b.Value; bb.Encapsulate(rb); b = bb; }
        }
        return b ?? new Bounds(transform.position, Vector3.one);
    }
}
