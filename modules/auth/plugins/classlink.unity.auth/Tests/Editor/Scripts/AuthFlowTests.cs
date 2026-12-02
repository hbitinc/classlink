using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ClassLink.Unity.Auth.Editor.Tests
{
    public sealed class AuthFlowTests
    {
        private sealed class Environment : IAuthEnvironment
        {
            public string DeviceId { get; set; } = "device-A";
            public bool NetworkAvailable { get; set; } = true;
            public DateTimeOffset UtcNow { get; set; } = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
            public void Quit() { }
        }
        private sealed class Store : IAuthStore
        {
            public AuthLocalRecord Record;
            public int Saves;
            public int Clears;
            public bool FailSave;
            public bool FailClear;
            public TaskCompletionSource<bool> SaveGate;
            public Task<AuthLocalRecord> LoadAsync(CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.FromResult(Record); }
            public async Task SaveAsync(AuthLocalRecord record, CancellationToken token)
            {
                if (SaveGate != null) await SaveGate.Task;
                token.ThrowIfCancellationRequested();
                if (FailSave) throw new IOException("private server/device details");
                Record = record; Saves++;
            }
            public Task ClearAsync(CancellationToken token) { token.ThrowIfCancellationRequested(); if (FailClear) throw new IOException(); Record = null; Clears++; return Task.CompletedTask; }
        }
        private sealed class Backend : IAuthBackend
        {
            public AuthStatusResponse Status = AuthStatusResponse.Success(AuthStatus.Valid);
            public SetAuthResponse Set;
            public TaskCompletionSource<AuthStatusResponse> StatusGate;
            public TaskCompletionSource<SetAuthResponse> SetGate;
            public bool Throws;
            public int StatusCalls;
            public int SetCalls;
            public AuthRequest Request;
            public Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken token)
            { StatusCalls++; Request = request; if (Throws) throw new Exception("secret"); return StatusGate?.Task ?? Task.FromResult(Status); }
            public Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken token)
            { SetCalls++; Request = request; if (Throws) throw new Exception("secret"); return SetGate?.Task ?? Task.FromResult(Set); }
        }
        private Environment environment;
        private Store store;
        private Backend backend;
        private AuthFlow flow;
        private AuthGrant Grant => new AuthGrant(environment.UtcNow.AddDays(-5), environment.UtcNow.AddDays(11), 1);
        [SetUp] public void Setup()
        {
            environment = new Environment(); store = new Store(); backend = new Backend();
            backend.Set = SetAuthResponse.Success(Grant); flow = new AuthFlow(backend, store, environment);
        }
        [TearDown] public void Teardown() => flow.Dispose();
        private void Cache() => store.Record = new AuthLocalRecord("123456", environment.DeviceId, Grant);

        [Test] public async Task NoCacheOpensEntryWithoutCallingServer()
        {
            await flow.InitializeAsync(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry));
            Assert.That(backend.StatusCalls + backend.SetCalls, Is.Zero); Assert.That(flow.CanContinue, Is.False);
        }
        [Test] public async Task BootPanelsStayHiddenUntilSavedStatusReturns()
        {
            Cache(); backend.StatusGate = new TaskCompletionSource<AuthStatusResponse>();
            var check = flow.InitializeAsync(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Hidden));
            Assert.That(flow.Current.State, Is.EqualTo(AuthState.Initializing));
            backend.StatusGate.SetResult(AuthStatusResponse.Success(AuthStatus.Valid)); await check;
            Assert.That(flow.CanContinue && flow.Current.AutoContinue, Is.True);
            Assert.That(backend.Request.AuthCode, Is.EqualTo("123456")); Assert.That(backend.Request.DeviceId, Is.EqualTo("device-A"));
            Assert.That(store.Saves, Is.Zero, "GetAuthStatus must not invent refreshed grant dates.");
        }
        [TestCase(AuthStatus.Expired)] [TestCase(AuthStatus.Suspended)]
        public async Task KnownNegativeStatusClearsOfflineGrantAndAllowsNewCode(AuthStatus status)
        {
            Cache(); backend.Status = AuthStatusResponse.Success(status); await flow.InitializeAsync();
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.SubscriptionExpired));
            Assert.That(flow.Current.PrimaryAction, Is.EqualTo(AuthAction.EnterCode)); Assert.That(store.Clears, Is.EqualTo(1));
            flow.ActivatePrimary(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(flow.Current.ResetCode, Is.True);
            environment.NetworkAvailable = false; await flow.InitializeAsync();
            Assert.That(flow.CanContinue, Is.False); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.SubscriptionExpired));
        }
        [Test] public async Task UnknownStatusAndOtherServerErrorsGoToExitOnlyHelp()
        {
            Cache(); backend.Status = AuthStatusResponse.Success((AuthStatus)100); await flow.InitializeAsync();
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Help));
            flow.ActivatePrimary(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.ExitConfirmation));
            Assert.That(flow.ActivatePrimary(), Is.EqualTo(AuthAction.Quit)); Assert.That(flow.CanContinue, Is.False);
        }
        [Test] public async Task SuccessWaitsForDurableSaveThenExplicitStart()
        {
            await flow.InitializeAsync(); store.SaveGate = new TaskCompletionSource<bool>();
            var request = flow.SetAuthAsync("654321");
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(flow.Current.State, Is.EqualTo(AuthState.Authenticating));
            Assert.That(flow.CanContinue, Is.False); store.SaveGate.SetResult(true); await request;
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Success)); Assert.That(flow.Current.AutoContinue, Is.False);
            Assert.That(store.Record.AuthCode, Is.EqualTo("654321")); Assert.That(store.Record.Grant.ExpiresAt, Is.EqualTo(Grant.ExpiresAt));
            Assert.That(store.Record.Grant.OfflineCompletionAllowanceDays, Is.EqualTo(1));
            Assert.That(flow.ActivatePrimary(), Is.EqualTo(AuthAction.Continue));
        }
        [Test] public async Task SaveFailureKeepsEntryWithoutAuthorization()
        {
            await flow.InitializeAsync(); store.FailSave = true; await flow.SetAuthAsync("123456");
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(flow.CanContinue, Is.False);
            Assert.That(flow.Current.ErrorMessage, Does.Contain("저장")); Assert.That(flow.Current.ErrorMessage, Does.Not.Contain("private"));
        }
        [Test] public async Task FailureNullExceptionAndInvalidGrantsNeverAuthorize()
        {
            await flow.InitializeAsync();
            foreach (var response in new[] { null, SetAuthResponse.Failure(new AuthError(AuthErrorKind.Rejected,"invalid_code")),
                SetAuthResponse.Success(null), SetAuthResponse.Success(new AuthGrant(environment.UtcNow, environment.UtcNow.AddDays(-1), 1)),
                SetAuthResponse.Success(new AuthGrant(environment.UtcNow.AddDays(-2), environment.UtcNow.AddDays(-1), 1)) })
            {
                backend.Set = response; await flow.SetAuthAsync("123456");
                Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(flow.CanContinue, Is.False);
            }
            backend.Throws = true; await flow.SetAuthAsync("123456");
            Assert.That(flow.Current.ErrorMessage, Does.Not.Contain("secret")); Assert.That(store.Saves, Is.Zero);
        }
        [Test] public async Task WrongDeviceOrMissingDeviceNeverUsesSavedCredentials()
        {
            Cache(); environment.DeviceId = "device-B"; await flow.InitializeAsync();
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(backend.StatusCalls, Is.Zero);
            environment.DeviceId = null; await flow.InitializeAsync(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Help));
        }
        [Test] public async Task DuplicateRequestAndCancelledLateResponseCannotSaveOrOverwriteRetry()
        {
            await flow.InitializeAsync(); backend.SetGate = new TaskCompletionSource<SetAuthResponse>();
            var pending = backend.SetGate; var old = flow.SetAuthAsync("123456"); await flow.SetAuthAsync("654321");
            Assert.That(backend.SetCalls, Is.EqualTo(1)); flow.RequestExit();
            await flow.InitializeAsync(); backend.SetGate = null;
            backend.Set = SetAuthResponse.Failure(new AuthError(AuthErrorKind.Rejected, "invalid_code"));
            await flow.SetAuthAsync("654321"); pending.SetResult(SetAuthResponse.Success(Grant)); await old;
            Assert.That(store.Saves, Is.Zero); Assert.That(flow.CanContinue, Is.False); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Entry));
        }
        [Test] public async Task OfflineUsesExpiryMinusAllowanceAndRechecksOnStart()
        {
            Cache(); environment.NetworkAvailable = false; await flow.InitializeAsync();
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.OfflineNotice)); Assert.That(flow.Current.RemainingOfflineDays, Is.EqualTo(10));
            Assert.That(flow.CanContinue, Is.True); Assert.That(flow.Current.AutoContinue, Is.False);
            environment.UtcNow = store.Record.Grant.ExpiresAt.AddDays(-1);
            Assert.That(flow.ActivatePrimary(), Is.EqualTo(AuthAction.None));
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.OfflineExpired)); Assert.That(flow.CanContinue, Is.False);
        }
        [Test] public async Task TransportUnavailableMayUseCacheButGenericServerErrorMayNot()
        {
            Cache(); backend.Status = AuthStatusResponse.Failure(new AuthError(AuthErrorKind.Unavailable, "network_unavailable"));
            await flow.InitializeAsync(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.OfflineNotice));
            backend.Status = AuthStatusResponse.Failure(new AuthError(AuthErrorKind.Other, "server_error"));
            await flow.InitializeAsync(); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Help)); Assert.That(flow.CanContinue, Is.False);
        }
        [TestCase(-1, AuthScreen.OfflineNotice)] [TestCase(0, AuthScreen.OfflineExpired)]
        [TestCase(1, AuthScreen.OfflineExpired)] [TestCase(86400, AuthScreen.SubscriptionExpired)]
        public void ExactOfflineDeadlineAndExpiryHaveNoGap(int secondsFromOfflineEnd, AuthScreen screen)
        {
            Cache(); var end = store.Record.Grant.ExpiresAt.AddDays(-1);
            var result = OfflineAuthPolicy.Evaluate(store.Record, environment.DeviceId, end.AddSeconds(secondsFromOfflineEnd));
            Assert.That(result.Screen, Is.EqualTo(screen));
            if (screen != AuthScreen.OfflineNotice) Assert.That(result.PrimaryAction, Is.EqualTo(AuthAction.ConfirmExit));
        }
        [Test] public void CalendarExampleAndTimeZoneOffsetsGiveTheSameCutoff()
        {
            var expiry = new DateTimeOffset(2026,12,31,0,0,0,TimeSpan.FromHours(9));
            var grant = new AuthGrant(expiry.AddDays(-30), expiry, 1);
            Assert.That(OfflineAuthPolicy.OfflineEnd(grant), Is.EqualTo(new DateTimeOffset(2026,12,30,0,0,0,TimeSpan.FromHours(9))));
            var record = new AuthLocalRecord("123456", "device-A", grant);
            var now = new DateTimeOffset(2026,12,29,12,0,0,TimeSpan.FromHours(9));
            Assert.That(OfflineAuthPolicy.Evaluate(record,"device-A",now).RemainingOfflineDays, Is.EqualTo(1));
            Assert.That(OfflineAuthPolicy.Evaluate(record,"device-A",now.ToUniversalTime()).Screen, Is.EqualTo(AuthScreen.OfflineNotice));
        }
        [Test] public async Task KnownSuspensionStillBlocksOfflineIfDeletingTheCacheFails()
        {
            Cache(); store.FailClear = true; backend.Status = AuthStatusResponse.Success(AuthStatus.Suspended);
            await flow.InitializeAsync(); Assert.That(flow.CanContinue, Is.False);
            environment.NetworkAvailable = false; await flow.InitializeAsync();
            Assert.That(flow.CanContinue, Is.False); Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.SubscriptionExpired));
        }
        [Test] public async Task SuccessStartRechecksExpiryAfterWaiting()
        {
            await flow.InitializeAsync(); await flow.SetAuthAsync("123456");
            environment.UtcNow = store.Record.Grant.ExpiresAt;
            Assert.That(flow.ActivatePrimary(), Is.EqualTo(AuthAction.None));
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.SubscriptionExpired)); Assert.That(flow.CanContinue, Is.False);
        }
        [Test] public async Task LosingNetworkOnSuccessUsesTheOfflineCutoffBeforeStart()
        {
            await flow.InitializeAsync(); await flow.SetAuthAsync("123456");
            environment.UtcNow = store.Record.Grant.ExpiresAt.AddHours(-12); environment.NetworkAvailable = false;
            Assert.That(flow.ActivatePrimary(), Is.EqualTo(AuthAction.None));
            Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.OfflineExpired));
        }
        [Test] public void MissingMalformedFutureAndExcessiveLeadTimesFailClosed()
        {
            Assert.That(OfflineAuthPolicy.Evaluate(null,"device-A",environment.UtcNow).Screen, Is.EqualTo(AuthScreen.Help));
            var future = new AuthLocalRecord("123456","device-A", new AuthGrant(environment.UtcNow.AddDays(1), environment.UtcNow.AddDays(5),1));
            Assert.That(OfflineAuthPolicy.Evaluate(future,"device-A",environment.UtcNow).Screen, Is.EqualTo(AuthScreen.Help));
            var huge = new AuthLocalRecord("123456","device-A", new AuthGrant(environment.UtcNow.AddDays(-1), environment.UtcNow.AddDays(1),int.MaxValue));
            Assert.That(OfflineAuthPolicy.Evaluate(huge,"device-A",environment.UtcNow).Screen, Is.EqualTo(AuthScreen.OfflineExpired));
        }
    }
}
