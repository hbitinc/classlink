using UnityEngine;

namespace ClassLink.Unity.Auth
{
    public sealed class AuthSettings : ScriptableObject
    {
        public const string ResourcePath = "ClassLink/AuthSettings";
        [SerializeField, HideInInspector] private string developerScenePath;
        [SerializeField, HideInInspector] private string developerSceneGuid;
        [SerializeField, HideInInspector] private AuthBackendProvider backend;

        public string DeveloperScenePath => developerScenePath;
        public string DeveloperSceneGuid => developerSceneGuid;
        public AuthBackendProvider Backend => backend;
        public bool HasEntryScene => !string.IsNullOrEmpty(developerSceneGuid) && !string.IsNullOrEmpty(developerScenePath);
        public static AuthSettings Load() => Resources.Load<AuthSettings>(ResourcePath);
    }
}
