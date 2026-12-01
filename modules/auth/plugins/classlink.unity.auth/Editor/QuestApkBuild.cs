using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace ClassLink.Unity.Auth.Editor
{
    public static class QuestApkBuild
    {
        [MenuItem("ClassLink/Auth/Build Quest APK")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("ClassLink: install Android Build Support, SDK, NDK and OpenJDK.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("ClassLink: switch to the Android/Quest Build Profile first.");
            if (PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP ||
                PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new BuildFailedException("ClassLink: configure Android IL2CPP and ARM64 for Quest.");
            AuthSetup.ValidateSettings();
            var scenes = AuthSetup.EffectiveScenes();
            AuthScenePolicy.Validate(scenes, AuthSetup.AuthScenePath, AuthSetup.Settings.DeveloperScenePath);
            var output = EditorUtility.SaveFilePanel("Build Quest APK", "", "ClassLinkQuest", "apk");
            if (string.IsNullOrEmpty(output)) return;
            var previousBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("ClassLink: Quest APK build failed. See the build report.");
            }
            finally { EditorUserBuildSettings.buildAppBundle = previousBundle; }
        }
    }
}
