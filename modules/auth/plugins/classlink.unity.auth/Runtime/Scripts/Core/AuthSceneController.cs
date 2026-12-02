using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClassLink.Unity.Auth
{
    public sealed class AuthSceneController : MonoBehaviour
    {
        private AuthStateManager manager;
        public const int AppStartSceneIndex = 1;
        public const string MissingStartSceneMessage = "ClassLink: 인증 후 실행할 앱 시작 씬(빌드 인덱스 1)이 없습니다.\n"
            + "1. 앱의 시작 화면을 담은 씬을 열고 저장하세요.\n"
            + "2. File > Build Profiles > Scene List에서 Add Open Scenes를 누르거나 저장한 씬을 끌어 넣으세요.\n"
            + "3. 그 씬의 체크박스를 켜고 AuthScene 바로 다음의 첫 번째 활성 씬으로 배치하세요.\n"
            + "별도 씬 목록을 사용하는 Build Profile은 해당 프로필의 목록에도 등록하세요. AuthScene은 SDK가 0번으로 유지합니다.";
        [SerializeField, HideInInspector] private AuthBackendProvider backend;
        public AuthBackendProvider Backend => backend;
        private IAuthUI ui;
        private IAuthContinueUI continueUI;
        private bool transitioning;

        private void Start()
        {
            manager = AuthStateManager.GetOrCreate();
            // Bind the SDK UI authored in this scene, including a Canvas on a separate root.
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (component is IAuthUI candidate)
                    {
                        if (ui != null) { manager.Fail("multiple_auth_ui"); return; }
                        ui = candidate;
                    }
            if (ui != null)
            {
                ui.Submitted += Submit;
                ui.CancelRequested += Cancel;
                manager.Changed += Present;
                continueUI = ui as IAuthContinueUI;
                if (continueUI != null) continueUI.ContinueRequested += ContinueToApp;
            }
            if (!CheckStartScene()) return;
            if (ui != null) Present(manager.State, manager.Response);
            else Submit(new AuthRequest()); // Default backend explicitly fails; no implicit success.
        }

        private bool CheckStartScene()
        {
            if (SceneManager.sceneCountInBuildSettings > AppStartSceneIndex)
            {
                var path = SceneUtility.GetScenePathByBuildIndex(AppStartSceneIndex);
                if (!string.IsNullOrEmpty(path) && path != gameObject.scene.path) return true;
            }
            manager.Fail("app_start_scene_missing");
            Debug.LogError(MissingStartSceneMessage);
            return false;
        }

        private void Present(AuthState state, AuthResponse response)
        {
            try { ui?.ShowState(state, response); }
            catch (Exception) { Debug.LogError("ClassLink: UI presentation failed."); }
        }

        public async void Submit(AuthRequest request)
        {
            if (manager == null || transitioning || !CheckStartScene()) return;
            try
            {
                IAuthBackend provider = backend != null ? backend : new UnconfiguredAuthBackend();
                var response = await manager.AuthenticateAsync(provider, request);
                if (this == null || response == null || !response.Succeeded || manager.State != AuthState.Authenticated) return;
                ContinueToApp();
            }
            catch (Exception)
            { transitioning = false; if (manager != null) manager.Fail("scene_load_failed"); }
        }

        private void ContinueToApp()
        {
            if (manager == null || manager.State != AuthState.Authenticated || transitioning || !CheckStartScene()) return;
            transitioning = true;
            try
            {
                if (SceneManager.LoadSceneAsync(AppStartSceneIndex, LoadSceneMode.Single) == null)
                { transitioning = false; manager.Fail("scene_load_failed"); }
            }
            catch (Exception) { transitioning = false; manager.Fail("scene_load_failed"); }
        }

        private void Cancel() { if (!transitioning) manager.Cancel(); }

        private void OnDestroy()
        {
            if (continueUI != null) continueUI.ContinueRequested -= ContinueToApp;
            if (ui != null) { ui.Submitted -= Submit; ui.CancelRequested -= Cancel; }
            if (manager != null)
            {
                manager.Changed -= Present;
                if (!transitioning) manager.Cancel();
            }
        }
    }
}
