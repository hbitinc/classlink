using UnityEngine;

namespace ClassLink.Unity.Auth
{
    public sealed class AuthSettings : ScriptableObject
    {
        public const string ResourcePath = "ClassLink/AuthSettings";
        [SerializeField, HideInInspector] private string developerScenePath;
        [SerializeField, HideInInspector] private string developerSceneGuid;
        [SerializeField, HideInInspector] private AuthBackendProvider backend;
        [SerializeField, HideInInspector] private GameObject uiPrefab;
        [SerializeField, HideInInspector] private bool setupApplied;

        public string DeveloperScenePath => developerScenePath;
        public string DeveloperSceneGuid => developerSceneGuid;
        public AuthBackendProvider Backend => backend;
        public GameObject UIPrefab => uiPrefab;
        public bool SetupApplied => setupApplied;
        public static AuthSettings Load() => Resources.Load<AuthSettings>(ResourcePath);
    }
}
