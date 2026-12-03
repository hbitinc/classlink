using System;
using System.IO;
using ClassLink.Unity.Auth.Editor;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Reusable local validation entry point; never included in the player.
[InitializeOnLoad]
public static class ClassLinkValidation
{
    private const string Request = "Library/ClassLinkAuthValidation.request";
    private const string Running = "ClassLink.Validation.TestsRunning";
    private static double nextPoll;
    static ClassLinkValidation()
    {
        TestRunnerApi.RegisterTestCallback(new Results()); // Register again after Enter/ExitPlayMode domain reloads.
        EditorApplication.delayCall += AutoRun;
        EditorApplication.update += Poll;
    }
    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1;
        AutoRun();
    }
    private static void AutoRun()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode ||
            BuildPipeline.isBuildingPlayer || SessionState.GetBool(Running, false)) return;
        if (!File.Exists(Request)) return;
        var action = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        if (action == "ui") { AuthUIAuthoring.Build(); Run(); }
        else if (action == "capture-ui") AuthUIAuthoring.CaptureAllScreens();
        else if (action == "packages") UnityEditor.PackageManager.Client.Resolve();
        else if (action == "backend-dev") ConfigureDevelopmentBackend();
        else if (action == "backend-live") ConfigureLiveBackend();
        else if (action == "android") BuildAndroid();
        else if (action == "xr-setup") ClassLinkXRValidation.ValidateBoth();
        else if (action == "xr-openxr") ClassLinkXRValidation.Configure(ClassLinkXRValidation.Provider.OpenXR);
        else if (action == "xr-oculus") ClassLinkXRValidation.Configure(ClassLinkXRValidation.Provider.Oculus);
        else if (action == "android-xr") ClassLinkXRValidation.BuildBoth();
        else if (action == "vr-setup") { AuthUIAuthoring.Build(); ValidationSceneAuthoring.Build(); ValidationDemoBuild.EnsureBackend(); Run(); }
        else if (action == "demo-build") ClassLinkXRValidation.BuildDemoBoth();
        else if (action.StartsWith("test:")) RunFiltered(action.Substring(5));
        else Run();
    }

    public static void Run() => RunFiltered(null);
    private static void ConfigureLiveBackend()
    {
        foreach (var target in new[] { UnityEditor.Build.NamedBuildTarget.Android, UnityEditor.Build.NamedBuildTarget.Standalone })
        {
            var defines = PlayerSettings.GetScriptingDefineSymbols(target);
            var remaining = Array.FindAll(defines.Split(';'), value => !string.IsNullOrWhiteSpace(value) && value != "BACKEND_DEV");
            var updated = string.Join(";",remaining);
            if (defines != updated) PlayerSettings.SetScriptingDefineSymbols(target,updated);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        // Configuration only: never probe the live server or enter Play automatically.
    }
    private static void ConfigureDevelopmentBackend()
    {
        foreach (var target in new[] { UnityEditor.Build.NamedBuildTarget.Android, UnityEditor.Build.NamedBuildTarget.Standalone })
        {
            var defines = PlayerSettings.GetScriptingDefineSymbols(target);
            if (!Array.Exists(defines.Split(';'), value => value == "BACKEND_DEV"))
                PlayerSettings.SetScriptingDefineSymbols(target, string.IsNullOrEmpty(defines) ? "BACKEND_DEV" : defines + ";BACKEND_DEV");
        }
        File.WriteAllText(Request,"test:ClassLink.Unity.Auth.Editor.Tests.AuthBackendLiveTests.DevelopmentServer");
        AssetDatabase.Refresh();
    }
    private static void RunFiltered(string testName)
    {
        try
        {
            SessionState.SetBool("ClassLink.Validation.LiveBackendProbe",
                testName == "ClassLink.Unity.Auth.Editor.Tests.AuthBackendLiveTests.DevelopmentServer");
            // Dedicated sample fixture; restore its baseline before tests that deliberately remove index 1.
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene("Assets/_Project/Scenes/main.unity", true) };
            AuthSetup.Repair();
            AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath);
            var runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            SessionState.SetBool(Running, true);
            try
            {
                runner.Execute(new ExecutionSettings(new Filter
                { testMode = TestMode.EditMode, assemblyNames = new[] { "ClassLink.Unity.Auth.Editor.Tests", "ClassLink.Unity.Auth.Validation.Tests" },
                  testNames = testName == null ? null : new[] { testName } }));
            }
            finally { UnityEngine.Object.DestroyImmediate(runner); }
        }
        catch (Exception e)
        {
            SessionState.SetBool(Running, false);
            File.WriteAllText("Logs/ClassLinkAuthValidation-error.txt", e.ToString());
            Debug.LogException(e);
        }
    }

    public static void BuildAndroid()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            File.WriteAllText(Request, "android");
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                File.Delete(Request);
                throw new InvalidOperationException("Could not switch validation project to Android.");
            }
            return;
        }
        try
        {
            AuthSetup.Repair();
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Builds");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/main.unity" },
                locationPathName = ClassLinkXRValidation.ApkPath("rejected"),
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            // Exercise the actual build callback with a custom, invalid scene list.
            string rejectionReason = null;
            Application.LogCallback capture = (message, stack, type) =>
            {
                if (message.Contains("ClassLink: actual build scenes must start with AuthScene at index 0"))
                    rejectionReason = message;
            };
            BuildReport rejected;
            Application.logMessageReceived += capture;
            try { rejected = BuildPipeline.BuildPlayer(options); }
            finally { Application.logMessageReceived -= capture; }
            if (rejected.summary.result == BuildResult.Succeeded || rejectionReason == null)
                throw new InvalidOperationException("Expected the SDK scene-list rejection; inspect the build log.");
            File.WriteAllText("Logs/ClassLinkInvalidBuild.txt", rejected.summary.result + "\n" + rejectionReason);
            var previousBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                options.scenes = AuthSetup.EffectiveScenes();
                options.locationPathName = ClassLinkXRValidation.ApkPath("android");
                var report = BuildPipeline.BuildPlayer(options);
                File.WriteAllText("Logs/ClassLinkAndroidBuild.txt", $"{report.summary.result}\n{report.summary.totalSize} bytes\n{report.SummarizeErrors()}");
            }
            finally { EditorUserBuildSettings.buildAppBundle = previousBundle; }
        }
        catch (Exception e) { File.WriteAllText("Logs/ClassLinkAndroidBuild.txt", e.ToString()); Debug.LogException(e); }
    }

    private sealed class Results : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
        public void RunFinished(ITestResultAdaptor result)
        {
            if (!SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false);
            TestRunnerApi.SaveResultToFile(result, "Logs/ClassLinkAuthTests.xml");
            AuthSetup.Repair();
            AssetDatabase.SaveAssets();
            Debug.Log($"ClassLink validation: {result.PassCount} passed, {result.FailCount} failed, {result.SkipCount} skipped.");
        }
    }
}
