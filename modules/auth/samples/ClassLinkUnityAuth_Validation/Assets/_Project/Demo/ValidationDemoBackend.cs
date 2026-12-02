#if UNITY_EDITOR || (CLASSLINK_AUTH_VALIDATION_DEMO && DEVELOPMENT_BUILD)
using System.Threading;
using System.Threading.Tasks;

namespace ClassLink.Unity.Auth.Validation.Demo
{
    // Explicitly authorized Validation development demo exception. Excluded from normal player builds.
    public sealed class ValidationDemoBackend : AuthBackendProvider
    {
        public override Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(AuthResponse.Success("validation-demo"));
        }
    }
}
#endif
