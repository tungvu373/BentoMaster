using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Bento.Persistence
{
    public static class SaveChecksum
    {
        internal const string EncryptedHeader = "BMENC1:";

        // Split key parts so no single plain-text secret literal exists in binary strings
        private static readonly byte[] KeySeedA = { 0x42, 0x65, 0x6E, 0x74, 0x6F, 0x2D, 0x48, 0x69, 0x6E, 0x6F, 0x6B, 0x69, 0x39, 0x37 };
        private static readonly byte[] KeySeedB = { 0x53, 0x61, 0x6B, 0x75, 0x72, 0x61, 0x23, 0x4D, 0x61, 0x73, 0x74, 0x65, 0x72, 0x21 };
        private static readonly byte[] AesKey = DeriveKey(0xA5);
        private static readonly byte[] HmacKey = DeriveKey(0x5A);

        public static string ComputeSha256Hex(string content)
        {
            if (content == null) content = string.Empty;
            using (var sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(content);
                byte[] hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool Verify(string content, string expectedHex)
        {
            if (string.IsNullOrWhiteSpace(expectedHex)) return false;
            string actual = ComputeSha256Hex(content);
            return string.Equals(actual, expectedHex.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Encrypt-then-MAC (AES-256-CBC with random 16-byte IV + HMAC-SHA256).
        /// Stops plain-text save editing (Coins, HasRemovedAds, OwnedThemes) on disk.
        /// </summary>
        public static byte[] EncryptEnvelope(string plainJson)
        {
            byte[] plainBytes = Encoding.UTF8.GetBytes(plainJson ?? string.Empty);
            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(iv);

            byte[] cipherBytes;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = AesKey;
                aes.IV = iv;
                using (var ms = new MemoryStream())
                using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                {
                    cs.Write(plainBytes, 0, plainBytes.Length);
                    cs.FlushFinalBlock();
                    cipherBytes = ms.ToArray();
                }
            }

            byte[] ivAndCipher = new byte[iv.Length + cipherBytes.Length];
            Buffer.BlockCopy(iv, 0, ivAndCipher, 0, iv.Length);
            Buffer.BlockCopy(cipherBytes, 0, ivAndCipher, iv.Length, cipherBytes.Length);

            byte[] tag;
            using (var hmac = new HMACSHA256(HmacKey))
                tag = hmac.ComputeHash(ivAndCipher);

            byte[] packed = new byte[ivAndCipher.Length + tag.Length];
            Buffer.BlockCopy(ivAndCipher, 0, packed, 0, ivAndCipher.Length);
            Buffer.BlockCopy(tag, 0, packed, ivAndCipher.Length, tag.Length);

            return Encoding.UTF8.GetBytes(EncryptedHeader + Convert.ToBase64String(packed));
        }

        public static bool TryDecryptEnvelope(string rawText, out string plainJson)
        {
            plainJson = null;
            if (string.IsNullOrEmpty(rawText) || !rawText.StartsWith(EncryptedHeader, StringComparison.Ordinal))
                return false;

            try
            {
                byte[] packed = Convert.FromBase64String(rawText.Substring(EncryptedHeader.Length).Trim());
                // Must hold at least 16-byte IV + 16-byte AES block + 32-byte HMAC tag
                if (packed.Length < 64) return false;

                int dataLen = packed.Length - 32;
                byte[] expectedTag;
                using (var hmac = new HMACSHA256(HmacKey))
                    expectedTag = hmac.ComputeHash(packed, 0, dataLen);

                if (!FixedTimeEquals(expectedTag, packed, dataLen))
                    return false;

                byte[] iv = new byte[16];
                Buffer.BlockCopy(packed, 0, iv, 0, 16);

                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = AesKey;
                    aes.IV = iv;
                    using (var ms = new MemoryStream(packed, 16, dataLen - 16))
                    using (var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Read))
                    using (var reader = new StreamReader(cs, Encoding.UTF8))
                    {
                        plainJson = reader.ReadToEnd();
                        return !string.IsNullOrEmpty(plainJson);
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        private static byte[] DeriveKey(byte domainSep)
        {
            byte[] buf = new byte[KeySeedA.Length + KeySeedB.Length + 1];
            for (int i = 0; i < KeySeedA.Length; i++)
                buf[i] = (byte)(KeySeedA[i] ^ domainSep);
            buf[KeySeedA.Length] = domainSep;
            for (int i = 0; i < KeySeedB.Length; i++)
                buf[KeySeedA.Length + 1 + i] = (byte)(KeySeedB[i] ^ (byte)(domainSep * 3));
            using (var sha = SHA256.Create())
                return sha.ComputeHash(buf);
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b, int bOffset)
        {
            if (a == null || b == null || b.Length - bOffset != a.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[bOffset + i];
            return diff == 0;
        }
    }
}
