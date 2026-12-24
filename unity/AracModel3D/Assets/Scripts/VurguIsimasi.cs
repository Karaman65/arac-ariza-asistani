using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Parçaların çevresine yumuşak ışıma (seçici bloom): arıza vurgulu parça kırmızı ve nabızlı, dokunarak seçilen
/// parça camgöbeği ve sabit; ikisi aynı anda çalışır (aynı dokunun R ve G kanalları, tek bulanıklaştırma zinciri).
/// Seçilen parçanın görünen yüzeyine ayrıca hafif bir ton eklenir (küçük parçalarda ışıma tek başına zor seçiliyor).
/// Yalnızca o parçalar ekranın 1/4 çözünürlüğündeki bir dokuya düz renkle çizilir, iki turda (yatay + dikey)
/// bulanıklaştırılır ve ekrana eklemeli karıştırılır. Tam ekran bloom'a göre ucuz: sahne ikinci kez çizilmez, büyük ara doku yok;
/// ek maliyet birkaç küçük çizim ve bir tam ekran karıştırma. Parça başka parçaların arkasında kalsa da
/// ışıma görünür (üstten çizilen vurgu katmanıyla aynı mantık).
/// </summary>
[RequireComponent(typeof(Camera))]
public class VurguIsimasi : MonoBehaviour
{
    /// <summary>AracModel3D/Isima shader'ını kullanan malzeme.</summary>
    public Material material;
    [Range(2, 8)] public int downsample = 4;
    public Color color = new Color(1f, 0.3f, 0.18f);
    public float intensity = 0.9f;
    /// <summary>Dokunarak seçilen parça: beyaza yakın camgöbeği, arıza kırmızısından ayrı ve daha hafif.</summary>
    public Color selectionColor = new Color(0.55f, 0.95f, 1f);
    public float selectionIntensity = 0.45f;
    /// <summary>Seçim tonu: parçanın ortasında ve kenarında (bakış açısına dik yüzeylerde) eklenen renk payı.</summary>
    public float selectionTint = 0.2f;
    public float selectionRim = 0.9f;
    /// <summary>Seçim maskesi ekranda bu kadar piksel dışa genişler: birkaç piksellik buji/sensörün hâlesi de görünsün.</summary>
    public float selectionGrowPixels = 5f;
    /// <summary>Bulanıklaştırma genişliği (düşük çözünürlüklü doku pikseli cinsinden çarpan).</summary>
    public float spread = 1.25f;

    private static readonly int MaskId = Shader.PropertyToID("_IsimaMaske");
    private static readonly int TempId = Shader.PropertyToID("_IsimaGecici");
    private static readonly int DirId = Shader.PropertyToID("_BlurDir");
    private static readonly int Color2Id = Shader.PropertyToID("_Color2");
    private static readonly int TintId = Shader.PropertyToID("_SecimTon");
    private static readonly int TintParamsId = Shader.PropertyToID("_TonAyar");
    private static readonly int GrowId = Shader.PropertyToID("_Genislet");
    private const CameraEvent When = CameraEvent.AfterEverything;
    /// <summary>Ton derinlik testi ister: saydamlardan sonra sahnenin derinlik tamponu hâlâ bağlı.</summary>
    private const CameraEvent TintWhen = CameraEvent.AfterForwardAlpha;

