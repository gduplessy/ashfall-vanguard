using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Batch entry points:
///   Unity -batchmode -quit -projectPath unity -executeMethod BuildTool.Setup
///   Unity -batchmode -quit -projectPath unity -executeMethod BuildTool.BuildAndroid
/// </summary>
public static class BuildTool
{
    const string ScenePath = "Assets/Game/Scenes/Main.unity";
    const string ApkPath = "../Builds/AshfallVanguard.apk";
    const string AabPath = "../Builds/AshfallVanguard.aab";

    [MenuItem("Ashfall/Setup Project")]
    public static void Setup()
    {
        ImportTmpEssentials();
        CreateMaterials();
        CreateScene();
        ConfigurePlayer();
        ConfigureUrp();
        AssetDatabase.SaveAssets();
        Debug.Log("[Ashfall] Setup complete");
    }

    [MenuItem("Ashfall/Build Android APK")]
    public static void BuildAndroid()
    {
        ConfigurePlayer();
        ConfigureUrp();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.Android.minifyRelease = false;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ApkPath)));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        var s = report.summary;
        Debug.Log($"[Ashfall] Build {s.result}: {s.outputPath} {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime}");
        if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
    }

    /// <summary>Windows player used only by the gauntlet capture harness (tools/gauntlet). Run with -shots &lt;dir&gt;.</summary>
    [MenuItem("Ashfall/Build Shots Player (Windows)")]
    public static void BuildShots()
    {
        ConfigurePlayer();
        ConfigureUrp();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 540;
        PlayerSettings.defaultScreenHeight = 1206;   // Pixel 11 Pro aspect (1280x2856), captured at 2x
        PlayerSettings.resizableWindow = false;
        PlayerSettings.runInBackground = true;
        const string exe = "../Builds/shots/AshfallShots.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(exe)));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var s = report.summary;
        Debug.Log($"[Ashfall] Shots build {s.result}: {s.outputPath}, {s.totalErrors} errors, {s.totalTime}");
        if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
    }

    [MenuItem("Ashfall/Build Android Release AAB")]
    public static void BuildAndroidRelease()
    {
        string ksPath = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
        string ksPass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
        string aliasName = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_NAME");
        string aliasPass = Environment.GetEnvironmentVariable("ANDROID_KEYALIAS_PASS");
        if (string.IsNullOrWhiteSpace(ksPath) || string.IsNullOrWhiteSpace(ksPass) ||
            string.IsNullOrWhiteSpace(aliasName) || string.IsNullOrWhiteSpace(aliasPass) ||
            !File.Exists(ksPath))
        {
            Debug.LogError("[Ashfall] Missing release signing env vars (ANDROID_KEYSTORE_PATH, ANDROID_KEYSTORE_PASS, ANDROID_KEYALIAS_NAME, ANDROID_KEYALIAS_PASS) or keystore file not found.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        ConfigurePlayer();
        ConfigureUrp();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        BuildResult result = BuildResult.Failed;
        try
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ksPath;
            PlayerSettings.Android.keystorePass = ksPass;
            PlayerSettings.Android.keyaliasName = aliasName;
            PlayerSettings.Android.keyaliasPass = aliasPass;
            PlayerSettings.Android.minifyRelease = true;
            EditorUserBuildSettings.buildAppBundle = true;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(AabPath)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = AabPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            var s = report.summary;
            result = s.result;
            Debug.Log($"[Ashfall] Release AAB {s.result}: {s.outputPath} {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime}");
        }
        finally
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            PlayerSettings.Android.useCustomKeystore = false;
        }
        if (Application.isBatchMode) EditorApplication.Exit(result == BuildResult.Succeeded ? 0 : 1);
    }

    static void ApplyVersioning()
    {
        string versionFile = Path.GetFullPath("../VERSION");
        string ver = File.Exists(versionFile) ? File.ReadAllText(versionFile).Trim() : "0.1.0";
        if (string.IsNullOrEmpty(ver)) ver = "0.1.0";
        PlayerSettings.bundleVersion = ver;
        string vcRaw = Environment.GetEnvironmentVariable("ANDROID_VERSION_CODE");
        if (!string.IsNullOrWhiteSpace(vcRaw) && int.TryParse(vcRaw.Trim(), out int vc) && vc > 0)
            PlayerSettings.Android.bundleVersionCode = vc;
    }

    static void ImportTmpEssentials()
    {
        if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return;
        var pkg = Directory.GetFiles(Path.GetFullPath("Packages/com.unity.ugui"), "TMP Essential Resources.unitypackage", SearchOption.AllDirectories).FirstOrDefault();
        if (pkg == null) { Debug.LogWarning("[Ashfall] TMP essentials package not found"); return; }
        AssetDatabase.ImportPackage(pkg, false);
        AssetDatabase.Refresh();
    }

    static void CreateMaterials()
    {
        const string dir = "Assets/Game/Resources/Materials";
        Directory.CreateDirectory(dir);
        void Mat(string name, string shader, float? intensity = null)
        {
            string path = $"{dir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError($"[Ashfall] Shader not found: {shader}"); return; }
            var m = new Material(sh);
            if (intensity.HasValue) m.SetFloat("_Intensity", intensity.Value);
            AssetDatabase.CreateAsset(m, path);
        }
        Mat("Additive", "Ashfall/AdditiveGlow", 3f);
        Mat("Unlit", "Universal Render Pipeline/2D/Sprite-Unlit-Default");
    }

    static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Boot").AddComponent<Ashfall.GameBoot>();
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static void ConfigurePlayer()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.companyName = "punchdev";
        PlayerSettings.productName = "Ashfall Vanguard";
        PlayerSettings.SetApplicationIdentifier(android, "com.punchdev.vanguard");
        ApplyVersioning();
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
        PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
        PlayerSettings.SetIl2CppCodeGeneration(android, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.usePlayerLog = false;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)31;
        PlayerSettings.Android.optimizedFramePacing = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.gpuSkinning = true;

        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Icons/app_icon.png");
        if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        // Use the top quality level everywhere.
        int top = QualitySettings.names.Length - 1;
        QualitySettings.SetQualityLevel(top, true);
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
    }

    static void ConfigureUrp()
    {
        var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset
                  ?? AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
        if (urp == null) { Debug.LogError("[Ashfall] No URP asset found"); return; }
        GraphicsSettings.defaultRenderPipeline = urp;
        urp.supportsHDR = true;
        urp.colorGradingMode = ColorGradingMode.LowDynamicRange; // HDR grading LUT misrenders on some mobile GPUs
        urp.renderScale = 1f;
        urp.msaaSampleCount = 1;
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
        }
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        EditorUtility.SetDirty(urp);
    }

    [MenuItem("Ashfall/Reimport Art")]
    public static void ReimportArt()
    {
        AssetDatabase.ImportAsset("Assets/Game/Resources/Art", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        AssetDatabase.SaveAssets();
        Debug.Log("[Ashfall] Reimported Assets/Game/Resources/Art");
    }
}
