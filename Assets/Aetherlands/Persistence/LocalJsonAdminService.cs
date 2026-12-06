using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Aetherlands.Persistence
{
    public sealed class LocalJsonAdminService : IAdminService
    {
        const string AuditFileName = "admin_audit.json";
        const string BackupsFolderName = "backups";
        const int MaxAuditEntries = 2000;
        const int MaxStackPerSlot = 99;
        public const int TempResetTokenExpiryMinutes = 30;

        readonly AtomicJsonFileStore store;
        readonly IAccountSaveService saveService;
        readonly Func<DateTime> utcNowProvider;

        public LocalJsonAdminService(
            AtomicJsonFileStore fileStore,
            IAccountSaveService accountSaveService = null,
            Func<DateTime> utcNowProvider = null)
        {
            store = fileStore ?? throw new ArgumentNullException(nameof(fileStore));
            saveService = accountSaveService ?? new LocalJsonSaveService(store);
            this.utcNowProvider = utcNowProvider ?? (() => DateTime.UtcNow);
        }

        public IReadOnlyList<AccountRecord> ListAccounts(string searchFilter = null)
        {
            var db = LoadAccountsDatabase();
            var result = new List<AccountRecord>(db.Accounts.Count);
            string filter = string.IsNullOrWhiteSpace(searchFilter) ? null : searchFilter.Trim();

            for (int i = 0; i < db.Accounts.Count; i++)
            {
                var rec = db.Accounts[i];
                if (filter != null)
                {
                    bool matchesUser = rec.Username != null &&
                                       rec.Username.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchesId = rec.AccountId != null &&
                                     rec.AccountId.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchesUser && !matchesId)
                    {
                        continue;
                    }
                }
                result.Add(rec);
            }

            return result;
        }

        public bool SetAccountRole(string actor, string surface, string accountId, AccountRole role, out string message)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                message = "Invalid account ID.";
                return false;
            }

            var db = LoadAccountsDatabase();
            AccountRecord rec = FindAccountById(db, accountId);
            if (rec == null)
            {
                message = "Account not found.";
                return false;
            }

            AccountRole previous = rec.Role;
            string demotedNames = string.Empty;
            if (role == AccountRole.Admin)
            {
                // Enforce sole-admin policy: at most one account may hold AccountRole.Admin at any time.
                for (int i = 0; i < db.Accounts.Count; i++)
                {
                    var other = db.Accounts[i];
                    if (other != null &&
                        !string.Equals(other.AccountId, rec.AccountId, StringComparison.Ordinal) &&
                        other.Role == AccountRole.Admin)
                    {
                        other.Role = AccountRole.Player;
                        demotedNames = string.IsNullOrEmpty(demotedNames)
                            ? other.Username
                            : demotedNames + ", " + other.Username;
                    }
                }
            }

            rec.Role = role;
            if (!store.TryWrite(LocalJsonAuthService.AccountsFileName, db))
            {
                message = "Failed to save account role.";
                return false;
            }

            string detail = string.IsNullOrEmpty(demotedNames)
                ? $"Username={rec.Username}; {previous} -> {role}"
                : $"Username={rec.Username}; {previous} -> {role}; DemotedPreviousAdmin={demotedNames}";
            RecordAudit(actor, surface, "SetAccountRole", rec.AccountId, detail);
            message = string.IsNullOrEmpty(demotedNames)
                ? $"Updated role for '{rec.Username}' to {role}."
                : $"Set '{rec.Username}' as sole Admin (demoted: {demotedNames}).";
            return true;
        }

        public bool SetAccountBan(string actor, string surface, string accountId, bool banned, string reason, out string message)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                message = "Invalid account ID.";
                return false;
            }

            var db = LoadAccountsDatabase();
            AccountRecord rec = FindAccountById(db, accountId);
            if (rec == null)
            {
                message = "Account not found.";
                return false;
            }

            string cleanReason = banned ? (reason ?? string.Empty).Trim() : string.Empty;
            rec.IsBanned = banned;
            rec.BanReason = cleanReason;

            if (!store.TryWrite(LocalJsonAuthService.AccountsFileName, db))
            {
                message = "Failed to save ban state.";
                return false;
            }

            RecordAudit(actor, surface, banned ? "BanAccount" : "UnbanAccount", rec.AccountId,
                banned ? $"Username={rec.Username}; Reason={cleanReason}" : $"Username={rec.Username}");
            message = banned
                ? $"Banned '{rec.Username}'."
                : $"Unbanned '{rec.Username}'.";
            return true;
        }

        public bool IssuePasswordResetToken(string actor, string surface, string accountId, out string tempCode, out string message)
        {
            tempCode = string.Empty;

            if (string.IsNullOrWhiteSpace(accountId))
            {
                message = "Invalid account ID.";
                return false;
            }

            var db = LoadAccountsDatabase();
            AccountRecord rec = FindAccountById(db, accountId);
            if (rec == null)
            {
                message = "Account not found.";
                return false;
            }

            tempCode = LocalJsonAuthService.GenerateRecoveryCode();
            PasswordHasher.CreateHash(
                LocalJsonAuthService.NormalizeRecoveryCode(tempCode),
                out string hash,
                out string salt);

            DateTime expiresUtc = utcNowProvider().AddMinutes(TempResetTokenExpiryMinutes);
            rec.TempResetCodeHash = hash;
            rec.TempResetCodeSalt = salt;
            rec.TempResetExpiresUtc = expiresUtc.ToString("O");
            rec.MustChangePassword = true;

            if (!store.TryWrite(LocalJsonAuthService.AccountsFileName, db))
            {
                tempCode = string.Empty;
                message = "Failed to save temporary reset token.";
                return false;
            }

            // Never log plaintext token in audit log
            RecordAudit(actor, surface, "IssuePasswordResetToken", rec.AccountId,
                $"Username={rec.Username}; ExpiresUtc={rec.TempResetExpiresUtc}");
            message = $"Issued temporary reset token for '{rec.Username}' (valid {TempResetTokenExpiryMinutes}m).";
            return true;
        }

        public bool DeleteAccount(string actor, string surface, string accountId, out string message)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                message = "Invalid account ID.";
                return false;
            }

            var db = LoadAccountsDatabase();
            int index = -1;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].AccountId, accountId, StringComparison.Ordinal))
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                message = "Account not found.";
                return false;
            }

            string username = db.Accounts[index].Username;
            db.Accounts.RemoveAt(index);

            if (!store.TryWrite(LocalJsonAuthService.AccountsFileName, db))
            {
                message = "Failed to save updated account database.";
                return false;
            }

            // Clean up associated character save files if present
            string charFile = store.GetPath("chars_" + AtomicJsonFileStore.SanitizeFileSegment(accountId) + ".json");
            TryDeleteFileQuietly(charFile);
            TryDeleteFileQuietly(charFile + ".bak");

            RecordAudit(actor, surface, "DeleteAccount", accountId, $"Username={username}");
            message = $"Deleted account '{username}'.";
            return true;
        }

        public IReadOnlyList<CharacterSlotData> GetAccountCharacters(string accountId)
        {
            return saveService.LoadCharacters(accountId);
        }

        public bool UpdateCharacterStats(
            string actor,
            string surface,
            string accountId,
            string characterId,
            int level,
            int xp,
            int gold,
            int hp,
            int mana,
            string lastZoneId,
            out string message)
        {
            if (!TryFindCharacter(accountId, characterId, out CharacterSlotData character))
            {
                message = "Character not found.";
                return false;
            }

            character.Level = Math.Max(1, level);
            character.Xp = Math.Max(0, xp);
            character.Gold = Math.Max(0, gold);
            character.Hp = Math.Max(1, hp);
            character.Mana = Math.Max(0, mana);
            if (!string.IsNullOrWhiteSpace(lastZoneId))
            {
                character.LastZoneId = lastZoneId.Trim();
            }

            if (!saveService.SaveCharacter(accountId, character))
            {
                message = "Failed to save character stats.";
                return false;
            }

            RecordAudit(actor, surface, "UpdateCharacterStats", $"{accountId}:{characterId}",
                $"Lv={character.Level}, XP={character.Xp}, Gold={character.Gold}, HP={character.Hp}, MP={character.Mana}, Zone={character.LastZoneId}");
            message = $"Updated stats for '{character.DisplayName}'.";
            return true;
        }

        public bool GrantItemToCharacter(
            string actor,
            string surface,
            string accountId,
            string characterId,
            string itemId,
            int quantity,
            out string message)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
            {
                message = "Item ID and positive quantity are required.";
                return false;
            }

            if (!TryFindCharacter(accountId, characterId, out CharacterSlotData character))
            {
                message = "Character not found.";
                return false;
            }

            EnsureInventoryArray(character);
            string cleanItemId = itemId.Trim();
            int remaining = quantity;

            // Stack into existing matching slots first
            for (int i = 0; i < character.InventorySlots.Length && remaining > 0; i++)
            {
                var slot = character.InventorySlots[i];
                if (string.Equals(slot.ItemId, cleanItemId, StringComparison.Ordinal) && slot.Quantity < MaxStackPerSlot)
                {
                    int add = Math.Min(remaining, MaxStackPerSlot - slot.Quantity);
                    slot.Quantity += add;
                    character.InventorySlots[i] = slot;
                    remaining -= add;
                }
            }

            // Place remainder into empty slots
            for (int i = 0; i < character.InventorySlots.Length && remaining > 0; i++)
            {
                var slot = character.InventorySlots[i];
                if (string.IsNullOrWhiteSpace(slot.ItemId) || slot.Quantity <= 0)
                {
                    int add = Math.Min(remaining, MaxStackPerSlot);
                    character.InventorySlots[i] = new InventorySlotDto
                    {
                        ItemId = cleanItemId,
                        Quantity = add
                    };
                    remaining -= add;
                }
            }

            int granted = quantity - remaining;
            if (granted <= 0)
            {
                message = "Character inventory is full.";
                return false;
            }

            if (!saveService.SaveCharacter(accountId, character))
            {
                message = "Failed to save character inventory.";
                return false;
            }

            RecordAudit(actor, surface, "GrantItem", $"{accountId}:{characterId}",
                $"Item={cleanItemId} x{granted}");
            message = $"Granted {cleanItemId} x{granted} to '{character.DisplayName}'.";
            return true;
        }

        public bool RemoveItemFromCharacter(
            string actor,
            string surface,
            string accountId,
            string characterId,
            string itemId,
            int quantity,
            out string message)
        {
            if (string.IsNullOrWhiteSpace(itemId) || quantity <= 0)
            {
                message = "Item ID and positive quantity are required.";
                return false;
            }

            if (!TryFindCharacter(accountId, characterId, out CharacterSlotData character))
            {
                message = "Character not found.";
                return false;
            }

            EnsureInventoryArray(character);
            string cleanItemId = itemId.Trim();
            int remaining = quantity;

            for (int i = 0; i < character.InventorySlots.Length && remaining > 0; i++)
            {
                var slot = character.InventorySlots[i];
                if (string.Equals(slot.ItemId, cleanItemId, StringComparison.Ordinal) && slot.Quantity > 0)
                {
                    int take = Math.Min(remaining, slot.Quantity);
                    slot.Quantity -= take;
                    if (slot.Quantity <= 0)
                    {
                        slot.ItemId = string.Empty;
                        slot.Quantity = 0;
                    }
                    character.InventorySlots[i] = slot;
                    remaining -= take;
                }
            }

            int removed = quantity - remaining;
            if (removed <= 0)
            {
                message = $"Item '{cleanItemId}' not found in inventory.";
                return false;
            }

            if (!saveService.SaveCharacter(accountId, character))
            {
                message = "Failed to save character inventory.";
                return false;
            }

            RecordAudit(actor, surface, "RemoveItem", $"{accountId}:{characterId}",
                $"Item={cleanItemId} x{removed}");
            message = $"Removed {cleanItemId} x{removed} from '{character.DisplayName}'.";
            return true;
        }

        public bool SetCharacterEquipment(
            string actor,
            string surface,
            string accountId,
            string characterId,
            string weaponId,
            string armorId,
            string accessoryId,
            out string message)
        {
            if (!TryFindCharacter(accountId, characterId, out CharacterSlotData character))
            {
                message = "Character not found.";
                return false;
            }

            character.EquippedWeaponId = weaponId == null ? string.Empty : weaponId.Trim();
            character.EquippedArmorId = armorId == null ? string.Empty : armorId.Trim();
            character.EquippedAccessoryId = accessoryId == null ? string.Empty : accessoryId.Trim();

            if (!saveService.SaveCharacter(accountId, character))
            {
                message = "Failed to save character equipment.";
                return false;
            }

            RecordAudit(actor, surface, "SetCharacterEquipment", $"{accountId}:{characterId}",
                $"Weapon={character.EquippedWeaponId}, Armor={character.EquippedArmorId}, Accessory={character.EquippedAccessoryId}");
            message = $"Updated equipment for '{character.DisplayName}'.";
            return true;
        }

        public bool ResetCharacterInventory(
            string actor,
            string surface,
            string accountId,
            string characterId,
            out string message)
        {
            if (!TryFindCharacter(accountId, characterId, out CharacterSlotData character))
            {
                message = "Character not found.";
                return false;
            }

            character.InventorySlots = new InventorySlotDto[PersistenceSchema.InventorySlotCount];
            character.InventorySlots[0] = new InventorySlotDto { ItemId = "fishing_rod", Quantity = 1 };
            character.InventorySlots[1] = new InventorySlotDto { ItemId = "coastal_potion", Quantity = 2 };
            character.EquippedWeaponId = string.Empty;
            character.EquippedArmorId = string.Empty;
            character.EquippedAccessoryId = string.Empty;
            character.SelectedHotbarIndex = 0;

            if (!saveService.SaveCharacter(accountId, character))
            {
                message = "Failed to reset character inventory.";
                return false;
            }

            RecordAudit(actor, surface, "ResetCharacterInventory", $"{accountId}:{characterId}",
                $"Character={character.DisplayName}");
            message = $"Reset inventory for '{character.DisplayName}' to starter loadout.";
            return true;
        }

        public void RecordAudit(string actor, string surface, string action, string targetId, string details)
        {
            var db = LoadAuditDatabase();
            db.Entries.Add(new AdminAuditEntry
            {
                TimestampUtc = utcNowProvider().ToString("O"),
                ActorUsername = string.IsNullOrWhiteSpace(actor) ? "system" : actor.Trim(),
                Surface = string.IsNullOrWhiteSpace(surface) ? "unknown" : surface.Trim(),
                Action = string.IsNullOrWhiteSpace(action) ? "Unknown" : action.Trim(),
                TargetId = targetId ?? string.Empty,
                Details = details ?? string.Empty
            });

            if (db.Entries.Count > MaxAuditEntries)
            {
                db.Entries.RemoveRange(0, db.Entries.Count - MaxAuditEntries);
            }

            store.TryWrite(AuditFileName, db);
        }

        public IReadOnlyList<AdminAuditEntry> GetAuditLog(int maxEntries = 200)
        {
            if (maxEntries <= 0)
            {
                return Array.Empty<AdminAuditEntry>();
            }

            var db = LoadAuditDatabase();
            int count = Math.Min(maxEntries, db.Entries.Count);
            var result = new List<AdminAuditEntry>(count);
            for (int i = db.Entries.Count - 1; i >= db.Entries.Count - count; i--)
            {
                result.Add(db.Entries[i]);
            }
            return result;
        }

        public bool CreateBackupSnapshot(string actor, string surface, out AdminBackupInfo info, out string message)
        {
            info = null;
            try
            {
                Directory.CreateDirectory(store.RootDirectory);
                string backupsRoot = Path.Combine(store.RootDirectory, BackupsFolderName);
                Directory.CreateDirectory(backupsRoot);

                DateTime nowUtc = utcNowProvider();
                string baseId = nowUtc.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string backupId = baseId;
                string backupDir = Path.Combine(backupsRoot, backupId);
                int suffix = 1;
                while (Directory.Exists(backupDir))
                {
                    backupId = $"{baseId}_{suffix:D2}";
                    backupDir = Path.Combine(backupsRoot, backupId);
                    suffix++;
                }

                Directory.CreateDirectory(backupDir);
                string[] jsonFiles = Directory.GetFiles(store.RootDirectory, "*.json", SearchOption.TopDirectoryOnly);
                int copied = 0;
                for (int i = 0; i < jsonFiles.Length; i++)
                {
                    string fileName = Path.GetFileName(jsonFiles[i]);
                    File.Copy(jsonFiles[i], Path.Combine(backupDir, fileName), true);
                    copied++;
                }

                info = new AdminBackupInfo
                {
                    BackupId = backupId,
                    CreatedUtc = nowUtc.ToString("O"),
                    DirectoryPath = backupDir,
                    FileCount = copied
                };

                RecordAudit(actor, surface, "CreateBackupSnapshot", backupId, $"Files={copied}");
                message = $"Created backup '{backupId}' ({copied} files).";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Failed to create backup: {ex.Message}";
                return false;
            }
        }

        public IReadOnlyList<AdminBackupInfo> ListBackups()
        {
            string backupsRoot = Path.Combine(store.RootDirectory, BackupsFolderName);
            if (!Directory.Exists(backupsRoot))
            {
                return Array.Empty<AdminBackupInfo>();
            }

            string[] dirs = Directory.GetDirectories(backupsRoot);
            var list = new List<AdminBackupInfo>(dirs.Length);
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string id = Path.GetFileName(dir);
                int fileCount = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly).Length;
                string createdUtc = Directory.GetCreationTimeUtc(dir).ToString("O");
                if (id.Length >= 15 &&
                    DateTime.TryParseExact(
                        id.Substring(0, 15),
                        "yyyyMMdd_HHmmss",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out DateTime parsed))
                {
                    createdUtc = parsed.ToString("O");
                }

                list.Add(new AdminBackupInfo
                {
                    BackupId = id,
                    CreatedUtc = createdUtc,
                    DirectoryPath = dir,
                    FileCount = fileCount
                });
            }

            list.Sort((a, b) => string.Compare(b.BackupId, a.BackupId, StringComparison.Ordinal));
            return list;
        }

        public bool RestoreBackupSnapshot(string actor, string surface, string backupId, out string message)
        {
            if (string.IsNullOrWhiteSpace(backupId) ||
                !string.Equals(Path.GetFileName(backupId), backupId, StringComparison.Ordinal) ||
                backupId.Contains(".."))
            {
                message = "Invalid backup ID.";
                return false;
            }

            string backupDir = Path.Combine(store.RootDirectory, BackupsFolderName, backupId);
            if (!Directory.Exists(backupDir))
            {
                message = $"Backup '{backupId}' not found.";
                return false;
            }

            try
            {
                string[] backupFiles = Directory.GetFiles(backupDir, "*.json", SearchOption.TopDirectoryOnly);
                if (backupFiles.Length == 0)
                {
                    message = $"Backup '{backupId}' contains no JSON files.";
                    return false;
                }

                var backedUpNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < backupFiles.Length; i++)
                {
                    backedUpNames.Add(Path.GetFileName(backupFiles[i]));
                }

                // Remove stale character files created after the backup snapshot
                string[] currentCharFiles = Directory.GetFiles(store.RootDirectory, "chars_*.json", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < currentCharFiles.Length; i++)
                {
                    string name = Path.GetFileName(currentCharFiles[i]);
                    if (!backedUpNames.Contains(name))
                    {
                        TryDeleteFileQuietly(currentCharFiles[i]);
                        TryDeleteFileQuietly(currentCharFiles[i] + ".bak");
                    }
                }

                // Copy snapshot files into RootDirectory (preserving .bak of prior primary)
                for (int i = 0; i < backupFiles.Length; i++)
                {
                    string fileName = Path.GetFileName(backupFiles[i]);
                    string destPath = store.GetPath(fileName);
                    if (File.Exists(destPath))
                    {
                        File.Copy(destPath, destPath + ".bak", true);
                    }
                    File.Copy(backupFiles[i], destPath, true);
                }

                RecordAudit(actor, surface, "RestoreBackupSnapshot", backupId, $"RestoredFiles={backupFiles.Length}");
                message = $"Restored backup '{backupId}' ({backupFiles.Length} files).";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Failed to restore backup: {ex.Message}";
                return false;
            }
        }

        bool TryFindCharacter(string accountId, string characterId, out CharacterSlotData character)
        {
            character = null;
            if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(characterId))
            {
                return false;
            }

            var chars = saveService.LoadCharacters(accountId);
            for (int i = 0; i < chars.Count; i++)
            {
                if (string.Equals(chars[i].CharacterId, characterId, StringComparison.Ordinal))
                {
                    character = chars[i];
                    return true;
                }
            }
            return false;
        }

        static void EnsureInventoryArray(CharacterSlotData character)
        {
            if (character.InventorySlots == null || character.InventorySlots.Length != PersistenceSchema.InventorySlotCount)
            {
                var resized = new InventorySlotDto[PersistenceSchema.InventorySlotCount];
                if (character.InventorySlots != null)
                {
                    int len = Math.Min(character.InventorySlots.Length, resized.Length);
                    Array.Copy(character.InventorySlots, resized, len);
                }
                character.InventorySlots = resized;
            }
        }

        static AccountRecord FindAccountById(AccountDatabaseDto db, string accountId)
        {
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].AccountId, accountId, StringComparison.Ordinal))
                {
                    return db.Accounts[i];
                }
            }
            return null;
        }

        AccountDatabaseDto LoadAccountsDatabase()
        {
            var db = store.ReadOrDefault(
                LocalJsonAuthService.AccountsFileName,
                () => new AccountDatabaseDto(),
                dto => dto.SchemaVersion == PersistenceSchema.CurrentVersion && dto.Accounts != null);
            if (db.Accounts == null) db.Accounts = new List<AccountRecord>();
            return db;
        }

        AdminAuditDatabase LoadAuditDatabase()
        {
            var db = store.ReadOrDefault(
                AuditFileName,
                () => new AdminAuditDatabase(),
                dto => dto.SchemaVersion == PersistenceSchema.CurrentVersion && dto.Entries != null);
            if (db.Entries == null) db.Entries = new List<AdminAuditEntry>();
            return db;
        }

        static void TryDeleteFileQuietly(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignore cleanup failure
            }
        }
    }
}
