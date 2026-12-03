using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    public sealed class ClassLinkAuthBackend : IAuthBackend
    {
#if BACKEND_DEV
        public const string ServerBaseUrl = "https://dev-api.metaclasslink.kr:8190";
        internal const string CacheFileName = "auth-development.cache";
#else
        public const string ServerBaseUrl = "https://api.metaclasslink.kr:8190";
        internal const string CacheFileName = "auth.cache";
#endif
        private readonly IAuthHttpTransport transport;
        public ClassLinkAuthBackend() : this(new UnityAuthTransport()) { }
        internal ClassLinkAuthBackend(IAuthHttpTransport transport)
        { this.transport = transport ?? throw new ArgumentNullException(nameof(transport)); }

        public async Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken cancellationToken)
        {
            var response = await Send("/teb/cert/app/GetAuthStatus", request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var error = TransportError(response);
            if (error != null) return AuthStatusResponse.Failure(error);
            var wire = Read(response.Body);
            error = EnvelopeError(wire);
            if (error != null) return AuthStatusResponse.Failure(error);
            switch (wire.data.result_code)
            {
                case 1: return AuthStatusResponse.Success(AuthStatus.Valid);
                case 5: return AuthStatusResponse.Success(AuthStatus.Expired);
                default: return AuthStatusResponse.Failure(ResultError(wire.data));
            }
        }

        public async Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken cancellationToken)
        {
            var response = await Send("/teb/cert/app/GetAppAuth", request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var error = TransportError(response);
            if (error != null) return SetAuthResponse.Failure(error);
            var wire = Read(response.Body);
            error = EnvelopeError(wire);
            if (error != null) return SetAuthResponse.Failure(error);
            if (wire.data.result_code != 1) return SetAuthResponse.Failure(ResultError(wire.data));
            if (!TryReadDate(wire.data.valid_start_date, out var start) ||
                !TryReadDate(wire.data.valid_end_date, out var end) || wire.data.offline_valid_day < 0)
                return SetAuthResponse.Failure(new AuthError(AuthErrorKind.Other, "invalid_auth_period", "인증 결과의 사용기간을 확인할 수 없습니다."));
            var grant = new AuthGrant(start, end, wire.data.offline_valid_day);
            return grant.IsValid ? SetAuthResponse.Success(grant)
                : SetAuthResponse.Failure(new AuthError(AuthErrorKind.Other, "invalid_auth_period", "인증 결과의 사용기간을 확인할 수 없습니다."));
        }

        private Task<AuthHttpResponse> Send(string path, AuthRequest request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (request == null || !AuthRequest.IsValidCode(request.AuthCode) || string.IsNullOrWhiteSpace(request.DeviceId))
                return Task.FromResult(new AuthHttpResponse(400, null));
            return transport.PostAsync(ServerBaseUrl + path,
                JsonUtility.ToJson(new RequestBody { class_code = request.AuthCode, device_code = request.DeviceId }), token);
        }

        private static AuthError TransportError(AuthHttpResponse response)
        {
            if (response.Failure == AuthTransportFailure.Unavailable && response.StatusCode == 0)
                return new AuthError(AuthErrorKind.Unavailable, "network_unavailable", "서버에 연결할 수 없습니다. 인터넷 연결을 확인해 주세요.");
            if (response.Failure != AuthTransportFailure.None || response.StatusCode < 200 || response.StatusCode >= 300)
                return new AuthError(AuthErrorKind.Other, "http_" + response.StatusCode, "인증 서버 요청을 처리하지 못했습니다. 다시 시도해 주세요.");
            return null;
        }

        private static ResponseBody Read(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 65536) return null;
            try
            {
                // Overwrite preserves the -1 sentinel if offline_valid_day is absent.
                var wire = new ResponseBody();
                JsonUtility.FromJsonOverwrite(json, wire);
                return wire;
            }
            catch (ArgumentException) { return null; }
        }
        private static AuthError EnvelopeError(ResponseBody wire)
        {
            if (wire == null) return new AuthError(AuthErrorKind.Other, "invalid_json");
            if (wire.return_code != 200)
                return new AuthError(AuthErrorKind.Rejected, "api_return_" + wire.return_code, wire.return_message);
            return wire.data == null ? new AuthError(AuthErrorKind.Other, "missing_auth_data") : null;
        }
        private static AuthError ResultError(ResponseData data)
        {
            var code = data.result_code == 2 ? "invalid_code" : data.result_code == 3 ? "already_using"
                : data.result_code == 5 ? "expired_code" : "unknown_auth_result";
            return new AuthError(AuthErrorKind.Rejected, code, data.result_message);
        }

        internal static bool TryReadDate(string value, out DateTimeOffset date)
        {
            date = default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            // The API returns yyyy-MM-dd. Preserve the existing expiry-date boundary policy:
            // Korean calendar date at 00:00, not an invented end-of-day extension.
            if (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var calendar))
            {
                date = new DateTimeOffset(DateTime.SpecifyKind(calendar, DateTimeKind.Unspecified), TimeSpan.FromHours(9)).ToUniversalTime();
                return true;
            }
            var formats = new[] { "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", "yyyy-MM-dd'T'HH:mm:sszzz",
                "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", "yyyy-MM-dd'T'HH:mm:ss'Z'" };
            return DateTimeOffset.TryParseExact(value, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out date);
        }

        [Serializable] private sealed class RequestBody { public string class_code; public string device_code; }
        [Serializable] private sealed class ResponseBody
        {
            public int return_code;
            public string return_message;
            public ResponseData data = new ResponseData();
        }
        [Serializable] private sealed class ResponseData
        {
            public int result_code;
            public string result_message;
            public string valid_start_date;
            public string valid_end_date;
            public int offline_valid_day = -1;
        }
    }
}
