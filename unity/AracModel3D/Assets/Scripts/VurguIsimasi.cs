using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Vurgulanan parçanın çevresine yumuşak ışıma (seçici bloom). Yalnızca o parça ekranın 1/4
/// çözünürlüğündeki bir dokuya düz renkle çizilir, iki turda (yatay + dikey) bulanıklaştırılır ve ekrana
/// eklemeli karıştırılır. Tam ekran bloom'a göre ucuz: sahne ikinci kez çizilmez, büyük ara doku yok;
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
    /// <summary>Bulanıklaştırma genişliği (düşük çözünürlüklü doku pikseli cinsinden çarpan).</summary>
    public float spread = 1.25f;

    private static readonly int MaskId = Shader.PropertyToID("_IsimaMaske");
    private static readonly int TempId = Shader.PropertyToID("_IsimaGecici");
    private static readonly int DirId = Shader.PropertyToID("_BlurDir");
    private const CameraEvent When = CameraEvent.AfterEverything;

    private Camera cam;
    private CommandBuffer cb;
    private Renderer[] targets;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        cb = new CommandBuffer { name = "Vurgu ışıması" };
        cam.AddCommandBuffer(When, cb);
        Rebuild();
    }

    void OnDisable()
    {
        if (cb == null) return;
        cam.RemoveCommandBuffer(When, cb);
        cb.Release();
        cb = null;
    }

    /// <summary>Işıyacak parçanın Renderer'ları; null ya da boş → ışıma kapalı.</summary>
    public void SetTargets(Renderer[] renderers)
    {
        targets = renderers;
        Rebuild();
    }

    private void Rebuild()
    {
        if (cb == null) return;
        cb.Clear();
        if (targets == null || targets.Length == 0 || material == null) return;

        material.color = color * intensity;
        var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
            ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
        // Negatif boyut: kamera çözünürlüğünün 1/downsample'ı (ekran boyutu değişse de doğru kalır).
        cb.GetTemporaryRT(MaskId, -downsample, -downsample, 0, FilterMode.Bilinear, format);
        cb.GetTemporaryRT(TempId, -downsample, -downsample, 0, FilterMode.Bilinear, format);

        cb.SetRenderTarget(MaskId);
        cb.ClearRenderTarget(false, true, Color.clear);
        foreach (var r in targets)
        {
            if (r == null) continue;
            int n = SubMeshCount(r);
            for (int i = 0; i < n; i++) cb.DrawRenderer(r, material, i, 0);
        }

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

    private static int SubMeshCount(Renderer r)
    {
        if (r is SkinnedMeshRenderer s) return s.sharedMesh ? s.sharedMesh.subMeshCount : 0;
        var f = r.GetComponent<MeshFilter>();
        return f && f.sharedMesh ? f.sharedMesh.subMeshCount : 0;
    }
}
