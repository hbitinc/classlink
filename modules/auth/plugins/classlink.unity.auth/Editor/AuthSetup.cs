using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClassLink.Unity.Auth.Editor
{
    // Editor installation policy only. No user settings, entry-scene cache or backend selection.
    [InitializeOnLoad]
    public static class AuthSetup
    {
        public const string AuthSceneGuid = "784514b226094e298671f6153069ec7b";
        public static string AuthScenePath => AssetDatabase.GUIDToAssetPath(AuthSceneGuid);
        private static bool repairing;
        private static bool missingStartSceneWarned;
        private static double nextPoll;

        static AuthSetup()
        {
            EditorBuildSettings.sceneListChanged += Repair;
            EditorApplication.projectChanged += Repair;
            EditorApplication.update += Poll;
            EditorApplication.delayCall += Repair;
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            Repair();
        }

        public static void Repair()
        {
            if (repairing || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            var path = AuthScenePath;
            if (string.IsNullOrEmpty(path)) return;
            repairing = true;
            try
            {
                var global = EditorBuildSettings.globalScenes;
                var normalized = AuthScenePolicy.Normalize(global, path);
                if (!AuthScenePolicy.Equal(global, normalized))
                {
                    EditorBuildSettings.globalScenes = normalized;
                    Debug.LogWarning("ClassLink: AuthScene을 활성 상태의 빌드 0번으로 복원했습니다. 기존 씬 인덱스가 변경될 수 있습니다. 인증 후 첫 번째 활성 콘텐츠 씬(1번)이 실행됩니다.");
                }
                foreach (var guid in AssetDatabase.FindAssets("t:BuildProfile", new[] { "Assets" }))
                {
                    var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(guid));
                    if (profile == null || !profile.overrideGlobalScenes) continue;
                    var scenes = AuthScenePolicy.Normalize(profile.scenes, path);
                    if (AuthScenePolicy.Equal(profile.scenes, scenes)) continue;
                    profile.scenes = scenes;
                    EditorUtility.SetDirty(profile);
                    AssetDatabase.SaveAssetIfDirty(profile);
                }
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                var missing = EffectiveScenes().Length <= AuthSceneController.AppStartSceneIndex;
                if (missing && !missingStartSceneWarned) Debug.LogWarning(AuthSceneController.MissingStartSceneMessage);
                missingStartSceneWarned = missing;
            }
            finally { repairing = false; }
        }

        public static string[] EffectiveScenes()
        {
            var profile = BuildProfile.GetActiveBuildProfile();
            var scenes = profile != null ? profile.GetScenesForBuild() : EditorBuildSettings.globalScenes;
            return scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        }
    }
}
