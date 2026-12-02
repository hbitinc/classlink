using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClassLink.Unity.Auth.Editor
{
    [InitializeOnLoad]
    public static class AuthSetup
    {
        public const string SettingsPath = "Assets/ClassLink/Resources/ClassLink/AuthSettings.asset";
        public const string AuthSceneGuid = "784514b226094e298671f6153069ec7b";
        public static string AuthScenePath => AssetDatabase.GUIDToAssetPath(AuthSceneGuid);
        private static bool repairing;
        private static double nextPoll;

        static AuthSetup()
        {
            EditorBuildSettings.sceneListChanged += Repair;
            EditorApplication.projectChanged += Repair;
            EditorApplication.update += Poll;
            EditorApplication.delayCall += Repair;
        }

        public static AuthSettings Settings => AssetDatabase.LoadAssetAtPath<AuthSettings>(SettingsPath);

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            Repair(); // BuildProfile edits do not consistently raise sceneListChanged.
        }

        public static void Repair()
        {
            if (repairing || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            if (string.IsNullOrEmpty(AuthScenePath)) return;
            repairing = true;
            try
            {
                var settings = Settings;
                if (settings == null || !settings.SetupApplied)
                {
                    // Preserve the project's existing entry point before inserting AuthScene.
                    // An empty/disabled scene list is not permission to guess a content scene.
                    var path = EffectiveScenes().FirstOrDefault(scene => scene != AuthScenePath);
                    var entry = AssetDatabase.LoadAssetAtPath<SceneAsset>(path ?? string.Empty);
                    if (entry == null || !path.StartsWith("Assets/", StringComparison.Ordinal)) return;
                    Apply(entry, settings != null ? settings.Backend : null, settings != null ? settings.UIPrefab : null);
                    settings = Settings;
                }
                SyncDeveloperPath(settings);
                var global = EditorBuildSettings.globalScenes;
                var normalized = AuthScenePolicy.Normalize(global, AuthScenePath);
                if (!AuthScenePolicy.Equal(global, normalized)) EditorBuildSettings.globalScenes = normalized;
                foreach (var guid in AssetDatabase.FindAssets("t:BuildProfile", new[] { "Assets" }))
                {
                    var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(guid));
                    if (profile == null || !profile.overrideGlobalScenes) continue;
                    var scenes = AuthScenePolicy.Normalize(profile.scenes, AuthScenePath);
                    if (AuthScenePolicy.Equal(profile.scenes, scenes)) continue;
                    profile.scenes = scenes;
                    EditorUtility.SetDirty(profile);
                    AssetDatabase.SaveAssetIfDirty(profile);
                }
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(AuthScenePath);
            }
            finally { repairing = false; }
        }

        private static void SyncDeveloperPath(AuthSettings settings)
        {
            var path = AssetDatabase.GUIDToAssetPath(settings.DeveloperSceneGuid);
            if (path == settings.DeveloperScenePath) return;
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("developerScenePath").stringValue = path;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        public static void Apply(SceneAsset developerScene, AuthBackendProvider backend, GameObject uiPrefab)
        {
            var path = AssetDatabase.GetAssetPath(developerScene);
            if (developerScene == null || !path.StartsWith("Assets/", StringComparison.Ordinal) || path == AuthScenePath)
                throw new InvalidOperationException("Assets 아래 개발사 시작 씬을 지정하세요.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(AuthScenePath) == null)
                throw new InvalidOperationException("SDK AuthScene 또는 .meta가 없습니다. 패키지를 복구하세요.");
            if (uiPrefab != null && (!PrefabUtility.IsPartOfPrefabAsset(uiPrefab) ||
                uiPrefab.GetComponentsInChildren<MonoBehaviour>(true).Count(c => c is IAuthUI) != 1))
                throw new InvalidOperationException("UI는 IAuthUI 구현이 정확히 하나인 프리팹이어야 합니다.");
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            AssetDatabase.Refresh();
            var settings = Settings;
            if (settings == null)
            { settings = ScriptableObject.CreateInstance<AuthSettings>(); AssetDatabase.CreateAsset(settings, SettingsPath); }
            Undo.RecordObject(settings, "Apply ClassLink Auth Setup");
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("developerScenePath").stringValue = path;
            serialized.FindProperty("developerSceneGuid").stringValue = AssetDatabase.AssetPathToGUID(path);
            serialized.FindProperty("backend").objectReferenceValue = backend;
            serialized.FindProperty("uiPrefab").objectReferenceValue = uiPrefab;
            serialized.FindProperty("setupApplied").boolValue = true;
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(settings);
            // Add the developer scene only to the global list. Profile-specific content remains explicit.
            var global = EditorBuildSettings.globalScenes;
            if (!global.Any(s => s.path == path))
                EditorBuildSettings.globalScenes = global.Concat(new[] { new EditorBuildSettingsScene(path, true) }).ToArray();
            Repair();
            Debug.LogWarning("ClassLink: AuthScene이 빌드 0번에 자동 등록되어 기존 씬 인덱스가 변경됩니다. 개발사 시작 씬: " + path + ". 씬 경로/GUID를 사용하세요.");
        }

        public static string[] EffectiveScenes()
        {
            var profile = BuildProfile.GetActiveBuildProfile();
            var scenes = profile != null ? profile.GetScenesForBuild() : EditorBuildSettings.globalScenes;
            return scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        }

        public static void ValidateSettings()
        {
            var settings = Settings;
            if (settings == null || !settings.SetupApplied)
                throw new BuildFailedException("ClassLink: automatic setup is not ready. Save and enable the project's entry scene in the regular Build Profiles scene list, then allow the Editor to initialize before building.");
            if (string.IsNullOrEmpty(AuthScenePath)) throw new BuildFailedException("ClassLink: SDK AuthScene is missing.");
            if (AssetDatabase.GUIDToAssetPath(settings.DeveloperSceneGuid) != settings.DeveloperScenePath ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(settings.DeveloperScenePath) == null)
                throw new BuildFailedException("ClassLink: recorded developer entry scene is missing. Restore the scene or have the SDK integration update its internal entry reference.");
            var matches = AssetDatabase.FindAssets("t:AuthSettings")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("/Resources/ClassLink/AuthSettings.asset")).ToArray();
            if (matches.Length != 1 || matches[0] != SettingsPath)
                throw new BuildFailedException("ClassLink: Resources/ClassLink/AuthSettings must be unique at " + SettingsPath);
            if (settings.UIPrefab != null && settings.UIPrefab.GetComponentsInChildren<MonoBehaviour>(true).Count(c => c is IAuthUI) != 1)
                throw new BuildFailedException("ClassLink: UI prefab requires exactly one IAuthUI implementation.");
            if (settings.Backend != null && !CompilationPipeline.GetAssemblies(AssembliesType.Player)
                .Any(assembly => assembly.name == settings.Backend.GetType().Assembly.GetName().Name))
                throw new BuildFailedException("ClassLink: Editor-only backends cannot be included in player builds. Clear the simulation backend.");
        }
    }
}
