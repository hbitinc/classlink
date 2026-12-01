using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    // Created on a dedicated empty root: no UI, backend objects or content are made persistent.
    public sealed class AuthStateManager : MonoBehaviour
    {
        public static AuthStateManager Instance { get; private set; }
        public AuthState State { get; private set; }
        public AuthResponse Response { get; private set; }
        public event Action<AuthState, AuthResponse> Changed;
        private CancellationTokenSource attempt;
        private int generation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        internal static AuthStateManager GetOrCreate()
        {
            if (Instance != null) return Instance;
            return new GameObject("ClassLink Auth State").AddComponent<AuthStateManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        internal async Task<AuthResponse> AuthenticateAsync(IAuthBackend backend, AuthRequest request)
        {
            if (State == AuthState.Authenticating || State == AuthState.Authenticated) return null;
            var current = ++generation;
            var source = new CancellationTokenSource();
            attempt = source;
            SetState(AuthState.Authenticating, null);
            try
            {
                var result = await backend.AuthenticateAsync(request ?? new AuthRequest(), source.Token);
                if (current != generation || source.IsCancellationRequested || this == null) return null;
                result = result ?? AuthResponse.Failure("empty_backend_response");
                SetState(result.Succeeded ? AuthState.Authenticated : AuthState.Failed, result);
                return result;
            }
            catch (OperationCanceledException)
            {
                if (current == generation && this != null) SetState(AuthState.Cancelled, AuthResponse.Failure("cancelled"));
                return null;
            }
            catch (Exception)
            {
                // Do not expose exception messages that could contain credentials or server data.
                if (current != generation || this == null) return null;
                var result = AuthResponse.Failure("backend_exception");
                SetState(AuthState.Failed, result);
                return result;
            }
            finally
            {
                if (attempt == source) attempt = null;
                source.Dispose();
            }
        }

        internal void Cancel()
        {
            ++generation;
            var source = attempt;
            attempt = null;
            SetState(AuthState.Cancelled, AuthResponse.Failure("cancelled"));
            source?.Cancel();
        }

        internal void Fail(string code) { SetState(AuthState.Failed, AuthResponse.Failure(code)); }

        private void SetState(AuthState state, AuthResponse response)
        {
            State = state;
            Response = response;
            // A faulty presentation subscriber must not change the authentication result.
            var handlers = Changed;
            if (handlers == null) return;
            foreach (Action<AuthState, AuthResponse> handler in handlers.GetInvocationList())
                try { handler(state, response); } catch (Exception) { Debug.LogError("ClassLink: state subscriber failed."); }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            ++generation;
            attempt?.Cancel();
            Instance = null;
        }
    }
}
