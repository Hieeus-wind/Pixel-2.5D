using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;

namespace Aetherlands.Persistence
{
    public sealed class LocalJsonAuthService : IAuthService
    {
        internal const string AccountsFileName = "accounts.json";
        public const int MaxFailedLoginAttempts = 5;
        public const int LockoutSeconds = 60;

        const string RecoveryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        readonly AtomicJsonFileStore store;
        readonly IAccountSaveService saveService;
        readonly Func<DateTime> utcNowProvider;

        public AccountSummary CurrentAccount { get; private set; }

        public LocalJsonAuthService(
            AtomicJsonFileStore fileStore,
            IAccountSaveService accountSaveService,
            Func<DateTime> utcNowProvider = null)
        {
            store = fileStore ?? throw new ArgumentNullException(nameof(fileStore));
            saveService = accountSaveService ?? throw new ArgumentNullException(nameof(accountSaveService));
            this.utcNowProvider = utcNowProvider ?? (() => DateTime.UtcNow);
        }

        public AuthResult Register(string username, string password)
        {
            return RegisterInternal(username, password, false, -1, null, out _);
        }

        public AuthResult Register(
            string username,
            string password,
            int securityQuestionId,
            string securityAnswer,
            out string oneTimeRecoveryCode)
        {
            return RegisterInternal(username, password, true, securityQuestionId, securityAnswer, out oneTimeRecoveryCode);
        }

