using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace ClassLink.Unity.Auth.Editor
{
    public static class AuthScenePolicy
    {
        public static EditorBuildSettingsScene[] Normalize(EditorBuildSettingsScene[] scenes, string authPath)
        {
            var result = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(authPath, true) };
            if (scenes != null)
                result.AddRange(scenes.Where(scene => scene != null && scene.path != authPath));
            return result.ToArray();
        }

        public static bool Equal(EditorBuildSettingsScene[] a, EditorBuildSettingsScene[] b) =>
            a != null && a.Length == b.Length && a.Where((scene, i) =>
                scene == null || scene.path != b[i].path || scene.enabled != b[i].enabled).Any() == false;

        public static void Validate(string[] actualScenes, string authPath)
        {
            if (actualScenes == null || actualScenes.Length == 0)
                throw new BuildFailedException(AuthSceneController.MissingStartSceneMessage);
            if (actualScenes[0] != authPath)
                throw new BuildFailedException("ClassLink: actual build scenes must start with AuthScene at index 0.");
            if (actualScenes.Length <= AuthSceneController.AppStartSceneIndex || string.IsNullOrEmpty(actualScenes[1]))
                throw new BuildFailedException(AuthSceneController.MissingStartSceneMessage);
            if (actualScenes.Count(path => path == authPath) != 1)
                throw new BuildFailedException("ClassLink: duplicate AuthScene in actual build scenes.");
            if (actualScenes.Distinct(StringComparer.Ordinal).Count() != actualScenes.Length)
                throw new BuildFailedException("ClassLink: duplicate scenes in actual build scenes.");
            foreach (var path in actualScenes)
                if (string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    throw new BuildFailedException("ClassLink: missing scene in actual build scenes: " + path);
        }
    }
}
