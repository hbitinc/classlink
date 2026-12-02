using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace ClassLink.Unity.Auth.Editor.Tests
{
    public class AuthTests
    {
        [Test]
        public void NoClassLinkMenuOrSDKSettingsPageIsRegistered()
        {
            var menuPaths = TypeCache.GetMethodsWithAttribute<MenuItem>()
                .SelectMany(method => method.GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>())
                .Select(menu => menu.menuItem);
            Assert.That(menuPaths.Any(path => path.StartsWith("ClassLink/", StringComparison.Ordinal)), Is.False);
            Assert.That(TypeCache.GetMethodsWithAttribute<SettingsProviderAttribute>()
                .Any(method => method.DeclaringType.Assembly == typeof(AuthSetup).Assembly), Is.False);
        }
        [Test]
        public void RepairPreservesContentAndIsIdempotent()
        {
            var input = new[] { new EditorBuildSettingsScene("Assets/A.unity", false),
                new EditorBuildSettingsScene("Auth", false), new EditorBuildSettingsScene("Auth", true),
                new EditorBuildSettingsScene("Assets/B.unity", true) };
            var result = AuthScenePolicy.Normalize(input, "Auth");
            Assert.That(result.Length, Is.EqualTo(3));
            Assert.That(result[0].path, Is.EqualTo("Auth"));
            Assert.That(result[0].enabled, Is.True);
            Assert.That(result[1], Is.SameAs(input[0]));
            Assert.That(result[2], Is.SameAs(input[3]));
            Assert.That(AuthScenePolicy.Equal(result, AuthScenePolicy.Normalize(result, "Auth")), Is.True);
        }

        [Test]
        public void ActualBuildRejectsBypassAndMissingIndexOne()
        {
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(new[] { "Content", "Auth" }, "Auth"));
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(new[] { "Auth", "Auth" }, "Auth"));
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(new[] { "Auth" }, "Auth"));
        }

        [Test]
        public void PackagedSceneReferencesController()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(AuthSetup.AuthScenePath), Is.Not.Null);
            var dependencies = AssetDatabase.GetDependencies(AuthSetup.AuthScenePath);
            Assert.That(Array.Exists(dependencies, p => p.EndsWith("/AuthSceneController.cs")), Is.True);
        }

        [Test]
        public async Task MissingBackendFailsClosed()
        {
            var backend = new UnconfiguredAuthBackend();
            var request = new AuthRequest("123456", "test-device");
            Assert.That((await backend.GetAuthStatusAsync(request, CancellationToken.None)).Succeeded, Is.False);
            var result = await backend.SetAuthAsync(request, CancellationToken.None);
            Assert.That(result.Completed, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo("backend_not_configured"));
        }
    }
}
