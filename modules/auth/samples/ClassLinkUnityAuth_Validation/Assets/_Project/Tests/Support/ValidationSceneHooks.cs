using ClassLink.Unity.Auth;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// Register an intentional startup error in the same frame as the missing-scene player fixture.
// Editor coroutine log expectations are evaluated before EnterPlayMode completes.
public static class ValidationSceneHooks
{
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
