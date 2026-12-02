using System;
using System.Security.Cryptography;

namespace Aetherlands.Persistence
{
    public static class PasswordHasher
    {
        const int SaltBytes = 16;
        const int HashBytes = 32;
        const int Iterations = 10000;

        public static bool ValidateUsername(string raw, out string sanitized, out string error)
        {
            sanitized = raw == null ? string.Empty : raw.Trim();
            if (sanitized.Length < 3 || sanitized.Length > 16)
            {
                error = "Username must be 3 to 16 characters.";
                return false;
            }

            for (int i = 0; i < sanitized.Length; i++)
            {
                char ch = sanitized[i];
                bool ok = (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-';
                if (!ok)
                {
                    error = "Username may only contain letters, digits, '_' or '-'.";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        public static bool ValidatePassword(string password, out string error)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 4)
            {
                error = "Password must be at least 4 characters.";
                return false;
            }

            if (password.Length > 64)
            {
                error = "Password is too long (max 64 characters).";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public static bool ValidateCharacterName(string raw, out string sanitized, out string error)
        {
            sanitized = raw == null ? string.Empty : raw.Trim();
            if (sanitized.Length < 2 || sanitized.Length > 16)
            {
                error = "Character name must be 2 to 16 characters.";
                return false;
            }

            for (int i = 0; i < sanitized.Length; i++)
            {
                char ch = sanitized[i];
                bool ok = (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == ' ' || ch == '_' || ch == '-';
                if (!ok)
                {
                    error = "Name may only contain letters, digits, spaces, '_' or '-'.";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        public static void CreateHash(string password, out string hashBase64, out string saltBase64)
        {
            byte[] salt = new byte[SaltBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] hash = DeriveKey(password, salt);
            saltBase64 = Convert.ToBase64String(salt);
            hashBase64 = Convert.ToBase64String(hash);
        }

        public static bool Verify(string password, string expectedHashBase64, string saltBase64)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(expectedHashBase64) || string.IsNullOrEmpty(saltBase64))
            {
                return false;
            }

            try
            {
                byte[] salt = Convert.FromBase64String(saltBase64);
                byte[] expected = Convert.FromBase64String(expectedHashBase64);
                byte[] actual = DeriveKey(password, salt);
                return ConstantTimeEquals(actual, expected);
            }
            catch
            {
                return false;
            }
        }

        static byte[] DeriveKey(string password, byte[] salt)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(HashBytes);
            }
        }

        static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }

            return diff == 0;
        }
    }
}
