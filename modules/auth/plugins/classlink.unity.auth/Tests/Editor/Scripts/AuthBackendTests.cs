using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace ClassLink.Unity.Auth.Editor.Tests
{
    public sealed class AuthBackendTests
    {
        private static readonly AuthRequest Request = new AuthRequest("123456", "device-\"\\한글");
        private const string ValidGrant = "{\"return_code\":200,\"data\":{\"result_code\":1,\"valid_start_date\":\"2026-12-01T00:00:00+09:00\",\"valid_end_date\":\"2026-12-31T00:00:00+09:00\",\"offline_valid_day\":7}}";

        [Test]
        public async Task UsesSelectedServerAndEscapedWireFieldNames()
        {
            var transport = new FakeTransport("{\"return_code\":200,\"data\":{\"result_code\":1}}");
            await new ClassLinkAuthBackend(transport).GetAuthStatusAsync(Request, CancellationToken.None);
#if BACKEND_DEV
            Assert.That(ClassLinkAuthBackend.ServerBaseUrl, Is.EqualTo("https://dev-api.metaclasslink.kr:8190"));
#else
            Assert.That(ClassLinkAuthBackend.ServerBaseUrl, Is.EqualTo("https://api.metaclasslink.kr:8190"));
#endif
            Assert.That(transport.Url, Is.EqualTo(ClassLinkAuthBackend.ServerBaseUrl + "/teb/cert/app/GetAuthStatus"));
            var body = JsonUtility.FromJson<WireRequest>(transport.Json);
            Assert.That(body.class_code, Is.EqualTo(Request.AuthCode));
            Assert.That(body.device_code, Is.EqualTo(Request.DeviceId));
            using (var native = UnityAuthTransport.CreateRequest(transport.Url, transport.Json))
            {
                Assert.That(native.method, Is.EqualTo("POST"));
                Assert.That(native.GetRequestHeader("Content-Type"), Is.EqualTo("application/json"));
                Assert.That(Encoding.UTF8.GetString(native.uploadHandler.data), Is.EqualTo(transport.Json));
                Assert.That(native.timeout, Is.EqualTo(15));
                Assert.That(native.redirectLimit, Is.Zero);
                Assert.That(native.certificateHandler, Is.Null);
            }
        }

        [TestCase(1, AuthStatus.Valid)]
        [TestCase(5, AuthStatus.Expired)]
        public async Task MapsOnlyDocumentedSuccessfulStatus(int result, AuthStatus expected)
        {
            var response = await new ClassLinkAuthBackend(new FakeTransport("{\"return_code\":200,\"data\":{\"result_code\":" + result + "}}"))
                .GetAuthStatusAsync(Request,CancellationToken.None);
            Assert.That(response.Succeeded, Is.True);
            Assert.That(response.Status, Is.EqualTo(expected));
        }

        [TestCase("null")]
        [TestCase("not json")]
        [TestCase("{}")]
        [TestCase("{\"return_code\":200}")]
        [TestCase("{\"return_code\":200,\"data\":null}")]
        [TestCase("{\"return_code\":200,\"data\":{\"result_code\":999}}")]
        [TestCase("{\"return_code\":500,\"data\":{\"result_code\":1}}")]
        public async Task MalformedOrUnknownResponsesNeverAuthorize(string json)
        {
            var backend = new ClassLinkAuthBackend(new FakeTransport(json));
            Assert.That((await backend.GetAuthStatusAsync(Request,CancellationToken.None)).Succeeded, Is.False);
            Assert.That((await backend.SetAuthAsync(Request,CancellationToken.None)).Completed, Is.False);
        }

        [Test]
        public async Task SetAuthMapsDatesAndAllowanceWithoutLocalTimezoneDependence()
        {
            var transport = new FakeTransport(ValidGrant);
            var result = await new ClassLinkAuthBackend(transport).SetAuthAsync(Request,CancellationToken.None);
            Assert.That(result.Completed, Is.True);
            Assert.That(transport.Url, Does.EndWith("/teb/cert/app/GetAppAuth"));
            Assert.That(result.Grant.AuthenticatedAt, Is.EqualTo(new DateTimeOffset(2026,11,30,15,0,0,TimeSpan.Zero)));
            Assert.That(result.Grant.ExpiresAt, Is.EqualTo(new DateTimeOffset(2026,12,30,15,0,0,TimeSpan.Zero)));
            Assert.That(result.Grant.OfflineCompletionAllowanceDays, Is.EqualTo(7));
        }

        [Test]
        public async Task ActualServerCalendarDatesKeepExpiryMinusAllowanceBoundary()
        {
            var json = ValidGrant.Replace("2026-12-01T00:00:00+09:00","2026-12-03")
                .Replace("2026-12-31T00:00:00+09:00","2033-12-03");
            var result = await new ClassLinkAuthBackend(new FakeTransport(json)).SetAuthAsync(Request,CancellationToken.None);
            Assert.That(result.Completed, Is.True);
            Assert.That(result.Grant.AuthenticatedAt, Is.EqualTo(new DateTimeOffset(2026,12,2,15,0,0,TimeSpan.Zero)));
            Assert.That(result.Grant.ExpiresAt, Is.EqualTo(new DateTimeOffset(2033,12,2,15,0,0,TimeSpan.Zero)));
            Assert.That(OfflineAuthPolicy.OfflineEnd(result.Grant), Is.EqualTo(new DateTimeOffset(2033,11,26,0,0,0,TimeSpan.FromHours(9))));
        }

        [Test]
        public async Task FailedStatusIsAnOrdinaryFailureNotExpiration()
        {
            var result = await new ClassLinkAuthBackend(new FakeTransport("{\"return_code\":200,\"data\":{\"result_code\":2}}"))
                .GetAuthStatusAsync(Request,CancellationToken.None);
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Status, Is.EqualTo(AuthStatus.Unknown));
            Assert.That(result.Error.Kind, Is.EqualTo(AuthErrorKind.Rejected));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public async Task SetAuthFailureUsingAndExpiredNeverBecomeSuccess(int result)
        {
            var json = ValidGrant.Replace("\"result_code\":1", "\"result_code\":" + result);
            var response = await new ClassLinkAuthBackend(new FakeTransport(json)).SetAuthAsync(Request,CancellationToken.None);
            Assert.That(response.Completed, Is.False);
            Assert.That(response.Grant, Is.Null);
        }

        [TestCase("\"offline_valid_day\":7", "\"unused\":7")]
        [TestCase("\"offline_valid_day\":7", "\"offline_valid_day\":-1")]
        [TestCase("2026-12-31T00:00:00+09:00", "2026-11-01T00:00:00+09:00")]
        [TestCase("2026-12-31T00:00:00+09:00", "2026-12-31 00:00:00")]
        public async Task MissingOrInvalidPeriodNeverProducesGrant(string before, string after)
        {
            var response = await new ClassLinkAuthBackend(new FakeTransport(ValidGrant.Replace(before,after)))
                .SetAuthAsync(Request,CancellationToken.None);
            Assert.That(response.Completed, Is.False);
        }

        [TestCase(400)]
        [TestCase(401)]
        [TestCase(403)]
        [TestCase(429)]
        [TestCase(500)]
        [TestCase(503)]
        public async Task HttpErrorsCannotEnableOfflineFallbackOrAuthorize(int status)
        {
            var response = await new ClassLinkAuthBackend(new FakeTransport(ValidGrant,status))
                .GetAuthStatusAsync(Request,CancellationToken.None);
            Assert.That(response.Succeeded, Is.False);
            Assert.That(response.Error.Kind, Is.Not.EqualTo(AuthErrorKind.Unavailable));
        }

        [Test]
        public async Task OnlyUnavailableTransportEnablesOfflinePolicy()
        {
            var response = await new ClassLinkAuthBackend(new FakeTransport(null,0,AuthTransportFailure.Unavailable))
                .GetAuthStatusAsync(Request,CancellationToken.None);
            Assert.That(response.Error.Kind, Is.EqualTo(AuthErrorKind.Unavailable));
            response = await new ClassLinkAuthBackend(new FakeTransport(null,0,AuthTransportFailure.Other))
                .GetAuthStatusAsync(Request,CancellationToken.None);
            Assert.That(response.Error.Kind, Is.Not.EqualTo(AuthErrorKind.Unavailable));
        }

        [Test]
        public async Task BadRequestsAndCancellationDoNotSendOrReturnSuccess()
        {
            var transport = new FakeTransport(ValidGrant);
            var backend = new ClassLinkAuthBackend(transport);
            Assert.That((await backend.SetAuthAsync(new AuthRequest("12345","device"),CancellationToken.None)).Completed, Is.False);
            Assert.That((await backend.SetAuthAsync(new AuthRequest("123456",""),CancellationToken.None)).Completed, Is.False);
            Assert.That(transport.Calls, Is.Zero);
            using (var source = new CancellationTokenSource())
            {
                source.Cancel();
                Assert.CatchAsync<OperationCanceledException>(() => backend.SetAuthAsync(Request,source.Token));
            }
            Assert.That(transport.Calls, Is.Zero);
            using (var source = new CancellationTokenSource())
            {
                transport.BeforeReply = source.Cancel;
                Assert.CatchAsync<OperationCanceledException>(() => backend.SetAuthAsync(Request,source.Token));
            }
        }

        [Serializable] private sealed class WireRequest { public string class_code; public string device_code; }
        private sealed class FakeTransport : IAuthHttpTransport
        {
            private readonly AuthHttpResponse response;
            internal string Url, Json;
            internal int Calls;
            internal Action BeforeReply;
            internal FakeTransport(string json,long status = 200,AuthTransportFailure failure = AuthTransportFailure.None)
            { response = new AuthHttpResponse(status,json,failure); }
            public Task<AuthHttpResponse> PostAsync(string url,string json,CancellationToken token)
            { Calls++; Url=url; Json=json; BeforeReply?.Invoke(); return Task.FromResult(response); }
        }
    }
}
