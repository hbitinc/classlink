using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClassLink.Unity.Auth
{
    public sealed class AuthSceneController : MonoBehaviour
    {
        private AuthStateManager manager;
        private AuthSettings settings;
        private IAuthUI ui;
        private bool transitioning;

        private void Start()
        {
            manager = AuthStateManager.GetOrCreate();
            settings = AuthSettings.Load();
            if (settings == null || !settings.SetupApplied)
            { manager.Fail("settings_not_configured"); Debug.LogError("ClassLink: automatic setup is not ready; authentication cannot start."); return; }
            if (settings.UIPrefab != null)
            {
                var instance = Instantiate(settings.UIPrefab, transform);
                foreach (var component in instance.GetComponentsInChildren<MonoBehaviour>(true))
                    if (component is IAuthUI candidate)
                    {
                        if (ui != null) { manager.Fail("multiple_auth_ui"); return; }
                        ui = candidate;
                    }
                if (ui == null) { manager.Fail("auth_ui_interface_missing"); return; }
                ui.Submitted += Submit;
                ui.CancelRequested += Cancel;
                manager.Changed += Present;
                Present(manager.State, manager.Response);
            }
            else Submit(new AuthRequest()); // Default backend explicitly fails; no implicit success.
        }

        private void Present(AuthState state, AuthResponse response)
        {
            try { ui?.ShowState(state, response); }
            catch (Exception) { Debug.LogError("ClassLink: UI presentation failed."); }
        }

        public async void Submit(AuthRequest request)
        {
            if (manager == null || settings == null || transitioning) return;
            try
            {
                IAuthBackend backend = settings.Backend != null ? settings.Backend : new UnconfiguredAuthBackend();
                var response = await manager.AuthenticateAsync(backend, request);
                if (this == null || response == null || !response.Succeeded || manager.State != AuthState.Authenticated) return;
                var path = settings.DeveloperScenePath;
                if (string.IsNullOrEmpty(path) || path == gameObject.scene.path ||
                    SceneUtility.GetBuildIndexByScenePath(path) < 1)
                { manager.Fail("developer_scene_not_in_build"); return; }
                transitioning = true;
                var operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
                if (operation == null) { transitioning = false; manager.Fail("scene_load_failed"); }
            }
            catch (Exception)
            { transitioning = false; if (manager != null) manager.Fail("scene_load_failed"); }
        }

        private void Cancel() { if (!transitioning) manager.Cancel(); }

        private void OnDestroy()
        {
            if (ui != null) { ui.Submitted -= Submit; ui.CancelRequested -= Cancel; }
            if (manager != null)
            {
                manager.Changed -= Present;
                if (!transitioning) manager.Cancel();
            }
        }
    }
}
