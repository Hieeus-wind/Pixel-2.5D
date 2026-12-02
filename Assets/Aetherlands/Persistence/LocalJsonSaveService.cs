using System;
using System.Collections.Generic;

namespace Aetherlands.Persistence
{
    public sealed class LocalJsonSaveService : IAccountSaveService
    {
        const string PreferenceFileName = "session_prefs.json";

        readonly AtomicJsonFileStore store;

        public LocalJsonSaveService(AtomicJsonFileStore fileStore)
        {
            store = fileStore ?? throw new ArgumentNullException(nameof(fileStore));
        }

        static string GetCharacterFileName(string accountId)
            => "chars_" + AtomicJsonFileStore.SanitizeFileSegment(accountId) + ".json";

        public IReadOnlyList<CharacterSlotData> LoadCharacters(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
            {
                return Array.Empty<CharacterSlotData>();
            }

            var db = LoadCharacterDatabase(accountId);
            db.Characters.Sort((a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
            return db.Characters;
        }

        public bool SaveCharacter(string accountId, CharacterSlotData character)
        {
            if (string.IsNullOrWhiteSpace(accountId) || character == null)
            {
                return false;
            }

            if (character.SlotIndex < 0 || character.SlotIndex >= PersistenceSchema.MaxCharacterSlots)
            {
                return false;
            }

            character.SchemaVersion = PersistenceSchema.CurrentVersion;
            if (string.IsNullOrWhiteSpace(character.CharacterId))
            {
                character.CharacterId = Guid.NewGuid().ToString("N");
            }
            character.Appearance = character.Appearance.Sanitized();
            character.UpdatedUtc = DateTime.UtcNow.ToString("O");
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

            var db = LoadCharacterDatabase(accountId);
            int existingIndex = -1;
            for (int i = 0; i < db.Characters.Count; i++)
            {
                if (string.Equals(db.Characters[i].CharacterId, character.CharacterId, StringComparison.Ordinal) ||
                    db.Characters[i].SlotIndex == character.SlotIndex)
                {
                    existingIndex = i;
                    break;
                }
            }

            if (existingIndex >= 0)
            {
                db.Characters[existingIndex] = character;
            }
            else
            {
                if (db.Characters.Count >= PersistenceSchema.MaxCharacterSlots)
                {
                    return false;
                }
                db.Characters.Add(character);
            }

            return store.TryWrite(GetCharacterFileName(accountId), db);
        }

        public bool DeleteCharacter(string accountId, string characterId)
        {
            if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(characterId))
            {
                return false;
            }

            var db = LoadCharacterDatabase(accountId);
            int removed = db.Characters.RemoveAll(c => string.Equals(c.CharacterId, characterId, StringComparison.Ordinal));
            if (removed == 0)
            {
                return false;
            }

            return store.TryWrite(GetCharacterFileName(accountId), db);
        }

        public SessionPreference LoadSessionPreference()
        {
            return store.ReadOrDefault(
                PreferenceFileName,
                () => new SessionPreference(),
                pref => pref.SchemaVersion == PersistenceSchema.CurrentVersion);
        }

        public bool SaveSessionPreference(SessionPreference preference)
        {
            if (preference == null) return false;
            preference.SchemaVersion = PersistenceSchema.CurrentVersion;
            return store.TryWrite(PreferenceFileName, preference);
        }

        CharacterDatabaseDto LoadCharacterDatabase(string accountId)
        {
            string fileName = GetCharacterFileName(accountId);
            var db = store.ReadOrDefault(
                fileName,
                () => new CharacterDatabaseDto { AccountId = accountId },
                dto => dto.SchemaVersion == PersistenceSchema.CurrentVersion && dto.Characters != null);
            if (db.Characters == null) db.Characters = new List<CharacterSlotData>();
            return db;
        }
    }
}
