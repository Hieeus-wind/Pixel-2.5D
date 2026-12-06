using System;
using Aetherlands.Character;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Persistence;
using Aetherlands.Vitals;
using UnityEngine;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Persistent DontDestroyOnLoad application root holding the active account,
    /// active character, persistence services, and multiplayer channel/zone routing state.
    /// Supports automatic lazy initialization so pressing Play directly in any gameplay scene works in the Editor.
    /// </summary>
    public sealed class AppSessionRoot : MonoBehaviour
    {
        public static AppSessionRoot Instance { get; private set; }

        public AtomicJsonFileStore FileStore { get; private set; }
        public IAccountSaveService SaveService { get; private set; }
        public IAuthService AuthService { get; private set; }
        public IAdminService Admin { get; private set; }
        public SceneTransitionManager Transitions { get; private set; }

        public AccountSummary CurrentAccount => AuthService != null ? AuthService.CurrentAccount : null;
        public bool IsCurrentUserAdmin => CurrentAccount != null && CurrentAccount.Role == AccountRole.Admin;
        public CharacterSlotData ActiveCharacter { get; private set; }

        public bool IsMultiplayerMode { get; set; }
        public string ActiveChannelName { get; set; } = CoastalZoneRoomPolicy.DefaultChannel;
        public string ActiveRegion { get; set; } = "asia";
        public string ActiveZoneId { get; set; } = PersistenceSchema.DefaultZoneId;
        public string PendingPortalId { get; set; } = PersistenceSchema.DefaultPortalId;

        public event Action<CharacterSlotData> OnActiveCharacterChanged;

        public static AppSessionRoot EnsureInitialized()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var existing = FindFirstObjectByType<AppSessionRoot>();
            if (existing != null)
            {
                existing.InitializeServices();
                return existing;
            }

            var rootObj = new GameObject("AppSessionRoot");
            var root = rootObj.AddComponent<AppSessionRoot>();
            root.InitializeServices();
            return root;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeServices();
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                CharacterSpriteCache.Clear();
                Instance = null;
            }
        }

        void InitializeServices()
        {
            if (FileStore != null) return;

            FileStore = new AtomicJsonFileStore(null);
            SaveService = new LocalJsonSaveService(FileStore);
            AuthService = new LocalJsonAuthService(FileStore, SaveService);
            Admin = new LocalJsonAdminService(FileStore, SaveService);

            Transitions = GetComponent<SceneTransitionManager>();
            if (Transitions == null)
            {
                Transitions = gameObject.AddComponent<SceneTransitionManager>();
            }

            var pref = SaveService.LoadSessionPreference();
            if (pref != null)
            {
                if (!string.IsNullOrWhiteSpace(pref.LastChannelName)) ActiveChannelName = pref.LastChannelName;
                if (!string.IsNullOrWhiteSpace(pref.LastRegion)) ActiveRegion = pref.LastRegion;
                if (!string.IsNullOrWhiteSpace(pref.LastZoneId)) ActiveZoneId = pref.LastZoneId;
            }
        }

        /// <summary>
        /// Ensures a guest account and default character exist when launching a gameplay scene directly in Editor.
        /// </summary>
        public void EnsureDirectPlayFallback()
        {
            InitializeServices();

            if (CurrentAccount == null)
            {
                AuthService.LoginAsGuest(null);
            }

            if (ActiveCharacter == null && CurrentAccount != null)
            {
                var chars = SaveService.LoadCharacters(CurrentAccount.AccountId);
                if (chars.Count > 0)
                {
                    SetActiveCharacter(chars[0]);
                }
                else
                {
                    var fallback = CharacterSlotData.CreateNew(0, CoastalPlayerProfile.LocalDisplayName, CharacterAppearanceData.CreateDefaultTraveler());
                    SaveService.SaveCharacter(CurrentAccount.AccountId, fallback);
                    SetActiveCharacter(fallback);
                }
            }
        }

        public void SetActiveCharacter(CharacterSlotData character)
        {
            ActiveCharacter = character;
            if (character != null)
            {
                CoastalPlayerProfile.SetLocalDisplayName(character.DisplayName);
                NetworkedTraveler.LocalPreferredAppearance = character.Appearance.Sanitized();
                if (!string.IsNullOrWhiteSpace(character.LastZoneId))
                {
                    ActiveZoneId = character.LastZoneId;
                }
            }

            OnActiveCharacterChanged?.Invoke(ActiveCharacter);
        }

        public void PersistChannelPreference(string channelName, string region, string zoneId)
        {
            ActiveChannelName = CoastalZoneRoomPolicy.SanitizeChannelName(channelName);
            ActiveRegion = string.IsNullOrWhiteSpace(region) ? "asia" : region.Trim().ToLowerInvariant();
            ActiveZoneId = CoastalZoneRoomPolicy.SanitizeZoneId(zoneId);

            if (SaveService != null)
            {
                var pref = SaveService.LoadSessionPreference();
                pref.LastChannelName = ActiveChannelName;
                pref.LastRegion = ActiveRegion;
                pref.LastZoneId = ActiveZoneId;
                SaveService.SaveSessionPreference(pref);
            }
        }

        public void SaveActiveCharacterFromLive(PlayerInventory inventory, PlayerVitals vitals, string zoneId, string portalId = null)
        {
            if (CurrentAccount == null || ActiveCharacter == null || SaveService == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(zoneId))
            {
                ActiveCharacter.LastZoneId = CoastalZoneRoomPolicy.SanitizeZoneId(zoneId);
            }
            if (!string.IsNullOrWhiteSpace(portalId))
            {
                ActiveCharacter.LastPortalId = portalId;
            }

            if (inventory != null && inventory.Model != null)
            {
                var model = inventory.Model;
                ActiveCharacter.Gold = model.Gold;
                ActiveCharacter.SelectedHotbarIndex = model.SelectedHotbarIndex;
                if (ActiveCharacter.InventorySlots == null || ActiveCharacter.InventorySlots.Length != PersistenceSchema.InventorySlotCount)
                {
                    ActiveCharacter.InventorySlots = new InventorySlotDto[PersistenceSchema.InventorySlotCount];
                }

                for (int i = 0; i < PersistenceSchema.InventorySlotCount; i++)
                {
                    var slot = model.GetSlot(i);
                    ActiveCharacter.InventorySlots[i] = new InventorySlotDto
                    {
                        ItemId = slot.IsEmpty ? string.Empty : slot.ItemId,
                        Quantity = slot.IsEmpty ? 0 : slot.Count
                    };
                }
            }

            if (inventory != null && inventory.Equipment != null)
            {
                ActiveCharacter.EquippedWeaponId = inventory.Equipment.EquippedWeaponId ?? string.Empty;
                ActiveCharacter.EquippedArmorId = inventory.Equipment.EquippedArmorId ?? string.Empty;
                ActiveCharacter.EquippedAccessoryId = inventory.Equipment.EquippedAccessoryId ?? string.Empty;
            }

            if (vitals != null && vitals.Model != null)
            {
                var vModel = vitals.Model;
                ActiveCharacter.Level = Mathf.Max(1, vModel.Level);
                ActiveCharacter.Xp = Mathf.Max(0, vModel.CurrentXp);
                ActiveCharacter.Hp = Mathf.Max(1, vModel.CurrentHp);
                ActiveCharacter.Mana = Mathf.Max(0, vModel.CurrentMana);
            }

            SaveService.SaveCharacter(CurrentAccount.AccountId, ActiveCharacter);
        }

        public void ApplyActiveCharacterToLive(PlayerInventory inventory, PlayerVitals vitals, TravelerView localView)
        {
            EnsureDirectPlayFallback();
            if (ActiveCharacter == null) return;

            CoastalPlayerProfile.SetLocalDisplayName(ActiveCharacter.DisplayName);
            NetworkedTraveler.LocalPreferredAppearance = ActiveCharacter.Appearance.Sanitized();

            if (localView != null)
            {
                localView.ApplyAppearance(ActiveCharacter.Appearance);
            }

            if (inventory != null && inventory.Model != null && ActiveCharacter.InventorySlots != null)
            {
                var model = inventory.Model;
                model.Clear();
                if (ActiveCharacter.Gold > 0)
                {
                    model.AddGold(ActiveCharacter.Gold);
                }

                bool hasAnyItem = false;
                for (int i = 0; i < ActiveCharacter.InventorySlots.Length && i < InventoryModel.TotalSlotCount; i++)
                {
                    var dto = ActiveCharacter.InventorySlots[i];
                    if (!string.IsNullOrWhiteSpace(dto.ItemId) && dto.Quantity > 0)
                    {
                        model.SetSlot(i, dto.ItemId, dto.Quantity);
                        hasAnyItem = true;
                    }
                }
                bool hasEquippedGear =
                    !string.IsNullOrWhiteSpace(ActiveCharacter.EquippedWeaponId) ||
                    !string.IsNullOrWhiteSpace(ActiveCharacter.EquippedArmorId) ||
                    !string.IsNullOrWhiteSpace(ActiveCharacter.EquippedAccessoryId);
                if (!hasAnyItem && !hasEquippedGear)
                {
                    model.SetSlot(0, ItemIds.FishingRod, 1);
                    model.SetSlot(1, ItemIds.CoastalBait, 5);
                }
                model.SelectHotbar(Mathf.Clamp(ActiveCharacter.SelectedHotbarIndex, 0, InventoryModel.HotbarSlotCount - 1));
            }

            if (inventory != null && inventory.Equipment != null)
            {
                inventory.Equipment.Clear();
                inventory.Equipment.SetEquippedDirect(EquipmentSlotType.Weapon, ActiveCharacter.EquippedWeaponId);
                inventory.Equipment.SetEquippedDirect(EquipmentSlotType.Armor, ActiveCharacter.EquippedArmorId);
                inventory.Equipment.SetEquippedDirect(EquipmentSlotType.Accessory, ActiveCharacter.EquippedAccessoryId);
            }

            if (vitals != null && vitals.Model != null)
            {
                vitals.RestoreState(ActiveCharacter.Level, ActiveCharacter.Xp, ActiveCharacter.Hp, ActiveCharacter.Mana);
            }
        }
    }
}
