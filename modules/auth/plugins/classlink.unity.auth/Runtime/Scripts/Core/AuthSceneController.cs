using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClassLink.Unity.Auth
{
    public sealed class AuthSceneController : MonoBehaviour
    {
        public const int AppStartSceneIndex = 1;
        public const string MissingStartSceneMessage = "ClassLink: 인증 후 실행할 앱 시작 씬(빌드 인덱스 1)이 없습니다.\n"
            + "1. 앱의 시작 화면을 담은 씬을 열고 저장하세요.\n"
            + "2. File > Build Profiles > Scene List에서 Add Open Scenes를 누르거나 저장한 씬을 끌어 넣으세요.\n"
            + "3. 그 씬의 체크박스를 켜고 AuthScene 바로 다음의 첫 번째 활성 씬으로 배치하세요.\n"
            + "별도 씬 목록을 사용하는 Build Profile은 해당 프로필의 목록에도 등록하세요. AuthScene은 SDK가 0번으로 유지합니다.";
        [SerializeField, HideInInspector] private AuthBackendProvider backend;
        public AuthBackendProvider Backend => backend;
        private AuthStateManager manager;
        private IAuthUI ui;
        private AuthFlow flow;
        private IAuthEnvironment environment;
        private bool started;
        private bool transitioning;

        private async void Start()
        {
            if (started) return;
            started = true;
            if (!BindUI()) return;
            environment = new UnityAuthEnvironment();
            ReplaceFlow(backend != null ? backend : new ClassLinkAuthBackend(),
                new EncryptedAuthStore(Path.Combine(Application.persistentDataPath, "ClassLink", ClassLinkAuthBackend.CacheFileName), environment.DeviceId, Application.identifier), environment);
            if (CheckStartScene()) await flow.InitializeAsync();
        }

        private bool BindUI()
        {
            manager = AuthStateManager.GetOrCreate();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (component is IAuthUI candidate)
                    {
                        if (ui != null)
                        { manager.Publish(new AuthPresentation(AuthState.Failed, AuthScreen.Help)); ui = null; return false; }
                        ui = candidate;
                    }
            if (ui == null) { manager.Publish(new AuthPresentation(AuthState.Failed, AuthScreen.Help)); return false; }
            ui.Submitted += Submit;
            ui.PrimaryRequested += Primary;
            ui.ExitRequested += Exit;
            manager.Changed += Present;
            return true;
        }
        private void ReplaceFlow(IAuthBackend provider, IAuthStore store, IAuthEnvironment platform)
        {
            if (flow != null) { flow.Changed -= UpdateState; flow.Dispose(); }
            environment = platform;
            flow = new AuthFlow(provider, store, platform);
            flow.Changed += UpdateState;
        }
        private void UpdateState(AuthPresentation presentation)
        {
            manager.Publish(presentation);
            if (presentation.AutoContinue && flow.CanContinue) ContinueToApp();
        }
        private void Present(AuthPresentation presentation)
        { try { ui?.Present(presentation); } catch (Exception) { Debug.LogError("ClassLink: UI presentation failed."); } }
        private async void Submit(string code)
        { if (!transitioning && flow != null && CheckStartScene()) await flow.SetAuthAsync(code); }
        private void Primary()
        {
            if (flow == null || transitioning) return;
            var action = flow.ActivatePrimary();
            if (action == AuthAction.Continue) ContinueToApp();
            else if (action == AuthAction.Quit) environment.Quit();
        }
        private void Exit() { if (!transitioning) flow?.RequestExit(); }
        private bool CheckStartScene()
        {
            if (SceneManager.sceneCountInBuildSettings > AppStartSceneIndex)
            {
                var path = SceneUtility.GetScenePathByBuildIndex(AppStartSceneIndex);
                if (!string.IsNullOrEmpty(path) && path != gameObject.scene.path) return true;
            }
            flow?.Fatal();
            Debug.LogError(MissingStartSceneMessage);
            return false;
        }
        private void ContinueToApp()
        {
            if (flow == null || !flow.CanContinue || manager.State != AuthState.Authenticated || transitioning || !CheckStartScene()) return;
            transitioning = true;
            try
            {
                if (SceneManager.LoadSceneAsync(AppStartSceneIndex, LoadSceneMode.Single) == null)
                { transitioning = false; flow.Fatal(); }
            }
            catch (Exception) { transitioning = false; flow.Fatal(); }
        }
        private void OnDestroy()
        {
            if (ui != null)
            { ui.Submitted -= Submit; ui.PrimaryRequested -= Primary; ui.ExitRequested -= Exit; }
            if (manager != null) manager.Changed -= Present;
            if (flow != null) { flow.Changed -= UpdateState; flow.Dispose(); }
            if (!transitioning && manager != null)
                manager.Publish(new AuthPresentation(AuthState.Cancelled, AuthScreen.Hidden));
        }

#if UNITY_EDITOR
        // Test dependencies exist only in the Editor; normal players cannot install a simulator here.
        public System.Threading.Tasks.Task ConfigureForValidation(IAuthBackend provider, IAuthStore store, IAuthEnvironment platform)
        {
            if (!started) { started = true; if (!BindUI()) return System.Threading.Tasks.Task.CompletedTask; }
            ReplaceFlow(provider, store, platform);
            return CheckStartScene() ? flow.InitializeAsync() : System.Threading.Tasks.Task.CompletedTask;
        }
#endif
    }
}
