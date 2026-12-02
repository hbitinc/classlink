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
            Assert.That(AuthStateManager.Instance.Presentation.Screen, Is.EqualTo(AuthScreen.Help));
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
            EditorBuildSettings.globalScenes = new[] { new EditorBuildSettingsScene(AuthSetup.AuthScenePath,true),
                new EditorBuildSettingsScene(AlternatePath,true), new EditorBuildSettingsScene(MainPath,true) };
            yield return new EnterPlayMode(); yield return null;
            Configure(); SubmitCode();
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
            Object.FindFirstObjectByType<ClassLink.Unity.Auth.UGUI.AuthUGUIView>().ActivateStatusAction();
            yield return WaitForScene(AlternatePath);
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));
            Assert.That(SceneManager.GetSceneByPath(MainPath).isLoaded, Is.False);
            yield return new ExitPlayMode();
        }
        finally { EditorBuildSettings.globalScenes = original; }
    }
    [UnityTest]
    public IEnumerator DuplicateSceneUIBlocksAuthentication()
    {
        yield return new EnterPlayMode(); yield return null;
        RemoveAuthEntryAndSceneUI(); yield return null;
        new GameObject("First scene UI").AddComponent<ValidationUI>();
        new GameObject("Second scene UI").AddComponent<ValidationUI>();
        new GameObject("Validation auth entry").AddComponent<AuthSceneController>();
        yield return null;
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        yield return new ExitPlayMode();
    }
    [UnityTest]
    public IEnumerator FailureStaysInAuthScene()
    {
        yield return new EnterPlayMode(); yield return null;
        var setup = Object.FindFirstObjectByType<AuthSceneController>().ConfigureForValidation(new UnconfiguredAuthBackend(), new ValidationMemoryStore(),new ValidationEnvironment());
        Assert.That(setup.IsCompleted, Is.True); SubmitCode();
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(AuthStateManager.Instance.Presentation.Screen, Is.EqualTo(AuthScreen.Entry));
        Assert.That(AuthStateManager.Instance.Presentation.ErrorMessage, Does.Contain("연결"));
        yield return new ExitPlayMode();
    }
    [UnityTest]
    public IEnumerator SuccessWaitsForStartThenDestroysAuthObjects()
    {
        CreateBackend();
        Assert.Throws<BuildFailedException>(() => AuthBuildSceneValidation.ValidateBackend(AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath)));
        yield return new EnterPlayMode(); yield return null;
        Configure(); var entry = Object.FindFirstObjectByType<AuthSceneController>(); SubmitCode();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        var ui = Object.FindFirstObjectByType<ClassLink.Unity.Auth.UGUI.AuthUGUIView>();
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Success)); ui.ActivateStatusAction();
        yield return WaitForScene(MainPath);
        Assert.That(entry == null, Is.True); Assert.That(ui == null, Is.True);
        Assert.That(Object.FindObjectsByType<AuthStateManager>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(AuthStateManager.Instance.gameObject.transform.childCount, Is.Zero);
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        yield return new ExitPlayMode();
    }
    [UnityTest]
    public IEnumerator ValidCachedStatusAutomaticallyStartsCurrentIndexOne()
    {
        CreateBackend(); yield return new EnterPlayMode(); yield return null;
        Configure(true); yield return WaitForScene(MainPath);
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        yield return new ExitPlayMode();
    }
    [UnityTest]
    public IEnumerator OfflineNoticeRequiresStartAndQuitConfirmationCallsHost()
    {
        CreateBackend(); yield return new EnterPlayMode(); yield return null;
        var now = System.DateTimeOffset.UtcNow;
        var platform = new ValidationEnvironment { NetworkAvailable = false, Now = now };
        var store = new ValidationMemoryStore { Record = new AuthLocalRecord("123456",platform.DeviceId,new AuthGrant(now.AddDays(-5),now.AddDays(5),1)) };
        var entry = Object.FindFirstObjectByType<AuthSceneController>();
        var setup = entry.ConfigureForValidation(AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath),store,platform);
        Assert.That(setup.IsCompleted, Is.True);
        var ui = Object.FindFirstObjectByType<ClassLink.Unity.Auth.UGUI.AuthUGUIView>();
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.OfflineNotice));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        platform.Now = now.AddDays(4); // exact offline end: expiry minus one day
        ui.ActivateStatusAction(); Assert.That(ui.Screen, Is.EqualTo(AuthScreen.OfflineExpired));
        ui.ActivateStatusAction(); Assert.That(ui.Screen, Is.EqualTo(AuthScreen.ExitConfirmation));
        ui.ActivateStatusAction(); Assert.That(platform.QuitCount, Is.EqualTo(1));
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        platform.Now = now;
        setup = entry.ConfigureForValidation(AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath),store,platform);
        Assert.That(setup.IsCompleted, Is.True); ui.ActivateStatusAction(); yield return WaitForScene(MainPath);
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
    private static void Configure(bool cached = false)
    {
        var platform = new ValidationEnvironment(); var now = platform.UtcNow;
        var store = new ValidationMemoryStore();
        if (cached) store.Record = new AuthLocalRecord("123456",platform.DeviceId,new AuthGrant(now.AddDays(-5),now.AddDays(20),1));
        var setup = Object.FindFirstObjectByType<AuthSceneController>().ConfigureForValidation(AssetDatabase.LoadAssetAtPath<ValidationBackend>(BackendPath),store,platform);
        Assert.That(setup.IsCompleted, Is.True);
    }
    private static void SubmitCode()
    {
        var ui = Object.FindFirstObjectByType<ClassLink.Unity.Auth.UGUI.AuthUGUIView>();
        for (var digit = 1; digit <= 6; digit++) ui.PressDigit(digit);
        ui.SubmitCode();
    }
    private static IEnumerator WaitForScene(string path)
    {
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().path != path && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null; Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(path));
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
