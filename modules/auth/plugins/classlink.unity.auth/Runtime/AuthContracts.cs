using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClassLink.Unity.Auth
{
    public enum AuthState { Idle, Authenticating, Authenticated, Failed, Cancelled }

    // The SDK deliberately does not prescribe credentials, endpoints or input devices.
    public sealed class AuthRequest
    {
        public string Payload { get; }
        public AuthRequest(string payload = null) { Payload = payload; }
    }

    public sealed class AuthResponse
    {
        public bool Succeeded { get; }
        public string SubjectId { get; }
        public string ErrorCode { get; }
        private AuthResponse(bool succeeded, string subjectId, string errorCode)
        { Succeeded = succeeded; SubjectId = subjectId; ErrorCode = errorCode; }
        public static AuthResponse Success(string subjectId)
        {
            if (string.IsNullOrWhiteSpace(subjectId)) throw new ArgumentException("Subject is required.", nameof(subjectId));
            return new AuthResponse(true, subjectId, null);
        }
        public static AuthResponse Failure(string errorCode) =>
            new AuthResponse(false, null, string.IsNullOrWhiteSpace(errorCode) ? "authentication_failed" : errorCode);
    }

    public interface IAuthBackend
    {
        Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken cancellationToken);
    }

    public interface IAuthUI
    {
        event Action<AuthRequest> Submitted;
        event Action CancelRequested;
        void ShowState(AuthState state, AuthResponse response);
    }

    // Optional UI continuation. The controller still verifies authenticated state and loads automatically.
    public interface IAuthContinueUI
    {
        event Action ContinueRequested;
    }

    public sealed class UnconfiguredAuthBackend : IAuthBackend
    {
        public Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(AuthResponse.Failure("backend_not_configured"));
        }
    }
}