        AuthResult RegisterInternal(
            string username,
            string password,
            bool requireRecoverySetup,
            int securityQuestionId,
            string securityAnswer,
            out string oneTimeRecoveryCode)
        {
            oneTimeRecoveryCode = string.Empty;

            if (!PasswordHasher.ValidateUsername(username, out string cleanName, out string userErr))
            {
                return AuthResult.Fail("invalid_username", userErr);
            }

            if (!PasswordHasher.ValidatePassword(password, out string passErr))
            {
                return AuthResult.Fail("invalid_password", passErr);
            }

            string normalizedAnswer = string.Empty;
            if (requireRecoverySetup)
            {
                if (securityQuestionId < 0 || securityQuestionId >= SecurityQuestions.Presets.Length)
                {
                    return AuthResult.Fail("invalid_security_question", "Please select a valid security question.");
                }

                normalizedAnswer = NormalizeSecurityAnswer(securityAnswer);
                if (normalizedAnswer.Length < 2)
                {
                    return AuthResult.Fail("invalid_security_answer", "Security answer must be at least 2 characters.");
                }
            }

            var db = LoadDatabase();
            string normalized = cleanName.ToLowerInvariant();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, normalized, StringComparison.Ordinal))
                {
                    return AuthResult.Fail("username_taken", $"Username '{cleanName}' is already registered.");
                }
            }

            PasswordHasher.CreateHash(password, out string hash, out string salt);
            string now = utcNowProvider().ToString("O");
            // Never auto-promote registering players to Admin; the project owner assigns the sole Admin explicitly via Admin Control Center.
            AccountRole assignedRole = AccountRole.Player;

            var record = new AccountRecord
            {
                SchemaVersion = PersistenceSchema.CurrentVersion,
                AccountId = Guid.NewGuid().ToString("N"),
                Username = cleanName,
                NormalizedUsername = normalized,
                PasswordHash = hash,
                PasswordSalt = salt,
                CreatedUtc = now,
                LastLoginUtc = now,
                Role = assignedRole,
                IsBanned = false,
                BanReason = string.Empty,
                SecurityQuestionId = requireRecoverySetup ? securityQuestionId : -1,
                SecurityAnswerHash = string.Empty,
                SecurityAnswerSalt = string.Empty,
                RecoveryCodeHash = string.Empty,
                RecoveryCodeSalt = string.Empty,
                TempResetCodeHash = string.Empty,
                TempResetCodeSalt = string.Empty,
                TempResetExpiresUtc = string.Empty,
                MustChangePassword = false,
                FailedLoginAttempts = 0,
                LockoutUntilUtc = string.Empty
            };

            if (requireRecoverySetup)
            {
                PasswordHasher.CreateHash(normalizedAnswer, out string answerHash, out string answerSalt);
                record.SecurityAnswerHash = answerHash;
                record.SecurityAnswerSalt = answerSalt;

                oneTimeRecoveryCode = GenerateRecoveryCode();
                PasswordHasher.CreateHash(NormalizeRecoveryCode(oneTimeRecoveryCode), out string recHash, out string recSalt);
                record.RecoveryCodeHash = recHash;
                record.RecoveryCodeSalt = recSalt;
            }

            db.Accounts.Add(record);
            if (!store.TryWrite(AccountsFileName, db))
            {
                oneTimeRecoveryCode = string.Empty;
                return AuthResult.Fail("storage_error", "Could not save account data.");
            }

            CurrentAccount = ToSummary(record);
            return AuthResult.Ok(CurrentAccount, $"Welcome, {record.Username}!");
        }

        public AuthResult Login(string username, string password, bool rememberMe)
        {
            if (!PasswordHasher.ValidateUsername(username, out string cleanName, out string userErr))
            {
                return AuthResult.Fail("invalid_username", userErr);
            }

            if (string.IsNullOrEmpty(password))
            {
                return AuthResult.Fail("invalid_password", "Please enter your password.");
            }

            var db = LoadDatabase();
            AccountRecord found = FindByNormalizedUsername(db, cleanName.ToLowerInvariant());
            if (found == null)
            {
                return AuthResult.Fail("invalid_credentials", "Invalid username or password.");
            }

            if (found.IsBanned)
            {
                return BuildBannedResult(found);
            }

            DateTime nowUtc = utcNowProvider();
            if (IsLockedOut(found, nowUtc, out int remainingSeconds))
            {
                return AuthResult.Fail("account_locked", $"Too many failed login attempts. Try again in {remainingSeconds}s.");
            }

            if (!PasswordHasher.Verify(password, found.PasswordHash, found.PasswordSalt))
            {
                found.FailedLoginAttempts++;
                if (found.FailedLoginAttempts >= MaxFailedLoginAttempts)
                {
                    found.LockoutUntilUtc = nowUtc.AddSeconds(LockoutSeconds).ToString("O");
                    store.TryWrite(AccountsFileName, db);
                    return AuthResult.Fail("account_locked", $"Too many failed login attempts. Account locked for {LockoutSeconds} seconds.");
                }

                store.TryWrite(AccountsFileName, db);
                return AuthResult.Fail("invalid_credentials", "Invalid username or password.");
            }

            found.FailedLoginAttempts = 0;
            found.LockoutUntilUtc = string.Empty;
            found.LastLoginUtc = nowUtc.ToString("O");
            store.TryWrite(AccountsFileName, db);

            CurrentAccount = ToSummary(found);

            var pref = saveService.LoadSessionPreference();
            if (rememberMe)
            {
                pref.RememberedAccountId = found.AccountId;
                pref.RememberedUsername = found.Username;
            }
            else if (string.Equals(pref.RememberedAccountId, found.AccountId, StringComparison.Ordinal))
            {
                pref.RememberedAccountId = string.Empty;
                pref.RememberedUsername = string.Empty;
            }
            saveService.SaveSessionPreference(pref);

            return AuthResult.Ok(CurrentAccount, $"Signed in as {found.Username}.");
        }

        public AuthResult LoginAsGuest(string guestTag)
        {
            string scope = AtomicJsonFileStore.SanitizeFileSegment(string.IsNullOrWhiteSpace(guestTag) ? AtomicJsonFileStore.ResolveMppmProfileScope() : guestTag);
            CurrentAccount = new AccountSummary
            {
                AccountId = "guest_" + scope,
                Username = scope == "default" ? "Guest" : "Guest_" + scope,
                IsGuest = true,
                Role = AccountRole.Player,
                MustChangePassword = false,
                IsBanned = false,
                BanReason = string.Empty
            };
            return AuthResult.Ok(CurrentAccount, $"Playing as {CurrentAccount.Username}.");
        }

        public void Logout()
        {
            CurrentAccount = null;
            var pref = saveService.LoadSessionPreference();
            pref.RememberedAccountId = string.Empty;
            saveService.SaveSessionPreference(pref);
        }

        public bool TryRestoreRememberedAccount(out AccountSummary account)
        {
            account = null;
            var pref = saveService.LoadSessionPreference();
            if (pref == null || string.IsNullOrWhiteSpace(pref.RememberedAccountId))
            {
                return false;
            }

            var db = LoadDatabase();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                var rec = db.Accounts[i];
                if (string.Equals(rec.AccountId, pref.RememberedAccountId, StringComparison.Ordinal))
                {
                    if (rec.IsBanned)
                    {
                        CurrentAccount = null;
                        return false;
                    }

                    account = ToSummary(rec);
                    CurrentAccount = account;
                    return true;
                }
            }

            return false;
        }

        public bool TryGetRecoveryChallenge(
            string username,
            out int securityQuestionId,
            out bool hasSecurityQuestion,
            out bool hasRecoveryCode)
        {
            securityQuestionId = -1;
            hasSecurityQuestion = false;
            hasRecoveryCode = false;

            if (string.IsNullOrWhiteSpace(username))
            {
                return false;
            }

            var db = LoadDatabase();
            AccountRecord found = FindByNormalizedUsername(db, username.Trim().ToLowerInvariant());
            if (found == null)
            {
                return false;
            }

            hasSecurityQuestion =
                !string.IsNullOrEmpty(found.SecurityAnswerHash) &&
                !string.IsNullOrEmpty(found.SecurityAnswerSalt) &&
                found.SecurityQuestionId >= 0 &&
                found.SecurityQuestionId < SecurityQuestions.Presets.Length;

            securityQuestionId = hasSecurityQuestion ? found.SecurityQuestionId : -1;

            bool hasPersonalCode =
                !string.IsNullOrEmpty(found.RecoveryCodeHash) &&
                !string.IsNullOrEmpty(found.RecoveryCodeSalt);

            bool hasTempCode = HasValidTempResetToken(found, utcNowProvider());
            hasRecoveryCode = hasPersonalCode || hasTempCode;
            return true;
        }

        public AuthResult ResetPasswordWithSecurityAnswer(string username, string securityAnswer, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return AuthResult.Fail("invalid_username", "Please enter your username.");
            }

            if (!PasswordHasher.ValidatePassword(newPassword, out string passErr))
            {
                return AuthResult.Fail("invalid_password", passErr);
            }

            var db = LoadDatabase();
            AccountRecord found = FindByNormalizedUsername(db, username.Trim().ToLowerInvariant());
            if (found == null)
            {
                return AuthResult.Fail("account_not_found", "Account not found.");
            }

            if (found.IsBanned)
            {
                return BuildBannedResult(found);
            }

            if (string.IsNullOrEmpty(found.SecurityAnswerHash) || string.IsNullOrEmpty(found.SecurityAnswerSalt))
            {
                return AuthResult.Fail("no_security_question", "No security question is configured for this account.");
            }

            string normalizedAnswer = NormalizeSecurityAnswer(securityAnswer);
            if (!PasswordHasher.Verify(normalizedAnswer, found.SecurityAnswerHash, found.SecurityAnswerSalt))
            {
                return AuthResult.Fail("invalid_security_answer", "Security answer is incorrect.");
            }

            PasswordHasher.CreateHash(newPassword, out string hash, out string salt);
            found.PasswordHash = hash;
            found.PasswordSalt = salt;
            found.FailedLoginAttempts = 0;
            found.LockoutUntilUtc = string.Empty;
            found.MustChangePassword = false;

            if (!store.TryWrite(AccountsFileName, db))
            {
                return AuthResult.Fail("storage_error", "Could not save updated password.");
            }

            var summary = ToSummary(found);
            SyncCurrentAccountIfMatches(summary);
            return AuthResult.Ok(summary, "Password reset successfully.");
        }

        public AuthResult ResetPasswordWithRecoveryCode(
            string username,
            string code,
            string newPassword,
            out string newOneTimeRecoveryCode)
        {
            newOneTimeRecoveryCode = string.Empty;

            if (string.IsNullOrWhiteSpace(username))
            {
                return AuthResult.Fail("invalid_username", "Please enter your username.");
            }

            if (string.IsNullOrWhiteSpace(code))
            {
                return AuthResult.Fail("invalid_recovery_code", "Please enter your recovery or reset code.");
            }

            if (!PasswordHasher.ValidatePassword(newPassword, out string passErr))
            {
                return AuthResult.Fail("invalid_password", passErr);
            }

            var db = LoadDatabase();
            AccountRecord found = FindByNormalizedUsername(db, username.Trim().ToLowerInvariant());
            if (found == null)
            {
                return AuthResult.Fail("account_not_found", "Account not found.");
            }

            if (found.IsBanned)
            {
                return BuildBannedResult(found);
            }

            string normalizedCode = NormalizeRecoveryCode(code);
            DateTime nowUtc = utcNowProvider();

            // Path 1: User's one-time recovery code (rotates on use)
            if (!string.IsNullOrEmpty(found.RecoveryCodeHash) &&
                !string.IsNullOrEmpty(found.RecoveryCodeSalt) &&
                PasswordHasher.Verify(normalizedCode, found.RecoveryCodeHash, found.RecoveryCodeSalt))
            {
                PasswordHasher.CreateHash(newPassword, out string passHash, out string passSalt);
                found.PasswordHash = passHash;
                found.PasswordSalt = passSalt;

                newOneTimeRecoveryCode = GenerateRecoveryCode();
                PasswordHasher.CreateHash(NormalizeRecoveryCode(newOneTimeRecoveryCode), out string recHash, out string recSalt);
                found.RecoveryCodeHash = recHash;
                found.RecoveryCodeSalt = recSalt;

                found.FailedLoginAttempts = 0;
                found.LockoutUntilUtc = string.Empty;
                found.MustChangePassword = false;

                if (!store.TryWrite(AccountsFileName, db))
                {
                    newOneTimeRecoveryCode = string.Empty;
                    return AuthResult.Fail("storage_error", "Could not save updated password.");
                }

                var summary = ToSummary(found);
                SyncCurrentAccountIfMatches(summary);
                return AuthResult.Ok(summary, "Password reset. Save your new one-time recovery code.");
            }

            // Path 2: Admin-issued temporary reset token (consumed on use)
            if (!string.IsNullOrEmpty(found.TempResetCodeHash) &&
                !string.IsNullOrEmpty(found.TempResetCodeSalt) &&
                PasswordHasher.Verify(normalizedCode, found.TempResetCodeHash, found.TempResetCodeSalt))
            {
                if (!TryParseUtc(found.TempResetExpiresUtc, out DateTime expiresUtc) || nowUtc > expiresUtc)
                {
                    return AuthResult.Fail("reset_token_expired", "Temporary reset code has expired. Request a new one from an admin.");
                }

                PasswordHasher.CreateHash(newPassword, out string passHash, out string passSalt);
                found.PasswordHash = passHash;
                found.PasswordSalt = passSalt;
                found.TempResetCodeHash = string.Empty;
                found.TempResetCodeSalt = string.Empty;
                found.TempResetExpiresUtc = string.Empty;
                found.MustChangePassword = false;
                found.FailedLoginAttempts = 0;
                found.LockoutUntilUtc = string.Empty;

                if (!store.TryWrite(AccountsFileName, db))
                {
                    return AuthResult.Fail("storage_error", "Could not save updated password.");
                }

                var summary = ToSummary(found);
                SyncCurrentAccountIfMatches(summary);
                return AuthResult.Ok(summary, "Password reset using temporary admin token.");
            }

            return AuthResult.Fail("invalid_recovery_code", "Invalid recovery or reset code.");
        }

        public AuthResult ChangePassword(string accountId, string currentPassword, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                return AuthResult.Fail("account_not_found", "Account not found.");
            }

            if (string.IsNullOrEmpty(currentPassword))
            {
                return AuthResult.Fail("invalid_credentials", "Please enter your current password.");
            }

            if (!PasswordHasher.ValidatePassword(newPassword, out string passErr))
            {
                return AuthResult.Fail("invalid_password", passErr);
            }

            var db = LoadDatabase();
            AccountRecord found = null;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].AccountId, accountId, StringComparison.Ordinal))
                {
                    found = db.Accounts[i];
                    break;
                }
            }

            if (found == null)
            {
                return AuthResult.Fail("account_not_found", "Account not found.");
            }

            if (found.IsBanned)
            {
                return BuildBannedResult(found);
            }

            if (!PasswordHasher.Verify(currentPassword, found.PasswordHash, found.PasswordSalt))
            {
                return AuthResult.Fail("invalid_credentials", "Current password is incorrect.");
            }

            PasswordHasher.CreateHash(newPassword, out string hash, out string salt);
            found.PasswordHash = hash;
            found.PasswordSalt = salt;
            found.MustChangePassword = false;
            found.FailedLoginAttempts = 0;
            found.LockoutUntilUtc = string.Empty;

            if (!store.TryWrite(AccountsFileName, db))
            {
                return AuthResult.Fail("storage_error", "Could not save updated password.");
            }

            var summary = ToSummary(found);
            SyncCurrentAccountIfMatches(summary);
            return AuthResult.Ok(summary, "Password changed successfully.");
        }

        internal static string GenerateRecoveryCode()
        {
            byte[] bytes = new byte[8];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            char[] chars = new char[9];
            for (int i = 0; i < 4; i++)
            {
                chars[i] = RecoveryAlphabet[bytes[i] % RecoveryAlphabet.Length];
            }
            chars[4] = '-';
            for (int i = 0; i < 4; i++)
            {
                chars[5 + i] = RecoveryAlphabet[bytes[4 + i] % RecoveryAlphabet.Length];
            }
            return new string(chars);
        }

        internal static string NormalizeRecoveryCode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var buffer = new char[raw.Length];
            int count = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == '-' || char.IsWhiteSpace(ch))
                {
                    continue;
                }
                buffer[count++] = char.ToUpperInvariant(ch);
            }
            return new string(buffer, 0, count);
        }

        internal static string NormalizeSecurityAnswer(string raw)
        {
            return raw == null ? string.Empty : raw.Trim().ToLowerInvariant();
        }

        internal static bool TryParseUtc(string isoUtc, out DateTime parsedUtc)
        {
            parsedUtc = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(isoUtc))
            {
                return false;
            }

            return DateTime.TryParse(
                isoUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out parsedUtc);
        }

        static bool HasValidTempResetToken(AccountRecord record, DateTime nowUtc)
        {
            if (record == null ||
                string.IsNullOrEmpty(record.TempResetCodeHash) ||
                string.IsNullOrEmpty(record.TempResetCodeSalt))
            {
                return false;
            }

            return TryParseUtc(record.TempResetExpiresUtc, out DateTime expiresUtc) && nowUtc <= expiresUtc;
        }

        static bool IsLockedOut(AccountRecord record, DateTime nowUtc, out int remainingSeconds)
        {
            remainingSeconds = 0;
            if (record == null || !TryParseUtc(record.LockoutUntilUtc, out DateTime lockoutUntil))
            {
                return false;
            }

            if (nowUtc < lockoutUntil)
            {
                remainingSeconds = Math.Max(1, (int)Math.Ceiling((lockoutUntil - nowUtc).TotalSeconds));
                return true;
            }

            // Lockout window elapsed; reset counter so user gets a fresh window
            record.FailedLoginAttempts = 0;
            record.LockoutUntilUtc = string.Empty;
            return false;
        }

        static AuthResult BuildBannedResult(AccountRecord record)
        {
            string reason = string.IsNullOrWhiteSpace(record.BanReason)
                ? "Account is banned."
                : $"Account is banned: {record.BanReason}";
            return AuthResult.Fail("account_banned", reason);
        }

        static AccountSummary ToSummary(AccountRecord record)
        {
            return new AccountSummary
            {
                AccountId = record.AccountId,
                Username = record.Username,
                IsGuest = false,
                Role = record.Role,
                MustChangePassword = record.MustChangePassword,
                IsBanned = record.IsBanned,
                BanReason = record.BanReason ?? string.Empty
            };
        }

        void SyncCurrentAccountIfMatches(AccountSummary updated)
        {
            if (CurrentAccount != null &&
                updated != null &&
                string.Equals(CurrentAccount.AccountId, updated.AccountId, StringComparison.Ordinal))
            {
                CurrentAccount = updated;
            }
        }

        static AccountRecord FindByNormalizedUsername(AccountDatabaseDto db, string normalizedUsername)
        {
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, normalizedUsername, StringComparison.Ordinal))
                {
                    return db.Accounts[i];
                }
            }
            return null;
        }

        AccountDatabaseDto LoadDatabase()
        {
            var db = store.ReadOrDefault(
                AccountsFileName,
                () => new AccountDatabaseDto(),
                dto => dto.SchemaVersion == PersistenceSchema.CurrentVersion && dto.Accounts != null);
            if (db.Accounts == null) db.Accounts = new List<AccountRecord>();
            return db;
        }
    }
}