    private Camera cam;
    private CommandBuffer cb;
    private CommandBuffer tintCb;
    private Renderer[] targets;
    private Renderer[] selection;
    private bool warming;
    private Material warmOverlay;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        cb = new CommandBuffer { name = "Vurgu ışıması" };
        tintCb = new CommandBuffer { name = "Seçim tonu" };
        cam.AddCommandBuffer(When, cb);
        cam.AddCommandBuffer(TintWhen, tintCb);
        Rebuild();
    }

    void OnDisable()
    {
        if (cb == null) return;
        cam.RemoveCommandBuffer(When, cb);
        cam.RemoveCommandBuffer(TintWhen, tintCb);
        cb.Release();
        tintCb.Release();
        cb = null;
        tintCb = null;
    }

    /// <summary>Arıza vurgulu parçanın Renderer'ları (kırmızı); null ya da boş → kapalı.</summary>
    public void SetTargets(Renderer[] renderers)
    {
        targets = renderers;
        Rebuild();
    }

    /// <summary>Dokunarak seçilen parçanın Renderer'ları (camgöbeği); null ya da boş → kapalı.</summary>
    public void SetSelection(Renderer[] renderers)
    {
        warming = false;
        selection = renderers;
        Rebuild();
    }

    /// <summary>
    /// İlk seçimdeki takılmayı (Redmi'de ~0,15 s: seçim geçişlerinin GPU programları ilk kullanımda hazırlanıyor)
    /// açılışa taşır: verilen Renderer'lar iki kare boyunca seçim yolundan (maske, bulanıklaştırma, ton) sıfır renkle
    /// çizilir; ekranda bir şey değişmez. Bütün seçilebilir parçalar verilirse her köşe düzeni de kapsanır.
    /// Seçim günlüğü: Debug.Log "[Secim] ısıtma ..." (kaç Renderer, ne zaman).
    /// <paramref name="overlay"/> verilirse (oyun: kırmızı vurgu açılışta değil, ilk cevapta çıkar) arıza maskesi ve
    /// üstten görünen vurgu katmanı da aynı karelerde saydam çizilip hazırlanır.
    /// </summary>
    public IEnumerator Warmup(Renderer[] renderers, Material overlay = null)
    {
        if (renderers == null || renderers.Length == 0 || selection != null) yield break;
        warming = true;
        selection = renderers;
        if (overlay != null) warmOverlay = new Material(overlay) { color = Color.clear };
        Rebuild();
        Debug.Log($"[Secim] ısıtma: {renderers.Length} Renderer, açılıştan {Time.realtimeSinceStartup:F1} s sonra");
        yield return null;
        float d1 = Time.unscaledDeltaTime;
        yield return null;
        Debug.Log($"[Secim] ısıtma kareleri {d1 * 1000f:F0} / {Time.unscaledDeltaTime * 1000f:F0} ms");
        if (warming) // değilse bu arada gerçek bir seçim yapıldı
        {
            warming = false;
            selection = null;
            Rebuild();
        }
        if (warmOverlay != null) Destroy(warmOverlay);
        warmOverlay = null;
    }

    private void Rebuild()
    {
        if (cb == null) return;
        cb.Clear();
        tintCb.Clear();
        bool hasTargets = targets != null && targets.Length > 0;
        bool hasSelection = selection != null && selection.Length > 0;
        if (!(hasTargets || hasSelection) || material == null) return;

        bool warmFault = warming && warmOverlay != null;
        material.color = warmFault ? Color.clear : color * intensity;
        material.SetColor(Color2Id, warming ? Color.clear : selectionColor * selectionIntensity);
        material.SetColor(TintId, warming ? Color.clear : selectionColor);
        material.SetVector(TintParamsId, new Vector4(selectionTint, selectionRim, 0f, 0f));
        material.SetVector(GrowId, new Vector4(2f * selectionGrowPixels / Mathf.Max(1, cam.pixelWidth),
            2f * selectionGrowPixels / Mathf.Max(1, cam.pixelHeight), 0f, 0f));
        if (hasSelection) Draw(tintCb, selection, 4);  // kamera hedefine, sahne derinliğiyle
        if (warmFault) Draw(tintCb, selection, 0, warmOverlay);
        var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RG16)
            ? RenderTextureFormat.RG16 : RenderTextureFormat.ARGB32;
        // Negatif boyut: kamera çözünürlüğünün 1/downsample'ı (ekran boyutu değişse de doğru kalır).
        cb.GetTemporaryRT(MaskId, -downsample, -downsample, 0, FilterMode.Bilinear, format);
        cb.GetTemporaryRT(TempId, -downsample, -downsample, 0, FilterMode.Bilinear, format);

        cb.SetRenderTarget(MaskId);
        cb.ClearRenderTarget(false, true, Color.clear);
        if (hasTargets) Draw(cb, targets, 0);      // R kanalı
        else if (warmFault) Draw(cb, selection, 0);
        if (hasSelection) Draw(cb, selection, 3);  // G kanalı

        // İki tur, ikincisi iki kat geniş: kenarda sert halka yerine yumuşak bir hale.
        for (int k = 1; k <= 2; k++)
        {
            cb.SetGlobalVector(DirId, new Vector4(spread * k, 0f, 0f, 0f));
            cb.Blit(MaskId, TempId, material, 1);
            cb.SetGlobalVector(DirId, new Vector4(0f, spread * k, 0f, 0f));
            cb.Blit(TempId, MaskId, material, 1);
        }
        cb.Blit(MaskId, BuiltinRenderTextureType.CameraTarget, material, 2);

        cb.ReleaseTemporaryRT(MaskId);
        cb.ReleaseTemporaryRT(TempId);
    }

    private void Draw(CommandBuffer buffer, Renderer[] renderers, int pass, Material with = null)
    {
        if (with == null) with = material;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            int n = SubMeshCount(r);
            for (int i = 0; i < n; i++) buffer.DrawRenderer(r, with, i, pass);
        }
    }

    private static int SubMeshCount(Renderer r)
    {
        if (r is SkinnedMeshRenderer s) return s.sharedMesh ? s.sharedMesh.subMeshCount : 0;
        var f = r.GetComponent<MeshFilter>();
        return f && f.sharedMesh ? f.sharedMesh.subMeshCount : 0;
    }
}
