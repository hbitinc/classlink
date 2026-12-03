using System;
using System.Collections;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace ClassLink.Unity.Auth.Editor.Tests
{
    public sealed class AuthBackendLiveTests
    {
        [UnityTest]
        public IEnumerator CapturedServerRepliesPersistAndResumeWithoutRegisteringAgain()
        {
#if BACKEND_DEV
            if (!File.Exists("Library/ClassLinkAuthBackendCapturedReplies.json") || !File.Exists("Library/ClassLinkAuthBackendProbeCode.txt"))
                Assert.Ignore("Requires one-shot local captured replies and the already registered code.");
            var operation = VerifyCapturedReplies();
            while (!operation.IsCompleted) yield return null;
            operation.GetAwaiter().GetResult();
#else
            Assert.Ignore("Development response validation requires BACKEND_DEV.");
            yield break;
#endif
        }

        // Explicit opt-in only. No live server calls in the regular package test suite.
        [UnityTest, Explicit("Uses the running ClassLink development server.")]
        public IEnumerator DevelopmentServer()
        {
            if (!SessionState.GetBool("ClassLink.Validation.LiveBackendProbe",false))
                Assert.Ignore("Development server probe requires an explicit validation request.");
            SessionState.SetBool("ClassLink.Validation.LiveBackendProbe",false);
#if !BACKEND_DEV
            Assert.Fail("BACKEND_DEV must be enabled for this test. The live API must never be probed by it.");
            yield break;
#else
            var operation = Probe();
            while (!operation.IsCompleted) yield return null;
            operation.GetAwaiter().GetResult();
#endif
        }

#if BACKEND_DEV
        private static async Task VerifyCapturedReplies()
        {
            const string source = "Library/ClassLinkAuthBackendCapturedReplies.json";
            const string input = "Library/ClassLinkAuthBackendProbeCode.txt";
            var replies = JsonUtility.FromJson<Report>(File.ReadAllText(source));
            var code = File.ReadAllText(input).Trim();
            File.Delete(source); File.Delete(input);
            Assert.That(AuthRequest.IsValidCode(code), Is.True);
            Assert.That(replies.set.http, Is.EqualTo(200));
            Assert.That(replies.status.http, Is.EqualTo(200));
            var transport = new CapturedTransport(replies);
            var backend = new ClassLinkAuthBackend(transport);
            var platform = new ProbeEnvironment();
            var temporary = Path.Combine(Application.temporaryCachePath,"ClassLinkAuthProbe-" + Guid.NewGuid().ToString("N") + ".cache");
            var store = new EncryptedAuthStore(temporary,platform.DeviceId,Application.identifier);
            var result = new CapturedResult { source = "Previously received development server replies; no HTTP requests", deviceIdSource = "SystemInfo.deviceUniqueIdentifier" };
            try
            {
                using (var flow = new AuthFlow(backend,store,platform))
                {
                    await flow.InitializeAsync();
                    await flow.SetAuthAsync(code);
                    Assert.That(flow.Current.Screen, Is.EqualTo(AuthScreen.Success));
                    Assert.That(flow.CanContinue, Is.True);
                    Assert.That(flow.ActivatePrimary(), Is.EqualTo(AuthAction.Continue));
                }
                var record = await store.LoadAsync(CancellationToken.None);
                Assert.That(record != null && record.Matches(platform.DeviceId) && record.AuthCode == code, Is.True);
                var encrypted = File.ReadAllBytes(temporary);
                Assert.That(System.Text.Encoding.ASCII.GetString(encrypted,0,4), Is.EqualTo("CLA1"));
                result.encryptedRoundTrip = true;
                result.authenticatedAtUtc = record.Grant.AuthenticatedAt.ToString("O");
                result.expiresAtUtc = record.Grant.ExpiresAt.ToString("O");
                using (var online = new AuthFlow(backend,store,platform))
                {
                    await online.InitializeAsync();
                    Assert.That(online.CanContinue && online.Current.AutoContinue, Is.True);
                    Assert.That(online.Current.Screen, Is.EqualTo(AuthScreen.Hidden));
                    result.onlineResume = true;
                }
                platform.NetworkAvailable = false;
                using (var offline = new AuthFlow(backend,store,platform))
                {
                    await offline.InitializeAsync();
                    Assert.That(offline.Current.Screen, Is.EqualTo(AuthScreen.OfflineNotice));
                    Assert.That(offline.ActivatePrimary(), Is.EqualTo(AuthAction.Continue));
                    result.offlineResume = true;
                }
                Assert.That(transport.SetCalls, Is.EqualTo(1));
                Assert.That(transport.StatusCalls, Is.EqualTo(1));
                // Install the validated grant only after the ordinary suite, so later Editor use needs no re-registration.
                var persistent = new EncryptedAuthStore(Path.Combine(Application.persistentDataPath,"ClassLink",ClassLinkAuthBackend.CacheFileName),platform.DeviceId,Application.identifier);
                await persistent.SaveAsync(record,CancellationToken.None);
                Assert.That((await persistent.LoadAsync(CancellationToken.None)).Matches(platform.DeviceId), Is.True);
                result.savedForEditorUse = true;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
                File.WriteAllText("Logs/ClassLinkAuthBackendCapturedFlow.json",JsonUtility.ToJson(result,true));
            }
        }

        private sealed class CapturedTransport : IAuthHttpTransport
        {
            private readonly Report replies;
            internal int SetCalls, StatusCalls;
            internal CapturedTransport(Report replies) { this.replies = replies; }
            public Task<AuthHttpResponse> PostAsync(string url,string json,CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                Reply reply;
                if (url.EndsWith("/GetAppAuth",StringComparison.Ordinal)) { SetCalls++; reply = replies.set; }
                else { StatusCalls++; reply = replies.status; }
                return Task.FromResult(new AuthHttpResponse(reply.http,JsonUtility.ToJson(reply)));
            }
        }
        private sealed class ProbeEnvironment : IAuthEnvironment
        {
            public string DeviceId => new UnityAuthEnvironment().DeviceId;
            public bool NetworkAvailable { get; set; } = true;
            public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
            public void Quit() { }
        }
        [Serializable] private sealed class CapturedResult
        {
            public string source, deviceIdSource, authenticatedAtUtc, expiresAtUtc;
            public bool encryptedRoundTrip, onlineResume, offlineResume, savedForEditorUse;
        }

        private static async Task Probe()
        {
            Assert.That(ClassLinkAuthBackend.ServerBaseUrl, Is.EqualTo("https://dev-api.metaclasslink.kr:8190"));
            var report = new Report { utc = DateTimeOffset.UtcNow.ToString("O"), server = ClassLinkAuthBackend.ServerBaseUrl };
            var transport = new RecordingTransport();
            using (var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
            {
                try
                {
                    // These requests exercise TLS/POST/JSON/input validation without registering a device.
                    var empty = "{\"class_code\":\"\",\"device_code\":\"\"}";
                    var reply = await transport.PostAsync(ClassLinkAuthBackend.ServerBaseUrl + "/teb/cert/app/GetAuthStatus", empty,cancel.Token);
                    report.statusValidationHttp = reply.StatusCode;
                    Assert.That(reply.StatusCode, Is.EqualTo(400));
                    reply = await transport.PostAsync(ClassLinkAuthBackend.ServerBaseUrl + "/teb/cert/app/GetAppAuth", empty,cancel.Token);
                    report.setValidationHttp = reply.StatusCode;
                    Assert.That(reply.StatusCode, Is.EqualTo(400));
                    const string input = "Library/ClassLinkAuthBackendProbeCode.txt";
                    if (!File.Exists(input)) return;
                    var code = File.ReadAllText(input).Trim();
                    File.Delete(input); // A one-shot local input; never committed or written to the result log.
                    Assert.That(AuthRequest.IsValidCode(code), Is.True);
                    var request = new AuthRequest(code,new UnityAuthEnvironment().DeviceId);
                    report.positiveProbePerformed = true;
                    var backend = new ClassLinkAuthBackend(transport);
                    var auth = await backend.SetAuthAsync(request,cancel.Token);
                    report.set = transport.Last;
                    report.setCompleted = auth.Completed;
                    report.setError = auth.Error?.Code;
                    var status = await backend.GetAuthStatusAsync(request,cancel.Token);
                    report.status = transport.Last;
                    report.mappedStatus = status.Status.ToString();
                    Assert.That(auth.Completed, Is.True, auth.Error?.Code);
                    Assert.That(status.Status, Is.EqualTo(AuthStatus.Valid));
                }
                finally
                {
                    Directory.CreateDirectory("Logs");
                    File.WriteAllText("Logs/ClassLinkAuthBackendLive.json",JsonUtility.ToJson(report,true));
                }
            }
        }

        private sealed class RecordingTransport : IAuthHttpTransport
        {
            private readonly UnityAuthTransport native = new UnityAuthTransport();
            internal Reply Last;
            public async Task<AuthHttpResponse> PostAsync(string url,string json,CancellationToken token)
            {
                var response = await native.PostAsync(url,json,token);
                // Only response status/period fields are recorded; never request credentials/device IDs.
                Last = new Reply { http = response.StatusCode };
                try { JsonUtility.FromJsonOverwrite(response.Body,Last); } catch (ArgumentException) { }
                return response;
            }
        }
        [Serializable] private sealed class Report
        {
            public string utc, server, setError, mappedStatus;
            public long statusValidationHttp, setValidationHttp;
            public bool positiveProbePerformed, setCompleted;
            public Reply set, status;
        }
        [Serializable] private sealed class Reply
        {
            public long http;
            public int return_code;
            public ReplyData data;
        }
        [Serializable] private sealed class ReplyData
        {
            public int result_code, offline_valid_day;
            public string valid_start_date, valid_end_date;
        }
#endif
    }
}
