using System;
using System.Collections.Generic;

namespace Aetherlands.Persistence
{
    public sealed class LocalJsonAuthService : IAuthService
    {
        const string AccountsFileName = "accounts.json";

        readonly AtomicJsonFileStore store;
        readonly IAccountSaveService saveService;

        public AccountSummary CurrentAccount { get; private set; }

        public LocalJsonAuthService(AtomicJsonFileStore fileStore, IAccountSaveService accountSaveService)
        {
            store = fileStore ?? throw new ArgumentNullException(nameof(fileStore));
            saveService = accountSaveService ?? throw new ArgumentNullException(nameof(accountSaveService));
        }

        public AuthResult Register(string username, string password)
        {
            if (!PasswordHasher.ValidateUsername(username, out string cleanName, out string userErr))
            {
                return AuthResult.Fail("invalid_username", userErr);
            }

            if (!PasswordHasher.ValidatePassword(password, out string passErr))
            {
                return AuthResult.Fail("invalid_password", passErr);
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
            string now = DateTime.UtcNow.ToString("O");
            var record = new AccountRecord
            {
                SchemaVersion = PersistenceSchema.CurrentVersion,
                AccountId = Guid.NewGuid().ToString("N"),
                Username = cleanName,
                NormalizedUsername = normalized,
                PasswordHash = hash,
                PasswordSalt = salt,
                CreatedUtc = now,
                LastLoginUtc = now
            };

            db.Accounts.Add(record);
            if (!store.TryWrite(AccountsFileName, db))
            {
                return AuthResult.Fail("storage_error", "Could not save account data.");
            }

            CurrentAccount = new AccountSummary
            {
                AccountId = record.AccountId,
                Username = record.Username,
                IsGuest = false
            };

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
            string normalized = cleanName.ToLowerInvariant();
            AccountRecord found = null;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, normalized, StringComparison.Ordinal))
                {
                    found = db.Accounts[i];
                    break;
                }
            }

            if (found == null || !PasswordHasher.Verify(password, found.PasswordHash, found.PasswordSalt))
            {
                return AuthResult.Fail("invalid_credentials", "Invalid username or password.");
            }

            found.LastLoginUtc = DateTime.UtcNow.ToString("O");
            store.TryWrite(AccountsFileName, db);

            CurrentAccount = new AccountSummary
            {
                AccountId = found.AccountId,
                Username = found.Username,
                IsGuest = false
            };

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
                IsGuest = true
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
                if (string.Equals(db.Accounts[i].AccountId, pref.RememberedAccountId, StringComparison.Ordinal))
                {
                    account = new AccountSummary
                    {
                        AccountId = db.Accounts[i].AccountId,
                        Username = db.Accounts[i].Username,
                        IsGuest = false
                    };
                    CurrentAccount = account;
                    return true;
                }
            }

            return false;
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
