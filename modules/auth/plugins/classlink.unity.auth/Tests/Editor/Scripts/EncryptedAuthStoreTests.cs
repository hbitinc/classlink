using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ClassLink.Unity.Auth.Editor.Tests
{
    public sealed class EncryptedAuthStoreTests
    {
        private string directory;
        private string path;
        private readonly DateTimeOffset authenticated = new DateTimeOffset(2026,12,1,0,0,0,TimeSpan.Zero);
        private AuthLocalRecord Record(string code = "123456") => new AuthLocalRecord(code, "device-private-A", new AuthGrant(authenticated, authenticated.AddDays(30),1));
        [SetUp] public void Setup()
        {
            directory = Path.GetFullPath(Path.Combine("Library", "AuthCryptoTests", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(directory); path = Path.Combine(directory,"auth.cache");
        }
        [TearDown] public void Cleanup()
        {
            foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }
        [Test] public async Task RoundTripEncryptsAllFieldsUsesRandomEnvelopeAndAtomicallyReplaces()
        {
            var store = new EncryptedAuthStore(path,"device-private-A","test.application"); await store.SaveAsync(Record(),CancellationToken.None);
            var first = File.ReadAllBytes(path); var text = Encoding.UTF8.GetString(first);
            Assert.That(text, Does.Not.Contain("123456")); Assert.That(text, Does.Not.Contain("device-private-A"));
            var restored = await store.LoadAsync(CancellationToken.None);
            Assert.That(restored.AuthCode, Is.EqualTo("123456")); Assert.That(restored.DeviceId, Is.EqualTo("device-private-A"));
            Assert.That(restored.Grant.AuthenticatedAt, Is.EqualTo(authenticated)); Assert.That(restored.Grant.ExpiresAt, Is.EqualTo(authenticated.AddDays(30)));
            Assert.That(restored.Grant.OfflineCompletionAllowanceDays, Is.EqualTo(1));
            await store.SaveAsync(Record(),CancellationToken.None); Assert.That(File.ReadAllBytes(path).SequenceEqual(first), Is.False);
            await store.SaveAsync(Record("654321"),CancellationToken.None);
            Assert.That((await store.LoadAsync(CancellationToken.None)).AuthCode, Is.EqualTo("654321"));
            Assert.That(Directory.GetFiles(directory,"*.tmp"), Is.Empty);
            await store.ClearAsync(CancellationToken.None); Assert.That(await store.LoadAsync(CancellationToken.None), Is.Null);
        }
        [Test] public async Task WrongDeviceAndTamperedHeaderSaltIvCiphertextOrMacAreRejected()
        {
            var store = new EncryptedAuthStore(path,"device-private-A","test.application"); await store.SaveAsync(Record(),CancellationToken.None);
            Assert.That(await new EncryptedAuthStore(path,"device-private-B","test.application").LoadAsync(CancellationToken.None), Is.Null);
            Assert.That(await new EncryptedAuthStore(path,"device-private-A","other.application").LoadAsync(CancellationToken.None), Is.Null);
            var original = File.ReadAllBytes(path);
            foreach (var index in new[] {0,4,20,36,original.Length-1})
            {
                var corrupt = (byte[])original.Clone(); corrupt[index] ^= 1; File.WriteAllBytes(path,corrupt);
                Assert.That(await store.LoadAsync(CancellationToken.None), Is.Null, "Tamper offset "+index);
            }
            File.WriteAllBytes(path,new byte[20000]); Assert.That(await store.LoadAsync(CancellationToken.None), Is.Null);
        }
        [Test] public async Task CancelledOrInvalidSaveCannotReplaceAValidGrant()
        {
            var store = new EncryptedAuthStore(path,"device-private-A","test.application"); await store.SaveAsync(Record(),CancellationToken.None);
            var original = File.ReadAllBytes(path);
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                Assert.CatchAsync<OperationCanceledException>(async () => await store.SaveAsync(Record("654321"),cancel.Token));
            }
            Assert.ThrowsAsync<ArgumentException>(async () => await store.SaveAsync(new AuthLocalRecord("123456","another-device",Record().Grant),CancellationToken.None));
            Assert.That(File.ReadAllBytes(path).SequenceEqual(original), Is.True);
        }
    }
}
