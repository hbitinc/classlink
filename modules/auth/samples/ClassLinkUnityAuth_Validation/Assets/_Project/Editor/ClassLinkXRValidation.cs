using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ClassLink.Unity.Auth.Editor;
using Unity.XR.Oculus;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

// Dedicated validation project tooling. Never shipped in the SDK or executed in consumer projects.
public static class ClassLinkXRValidation
{
    public enum Provider { OpenXR, Oculus }
    private const string GeneralPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
    private const string OculusKey = "Unity.XR.Oculus.Settings";

    public static void Configure(Provider provider)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Stop Play/build before changing the validation XR provider.");
        Directory.CreateDirectory("Assets/XR/Settings");
        Directory.CreateDirectory("Logs");
        AssetDatabase.Refresh();
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget store))
        {
            store = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(GeneralPath);
            if (store == null)
            {
                store = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(store, GeneralPath);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, store, true);
        }
        foreach (var target in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
        {
            if (!store.HasSettingsForBuildTarget(target)) store.CreateDefaultSettingsForBuildTarget(target);
            if (!store.HasManagerSettingsForBuildTarget(target)) store.CreateDefaultManagerSettingsForBuildTarget(target);
            var general = store.SettingsForBuildTarget(target);
            general.InitManagerOnStart = target == BuildTargetGroup.Android;
            // XRGeneralSettings owns startup/shutdown. Avoid a second lifecycle on this settings object.
            general.Manager.automaticLoading = false;
            general.Manager.automaticRunning = false;
            // Editor tests use a flat preview; Android initializes its provider before AuthScene starts.
            if (!general.Manager.TrySetLoaders(new List<XRLoader>())) throw new InvalidOperationException("Cannot clear XR loaders.");
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
        }
        var manager = store.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
        var loader = provider == Provider.OpenXR ? typeof(OpenXRLoader) : typeof(OculusLoader);
        if (!XRPackageMetadataStore.AssignLoader(manager, loader.FullName, BuildTargetGroup.Android))
            throw new InvalidOperationException("Cannot assign " + loader.FullName);
        EditorUtility.SetDirty(store);

        ConfigureOpenXR();
        ConfigureOculus();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        var mobilePipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        if (mobilePipeline == null) throw new InvalidOperationException("Validation mobile URP asset is missing.");
        mobilePipeline.msaaSampleCount = 4;
        mobilePipeline.renderScale = 1;
        mobilePipeline.supportsHDR = false;
        EditorUtility.SetDirty(mobilePipeline);
        AssetDatabase.SaveAssets();
        AuthSetup.Repair();
        Debug.Log("ClassLink validation: Android XR provider set to " + provider + ".");
    }

    private static void ConfigureOpenXR()
    {
        // Public helper also creates/registers the package settings and discovers serialized feature assets.
        FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        if (settings == null) throw new InvalidOperationException("OpenXR settings could not be created.");
        settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
        settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
        Enable<OculusTouchControllerProfile>(settings);
        Enable<HandInteractionProfile>(settings);
        Enable<MetaQuestTouchProControllerProfile>(settings);
        Enable<MetaQuestTouchPlusControllerProfile>(settings);
        var quest = Enable<MetaQuestFeature>(settings);
        quest.ForceRemoveInternetPermission = false;
        quest.AddTargetDevice("quest2", "Quest 2", true);
        quest.AddTargetDevice("cambria", "Quest Pro", true);
        quest.AddTargetDevice("eureka", "Quest 3", true);
        quest.AddTargetDevice("quest3s", "Quest 3S", true);
        // AddTargetDevice preserves existing flags. Explicitly enable the supported validation devices.
        var serialized = new SerializedObject(quest);
        var devices = serialized.FindProperty("targetDevices");
        if (devices == null) throw new InvalidOperationException("Pinned OpenXR target-device schema changed.");
        for (var i = 0; i < devices.arraySize; i++)
        {
            var device = devices.GetArrayElementAtIndex(i);
            var name = device.FindPropertyRelative("manifestName").stringValue;
            device.FindPropertyRelative("enabled").boolValue = name == "quest2" || name == "cambria" || name == "eureka" || name == "quest3s";
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(quest);
        EditorUtility.SetDirty(settings);
    }

    private static T Enable<T>(OpenXRSettings settings) where T : OpenXRFeature
    {
        var feature = settings.GetFeature<T>();
        if (feature == null) throw new InvalidOperationException("OpenXR feature missing: " + typeof(T).FullName);
        feature.enabled = true;
        EditorUtility.SetDirty(feature);
        return feature;
    }

    private static void ConfigureOculus()
    {
        if (!EditorBuildSettings.TryGetConfigObject(OculusKey, out OculusSettings settings))
        {
            const string path = "Assets/XR/Settings/Oculus Settings.asset";
            settings = AssetDatabase.LoadAssetAtPath<OculusSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<OculusSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            EditorBuildSettings.AddConfigObject(OculusKey, settings, true);
        }
        settings.m_StereoRenderingModeAndroid = OculusSettings.StereoRenderingModeAndroid.Multiview;
        settings.TargetQuest2 = settings.TargetQuestPro = settings.TargetQuest3 = settings.TargetQuest3S = true;
        EditorUtility.SetDirty(settings);
    }

    public static void Validate(Provider provider)
    {
        var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        var expected = provider == Provider.OpenXR ? typeof(OpenXRLoader) : typeof(OculusLoader);
        if (general == null || !general.InitManagerOnStart || general.Manager == null ||
            general.Manager.activeLoaders.Count != 1 || general.Manager.activeLoaders[0].GetType() != expected)
            throw new InvalidOperationException("Expected exactly one Android XR loader with initialization on startup: " + provider);
        var issues = new List<OpenXRFeature.ValidationRule>();
        if (provider == Provider.OpenXR)
        {
            if (OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android)
                .GetFeature<HandInteractionProfile>()?.enabled != true)
                throw new InvalidOperationException("Validation requires the Android Hand Interaction Profile.");
            OpenXRProjectValidation.GetCurrentValidationIssues(issues, BuildTargetGroup.Android);
        }
        var errors = issues.Where(issue => issue.error).Select(issue => issue.message).ToArray();
        File.WriteAllLines("Logs/ClassLinkXRValidation-" + provider + ".txt",
            new[] { "Loader: " + expected.FullName, "Initialize XR on Startup: true", "Errors: " + errors.Length }
                .Concat(issues.Select(issue => (issue.error ? "ERROR: " : "NOTE: ") + issue.message)));
        if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors));
        AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath);
    }

    public static void ValidateBoth()
    {
        try
        {
            foreach (var provider in new[] { Provider.Oculus, Provider.OpenXR }) { Configure(provider); Validate(provider); }
        }
        finally { Configure(Provider.OpenXR); }
        Debug.Log("ClassLink validation: Oculus and OpenXR settings passed; OpenXR is active.");
    }

    public static void BuildBoth() => BuildVariants(false);
    public static void BuildDemoBoth() => BuildVariants(true);

    public static string AuthPackageVersion =>
        UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(AuthSetup).Assembly)?.version
        ?? throw new InvalidOperationException("Cannot determine the installed ClassLink Auth package version.");

    public static string ApkPath(string variant)
    {
        var development = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android)
            .Split(';').Any(value => value.Trim() == "BACKEND_DEV");
        return "Builds/classlink-auth-validation-" + variant.ToLowerInvariant() + "-" +
            (development ? "dev" : "live") + "-v" + AuthPackageVersion.ToLowerInvariant() + ".apk";
    }

    private static void BuildVariants(bool demo)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new InvalidOperationException("Switch the validation project to Android before building XR variants.");
        Directory.CreateDirectory("Builds");
        var previousBundle = EditorUserBuildSettings.buildAppBundle;
        var previousId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        var previousName = PlayerSettings.productName;
        var previousVersion = PlayerSettings.bundleVersion;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.bundleVersion = AuthPackageVersion;
            if (demo)
            {
                ValidationDemoBuild.EnsureBackend();
                SessionState.SetBool(ValidationDemoBuild.BuildFlag, true);
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.withugames.classlink.auth.validation.demo");
                PlayerSettings.productName = "ClassLink Auth Validation DEMO";
            }
            foreach (var provider in new[] { Provider.Oculus, Provider.OpenXR })
            {
                Configure(provider);
                Validate(provider);
                var apkPath = ApkPath(provider + (demo ? "-demo" : ""));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = AuthSetup.EffectiveScenes(), target = BuildTarget.Android,
                    locationPathName = apkPath,
                    options = demo ? BuildOptions.Development : BuildOptions.None,
                    extraScriptingDefines = demo ? new[] { "CLASSLINK_AUTH_VALIDATION_DEMO" } : Array.Empty<string>()
                });
                File.WriteAllText("Logs/" + Path.GetFileNameWithoutExtension(apkPath) + ".txt",
                    report.summary.result + "\n" + report.summary.totalSize + " bytes\n" + report.SummarizeErrors());
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException(provider + " APK build failed.");
            }
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundle;
            SessionState.SetBool(ValidationDemoBuild.BuildFlag, false);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, previousId);
            PlayerSettings.productName = previousName;
            PlayerSettings.bundleVersion = previousVersion;
            AssetDatabase.SaveAssets();
            Configure(Provider.OpenXR);
        }
    }
}

// Both validation APKs opt into Quest hands. Consumer manifests belong to the host app.
public sealed class ValidationHandManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 1000;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        if (!general.Manager.activeLoaders.Any(loader => loader is OpenXRLoader || loader is OculusLoader)) return;
        var file = Path.Combine(path, "src/main/AndroidManifest.xml");
        var manifest = XDocument.Load(file);
        XNamespace android = "http://schemas.android.com/apk/res/android";
        void Add(string element, string name, bool optional = false)
        {
            if (manifest.Root.Elements(element).Any(node => (string)node.Attribute(android + "name") == name)) return;
            var node = new XElement(element, new XAttribute(android + "name", name));
            if (optional) node.SetAttributeValue(android + "required", "false");
            manifest.Root.AddFirst(node);
        }
        Add("uses-permission", "com.oculus.permission.HAND_TRACKING");
        Add("uses-feature", "oculus.software.handtracking", true);
        manifest.Save(file);
    }
}
