using System;
using UnityEditor;
using UnityEngine;

namespace ClassLink.Unity.Auth.Editor
{
    public sealed class AuthSettingsWindow : SettingsProvider
    {
        private SceneAsset developerScene;
        private AuthBackendProvider backend;
        private GameObject ui;
        private bool loaded;
        public AuthSettingsWindow() : base("Project/ClassLink Auth", SettingsScope.Project) { }
        [SettingsProvider] public static SettingsProvider Create() => new AuthSettingsWindow();
        [MenuItem("ClassLink/Auth/Settings")]
        public static void Open() => SettingsService.OpenProjectSettings("Project/ClassLink Auth");

        public override void OnGUI(string searchContext)
        {
            if (!loaded)
            {
                var settings = AuthSetup.Settings;
                if (settings != null)
                {
                    developerScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(settings.DeveloperScenePath);
                    backend = settings.Backend;
                    ui = settings.UIPrefab;
                }
                loaded = true;
            }
            EditorGUILayout.HelpBox("설정 적용 시 AuthScene이 활성 상태로 0번에 고정되어 기존 씬 인덱스가 변경됩니다. 전역 및 Assets의 별도 Build Profile 씬 목록을 자동 복원합니다. Play 시작 씬도 AuthScene으로 지정합니다.", MessageType.Warning);
            developerScene = (SceneAsset)EditorGUILayout.ObjectField("개발사 시작 씬", developerScene, typeof(SceneAsset), false);
            backend = (AuthBackendProvider)EditorGUILayout.ObjectField("백엔드 (비어 있으면 실패)", backend, typeof(AuthBackendProvider), false);
            ui = (GameObject)EditorGUILayout.ObjectField("IAuthUI 프리팹 (선택)", ui, typeof(GameObject), false);
            if (GUILayout.Button("초기 설정 / 변경 적용"))
                try { AuthSetup.Apply(developerScene, backend, ui); }
                catch (Exception e) { Debug.LogError("ClassLink: " + e.Message); }
            if (GUILayout.Button("활성 Build Profile 검증"))
                try
                {
                    AuthSetup.ValidateSettings();
                    AuthScenePolicy.Validate(AuthSetup.EffectiveScenes(), AuthSetup.AuthScenePath, AuthSetup.Settings.DeveloperScenePath);
                    Debug.Log("ClassLink: settings and active scene list validated.");
                }
                catch (Exception e) { Debug.LogError("ClassLink: " + e.Message); }
            EditorGUILayout.HelpBox("서버 API, UI, XR 리그 및 입력은 제공하지 않습니다. UI가 없으면 빈 요청으로 한 번 시도합니다. 설정은 " + AuthSetup.SettingsPath + " 에 저장됩니다.", MessageType.Info);
        }
    }
}
