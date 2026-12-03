using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace ClassLink.Unity.Auth
{
    internal enum AuthTransportFailure { None, Unavailable, Other }

    internal readonly struct AuthHttpResponse
    {
        internal readonly long StatusCode;
        internal readonly string Body;
        internal readonly AuthTransportFailure Failure;
        internal AuthHttpResponse(long statusCode, string body, AuthTransportFailure failure = AuthTransportFailure.None)
        { StatusCode = statusCode; Body = body; Failure = failure; }
    }

    internal interface IAuthHttpTransport
    {
        Task<AuthHttpResponse> PostAsync(string url, string json, CancellationToken token);
    }

    // Unity APIs and abort/dispose run on the caller's Unity main-thread context.
    internal sealed class UnityAuthTransport : IAuthHttpTransport
    {
        internal const int TimeoutSeconds = 15;

        internal static UnityWebRequest CreateRequest(string url, string json)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Accept", "application/json");
            request.timeout = TimeoutSeconds;
            request.redirectLimit = 0; // Do not forward a code/device ID to a redirected endpoint.
            return request; // Platform TLS certificate validation stays enabled.
        }

        public async Task<AuthHttpResponse> PostAsync(string url, string json, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using (var request = CreateRequest(url, json))
            {
                try
                {
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        token.ThrowIfCancellationRequested();
                        await Task.Yield();
                    }
                    token.ThrowIfCancellationRequested();
                    var failure = AuthTransportFailure.None;
                    if (request.result == UnityWebRequest.Result.ConnectionError)
                        failure = IsCertificateError(request.error) ? AuthTransportFailure.Other : AuthTransportFailure.Unavailable;
                    else if (request.result != UnityWebRequest.Result.Success)
                        failure = AuthTransportFailure.Other;
                    return new AuthHttpResponse(request.responseCode, request.downloadHandler.text, failure);
                }
                finally
                {
                    if (!request.isDone) request.Abort();
                }
            }
        }

        private static bool IsCertificateError(string error) => !string.IsNullOrEmpty(error) &&
            (error.IndexOf("certificate", StringComparison.OrdinalIgnoreCase) >= 0 ||
             error.IndexOf("SSL", StringComparison.OrdinalIgnoreCase) >= 0 ||
             error.IndexOf("TLS", StringComparison.OrdinalIgnoreCase) >= 0);
    }
}
