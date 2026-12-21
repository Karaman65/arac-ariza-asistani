using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Unity projesini Android uygulamasına gömülecek kütüphane (unityLibrary) olarak dışa aktarır.
///
/// Komut satırından:
///   Unity.exe -batchmode -quit -projectPath unity/AracModel3D -executeMethod AndroidLibraryExport.Export
/// Çıktı: unity/export/unityLibrary  (git'e eklenmez; Android projesi settings.gradle.kts ile bağlar)
/// </summary>
public static class AndroidLibraryExport
{
    private const string ScenePath = "Assets/Scenes/Model.unity";
    private const string ExportDir = "../export";
    private const string ModelPath = "Assets/Models/arac_modeli.fbx";
    private const string MaterialDir = "Assets/Materials";

    /// <summary>
    /// FBX'teki gövde malzemeleri (3d/arac_modeli_olustur.py) → Unity'de "röntgen" karşılıkları (Shaders/Rontgen).
    /// Renk Blender'dakiyle aynı; alfa ortadaki saydamlık (kenarlar shader'da Fresnel ile parlar).
    /// Saydam olmasalar gövde motoru kapatır.
    /// </summary>
    private static readonly (string name, Color color, float rim)[] XrayBody =
    {
        ("kaporta_saydam", new Color(0.45f, 0.62f, 0.85f, 0.06f), 1.1f),
        ("cam_saydam", new Color(0.55f, 0.70f, 0.85f, 0.04f), 0.45f),
    };

