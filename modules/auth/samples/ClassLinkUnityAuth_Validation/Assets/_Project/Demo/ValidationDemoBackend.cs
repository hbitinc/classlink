#if UNITY_EDITOR || (CLASSLINK_AUTH_VALIDATION_DEMO && DEVELOPMENT_BUILD)
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClassLink.Unity.Auth.Validation.Demo
{
    // Validation-only server substitute. Never compiled into normal players.
    public sealed class ValidationDemoBackend : AuthBackendProvider
    {
        public override Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken cancellationToken)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(AuthStatusResponse.Success(AuthStatus.Valid)); }
        public override Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(SetAuthResponse.Success(new AuthGrant(now, now.AddDays(30), 7)));
        }
    }
}
#endif
