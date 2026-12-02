using System;
using ClassLink.Unity.Auth;
using ClassLink.Unity.Auth.Editor;
using ClassLink.Unity.Auth.UGUI;
using ClassLink.Unity.Auth.Validation.Demo;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class ValidationDemoBuild : IProcessSceneWithReport
{
    public const string BuildFlag = "ClassLink.Validation.DemoBuild";
    public const string BackendPath = "Assets/_Project/Demo/ValidationDemoBackend.asset";
    public int callbackOrder => int.MaxValue - 1;

    public static ValidationDemoBackend EnsureBackend()
    {
        var backend = AssetDatabase.LoadAssetAtPath<ValidationDemoBackend>(BackendPath);
        if (backend == null)
        {
            backend = ScriptableObject.CreateInstance<ValidationDemoBackend>();
            AssetDatabase.CreateAsset(backend, BackendPath);
        }
        AssetDatabase.SaveAssets();
        return backend;
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || scene.path != AuthSetup.AuthScenePath) return;
        AuthSceneController entry = null; Canvas canvas = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent<AuthSceneController>(out var controller)) entry = controller;
            if (root.TryGetComponent<Canvas>(out var candidate)) canvas = candidate;
        }
        var demo = SessionState.GetBool(BuildFlag, false) && (report.summary.options & BuildOptions.Development) != 0;
        if (!demo)
        {
            if (entry != null && entry.Backend is ValidationDemoBackend)
                throw new BuildFailedException("Validation demo backend cannot be serialized in a normal build.");
            return;
        }
        if (entry == null || canvas == null) throw new InvalidOperationException("AuthScene demo build resources are missing.");
        // Modify only the build scene copy. The SDK scene and normal APK keep their unconfigured backend.
        var serialized = new SerializedObject(entry);
        var backend = AssetDatabase.LoadAssetAtPath<ValidationDemoBackend>(BackendPath);
        if (backend == null) throw new BuildFailedException("Create the validation demo backend before building.");
        serialized.FindProperty("backend").objectReferenceValue = backend;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        entry.gameObject.AddComponent<ValidationDemoEntry>();
        var label = new GameObject("VALIDATION DEMO", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(canvas.transform, false);
        var text = label.GetComponent<Text>();
        text.font = AssetDatabase.LoadAssetAtPath<Font>(AuthUIAuthoring.Root + "/Fonts/NotoSansKR-Regular.otf");
        text.text = "VALIDATION DEMO · 인증 버튼은 항상 성공합니다 · 실제 서버 검증 없음";
        text.fontSize = 18; text.color = new Color(1, .75f, .3f); text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
        var rect = text.rectTransform; rect.anchoredPosition = new Vector2(0, -510); rect.sizeDelta = new Vector2(1400, 34);
    }
}
