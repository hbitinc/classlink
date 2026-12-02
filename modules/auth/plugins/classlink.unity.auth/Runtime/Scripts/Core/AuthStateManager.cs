using System;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    // Only this empty state root survives the scene handoff. No UI/input/backend is made persistent.
    public sealed class AuthStateManager : MonoBehaviour
    {
        public static AuthStateManager Instance { get; private set; }
        public AuthPresentation Presentation { get; private set; } = new AuthPresentation(AuthState.Initializing, AuthScreen.Hidden);
        public AuthState State => Presentation.State;
        public event Action<AuthPresentation> Changed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }
        internal static AuthStateManager GetOrCreate() => Instance != null ? Instance : new GameObject("ClassLink Auth State").AddComponent<AuthStateManager>();
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
        }
        internal void Publish(AuthPresentation presentation)
        {
            Presentation = presentation;
            var handlers = Changed;
            if (handlers == null) return;
            foreach (Action<AuthPresentation> handler in handlers.GetInvocationList())
                try { handler(presentation); } catch (Exception) { Debug.LogError("ClassLink: state subscriber failed."); }
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
