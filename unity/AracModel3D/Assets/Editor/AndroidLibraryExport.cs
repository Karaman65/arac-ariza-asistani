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
    /// FBX'teki gövde malzemeleri (3d/arac_modeli_olustur.py) → Unity'de saydam karşılıkları.
    /// Renk ve alfa Blender'daki değerlerle aynı; saydam olmasalar gövde motoru kapatır.
    /// </summary>
    private static readonly (string name, Color color)[] TransparentBody =
    {
        ("kaporta_saydam", new Color(0.45f, 0.62f, 0.85f, 0.22f)),
        ("cam_saydam", new Color(0.55f, 0.70f, 0.85f, 0.10f)),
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

        // Gölgeler küçük parçaları karartıyor ve mobilde pahalı; kapalı. Ortam ışığı biraz artırıldı.
        var light = Object.FindFirstObjectByType<Light>();
        light.shadows = LightShadows.None;
        light.intensity = 1.1f;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.62f);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "AracModeli"; // UnitySendMessage hedefi bu ad
        var highlighter = model.AddComponent<PartHighlighter>();
        highlighter.orbitCamera = orbit;
        highlighter.overlayMaterial = OverlayMaterial();

        CheckPartIds(model);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("[AracModel3D] Model sahnesi kuruldu: " + ScenePath);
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

    /// <summary>İçe aktarma ayarları (3d/README.md): Scale Factor 1, Convert Units açık; gövde malzemeleri saydam.</summary>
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
        foreach (var (name, color) in TransparentBody)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, path);
            }
            MakeTransparent(mat, color);
            EditorUtility.SetDirty(mat);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
        }
        AssetDatabase.SaveAssets();
        importer.SaveAndReimport();
    }

    /// <summary>Standard shader'ı "Fade" moduna alır (Inspector'daki Rendering Mode = Fade ile aynı ayarlar).</summary>
    private static void MakeTransparent(Material mat, Color color)
    {
        mat.shader = Shader.Find("Standard");
        mat.color = color;
        mat.SetFloat("_Mode", 2f);
        mat.SetFloat("_Glossiness", 0.8f);
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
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
