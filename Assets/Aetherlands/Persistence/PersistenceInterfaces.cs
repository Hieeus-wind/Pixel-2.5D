using System.Collections.Generic;

namespace Aetherlands.Persistence
{
    /// <summary>
    /// Abstraction for account authentication. Swappable from LocalJsonAuthService
    /// to an online backend (Supabase / PlayFab / REST) without modifying UI or gameplay.
    /// </summary>
    public interface IAuthService
    {
        AccountSummary CurrentAccount { get; }
        AuthResult Register(string username, string password);
        AuthResult Register(string username, string password, int securityQuestionId, string securityAnswer, out string oneTimeRecoveryCode);
        AuthResult Login(string username, string password, bool rememberMe);
        AuthResult LoginAsGuest(string guestTag);
        void Logout();
        bool TryRestoreRememberedAccount(out AccountSummary account);
        bool TryGetRecoveryChallenge(string username, out int securityQuestionId, out bool hasSecurityQuestion, out bool hasRecoveryCode);
        AuthResult ResetPasswordWithSecurityAnswer(string username, string securityAnswer, string newPassword);
        AuthResult ResetPasswordWithRecoveryCode(string username, string code, string newPassword, out string newOneTimeRecoveryCode);
        AuthResult ChangePassword(string accountId, string currentPassword, string newPassword);
    }

    /// <summary>
    /// Abstraction for local/online administrative operations, character moderation,
    /// audit logging, and backup/restore snapshots.
    /// </summary>
    public interface IAdminService
    {
        IReadOnlyList<AccountRecord> ListAccounts(string searchFilter = null);
        bool SetAccountRole(string actor, string surface, string accountId, AccountRole role, out string message);
        bool SetAccountBan(string actor, string surface, string accountId, bool banned, string reason, out string message);
        bool IssuePasswordResetToken(string actor, string surface, string accountId, out string tempCode, out string message);
        bool DeleteAccount(string actor, string surface, string accountId, out string message);
        IReadOnlyList<CharacterSlotData> GetAccountCharacters(string accountId);
        bool UpdateCharacterStats(string actor, string surface, string accountId, string characterId, int level, int xp, int gold, int hp, int mana, string lastZoneId, out string message);
        bool GrantItemToCharacter(string actor, string surface, string accountId, string characterId, string itemId, int quantity, out string message);
        bool RemoveItemFromCharacter(string actor, string surface, string accountId, string characterId, string itemId, int quantity, out string message);
        bool SetCharacterEquipment(string actor, string surface, string accountId, string characterId, string weaponId, string armorId, string accessoryId, out string message);
        bool ResetCharacterInventory(string actor, string surface, string accountId, string characterId, out string message);
        void RecordAudit(string actor, string surface, string action, string targetId, string details);
        IReadOnlyList<AdminAuditEntry> GetAuditLog(int maxEntries = 200);
        bool CreateBackupSnapshot(string actor, string surface, out AdminBackupInfo info, out string message);
        IReadOnlyList<AdminBackupInfo> ListBackups();
        bool RestoreBackupSnapshot(string actor, string surface, string backupId, out string message);
    }

    /// <summary>
    /// Abstraction for character slot persistence and session preferences.
    /// </summary>
    public interface IAccountSaveService
    {
        IReadOnlyList<CharacterSlotData> LoadCharacters(string accountId);
        bool SaveCharacter(string accountId, CharacterSlotData character);
        bool DeleteCharacter(string accountId, string characterId);
        SessionPreference LoadSessionPreference();
        bool SaveSessionPreference(SessionPreference preference);
    }
}
