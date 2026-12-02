using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClassLink.Unity.Auth
{
    // Scene-scoped orchestration; backend/store/environment are replaceable without a Unity scene.
    public sealed class AuthFlow : IDisposable
    {
        private readonly IAuthBackend backend;
        private readonly IAuthStore store;
        private readonly IAuthEnvironment environment;
        private CancellationTokenSource operation;
        private int generation;
        private bool busy;
        private bool disposed;
        private bool authorized;
        private bool knownRevoked;
        private AuthLocalRecord record;
        public AuthPresentation Current { get; private set; } = new AuthPresentation(AuthState.Initializing, AuthScreen.Hidden);
        public bool CanContinue => !disposed && authorized && Current.State == AuthState.Authenticated;
        public event Action<AuthPresentation> Changed;

        public AuthFlow(IAuthBackend backend, IAuthStore store, IAuthEnvironment environment)
        { this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
          this.store = store ?? throw new ArgumentNullException(nameof(store));
          this.environment = environment ?? throw new ArgumentNullException(nameof(environment)); }

        public Task InitializeAsync() => Run(async (token, checkpoint) =>
        {
            authorized = false;
            Publish(new AuthPresentation(AuthState.Initializing, AuthScreen.Hidden));
            if (string.IsNullOrWhiteSpace(environment.DeviceId)) { Fatal(); return; }
            record = await store.LoadAsync(token); checkpoint();
            if (record != null && !record.Matches(environment.DeviceId)) record = null;
            if (!environment.NetworkAvailable) { PresentOffline(); return; }
            if (record == null) { EnterCode(); return; }
            var response = await backend.GetAuthStatusAsync(new AuthRequest(record.AuthCode, environment.DeviceId), token); checkpoint();
            if (response != null && response.Succeeded)
            {
                if (response.Status == AuthStatus.Valid)
                {
                    knownRevoked = false; authorized = true;
                    Publish(new AuthPresentation(AuthState.Authenticated, AuthScreen.Hidden, autoContinue: true));
                }
                else
                {
                    // A known expiration/suspension must not leave an old usable offline grant behind.
                    knownRevoked = true; authorized = false; record = null;
                    await store.ClearAsync(token); checkpoint();
                    Publish(new AuthPresentation(AuthState.Failed, AuthScreen.SubscriptionExpired, AuthAction.EnterCode));
                }
            }
            else if (response?.Error?.Kind == AuthErrorKind.Unavailable) PresentOffline();
            else Fatal();
        }, true);

        public Task SetAuthAsync(string code)
        {
            if (Current.Screen != AuthScreen.Entry || busy || disposed) return Task.CompletedTask;
            if (!AuthRequest.IsValidCode(code)) { EntryError("인증코드 6자리를 입력해 주세요."); return Task.CompletedTask; }
            return Run(async (token, checkpoint) =>
            {
                authorized = false;
                Publish(new AuthPresentation(AuthState.Authenticating, AuthScreen.Entry));
                if (string.IsNullOrWhiteSpace(environment.DeviceId)) { EntryError("디바이스 정보를 확인할 수 없습니다."); return; }
                var response = await backend.SetAuthAsync(new AuthRequest(code, environment.DeviceId), token); checkpoint();
                if (response == null || !response.Completed || response.Error != null)
                { EntryError(FailureMessage(response?.Error)); return; }
                if (response.Grant == null || !response.Grant.IsValid || response.Grant.ExpiresAt <= environment.UtcNow)
                { EntryError("인증 결과의 사용기간을 확인할 수 없습니다."); return; }
                var next = new AuthLocalRecord(code, environment.DeviceId, response.Grant);
                try { await store.SaveAsync(next, token); }
                catch (OperationCanceledException) { throw; }
                catch (Exception) { checkpoint(); EntryError("인증 정보를 저장하지 못했습니다. 다시 시도해 주세요."); return; }
                checkpoint(); record = next; knownRevoked = false; authorized = true;
                Publish(new AuthPresentation(AuthState.Authenticated, AuthScreen.Success, AuthAction.Continue));
            }, false);
        }

        public AuthAction ActivatePrimary()
        {
            if (disposed || busy) return AuthAction.None;
            switch (Current.PrimaryAction)
            {
                case AuthAction.Continue:
                    if (!CanContinue) return AuthAction.None;
                    // Re-evaluate time at the actual offline start button, even if the panel stayed open.
                    if (Current.Screen == AuthScreen.OfflineNotice || !environment.NetworkAvailable)
                    {
                        PresentOffline();
                        if (!CanContinue) return AuthAction.None;
                    }
                    else if (record?.Grant != null && Current.Screen == AuthScreen.Success && environment.UtcNow >= record.Grant.ExpiresAt)
                    {
                        authorized = false;
                        Publish(new AuthPresentation(AuthState.Failed,AuthScreen.SubscriptionExpired,AuthAction.EnterCode));
                        return AuthAction.None;
                    }
                    return AuthAction.Continue;
                case AuthAction.EnterCode: EnterCode(); return AuthAction.None;
                case AuthAction.ConfirmExit: RequestExit(); return AuthAction.None;
                case AuthAction.Quit: return AuthAction.Quit;
                default: return AuthAction.None;
            }
        }

        public void RequestExit()
        {
            if (disposed) return;
            CancelOperation(); authorized = false;
            Publish(new AuthPresentation(AuthState.Cancelled, AuthScreen.ExitConfirmation, AuthAction.Quit));
        }
        public void Fatal()
        { CancelOperation(); authorized = false; Publish(new AuthPresentation(AuthState.Failed, AuthScreen.Help, AuthAction.ConfirmExit)); }
        private void EnterCode()
        { authorized = false; Publish(new AuthPresentation(AuthState.Idle, AuthScreen.Entry, resetCode: true)); }
        private void EntryError(string message)
        { authorized = false; Publish(new AuthPresentation(AuthState.Failed, AuthScreen.Entry, errorMessage: message)); }
        private void PresentOffline()
        {
            var result = knownRevoked
                ? new AuthPresentation(AuthState.Failed,AuthScreen.SubscriptionExpired,AuthAction.ConfirmExit)
                : OfflineAuthPolicy.Evaluate(record, environment.DeviceId, environment.UtcNow);
            authorized = result.State == AuthState.Authenticated;
            Publish(result);
        }

        private async Task Run(Func<CancellationToken, Action, Task> body, bool initializing)
        {
            if (busy || disposed) return;
            busy = true;
            var source = new CancellationTokenSource(); operation = source;
            var token = source.Token; var current = ++generation;
            void Checkpoint()
            { if (disposed || current != generation || token.IsCancellationRequested) throw new OperationCanceledException(token); }
            try { await body(token, Checkpoint); }
            catch (OperationCanceledException) when (token.IsCancellationRequested || disposed || current != generation) { }
            catch (Exception)
            {
                if (!disposed && current == generation)
                { if (initializing) Fatal(); else EntryError("인증 처리 중 오류가 발생했습니다. 다시 시도해 주세요."); }
            }
            finally
            {
                if (operation == source) { operation = null; busy = false; }
                source.Dispose();
            }
        }
        private void CancelOperation()
        { generation++; busy = false; var source = operation; operation = null;
          try { source?.Cancel(); } catch (AggregateException) { /* A backend cancellation callback cannot restore authorization. */ } }
        private void Publish(AuthPresentation presentation)
        {
            if (disposed) return;
            Current = presentation;
            var handlers = Changed;
            if (handlers == null) return;
            foreach (Action<AuthPresentation> handler in handlers.GetInvocationList())
                try { handler(presentation); } catch (Exception) { UnityEngine.Debug.LogError("ClassLink: presentation subscriber failed."); }
        }
        private static string FailureMessage(AuthError error)
        {
            if (!string.IsNullOrWhiteSpace(error?.DisplayMessage)) return error.DisplayMessage;
            switch (error?.Code)
            {
                case "invalid_code": return "유효하지 않은 인증코드입니다. 다시 확인해 주세요.";
                case "capacity_exceeded": return "구매한 기기 수량을 초과하였습니다.";
                case "backend_not_configured": return "인증 서비스가 연결되지 않았습니다. 관리자에게 문의해 주세요.";
                default: return error?.Kind == AuthErrorKind.Unavailable ? "서버에 연결할 수 없습니다. 인터넷 연결을 확인해 주세요." : "인증하지 못했습니다. 다시 시도해 주세요.";
            }
        }
        public void Dispose() { if (disposed) return; disposed = true; CancelOperation(); Changed = null; }
    }
}
