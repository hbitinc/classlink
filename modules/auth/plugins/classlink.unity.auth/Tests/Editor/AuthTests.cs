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
        public void ActualBuildRejectsBypassAndMissingDeveloper()
        {
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(new[] { "Content", "Auth" }, "Auth", "Content"));
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(new[] { "Auth", "Auth" }, "Auth", "Content"));
            Assert.Throws<BuildFailedException>(() => AuthScenePolicy.Validate(new[] { "Auth", "Other" }, "Auth", "Content"));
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
            var result = await new UnconfiguredAuthBackend().AuthenticateAsync(new AuthRequest(), CancellationToken.None);
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("backend_not_configured"));
            Assert.Throws<ArgumentException>(() => AuthResponse.Success(" "));
        }

        [Test]
        public async Task CancelledAttemptCannotOverwriteRetry()
        {
            // Avoid calling Awake/DontDestroyOnLoad in EditMode: use an inactive object.
            var root = new GameObject("Auth test");
            root.SetActive(false);
            var manager = root.AddComponent<AuthStateManager>();
            try
            {
                var delayed = new DelayedBackend();
                var oldAttempt = manager.AuthenticateAsync(delayed, new AuthRequest());
                Assert.That(await manager.AuthenticateAsync(new UnconfiguredAuthBackend(), new AuthRequest()), Is.Null);
                manager.Cancel();
                await manager.AuthenticateAsync(new UnconfiguredAuthBackend(), new AuthRequest());
                delayed.Completion.SetResult(AuthResponse.Success("stale"));
                Assert.That(await oldAttempt, Is.Null);
                Assert.That(manager.State, Is.EqualTo(AuthState.Failed));
                Assert.That(manager.Response.ErrorCode, Is.EqualTo("backend_not_configured"));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public async Task ExceptionAndNullResponsesFailClosed()
        {
            var root = new GameObject("Auth test");
            root.SetActive(false);
            var manager = root.AddComponent<AuthStateManager>();
            try
            {
                Assert.That((await manager.AuthenticateAsync(new InvalidBackend(true), null)).Succeeded, Is.False);
                Assert.That(manager.Response.ErrorCode, Is.EqualTo("backend_exception"));
                Assert.That((await manager.AuthenticateAsync(new InvalidBackend(false), null)).Succeeded, Is.False);
                Assert.That(manager.Response.ErrorCode, Is.EqualTo("empty_backend_response"));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private class DelayedBackend : IAuthBackend
        {
            public readonly TaskCompletionSource<AuthResponse> Completion = new TaskCompletionSource<AuthResponse>();
            public Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken token) => Completion.Task;
        }
        private class InvalidBackend : IAuthBackend
        {
            private readonly bool throws;
            public InvalidBackend(bool throws) { this.throws = throws; }
            public Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken token) =>
                throws ? throw new InvalidOperationException() : Task.FromResult<AuthResponse>(null);
        }
    }
}