    [MenuItem("Araç Arıza/Android kütüphanesi olarak dışa aktar")]
    public static void Export()
    {
        BuildModelScene();
        ConfigurePlayer();

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.exportAsGoogleAndroidProject = true;

        var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ExportDir));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });

        Debug.Log($"[AracModel3D] Dışa aktarma: {report.summary.result} -> {outDir}");
        if (report.summary.result == BuildResult.Succeeded) PatchForEmbedding(outDir);
        else if (Application.isBatchMode) EditorApplication.Exit(1);
    }

    /// <summary>Yalnızca son dışa aktarmayı yamalar (yeniden derlemeden).</summary>
    public static void PatchOnly()
    {
        PatchForEmbedding(Path.GetFullPath(Path.Combine(Application.dataPath, "..", ExportDir)));
    }

    /// <summary>
    /// Dışa aktarılan projeyi Android uygulamasına gömmeye hazırlar:
    ///  - UnityPlayerActivity ayrı süreçte (":Unity") çalışır. Unity kapanırken kendi sürecini
    ///    sonlandırdığı için aynı süreçte olsaydı ana uygulama (ve OBD bağlantısı) da kapanırdı.
    ///  - LAUNCHER kaldırılır: telefonda ikinci bir uygulama simgesi çıkmasın.
    ///  - appCategory="game" kaldırılır: ana uygulamaya oyun kategorisi geçmesin.
    ///  - unity.* ayarları unityLibrary/gradle.properties'e kopyalanır; makineye özel yollar
    ///    (NDK, SDK) kök projeye ve git'e girmesin.
    /// </summary>
    private static void PatchForEmbedding(string outDir)
    {
        const string ns = "http://schemas.android.com/apk/res/android";
        var lib = Path.Combine(outDir, "unityLibrary");
        var manifestPath = Path.Combine(lib, "src", "main", "AndroidManifest.xml");

        var doc = new XmlDocument();
        doc.Load(manifestPath);
        var nsm = new XmlNamespaceManager(doc.NameTable);
        nsm.AddNamespace("android", ns);

        var app = (XmlElement)doc.SelectSingleNode("/manifest/application");
        app.RemoveAttribute("appCategory", ns);

        var activity = (XmlElement)doc.SelectSingleNode(
            "/manifest/application/activity[@android:name='com.unity3d.player.UnityPlayerActivity']", nsm);
        activity.SetAttribute("process", ns, ":Unity");
        activity.SetAttribute("exported", ns, "false");
        foreach (XmlNode filter in activity.SelectNodes("intent-filter"))
        {
            activity.RemoveChild(filter);
        }
        doc.Save(manifestPath);

        var props = File.ReadAllLines(Path.Combine(outDir, "gradle.properties"))
            .Where(l => l.StartsWith("unity") || l.StartsWith("unityStreamingAssets"));
        File.WriteAllLines(Path.Combine(lib, "gradle.properties"),
            new[] { "# AndroidLibraryExport tarafından üretildi (makineye özel; git'e eklenmez)" }.Concat(props));

        Debug.Log("[AracModel3D] Gömme yamaları uygulandı: " + lib);
    }

    private static void ConfigurePlayer()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.companyName = "Karaman";
        PlayerSettings.productName = "AracModel3D";
        PlayerSettings.SetApplicationIdentifier(android, "com.karaman.arizaasistani.model3d");
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        // ARM64: gerçek telefonlar (ARCore da ister). X86_64: Android Studio sanal telefonu.
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
        // Klasik Activity: GameActivity'nin ek bağımlılıkları olmadan gömülür.
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
    }

    /// <summary>Model sahnesini koddan kurar (her dışa aktarmada yeniden; elle düzenlenmez).</summary>
    [MenuItem("Araç Arıza/Model sahnesini yeniden kur")]
    public static void BuildModelScene()
    {
        AssetDatabase.Refresh();
        ConfigureModelImport();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f);
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 100f;
        var orbit = cam.gameObject.AddComponent<OrbitCamera>();

        // Önden beyaz ana ışık, arkadan mavi kenar ışığı; yönlerini OrbitCamera kameraya göre ayarlar.
        // Gölgeler küçük parçaları karartıyor ve mobilde pahalı; kapalı.
        var key = Object.FindFirstObjectByType<Light>();
        key.name = "AnaIsik";
        key.shadows = LightShadows.None;
        key.color = new Color(1f, 0.96f, 0.9f);
        key.intensity = 1.0f;
        key.renderMode = LightRenderMode.ForcePixel;
        RenderSettings.sun = key; // röntgen shader'ının parlaması bu ışıktan

        var rim = new GameObject("KenarIsigi").AddComponent<Light>();
        rim.type = LightType.Directional;
        rim.shadows = LightShadows.None;
        rim.color = new Color(0.30f, 0.55f, 1f);
        rim.intensity = 1.4f;
        // Android "Medium" kalitede piksel ışığı sınırı 1; kenar ışığı piksel ışığına zorlanır (opak parçalar
        // için ek bir çizim geçişi demek, FPS'i ölçülerek seçildi).
        rim.renderMode = LightRenderMode.ForcePixel;
        orbit.keyLight = key;
        orbit.rimLight = rim;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.56f);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "AracModeli"; // UnitySendMessage hedefi bu ad
        var highlighter = model.AddComponent<PartHighlighter>();
        highlighter.orbitCamera = orbit;
        highlighter.overlayMaterial = OverlayMaterial();
        var glow = cam.gameObject.AddComponent<VurguIsimasi>();
        glow.material = Mat("vurgu_isima", "AracModel3D/Isima");
        highlighter.glow = glow;

        // Torpido sacı (motor bölmesi ile kabin arası) şasiyle aynı opak malzemeyi kullanıyor; kabinden bakınca
        // motoru kapatmasın diye Blender önizlemesindeki gibi o da röntgen malzemesiyle çizilir.
        var torpido = model.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "torpido_saci");
        if (torpido != null) torpido.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/kaporta_saydam.mat");

        // Patlatılmış görünüm: parçaların "patlatma" vektörü FBX'ten (ParcaOzellikleri) gelir.
        var explode = model.AddComponent<PatlatilmisGorunum>();
        explode.orbitCamera = orbit;
        explode.ghostMaterial = GhostMaterial();
        var body = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "govde");
        explode.bodyRenderers = body.GetComponentsInChildren<Renderer>(true);
        highlighter.explode = explode;
        Debug.Log($"[AracModel3D] Patlatma: {model.GetComponentsInChildren<Patlatma>(true).Length} parça, " +
                  $"gövde {explode.bodyRenderers.Length} Renderer");

        BuildStage(model, cam, explode);
        CheckPartIds(model);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("[AracModel3D] Model sahnesi kuruldu: " + ScenePath);
    }

    /// <summary>
    /// Arka plan (lacivert-siyah gradyan), ızgaralı zemin ve sahte yumuşak gölgeler. Zemin yüksekliği, aracın
    /// yönü ve teker konumları modelden ölçülür (teker_on_sol, teker_on_sag, teker_arka_sol, teker_arka_sag);
    /// model değişse de sahne yeniden kurulunca yerine oturur. Zemin ve gölgeler AracModeli'nin dışında durur:
    /// vurgu ve kamera çerçevelemesi onları görmez.
    /// </summary>
    private static void BuildStage(GameObject model, Camera cam, PatlatilmisGorunum explode)
    {
        RenderSettings.skybox = Mat("arka_plan", "AracModel3D/GradyanArkaPlan");
        cam.clearFlags = CameraClearFlags.Skybox;

        var transforms = model.GetComponentsInChildren<Transform>(true);
        Bounds Of(string name) => BoundsOf(transforms.First(t => t.name == name).GetComponentsInChildren<Renderer>(true));
        var wheels = new[] { "teker_on_sol", "teker_on_sag", "teker_arka_sol", "teker_arka_sag" }
            .Select(n => (name: n, b: Of(n))).ToArray();

        float groundY = wheels.Min(w => w.b.min.y);
        var forward = wheels[0].b.center + wheels[1].b.center - wheels[2].b.center - wheels[3].b.center;
        forward.y = 0f;
        forward.Normalize();
        var right = Vector3.Cross(Vector3.up, forward);
        // Blender ekseni (+X ileri, +Y sol) Unity'de nereye düştü: tekerlerden ölçülür, varsayılmaz.
        var left = wheels[0].b.center + wheels[2].b.center - wheels[1].b.center - wheels[3].b.center;
        left.y = 0f;
        explode.blenderX = forward;
        explode.blenderY = left.normalized;
        float yaw = Quaternion.LookRotation(forward).eulerAngles.y;
        // Açılışta araç sol ön çaprazdan görünsün: kamera aracın önüne bakar, 40° sola kaymış.
        cam.GetComponent<OrbitCamera>().yaw = Mathf.Repeat(yaw + 180f - 40f, 360f);
        float Along(Vector3 size, Vector3 axis) => Mathf.Abs(size.x * axis.x) + Mathf.Abs(size.z * axis.z);

        var body = Of("kaporta");
        var center = new Vector3(body.center.x, groundY, body.center.z);
        var stage = new GameObject("Sahne").transform;

        var floor = Mat("zemin", "AracModel3D/Zemin");
        floor.SetColor("_Color", new Color(0.08f, 0.11f, 0.18f, 0.55f));
        floor.SetColor("_PoolColor", new Color(0.17f, 0.24f, 0.38f, 1f));
        floor.SetColor("_LineColor", new Color(0.30f, 0.50f, 0.85f, 0.16f)); // hafif ızgara
        floor.SetFloat("_Cell", 0.5f);
        floor.SetFloat("_FadeStart", 1.5f);
        floor.SetFloat("_FadeEnd", 5f);
        floor.SetVector("_Center", center);
        Quad("Zemin", stage, center, yaw, new Vector2(16f, 16f), floor);

        // Gövdenin altına geniş ve soluk, tekerlerin altına küçük ve koyu gölge. Gövde gölgesi aracın
        // dışına taşar ki yukarıdan bakınca opak taban onu tamamen örtmesin.
        var shadows = new System.Collections.Generic.List<Renderer>();
        var bodyShadow = Mat("sahte_golge_govde", "AracModel3D/SahteGolge");
        bodyShadow.color = new Color(0f, 0f, 0.01f, 0.7f);
        bodyShadow.SetFloat("_Inner", 0.6f);
        shadows.Add(Quad("golge_govde", stage, center + Vector3.up * 0.002f, yaw,
            new Vector2(Along(body.size, right) * 1.3f, Along(body.size, forward) * 1.15f), bodyShadow));

        var wheelShadow = Mat("sahte_golge_teker", "AracModel3D/SahteGolge");
        wheelShadow.color = new Color(0f, 0f, 0.01f, 0.8f);
        wheelShadow.SetFloat("_Inner", 0.35f);
        foreach (var (name, b) in wheels)
        {
            var p = new Vector3(b.center.x, groundY + 0.004f, b.center.z);
            shadows.Add(Quad("golge_" + name, stage, p, yaw, new Vector2(Along(b.size, right) * 2.4f, b.size.y * 1.1f), wheelShadow));
        }
        explode.groundShadows = shadows.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log($"[AracModel3D] Zemin y={groundY:F3}, araç yönü {forward}");
    }

    /// <summary>Zemine yatırılmış dörtgen: yerel X = aracın sağı, yerel Y = aracın önü.</summary>
    private static Renderer Quad(string name, Transform parent, Vector3 position, float yaw, Vector2 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, yaw, 0f));
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    private static Material Mat(string name, string shader)
    {
        var path = $"{MaterialDir}/{name}.mat";
        var sh = Shader.Find(shader);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = sh;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Bounds BoundsOf(Renderer[] rs)
    {
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>
    /// Bilgi tabanındaki (app/src/main/assets/dtc_tr.json) her parcaId modelde Renderer'ı olan bir nesne mi?
    /// Eksik olan kodun 3D'de "Modelde bu parça yok" demesine yol açar; günlükte uyarı verir.
    /// </summary>
    private static void CheckPartIds(GameObject model)
    {
        var jsonPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../app/src/main/assets/dtc_tr.json"));
        if (!File.Exists(jsonPath))
        {
            Debug.LogWarning("[AracModel3D] dtc_tr.json bulunamadı: " + jsonPath);
            return;
        }
        var ids = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(jsonPath), "\"parcaId\"\\s*:\\s*\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value).Distinct().ToList();
        var names = model.GetComponentsInChildren<Transform>(true)
            .Where(t => t.GetComponentsInChildren<Renderer>(true).Length > 0)
            .Select(t => t.name).ToHashSet();
        var missing = ids.Where(id => !names.Contains(id)).ToList();
        foreach (var id in new[] { "katalizor", "buji_1" })
        {
            var t = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == id);
            Debug.Log($"[AracModel3D] {id}: {(t == null ? "YOK" : t.GetComponentsInChildren<Renderer>(true).Length + " Renderer")}");
        }
        if (missing.Count == 0) Debug.Log($"[AracModel3D] Bilgi tabanındaki {ids.Count} parcaId'nin hepsi modelde var.");
        else Debug.LogWarning($"[AracModel3D] Modelde olmayan parcaId: {string.Join(", ", missing)}");
    }

    /// <summary>İçe aktarma ayarları (3d/README.md): Scale Factor 1, Convert Units açık; gövde malzemeleri röntgen.</summary>
    private static void ConfigureModelImport()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.globalScale = 1f;
        importer.useFileScale = true; // "Convert Units"
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

        Directory.CreateDirectory(MaterialDir);
        var xray = Shader.Find("AracModel3D/Rontgen");
        foreach (var (name, color, rim) in XrayBody)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(xray);
                AssetDatabase.CreateAsset(mat, path);
            }
            // Eski (Standard/Fade) malzemeden kalan anahtar sözcük ve ayarlar temizlensin.
            mat.shader = xray;
            mat.shaderKeywords = new string[0];
            mat.renderQueue = -1; // shader'ın kuyruğu (Transparent)
            mat.color = color;
            mat.SetFloat("_RimStrength", rim);
            mat.SetFloat("_RimPower", 4.5f);
            EditorUtility.SetDirty(mat);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
        }
        AssetDatabase.SaveAssets();
        importer.SaveAndReimport();

        // İçe aktarma kancası (ParcaOzellikleri) yeni eklendiyse model henüz onunla aktarılmamış olabilir.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab.GetComponentsInChildren<Patlatma>(true).Length == 0)
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
    }

    /// <summary>Patlatılmış görünümde opak gövde parçalarının (şasi, koltuklar, tekerler) geçtiği röntgen malzemesi.</summary>
    private static Material GhostMaterial()
    {
        var mat = Mat("govde_hayalet", "AracModel3D/Rontgen");
        mat.shaderKeywords = new string[0];
        mat.renderQueue = -1;
        mat.color = new Color(0.45f, 0.62f, 0.85f, 0.10f);
        mat.SetFloat("_RimStrength", 0.9f);
        mat.SetFloat("_RimPower", 3.5f);
        return mat;
    }

    private static Material OverlayMaterial()
    {
        var path = $"{MaterialDir}/vurgu_ustte.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("AracModel3D/VurguUstte"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = new Color(1f, 0.15f, 0.1f, 0.45f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

}
