using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    // Versioned encrypt-then-MAC envelope. Never decrypt unauthenticated ciphertext.
    public sealed class EncryptedAuthStore : IAuthStore
    {
        private const string Key = "3bc57884-bb4d-46c5-90b5-d211fabaf94e";
#if CLASSLINK_AUTH_VALIDATION_DEMO && DEVELOPMENT_BUILD
        private const string BuildScope = "validation-demo";
#elif BACKEND_DEV
        private const string BuildScope = "development";
#else
        private const string BuildScope = "production";
#endif
        private const int Iterations = 100000;
        private const int HeaderSize = 36; // CLA1 + random salt + IV
        private const int TagSize = 32;
        private const int MaxFileSize = 16384;
        private readonly string path;
        private readonly string deviceId;
        private readonly string applicationId;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);

        [Serializable]
        private sealed class Document
        {
            public int version;
            public string authCode;
            public string deviceId;
            public string authenticatedAt;
            public string expiresAt;
            public int offlineCompletionAllowanceDays;
        }

        public EncryptedAuthStore(string path, string deviceId, string applicationId)
        {
            this.path = path ?? throw new ArgumentNullException(nameof(path));
            this.deviceId = deviceId;
            this.applicationId = !string.IsNullOrWhiteSpace(applicationId) ? applicationId : throw new ArgumentException("Application identity is required.",nameof(applicationId));
        }

        public async Task<AuthLocalRecord> LoadAsync(CancellationToken cancellationToken)
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                var plain = await Task.Run(() =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!File.Exists(path)) return null;
                    if (new FileInfo(path).Length > MaxFileSize) return null;
                    try { return Decrypt(File.ReadAllBytes(path)); }
                    catch (CryptographicException) { return null; }
                }, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (plain == null) return null;
                Document document;
                try { document = JsonUtility.FromJson<Document>(plain); }
                catch (ArgumentException) { return null; }
                if (document == null || document.version != 1
                    || !DateTimeOffset.TryParseExact(document.authenticatedAt, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var authenticated)
                    || !DateTimeOffset.TryParseExact(document.expiresAt, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expires)) return null;
                var record = new AuthLocalRecord(document.authCode, document.deviceId, new AuthGrant(authenticated, expires, document.offlineCompletionAllowanceDays));
                return record.Matches(deviceId) && record.HasValidGrant ? record : null;
            }
            finally { gate.Release(); }
        }

        public async Task SaveAsync(AuthLocalRecord record, CancellationToken cancellationToken)
        {
            if (record == null || !record.Matches(deviceId) || !record.HasValidGrant)
                throw new ArgumentException("A device-bound authentication grant is required.", nameof(record));
            var plain = JsonUtility.ToJson(new Document { version = 1, authCode = record.AuthCode, deviceId = record.DeviceId,
                authenticatedAt = record.Grant.AuthenticatedAt.ToString("O", CultureInfo.InvariantCulture),
                expiresAt = record.Grant.ExpiresAt.ToString("O", CultureInfo.InvariantCulture), offlineCompletionAllowanceDays = record.Grant.OfflineCompletionAllowanceDays });
            await gate.WaitAsync(cancellationToken);
            try
            {
                await Task.Run(() =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var bytes = Encrypt(plain);
                    if (bytes.Length > MaxFileSize) throw new CryptographicException("Authentication cache is too large.");
                    var directory = Path.GetDirectoryName(Path.GetFullPath(path));
                    Directory.CreateDirectory(directory);
                    var temporary = Path.Combine(directory, Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
                    try
                    {
                        using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
                        cancellationToken.ThrowIfCancellationRequested();
                        if (File.Exists(path)) File.Replace(temporary, path, null);
                        else File.Move(temporary, path);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }, cancellationToken);
            }
            finally { gate.Release(); }
        }

        public async Task ClearAsync(CancellationToken cancellationToken)
        {
            await gate.WaitAsync(cancellationToken);
            try { cancellationToken.ThrowIfCancellationRequested(); File.Delete(path); }
            finally { gate.Release(); }
        }

        private byte[] Derive(byte[] salt)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) throw new CryptographicException("Device identity is unavailable.");
            var device = Encoding.UTF8.GetBytes(deviceId + "\0" + applicationId + "\0" + BuildScope);
            var combined = new byte[device.Length + salt.Length];
            Buffer.BlockCopy(device, 0, combined, 0, device.Length);
            Buffer.BlockCopy(salt, 0, combined, device.Length, salt.Length);
            using (var sha = SHA256.Create())
            using (var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(Key), sha.ComputeHash(combined), Iterations, HashAlgorithmName.SHA256))
                return kdf.GetBytes(64);
        }

        private byte[] Encrypt(string plain)
        {
            var salt = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            var keys = Derive(salt);
            try
            {
                using (var aes = Aes.Create())
                {
                    aes.Key = Part(keys, 0, 32); aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7; aes.GenerateIV();
                    var input = Encoding.UTF8.GetBytes(plain);
                    byte[] cipher;
                    using (var encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(input, 0, input.Length);
                    var envelope = new byte[HeaderSize + cipher.Length + TagSize];
                    Buffer.BlockCopy(Encoding.ASCII.GetBytes("CLA1"), 0, envelope, 0, 4);
                    Buffer.BlockCopy(salt, 0, envelope, 4, 16);
                    Buffer.BlockCopy(aes.IV, 0, envelope, 20, 16);
                    Buffer.BlockCopy(cipher, 0, envelope, HeaderSize, cipher.Length);
                    using (var mac = new HMACSHA256(Part(keys, 32, 32)))
                        Buffer.BlockCopy(mac.ComputeHash(envelope, 0, envelope.Length - TagSize), 0, envelope, envelope.Length - TagSize, TagSize);
                    return envelope;
                }
            }
            finally { Array.Clear(keys, 0, keys.Length); }
        }

        private string Decrypt(byte[] bytes)
        {
            if (bytes.Length < HeaderSize + 16 + TagSize || bytes.Length > MaxFileSize
                || Encoding.ASCII.GetString(bytes, 0, 4) != "CLA1" || (bytes.Length - HeaderSize - TagSize) % 16 != 0)
                throw new CryptographicException("Invalid authentication cache.");
            var keys = Derive(Part(bytes, 4, 16));
            try
            {
                byte[] tag;
                using (var mac = new HMACSHA256(Part(keys, 32, 32))) tag = mac.ComputeHash(bytes, 0, bytes.Length - TagSize);
                var difference = 0;
                for (var i = 0; i < TagSize; i++) difference |= tag[i] ^ bytes[bytes.Length - TagSize + i];
                if (difference != 0) throw new CryptographicException("Invalid authentication cache.");
                using (var aes = Aes.Create())
                {
                    aes.Key = Part(keys, 0, 32); aes.IV = Part(bytes, 20, 16); aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                    using (var decryptor = aes.CreateDecryptor())
                        return Encoding.UTF8.GetString(decryptor.TransformFinalBlock(bytes, HeaderSize, bytes.Length - HeaderSize - TagSize));
                }
            }
            finally { Array.Clear(keys, 0, keys.Length); }
        }

        private static byte[] Part(byte[] input, int offset, int length)
        { var output = new byte[length]; Buffer.BlockCopy(input, offset, output, 0, length); return output; }
    }
}
