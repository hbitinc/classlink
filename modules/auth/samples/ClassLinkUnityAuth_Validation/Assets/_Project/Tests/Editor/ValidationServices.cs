using System;
using System.Threading;
using System.Threading.Tasks;
using ClassLink.Unity.Auth;

public sealed class ValidationEnvironment : IAuthEnvironment
{
    public string DeviceId { get; set; } = "validation-device";
    public bool NetworkAvailable { get; set; } = true;
    public DateTimeOffset? Now;
    public DateTimeOffset UtcNow => Now ?? DateTimeOffset.UtcNow;
    public int QuitCount;
    public void Quit() { QuitCount++; }
}
public sealed class ValidationMemoryStore : IAuthStore
{
    public AuthLocalRecord Record;
    public Task<AuthLocalRecord> LoadAsync(CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.FromResult(Record); }
    public Task SaveAsync(AuthLocalRecord record, CancellationToken token) { token.ThrowIfCancellationRequested(); Record = record; return Task.CompletedTask; }
    public Task ClearAsync(CancellationToken token) { token.ThrowIfCancellationRequested(); Record = null; return Task.CompletedTask; }
}
