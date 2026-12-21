using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Model sahnesinin telefon oranında (9:20) ekran görüntülerini alır; görünüm ayarlarını telefona derlemeden
/// denemek için. Son kontrol yine telefonda yapılır (mobil GPU'da sonuç biraz farklı olabilir).
///
///   Unity.exe -batchmode -quit -projectPath unity/AracModel3D -executeMethod Onizleme.Render -onizleme &lt;klasör&gt;
/// Çıktı: genel.png, katalizor.png, buji_1.png, patlatilmis.png
/// </summary>
public static class Onizleme
{
    private static readonly (string file, string part, float yaw, bool exploded)[] Shots =
    {
        ("genel", null, 130f, false),
        ("katalizor", "katalizor", 150f, false),
        ("buji_1", "buji_1", 120f, false),
        ("patlatilmis", null, 130f, true),
    };

    public static void Render()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-onizleme");
        var outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.dataPath, "../Temp/onizleme");
        Directory.CreateDirectory(outDir);

        AndroidLibraryExport.BuildModelScene(); // sahne açık ve güncel kalır
        var cam = Camera.main;
        var orbit = cam.GetComponent<OrbitCamera>();
        var model = GameObject.Find("AracModeli");
        var all = model.GetComponentsInChildren<Renderer>();

        const int w = 540, h = 1200;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);

        var explode = model.GetComponent<PatlatilmisGorunum>();
        foreach (var (file, part, yaw, exploded) in Shots)
        {
            explode.SetInstant(exploded);
            orbit.yaw = yaw;
            orbit.Frame(BoundsOf(all), whole: true);
            if (part != null)
            {
                var t = model.GetComponentsInChildren<Transform>(true).First(x => x.name == part);
                orbit.Frame(BoundsOf(t.GetComponentsInChildren<Renderer>()), whole: false);
            }
            orbit.SnapNow();
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(outDir, file + ".png"), tex.EncodeToPNG());
        }
        explode.SetInstant(false);
        cam.targetTexture = null;
        Debug.Log("[AracModel3D] Önizleme: " + outDir);
    }

    private static Bounds BoundsOf(Renderer[] rs)
    {
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
