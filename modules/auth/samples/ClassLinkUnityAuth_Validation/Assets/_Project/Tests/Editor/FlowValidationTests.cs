using System.Collections;
using System.Linq;
using ClassLink.Unity.Auth;
using ClassLink.Unity.Auth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class FlowValidationTests
{
    private const string BackendPath = "Assets/_Project/Tests/Editor/ValidationBackendTemp.asset";
    private const string ProfilePath = "Assets/_Project/Tests/Editor/ValidationProfileTemp.asset";

    [Test]
    public void MissingRecordedSceneDoesNotSelectAnotherEntry()
    {
        var settings = AuthSetup.Settings;
        var guid = settings.DeveloperSceneGuid;
        var path = settings.DeveloperScenePath;
        var serialized = new SerializedObject(settings);
        try
        {
            serialized.FindProperty("developerSceneGuid").stringValue = "ffffffffffffffffffffffffffffffff";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AuthSetup.Repair();
            AuthSetup.Repair();
            Assert.That(settings.HasEntryScene, Is.False);
            Assert.That(settings.DeveloperSceneGuid, Is.EqualTo("ffffffffffffffffffffffffffffffff"));
            Assert.Throws<BuildFailedException>(AuthSetup.ValidateSettings);
        }
        finally
        {
            serialized.Update();
            serialized.FindProperty("developerSceneGuid").stringValue = guid;
            serialized.FindProperty("developerScenePath").stringValue = path;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(settings);
        }
    }

    [UnityTest]
    public IEnumerator DuplicateSceneUIBlocksAuthentication()
    {
        SetBackend(null);
        yield return new EnterPlayMode();
        yield return null;
        Object.Destroy(Object.FindFirstObjectByType<AuthSceneController>().gameObject);
        yield return null;
        new GameObject("First scene UI").AddComponent<ValidationUI>();
        new GameObject("Second scene UI").AddComponent<ValidationUI>();
        new GameObject("Validation auth entry").AddComponent<AuthSceneController>();
        yield return null;
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(AuthStateManager.Instance.Response.ErrorCode, Is.EqualTo("multiple_auth_ui"));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(SceneManager.GetSceneByPath(AuthSetup.Settings.DeveloperScenePath).isLoaded, Is.False);
        yield return new ExitPlayMode();
    }

    [Test]
    public void SetupWaitsForEntrySceneThenInitializesWithoutMenu()
    {
        const string backup = "Assets/_Project/Tests/Editor/ValidationSettingsTemp.asset";
        RestoreSettingsBackup(backup);
        var original = EditorBuildSettings.globalScenes;
        var entryPath = AuthSetup.Settings.DeveloperScenePath;
        try
        {
            // This sample uses the global list. Disabled content must never be guessed as entry.
            Assert.That(BuildProfile.GetActiveBuildProfile(), Is.Null);
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(entryPath, false) };
            Assert.That(AssetDatabase.MoveAsset(AuthSetup.SettingsPath, backup), Is.Empty);
            AuthSetup.Repair();
            Assert.That(AuthSetup.Settings, Is.Null);

            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(entryPath, true) };
            AuthSetup.Repair();
            var settings = AuthSetup.Settings;
            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.HasEntryScene, Is.True);
            Assert.That(settings.DeveloperScenePath, Is.EqualTo(entryPath));
            Assert.That(settings.Backend, Is.Null);
            Assert.That(IsCorrect(EditorBuildSettings.globalScenes), Is.True);
            AuthSetup.Repair();
            Assert.That(AuthSetup.Settings, Is.SameAs(settings));
            AuthSetup.ValidateSettings();
        }
        finally
        {
            RestoreSettingsBackup(backup);
            EditorBuildSettings.globalScenes = original;
            AuthSetup.Repair();
        }
    }

    private static void RestoreSettingsBackup(string backup)
    {
        if (AssetDatabase.LoadMainAssetAtPath(backup) == null) return;
        // Batch the swap so automatic initialization cannot fill the temporary deletion gap.
        AssetDatabase.StartAssetEditing();
        try
        {
            AssetDatabase.DeleteAsset(AuthSetup.SettingsPath);
            Assert.That(AssetDatabase.MoveAsset(backup, AuthSetup.SettingsPath), Is.Empty);
        }
        finally { AssetDatabase.StopAssetEditing(); }
    }

    [UnityTest]
    public IEnumerator CancelledUIRequestCanRetryBeforeBackendCompletes()
    {
        var backend = ScriptableObject.CreateInstance<ValidationBackend>();
        AssetDatabase.CreateAsset(backend, BackendPath);
        SetBackend(null);
        yield return new EnterPlayMode();
        yield return null;
        Object.Destroy(Object.FindFirstObjectByType<AuthSceneController>().gameObject);
        yield return null;
        SetBackend(AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath));
        // Scene-owned UI on a separate root; there is no settings reference or prefab instantiation.
        var root = new GameObject("Validation scene UI");
        var ui = root.AddComponent<ValidationUI>();
        new GameObject("Validation auth entry").AddComponent<AuthSceneController>();
        yield return null;
        Assert.That(ui, Is.Not.Null);
        ui.Submit("pending");
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticating));
        ui.Cancel();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Cancelled));
        ui.Submit();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        ValidationBackend.Pending.SetResult(AuthResponse.Success("stale-subject"));
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().path != AuthSetup.Settings.DeveloperScenePath && Time.realtimeSinceStartup < deadline)
            yield return null;
        yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.Settings.DeveloperScenePath));
        Assert.That(AuthStateManager.Instance.Response.SubjectId, Is.EqualTo("editor-validation-subject"));
        Assert.That(Object.FindObjectsByType<ValidationUI>(FindObjectsSortMode.None), Is.Empty);
        Assert.That(Object.FindObjectsByType<AuthSceneController>(FindObjectsSortMode.None), Is.Empty);
        Assert.That(Object.FindObjectsByType<AuthStateManager>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator FailureStaysInAuthScene()
    {
        SetBackend(null);
        yield return new EnterPlayMode();
        for (var i = 0; i < 10; i++) yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(AuthStateManager.Instance.Response.ErrorCode, Is.EqualTo("backend_not_configured"));
        Assert.That(SceneManager.GetSceneByPath(AuthSetup.Settings.DeveloperScenePath).isLoaded, Is.False);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator SuccessLoadsDeveloperSceneAndDestroysAuthObjects()
    {
        var backend = ScriptableObject.CreateInstance<ValidationBackend>();
        AssetDatabase.CreateAsset(backend, BackendPath);
        SetBackend(backend);
        Assert.Throws<BuildFailedException>(AuthSetup.ValidateSettings, "Editor simulation must not enter player builds");
        yield return new EnterPlayMode();
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().path != AuthSetup.Settings.DeveloperScenePath && Time.realtimeSinceStartup < deadline)
            yield return null;
        yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.Settings.DeveloperScenePath));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        Assert.That(AuthStateManager.Instance.Response.SubjectId, Is.EqualTo("editor-validation-subject"));
        Assert.That(Object.FindObjectsByType<AuthSceneController>(FindObjectsSortMode.None), Is.Empty);
        Assert.That(Object.FindObjectsByType<AuthStateManager>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(AuthStateManager.Instance.gameObject.transform.childCount, Is.Zero);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator GlobalAndSeparateProfileSceneListsAutomaticallyRecover()
    {
        var original = EditorBuildSettings.globalScenes;
        var profile = ScriptableObject.CreateInstance<BuildProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);
        profile.overrideGlobalScenes = true;
        try
        {
            // Deletion from global list must be restored by the scene-list event or polling.
            EditorBuildSettings.globalScenes = original.Where(s => s.path != AuthSetup.AuthScenePath).ToArray();
            // An inactive profile is also monitored; disable, move and duplicate AuthScene.
            profile.scenes = new[] { new EditorBuildSettingsScene(AuthSetup.Settings.DeveloperScenePath, true),
                new EditorBuildSettingsScene(AuthSetup.AuthScenePath, false), new EditorBuildSettingsScene(AuthSetup.AuthScenePath, true) };
            EditorUtility.SetDirty(profile);
            var deadline = EditorApplication.timeSinceStartup + 4;
            while ((!IsCorrect(EditorBuildSettings.globalScenes) || !IsCorrect(profile.scenes)) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(IsCorrect(EditorBuildSettings.globalScenes), Is.True);
            Assert.That(IsCorrect(profile.scenes), Is.True);
            Assert.That(profile.scenes[1].path, Is.EqualTo(AuthSetup.Settings.DeveloperScenePath));
        }
        finally { EditorBuildSettings.globalScenes = original; AssetDatabase.DeleteAsset(ProfilePath); }
    }

    private static bool IsCorrect(EditorBuildSettingsScene[] scenes) =>
        scenes.Length > 0 && scenes[0].enabled && scenes[0].path == AuthSetup.AuthScenePath && scenes.Count(s => s.path == AuthSetup.AuthScenePath) == 1;

    private static void SetBackend(AuthBackendProvider backend)
    {
        var settings = new SerializedObject(AuthSetup.Settings);
        settings.FindProperty("backend").objectReferenceValue = backend;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(AuthSetup.Settings);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
        SetBackend(null);
        if (AssetDatabase.LoadMainAssetAtPath(BackendPath) != null) AssetDatabase.DeleteAsset(BackendPath);
        if (AssetDatabase.LoadMainAssetAtPath(ProfilePath) != null) AssetDatabase.DeleteAsset(ProfilePath);
    }
}
