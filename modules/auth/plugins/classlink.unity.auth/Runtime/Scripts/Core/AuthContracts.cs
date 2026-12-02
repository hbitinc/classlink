using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClassLink.Unity.Auth
{
    public enum AuthState { Idle, Initializing, Authenticating, Authenticated, Failed, Cancelled }
    public enum AuthStatus { Unknown, Valid, Expired, Suspended }
    public enum AuthErrorKind { None, Rejected, Unavailable, Unconfigured, Other }
    public enum AuthScreen { Hidden, Entry, Checking, Success, OfflineNotice, OfflineExpired, SubscriptionExpired, Help, ExitConfirmation }
    public enum AuthAction { None, Continue, EnterCode, ConfirmExit, Quit }

    public sealed class AuthRequest
    {
        public string AuthCode { get; }
        public string DeviceId { get; }
        public AuthRequest(string authCode, string deviceId) { AuthCode = authCode; DeviceId = deviceId; }
        public static bool IsValidCode(string value)
        {
            if (value == null || value.Length != 6) return false;
            foreach (var digit in value) if (digit < '0' || digit > '9') return false;
            return true;
        }
    }

    public sealed class AuthError
    {
        public AuthErrorKind Kind { get; }
        public string Code { get; }
        public string DisplayMessage { get; }
        public AuthError(AuthErrorKind kind, string code, string displayMessage = null)
        { Kind = kind; Code = code; DisplayMessage = displayMessage; }
    }

    public sealed class AuthGrant
    {
        public DateTimeOffset AuthenticatedAt { get; }
        public DateTimeOffset ExpiresAt { get; }
        public int OfflineCompletionAllowanceDays { get; }
        public AuthGrant(DateTimeOffset authenticatedAt, DateTimeOffset expiresAt, int offlineCompletionAllowanceDays)
        { AuthenticatedAt = authenticatedAt.ToUniversalTime(); ExpiresAt = expiresAt.ToUniversalTime(); OfflineCompletionAllowanceDays = offlineCompletionAllowanceDays; }
        public bool IsValid => AuthenticatedAt != default && ExpiresAt > AuthenticatedAt
            && OfflineCompletionAllowanceDays >= 0;
    }

    public sealed class AuthStatusResponse
    {
        public AuthStatus Status { get; }
        public AuthError Error { get; }
        public bool Succeeded => Error == null && (Status == AuthStatus.Valid || Status == AuthStatus.Expired || Status == AuthStatus.Suspended);
        private AuthStatusResponse(AuthStatus status, AuthError error) { Status = status; Error = error; }
        public static AuthStatusResponse Success(AuthStatus status) => new AuthStatusResponse(status, null);
        public static AuthStatusResponse Failure(AuthError error) => new AuthStatusResponse(AuthStatus.Unknown,
            error ?? new AuthError(AuthErrorKind.Other, "empty_status_response"));
    }

    public sealed class SetAuthResponse
    {
        public bool Completed { get; }
        public AuthGrant Grant { get; }
        public AuthError Error { get; }
        private SetAuthResponse(bool completed, AuthGrant grant, AuthError error)
        { Completed = completed; Grant = grant; Error = error; }
        public static SetAuthResponse Success(AuthGrant grant) => new SetAuthResponse(true, grant, null);
        public static SetAuthResponse Failure(AuthError error) => new SetAuthResponse(false, null,
            error ?? new AuthError(AuthErrorKind.Other, "authentication_failed"));
    }

    public interface IAuthBackend
    {
        Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken cancellationToken);
        Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken cancellationToken);
    }

    public sealed class AuthPresentation
    {
        public AuthState State { get; }
        public AuthScreen Screen { get; }
        public AuthAction PrimaryAction { get; }
        public string ErrorMessage { get; }
        public int RemainingOfflineDays { get; }
        public bool ResetCode { get; }
        public bool AutoContinue { get; }
        public AuthPresentation(AuthState state, AuthScreen screen, AuthAction primaryAction = AuthAction.None,
            string errorMessage = null, int remainingOfflineDays = 0, bool resetCode = false, bool autoContinue = false)
        { State = state; Screen = screen; PrimaryAction = primaryAction; ErrorMessage = errorMessage;
          RemainingOfflineDays = remainingOfflineDays; ResetCode = resetCode; AutoContinue = autoContinue; }
    }

    public interface IAuthUI
    {
        event Action<string> Submitted;
        event Action PrimaryRequested;
        event Action ExitRequested;
        void Present(AuthPresentation presentation);
    }

    public sealed class UnconfiguredAuthBackend : IAuthBackend
    {
        private static AuthError Error => new AuthError(AuthErrorKind.Unconfigured, "backend_not_configured",
            "인증 서비스가 연결되지 않았습니다. 관리자에게 문의해 주세요.");
        public Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken cancellationToken)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(AuthStatusResponse.Failure(Error)); }
        public Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken cancellationToken)
        { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(SetAuthResponse.Failure(Error)); }
    }
}
