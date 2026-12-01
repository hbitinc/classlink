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
    static ClassLinkValidation()
    {
        TestRunnerApi.RegisterTestCallback(new Results()); // Register again after Enter/ExitPlayMode domain reloads.
        EditorApplication.delayCall += AutoRun;
    }
    private static void AutoRun()
    {
        if (!File.Exists(Request)) return;
        var action = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        if (action == "android") BuildAndroid();
        else Run();
    }

    [MenuItem("ClassLink/Validation/Run SDK Tests")]
    public static void Run()
    {
        try
        {
            AuthSetup.Apply(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/main.unity"), null, null);
            AuthSetup.ValidateSettings();
            AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath, AuthSetup.Settings.DeveloperScenePath);
            var runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            SessionState.SetBool(Running, true);
            try
            {
                runner.Execute(new ExecutionSettings(new Filter
                { testMode = TestMode.EditMode, assemblyNames = new[] { "ClassLink.Unity.Auth.Editor.Tests", "ClassLink.Unity.Auth.Validation.Tests" } }));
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

    [MenuItem("ClassLink/Validation/Build Android Validation APK")]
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
            AuthSetup.ValidateSettings();
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Builds");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { AuthSetup.Settings.DeveloperScenePath },
                locationPathName = "Builds/Rejected.apk",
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
                options.locationPathName = "Builds/ClassLinkAuthValidation.apk";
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
