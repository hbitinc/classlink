using System.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEngine.SceneManagement;

namespace ClassLink.Unity.Auth.Editor
{
    public sealed class AuthBuildValidation : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            AuthScenePolicy.Validate(context.BuildPlayerOptions.scenes, AuthSetup.AuthScenePath);
        }
    }

    public sealed class AuthBuildSceneValidation : IProcessSceneWithReport
    {
        public int callbackOrder => int.MaxValue;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || scene.path != AuthSetup.AuthScenePath) return;
            var entries = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AuthSceneController>(true)).ToArray();
            if (entries.Length != 1) throw new BuildFailedException("ClassLink: AuthScene requires exactly one AuthSceneController.");
            ValidateBackend(entries[0].Backend);
        }

        public static void ValidateBackend(AuthBackendProvider backend)
        {
            if (backend != null && !CompilationPipeline.GetAssemblies(AssembliesType.Player)
                .Any(assembly => assembly.name == backend.GetType().Assembly.GetName().Name))
                throw new BuildFailedException("ClassLink: Editor-only backends cannot be included in player builds. Clear the simulation backend.");
        }
    }
}
