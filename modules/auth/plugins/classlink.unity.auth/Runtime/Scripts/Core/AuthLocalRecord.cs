using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClassLink.Unity.Auth
{
    public sealed class AuthLocalRecord
    {
        public string AuthCode { get; }
        public string DeviceId { get; }
        public AuthGrant Grant { get; }
        public AuthLocalRecord(string authCode, string deviceId, AuthGrant grant)
        { AuthCode = authCode; DeviceId = deviceId; Grant = grant; }
        public bool Matches(string deviceId) => AuthRequest.IsValidCode(AuthCode)
            && !string.IsNullOrWhiteSpace(DeviceId) && string.Equals(DeviceId, deviceId, StringComparison.Ordinal);
        public bool HasValidGrant => Grant != null && Grant.IsValid;
    }

    public interface IAuthStore
    {
        Task<AuthLocalRecord> LoadAsync(CancellationToken cancellationToken);
        Task SaveAsync(AuthLocalRecord record, CancellationToken cancellationToken);
        Task ClearAsync(CancellationToken cancellationToken);
    }
    public interface IAuthEnvironment
    {
        string DeviceId { get; }
        bool NetworkAvailable { get; }
        DateTimeOffset UtcNow { get; }
        void Quit();
    }
}
