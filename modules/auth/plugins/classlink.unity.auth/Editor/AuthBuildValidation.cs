using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace ClassLink.Unity.Auth.Editor
{
    // This receives the actual BuildPlayerOptions, including scenes passed by custom build scripts.
    public sealed class AuthBuildValidation : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            AuthSetup.ValidateSettings();
            AuthScenePolicy.Validate(buildPlayerContext.BuildPlayerOptions.scenes,
                AuthSetup.AuthScenePath, AuthSetup.Settings.DeveloperScenePath);
        }
    }

    public sealed class AuthBuildSettingsValidation : IPreprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;
        public void OnPreprocessBuild(BuildReport report) { AuthSetup.ValidateSettings(); }
    }
}
