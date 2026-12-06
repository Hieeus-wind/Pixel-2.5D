using System;
using System.Collections.Generic;
using Aetherlands.Character;

namespace Aetherlands.Persistence
{
    public static class PersistenceSchema
    {
        public const int CurrentVersion = 1;
        public const int MaxCharacterSlots = 4;
        public const int InventorySlotCount = 36;
        public const string DefaultZoneId = "coastal_crossing";
        public const string DefaultPortalId = "default";
    }

    public enum AccountRole
    {
        Player = 0,
        Admin = 1
    }

    public static class SecurityQuestions
    {
        public static readonly string[] Presets =
        {
            "What is your first pet's name?",
            "What city were you born in?",
            "What is your favorite coastal fish?",
            "What was your childhood nickname?",
            "What is your favorite fantasy weapon?"
        };

        public static string GetLabel(int id)
        {
            return id >= 0 && id < Presets.Length ? Presets[id] : string.Empty;
        }
    }

    [Serializable]
    public sealed class AccountSummary
    {
        public string AccountId;
        public string Username;
        public bool IsGuest;
        public AccountRole Role;
        public bool MustChangePassword;
        public bool IsBanned;
        public string BanReason;
    }

    public readonly struct AuthResult
    {
        public readonly bool Success;
        public readonly string ErrorCode;
        public readonly string Message;
        public readonly AccountSummary Account;

        public AuthResult(bool success, string errorCode, string message, AccountSummary account)
        {
            Success = success;
            ErrorCode = errorCode ?? string.Empty;
            Message = message ?? string.Empty;
            Account = account;
        }

        public static AuthResult Ok(AccountSummary account, string message = "Signed in.")
            => new AuthResult(true, string.Empty, message, account);

        public static AuthResult Fail(string code, string message)
            => new AuthResult(false, code, message, null);
    }

    [Serializable]
    public sealed class AccountRecord
    {
        public int SchemaVersion = PersistenceSchema.CurrentVersion;
        public string AccountId;
        public string Username;
        public string NormalizedUsername;
        public string PasswordHash;
        public string PasswordSalt;
        public string CreatedUtc;
        public string LastLoginUtc;
        public AccountRole Role;
        public bool IsBanned;
        public string BanReason;
        public int SecurityQuestionId;
        public string SecurityAnswerHash;
        public string SecurityAnswerSalt;
        public string RecoveryCodeHash;
        public string RecoveryCodeSalt;
        public string TempResetCodeHash;
        public string TempResetCodeSalt;
        public string TempResetExpiresUtc;
        public bool MustChangePassword;
        public int FailedLoginAttempts;
        public string LockoutUntilUtc;
    }

    [Serializable]
    public sealed class AdminAuditEntry
    {
        public string TimestampUtc;
        public string ActorUsername;
        public string Surface;
        public string Action;
        public string TargetId;
        public string Details;
    }

    [Serializable]
    public sealed class AdminAuditDatabase
    {
        public int SchemaVersion = PersistenceSchema.CurrentVersion;
        public List<AdminAuditEntry> Entries = new List<AdminAuditEntry>();
    }

    [Serializable]
    public sealed class AdminBackupInfo
    {
        public string BackupId;
        public string CreatedUtc;
        public string DirectoryPath;
        public int FileCount;
    }

    [Serializable]
    public sealed class AccountDatabaseDto
    {
        public int SchemaVersion = PersistenceSchema.CurrentVersion;
        public List<AccountRecord> Accounts = new List<AccountRecord>();
    }

    [Serializable]
    public struct InventorySlotDto
    {
        public string ItemId;
        public int Quantity;
    }

    [Serializable]
    public sealed class CharacterSlotData
    {
        public int SchemaVersion = PersistenceSchema.CurrentVersion;
        public string CharacterId;
        public int SlotIndex;
        public string DisplayName;
        public CharacterAppearanceData Appearance;
        public string LastZoneId = PersistenceSchema.DefaultZoneId;
        public string LastPortalId = PersistenceSchema.DefaultPortalId;
        public int Level = 1;
        public int Xp;
        public int Hp = 100;
        public int Mana = 50;
        public int Gold = 50;
        public int SelectedHotbarIndex;
        public string EquippedWeaponId = string.Empty;
        public string EquippedArmorId = string.Empty;
        public string EquippedAccessoryId = string.Empty;
        public InventorySlotDto[] InventorySlots = new InventorySlotDto[PersistenceSchema.InventorySlotCount];
        public string UpdatedUtc;

        public static CharacterSlotData CreateNew(int slotIndex, string displayName, CharacterAppearanceData appearance)
        {
            var data = new CharacterSlotData
            {
                SchemaVersion = PersistenceSchema.CurrentVersion,
                CharacterId = Guid.NewGuid().ToString("N"),
                SlotIndex = slotIndex,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Traveler" : displayName.Trim(),
                Appearance = appearance.Sanitized(),
                LastZoneId = PersistenceSchema.DefaultZoneId,
                LastPortalId = PersistenceSchema.DefaultPortalId,
                Level = 1,
                Xp = 0,
                Hp = 100,
                Mana = 50,
                Gold = 50,
                SelectedHotbarIndex = 0,
                InventorySlots = new InventorySlotDto[PersistenceSchema.InventorySlotCount],
                UpdatedUtc = DateTime.UtcNow.ToString("O")
            };

            // Starter loadout: Fishing Rod in slot 0, 2 Coastal Potions in slot 1
            data.InventorySlots[0] = new InventorySlotDto { ItemId = "fishing_rod", Quantity = 1 };
            data.InventorySlots[1] = new InventorySlotDto { ItemId = "coastal_potion", Quantity = 2 };
            return data;
        }
    }

    [Serializable]
    public sealed class CharacterDatabaseDto
    {
        public int SchemaVersion = PersistenceSchema.CurrentVersion;
        public string AccountId;
        public List<CharacterSlotData> Characters = new List<CharacterSlotData>();
    }

    [Serializable]
    public sealed class SessionPreference
    {
        public int SchemaVersion = PersistenceSchema.CurrentVersion;
        public string RememberedAccountId;
        public string RememberedUsername;
        public string LastChannelName = "Harbor-1";
        public string LastRegion = "asia";
        public string LastZoneId = PersistenceSchema.DefaultZoneId;
    }
}
