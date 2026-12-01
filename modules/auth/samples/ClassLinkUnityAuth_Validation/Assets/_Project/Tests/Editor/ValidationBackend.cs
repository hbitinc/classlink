using System.Threading;
using System.Threading.Tasks;
using ClassLink.Unity.Auth;

// The entire assembly is Editor-only. This simulator is never a player implementation.
public sealed class ValidationBackend : AuthBackendProvider
{
    public static TaskCompletionSource<AuthResponse> Pending;
    public override Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (request.Payload == "pending")
        {
            Pending = new TaskCompletionSource<AuthResponse>();
            return Pending.Task; // Deliberately ignore cancellation to test the SDK boundary.
        }
        return Task.FromResult(AuthResponse.Success("editor-validation-subject"));
    }
}
