using System;
using System.Threading;
using System.Threading.Tasks;
using ClassLink.Unity.Auth;

// Editor-only provider used to verify that test backends cannot be serialized into a player scene.
public sealed class ValidationBackend : AuthBackendProvider
{
    public override Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken token)
    { token.ThrowIfCancellationRequested(); return Task.FromResult(AuthStatusResponse.Success(AuthStatus.Valid)); }
    public override Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested(); var now = DateTimeOffset.UtcNow;
        return Task.FromResult(SetAuthResponse.Success(new AuthGrant(now,now.AddDays(30),1)));
    }
}
