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
    private const string MainPath = "Assets/_Project/Scenes/main.unity";
    private const string AlternatePath = "Assets/_Project/Tests/Editor/AlternateEntryTemp.unity";
    private const string BackendPath = "Assets/_Project/Tests/Editor/ValidationBackendTemp.asset";
    private const string ProfilePath = "Assets/_Project/Tests/Editor/ValidationProfileTemp.asset";

    [Test]
    public void MissingAppSceneHasRegistrationInstructions()
    {
        var original = EditorBuildSettings.globalScenes;
        try
        {
            EditorBuildSettings.globalScenes = new EditorBuildSettingsScene[0];
            AuthSetup.Repair();
            Assert.That(IsCorrect(EditorBuildSettings.globalScenes), Is.True);
            var error = Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath));
            Assert.That(error.Message, Does.Contain("File > Build Profiles > Scene List"));
            Assert.That(error.Message, Does.Contain("Add Open Scenes"));
            Assert.That(error.Message, Does.Contain("체크박스"));
            Assert.That(error.Message, Does.Contain("1"));
            AuthSetup.Repair();
            Assert.That(EditorBuildSettings.globalScenes.Length, Is.EqualTo(1));
        }
        finally { EditorBuildSettings.globalScenes = original; }
    }

    [Test]
    public void DisabledContentDoesNotCountAsIndexOne()
    {
        var original = EditorBuildSettings.globalScenes;
        try
        {
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(MainPath, false) };
            AuthSetup.Repair();
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath));
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(MainPath, true) };
            AuthSetup.Repair();
            AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath);
            Assert.That(AuthSetup.EffectiveScenes()[1], Is.EqualTo(MainPath));
        }
        finally { EditorBuildSettings.globalScenes = original; }
    }

    [UnityTest]
    public IEnumerator MissingAppSceneBlocksRuntimeWithSameGuide()
    {
        var original = EditorBuildSettings.globalScenes;
        try
        {
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(AuthSetup.AuthScenePath, true) };
            SessionState.SetBool("ClassLink.Validation.ExpectMissingEntry", true);
            yield return new EnterPlayMode();
            yield return null;
            Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
            Assert.That(AuthStateManager.Instance.Response.ErrorCode, Is.EqualTo("app_start_scene_missing"));
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        }
        finally
        {
            SessionState.SetBool("ClassLink.Validation.ExpectMissingEntry", false);
            EditorBuildSettings.globalScenes = original;
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator SuccessUsesCurrentIndexOneAfterReordering()
    {
        var original = EditorBuildSettings.globalScenes;
        Assert.That(AssetDatabase.CopyAsset(MainPath, AlternatePath), Is.True);
        CreateBackend();
        try
        {
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(AuthSetup.AuthScenePath, true),
                new EditorBuildSettingsScene(AlternatePath, true), new EditorBuildSettingsScene(MainPath, true) };
            yield return new EnterPlayMode();
            yield return null;
            RemoveAuthEntryAndSceneUI();
            yield return null;
            CreateEntryWithBackend();
            var deadline = Time.realtimeSinceStartup + 10;
            while (SceneManager.GetActiveScene().path != AlternatePath && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AlternatePath));
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));
            Assert.That(SceneManager.GetSceneByPath(MainPath).isLoaded, Is.False);
            yield return new ExitPlayMode();
        }
        finally { EditorBuildSettings.globalScenes = original; }
    }

    [UnityTest]
    public IEnumerator DuplicateSceneUIBlocksAuthentication()
    {
        yield return new EnterPlayMode();
        yield return null;
        RemoveAuthEntryAndSceneUI();
        yield return null;
        new GameObject("First scene UI").AddComponent<ValidationUI>();
        new GameObject("Second scene UI").AddComponent<ValidationUI>();
        new GameObject("Validation auth entry").AddComponent<AuthSceneController>();
        yield return null;
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(AuthStateManager.Instance.Response.ErrorCode, Is.EqualTo("multiple_auth_ui"));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(SceneManager.GetSceneByPath(MainPath).isLoaded, Is.False);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator CancelledUIRequestCanRetryBeforeBackendCompletes()
    {
        CreateBackend();
        yield return new EnterPlayMode();
        yield return null;
        RemoveAuthEntryAndSceneUI();
        yield return null;
        var ui = new GameObject("Validation scene UI").AddComponent<ValidationUI>();
        CreateEntryWithBackend();
        yield return null;
        ui.Submit("pending");
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticating));
        ui.Cancel();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Cancelled));
        ui.Submit();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        ValidationBackend.Pending.SetResult(AuthResponse.Success("stale-subject"));
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().path != MainPath && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainPath));
        Assert.That(AuthStateManager.Instance.Response.SubjectId, Is.EqualTo("editor-validation-subject"));
        Assert.That(Object.FindObjectsByType<ValidationUI>(FindObjectsSortMode.None), Is.Empty);
        Assert.That(Object.FindObjectsByType<AuthSceneController>(FindObjectsSortMode.None), Is.Empty);
        Assert.That(Object.FindObjectsByType<AuthStateManager>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator FailureStaysInAuthScene()
    {
        yield return new EnterPlayMode();
        for (var i = 0; i < 10; i++) yield return null;
        Object.FindFirstObjectByType<AuthSceneController>().Submit(new AuthRequest("123456"));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(AuthStateManager.Instance.Response.ErrorCode, Is.EqualTo("backend_not_configured"));
        Assert.That(SceneManager.GetSceneByPath(MainPath).isLoaded, Is.False);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator SuccessLoadsIndexOneAndDestroysAuthObjects()
    {
        CreateBackend();
        Assert.Throws<BuildFailedException>(() => AuthBuildSceneValidation.ValidateBackend(AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath)));
        yield return new EnterPlayMode();
        yield return null;
        RemoveAuthEntryAndSceneUI();
        yield return null;
        CreateEntryWithBackend();
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().path != MainPath && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(MainPath));
        Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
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
            EditorBuildSettings.globalScenes = original.Where(s => s.path != AuthSetup.AuthScenePath).ToArray();
            profile.scenes = new[] { new EditorBuildSettingsScene(MainPath, true),
                new EditorBuildSettingsScene(AuthSetup.AuthScenePath, false), new EditorBuildSettingsScene(AuthSetup.AuthScenePath, true) };
            EditorUtility.SetDirty(profile);
            var deadline = EditorApplication.timeSinceStartup + 4;
            while ((!IsCorrect(EditorBuildSettings.globalScenes) || !IsCorrect(profile.scenes)) && EditorApplication.timeSinceStartup < deadline) yield return null;
            Assert.That(IsCorrect(EditorBuildSettings.globalScenes), Is.True);
            Assert.That(IsCorrect(profile.scenes), Is.True);
            Assert.That(profile.scenes[1].path, Is.EqualTo(MainPath));
        }
        finally { EditorBuildSettings.globalScenes = original; AssetDatabase.DeleteAsset(ProfilePath); }
    }

    private static bool IsCorrect(EditorBuildSettingsScene[] scenes) => scenes.Length > 0 && scenes[0].enabled
        && scenes[0].path == AuthSetup.AuthScenePath && scenes.Count(s => s.path == AuthSetup.AuthScenePath) == 1;

    private static void RemoveAuthEntryAndSceneUI()
    {
        var scene = SceneManager.GetActiveScene();
        foreach (var component in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (component.gameObject.scene == scene && component is IAuthUI) Object.Destroy(component.gameObject);
        Object.Destroy(Object.FindFirstObjectByType<AuthSceneController>().gameObject);
    }

    private static void CreateBackend() => AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ValidationBackend>(), BackendPath);
    private static void CreateEntryWithBackend()
    {
        var entry = new GameObject("Validation auth entry").AddComponent<AuthSceneController>();
        var serialized = new SerializedObject(entry);
        serialized.FindProperty("backend").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        SessionState.SetBool("ClassLink.Validation.ExpectMissingEntry", false);
        if (Application.isPlaying) yield return new ExitPlayMode();
        // Exiting Play can restore its pre-Play scene list. Restore the dedicated sample baseline afterwards.
        EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(AuthSetup.AuthScenePath, true), new EditorBuildSettingsScene(MainPath, true) };
        if (AssetDatabase.LoadMainAssetAtPath(AlternatePath) != null) AssetDatabase.DeleteAsset(AlternatePath);
        if (AssetDatabase.LoadMainAssetAtPath(BackendPath) != null) AssetDatabase.DeleteAsset(BackendPath);
        if (AssetDatabase.LoadMainAssetAtPath(ProfilePath) != null) AssetDatabase.DeleteAsset(ProfilePath);
    }
}
