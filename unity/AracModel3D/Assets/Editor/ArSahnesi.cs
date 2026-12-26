using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

/// <summary>
/// AR sahnesini (Ar.unity) ve ARCore ayarlarını koddan kurar; AndroidLibraryExport.Export çağırır, elle düzenlenmez.
/// Model sahnesinden bütünüyle ayrıdır: vurgu ışıması (VurguIsimasi), dönen kamera ve oyun burada yoktur.
/// </summary>
public static class ArSahnesi
{
    public const string ScenePath = "Assets/Scenes/Ar.unity";
    private const string SettingsDir = "Assets/XR";

    /// <summary>
    /// ARCore açık ama uygulamayla birlikte başlamaz ("Initialize XR on Startup" kapalı; ArOturumu elle başlatır).
    /// AR ve derinlik isteğe bağlı: ARCore'suz telefona da kurulabilsin.
    /// </summary>
    public static void ConfigureXr()
    {
        Directory.CreateDirectory(SettingsDir);
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings))
        {
            settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings, SettingsDir + "/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
        }
        if (!settings.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
            settings.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
        var android = settings.SettingsForBuildTarget(BuildTargetGroup.Android);
        android.InitManagerOnStart = false;
        if (!XRPackageMetadataStore.AssignLoader(android.Manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android))
            Debug.LogError("[AracModel3D] ARCore yükleyicisi atanamadı");
        EditorUtility.SetDirty(android);
        EditorUtility.SetDirty(settings);

        var arcore = ARCoreSettings.currentSettings;
        if (arcore == null)
        {
            arcore = ScriptableObject.CreateInstance<ARCoreSettings>();
            AssetDatabase.CreateAsset(arcore, SettingsDir + "/ARCoreSettings.asset");
            ARCoreSettings.currentSettings = arcore;
        }
        arcore.requirement = ARCoreSettings.Requirement.Optional;
        arcore.depth = ARCoreSettings.Requirement.Optional;
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Araç Arıza/AR sahnesini yeniden kur")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Kapalı başlarlar: AR bileşenleri açılınca ARCore'u arar, onu ArAkisi başlatır.
        var session = new GameObject("ArOturumu");
        session.SetActive(false);
        var arSession = session.AddComponent<ARSession>();
        arSession.attemptUpdate = false; // kurulum / güncelleme Android tarafında yapılır (MainActivity)
        arSession.matchFrameRateRequested = false; // açıkken Unity'yi kameranın hızına (30 FPS) kilitler
        session.AddComponent<ARInputManager>(); // kameranın konumunu üretir (ArKamerasi okur)

        var origin = new GameObject("ArKoken");
        origin.SetActive(false);
        var offset = new GameObject("KameraOfseti");
        offset.transform.SetParent(origin.transform, false);
        var camera = new GameObject("ArKamera") { tag = "MainCamera" };
        camera.transform.SetParent(offset.transform, false);
        var cam = camera.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 30f;
        var cameraManager = camera.AddComponent<ARCameraManager>();
        camera.AddComponent<ARCameraBackground>();
        camera.AddComponent<ArKamerasi>();

        var xrOrigin = origin.AddComponent<XROrigin>();
        xrOrigin.Origin = origin;
        xrOrigin.CameraFloorOffsetObject = offset;
        xrOrigin.Camera = cam;
        xrOrigin.CameraYOffset = 0f; // konumun sıfırı telefonun AR açılırkenki yeri
        var planes = origin.AddComponent<ARPlaneManager>();
        planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
        var raycasts = origin.AddComponent<ARRaycastManager>();
        var anchors = origin.AddComponent<ARAnchorManager>();

        var blank = new GameObject("BosKamera").AddComponent<Camera>();
        blank.clearFlags = CameraClearFlags.SolidColor;
        blank.backgroundColor = Color.black;
        blank.cullingMask = 0;
        blank.depth = -10;

        var light = new GameObject("Isik").AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.None;
        light.transform.rotation = Quaternion.Euler(50f, 30f, 0f);

        var root = new GameObject("ArSahnesi");
        var flow = root.AddComponent<ArAkisi>();
        flow.session = session;
        flow.origin = origin;
        flow.blankCamera = blank;
        var test = root.AddComponent<ArTest>();
        test.cam = cam;
        test.cameraManager = cameraManager;
        test.planes = planes;

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "DenemeKupu";
        cube.transform.localScale = Vector3.one * 0.1f;
        cube.SetActive(false);
        var trial = root.AddComponent<ArDeneme>();
        trial.flow = flow;
        trial.raycasts = raycasts;
        trial.planes = planes;
        trial.anchors = anchors;
        trial.cube = cube.transform;

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[AracModel3D] AR sahnesi kuruldu: " + ScenePath);
    }
}
