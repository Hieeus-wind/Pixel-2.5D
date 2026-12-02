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
        AuthResult Login(string username, string password, bool rememberMe);
        AuthResult LoginAsGuest(string guestTag);
        void Logout();
        bool TryRestoreRememberedAccount(out AccountSummary account);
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
