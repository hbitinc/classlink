using ClassLink.Unity.Auth;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using System.Threading;
using System.Threading.Tasks;

// Register an intentional startup error in the same frame as the missing-scene player fixture.
// Editor coroutine log expectations are evaluated before EnterPlayMode completes.
public static class ValidationSceneHooks
{
    private static bool RunningTests => SessionState.GetBool("ClassLink.Validation.TestsRunning", false) ||
        (Application.isBatchMode && System.Array.Exists(System.Environment.GetCommandLineArgs(),
            arg => string.Equals(arg, "-runTests", System.StringComparison.OrdinalIgnoreCase)));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void IsolateOrdinaryTestsFromRegisteredDevice()
    {
        SceneManager.sceneLoaded -= PrepareTestScene;
        if (RunningTests)
            SceneManager.sceneLoaded += PrepareTestScene;
    }
    private static void PrepareTestScene(Scene scene, LoadSceneMode mode)
    {
        if (!RunningTests ||
            SessionState.GetBool("ClassLink.Validation.ExpectMissingEntry",false)) return;
        foreach (var root in scene.GetRootGameObjects())
            if (root.TryGetComponent<AuthSceneController>(out var entry))
                // Configure before Start: tests must never consume the real PC's cache or call its server.
                _ = entry.ConfigureForValidation(entry.Backend != null ? entry.Backend : new UnconfiguredAuthBackend(),
                    new IsolatedStore(),new UnityAuthEnvironment());
    }
    private sealed class IsolatedStore : IAuthStore
    {
        private AuthLocalRecord record;
        public Task<AuthLocalRecord> LoadAsync(CancellationToken token)
        { token.ThrowIfCancellationRequested(); return Task.FromResult(record); }
        public Task SaveAsync(AuthLocalRecord value,CancellationToken token)
        { token.ThrowIfCancellationRequested(); record=value; return Task.CompletedTask; }
        public Task ClearAsync(CancellationToken token)
        { token.ThrowIfCancellationRequested(); record=null; return Task.CompletedTask; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ExpectMissingEntry()
    {
        // Editor coroutine tests must keep advancing player frames while the user works in another window.
        Application.runInBackground = true;
        const string key = "ClassLink.Validation.ExpectMissingEntry";
        if (!SessionState.GetBool(key, false)) return;
        SessionState.SetBool(key, false);
        LogAssert.Expect(LogType.Error, AuthSceneController.MissingStartSceneMessage);
    }
}
