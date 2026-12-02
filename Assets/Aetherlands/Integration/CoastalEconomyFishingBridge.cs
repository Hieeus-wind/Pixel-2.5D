using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Fishing;
using Aetherlands.Networking;
using Aetherlands.Vitals;
using Fusion;
using UnityEngine;

namespace Aetherlands.Integration
{
    /// <summary>
    /// Bridges local FishingController (both solo traveler and spawned local NetworkedTraveler)
    /// with PlayerInventory, PlayerVitals, and world-space TravelerHeldItemView:
    /// - Enforces equipped Fishing Rod gating synced with the active hotbar slot.
    /// - Consumes cast mana via PlayerVitals.TrySpendFishingCastMana().
    /// - Routes caught fish into PlayerInventory and grants fishing XP via PlayerVitals.
    /// - Pushes local player level and held item updates to the spawned local NetworkedTraveler.
    /// - Subscribes to NetworkedTraveler.OnAnyHeldItemChanged so remote peers display their held item.
    ///
    /// Note: CoastalGameHudController already subscribes to CoastalWorldRecord.OnTradeCommitted
    /// and calls PlayerInventory.ApplyCommittedTrade(...), so this bridge intentionally does
    /// not subscribe to OnTradeCommitted to avoid double-applying bilateral trades.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoastalEconomyFishingBridge : MonoBehaviour
    {
        [Header("Wiring (Auto-discovered if left unassigned)")]
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private CoastalSessionRunner sessionRunner;
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private FishingController soloFishingController;
        [SerializeField] private TravelerHeldItemView soloHeldItemView;

        private readonly Dictionary<string, Sprite> _worldHandSpriteCache =
            new Dictionary<string, Sprite>(16, StringComparer.Ordinal);
        private readonly List<UnityEngine.Object> _ownedHandResources = new List<UnityEngine.Object>(32);

        private FishingController _boundSoloFishing;
        private FishingController _boundNetworkFishing;
        private NetworkedTraveler _boundLocalTraveler;
        private bool _runnerBound;
        private bool _inventoryBound;
        private bool _vitalsBound;
        private bool _heldItemEventBound;
        private Func<bool> _cachedConsumeCastMana;

        public void Configure(
            PlayerInventory inventory,
            CoastalSessionRunner runner,
            FishingController soloFishing = null)
        {
            Configure(inventory, runner, playerVitals, soloFishing);
        }

        public void Configure(
            PlayerInventory inventory,
            CoastalSessionRunner runner,
            PlayerVitals vitals,
            FishingController soloFishing = null)
        {
            UnbindAll();

            if (inventory != null) playerInventory = inventory;
            if (runner != null) sessionRunner = runner;
            if (vitals != null) playerVitals = vitals;
            if (soloFishing != null) soloFishingController = soloFishing;

            if (isActiveAndEnabled && Application.isPlaying)
            {
                ResolveMissingReferences();
                BindAll();
            }
        }

        private void Awake()
        {
            _cachedConsumeCastMana = HandleTryConsumeCastMana;
        }

        private void OnEnable()
        {
            if (_cachedConsumeCastMana == null)
            {
                _cachedConsumeCastMana = HandleTryConsumeCastMana;
            }

            ResolveMissingReferences();
            BindAll();
        }

        private void OnDisable()
        {
            UnbindAll();
        }

        private void OnDestroy()
        {
            UnbindAll();
            DisposeWorldHandSprites();
        }

        private void ResolveMissingReferences()
        {
            if (playerInventory == null)
            {
                playerInventory = GetComponent<PlayerInventory>();
                if (playerInventory == null)
                {
                    playerInventory = FindFirstObjectByType<PlayerInventory>();
                }
            }

            if (sessionRunner == null)
            {
                sessionRunner = GetComponent<CoastalSessionRunner>();
                if (sessionRunner == null)
                {
                    sessionRunner = FindFirstObjectByType<CoastalSessionRunner>();
                }
            }

            if (playerVitals == null)
            {
                playerVitals = GetComponent<PlayerVitals>();
                if (playerVitals == null)
                {
                    playerVitals = FindFirstObjectByType<PlayerVitals>();
                }
            }

            if (soloFishingController == null)
            {
                FishingController[] allControllers = FindObjectsByType<FishingController>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                for (int i = 0; i < allControllers.Length; i++)
                {
                    FishingController candidate = allControllers[i];
                    if (candidate != null && candidate.GetComponent<NetworkObject>() == null)
                    {
                        soloFishingController = candidate;
                        break;
                    }
                }
            }

            if (soloHeldItemView == null && soloFishingController != null)
            {
                soloHeldItemView = soloFishingController.GetComponent<TravelerHeldItemView>();
            }

            if (soloHeldItemView == null)
            {
                TravelerHeldItemView[] allHeldViews = FindObjectsByType<TravelerHeldItemView>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                for (int i = 0; i < allHeldViews.Length; i++)
                {
                    TravelerHeldItemView candidate = allHeldViews[i];
                    if (candidate != null && candidate.GetComponent<NetworkObject>() == null)
                    {
                        soloHeldItemView = candidate;
                        break;
                    }
                }
            }
        }

        private void BindAll()
        {
            if (playerInventory != null && !_inventoryBound)
            {
                playerInventory.EnsureInitialized();
                playerInventory.Model.OnChanged += HandleInventoryChanged;
                playerInventory.Model.OnHotbarChanged += HandleHotbarChanged;
                _inventoryBound = true;
            }

            if (playerVitals != null && !_vitalsBound)
            {
                playerVitals.EnsureInitialized();
                playerVitals.Model.OnLevelUp += HandlePlayerLevelUp;
                _vitalsBound = true;
            }

            if (soloFishingController != null && _boundSoloFishing != soloFishingController)
            {
                UnbindFishingController(ref _boundSoloFishing);
                BindFishingController(soloFishingController, ref _boundSoloFishing);
            }

            if (!_heldItemEventBound)
            {
                NetworkedTraveler.OnAnyHeldItemChanged += HandleAnyNetworkHeldItemChanged;
                _heldItemEventBound = true;
            }

            if (sessionRunner != null && !_runnerBound)
            {
                sessionRunner.OnLocalTravelerSpawned += HandleLocalTravelerSpawned;
                _runnerBound = true;

                if (sessionRunner.LocalTraveler != null)
                {
                    BindNetworkedTraveler(sessionRunner.LocalTraveler);
                }
            }

            SyncExistingNetworkedTravelersHeldItems();
            SyncRodEquippedState();
            SyncLocalTravelerLevel();
            SyncLocalHeldItemState();
        }

        private void UnbindAll()
        {
            UnbindFishingController(ref _boundSoloFishing);
            UnbindFishingController(ref _boundNetworkFishing);
            _boundLocalTraveler = null;

            if (playerInventory != null && _inventoryBound)
            {
                playerInventory.Model.OnChanged -= HandleInventoryChanged;
                playerInventory.Model.OnHotbarChanged -= HandleHotbarChanged;
                _inventoryBound = false;
            }

            if (playerVitals != null && _vitalsBound)
            {
                playerVitals.Model.OnLevelUp -= HandlePlayerLevelUp;
                _vitalsBound = false;
            }

            if (_heldItemEventBound)
            {
                NetworkedTraveler.OnAnyHeldItemChanged -= HandleAnyNetworkHeldItemChanged;
                _heldItemEventBound = false;
            }

            if (sessionRunner != null && _runnerBound)
            {
                sessionRunner.OnLocalTravelerSpawned -= HandleLocalTravelerSpawned;
                _runnerBound = false;
            }
        }

        private void BindFishingController(FishingController controller, ref FishingController targetSlot)
        {
            if (controller == null)
            {
                return;
            }

            targetSlot = controller;
            targetSlot.requireEquippedRod = true;
            targetSlot.IsFishingRodEquipped = IsRodSelectedInHotbar();
            targetSlot.TryConsumeCastMana = _cachedConsumeCastMana;
            targetSlot.OnFishCaught += HandleFishCaught;
        }

        private void UnbindFishingController(ref FishingController targetSlot)
        {
            if (targetSlot == null)
            {
                return;
            }

            targetSlot.OnFishCaught -= HandleFishCaught;
            if (targetSlot.TryConsumeCastMana == _cachedConsumeCastMana)
            {
                targetSlot.TryConsumeCastMana = null;
            }

            targetSlot = null;
        }

        private void HandleLocalTravelerSpawned(NetworkedTraveler traveler)
        {
            BindNetworkedTraveler(traveler);
        }

        private void BindNetworkedTraveler(NetworkedTraveler traveler)
        {
            UnbindFishingController(ref _boundNetworkFishing);
            _boundLocalTraveler = traveler;

            if (traveler == null)
            {
                return;
            }

            FishingController networkFishing = traveler.GetComponent<FishingController>();
            if (networkFishing != null)
            {
                BindFishingController(networkFishing, ref _boundNetworkFishing);
            }

            SyncLocalTravelerLevel();
            SyncLocalHeldItemState();
        }

        private void HandleInventoryChanged()
        {
            SyncRodEquippedState();
            SyncLocalHeldItemState();
        }

        private void HandleHotbarChanged(int _)
        {
            SyncRodEquippedState();
            SyncLocalHeldItemState();
        }

        private void HandlePlayerLevelUp(int newLevel)
        {
            if (_boundLocalTraveler != null)
            {
                _boundLocalTraveler.SetLocalLevel(newLevel);
            }
        }

        private void HandleAnyNetworkHeldItemChanged(NetworkedTraveler traveler, string itemId)
        {
            ApplyHeldItemToNetworkedTraveler(traveler, itemId);
        }

        private void SyncExistingNetworkedTravelersHeldItems()
        {
            NetworkedTraveler[] travelers = FindObjectsByType<NetworkedTraveler>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            for (int i = 0; i < travelers.Length; i++)
            {
                NetworkedTraveler traveler = travelers[i];
                if (traveler != null && traveler != _boundLocalTraveler)
                {
                    ApplyHeldItemToNetworkedTraveler(traveler, traveler.CurrentHeldItemId);
                }
            }
        }

        private void SyncLocalHeldItemState()
        {
            string selectedItemId = GetSelectedHotbarItemId();
            ApplyHeldItemToView(soloHeldItemView, selectedItemId);

            if (_boundLocalTraveler != null)
            {
                _boundLocalTraveler.SetLocalHeldItem(selectedItemId);
                ApplyHeldItemToNetworkedTraveler(_boundLocalTraveler, selectedItemId);
            }
        }

        private void ApplyHeldItemToNetworkedTraveler(NetworkedTraveler traveler, string itemId)
        {
            if (traveler == null)
            {
                return;
            }

            TravelerHeldItemView heldView = traveler.GetComponent<TravelerHeldItemView>();
            if (heldView == null)
            {
                heldView = traveler.gameObject.AddComponent<TravelerHeldItemView>();
            }

            ApplyHeldItemToView(heldView, itemId);
        }

        private void ApplyHeldItemToView(TravelerHeldItemView heldView, string itemId)
        {
            if (heldView == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(itemId))
            {
                heldView.SetHeldItem(null, false);
                return;
            }

            Sprite handSprite = GetOrCreateWorldHandSprite(itemId);
            heldView.SetHeldItem(handSprite, ItemPixelArt.IsToolItem(itemId));
        }

        private Sprite GetOrCreateWorldHandSprite(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return null;
            }

            if (_worldHandSpriteCache.TryGetValue(itemId, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite created = ItemPixelArt.CreateWorldHandSprite(itemId, _ownedHandResources);
            _worldHandSpriteCache[itemId] = created;
            return created;
        }

        private void DisposeWorldHandSprites()
        {
            _worldHandSpriteCache.Clear();

            for (int i = _ownedHandResources.Count - 1; i >= 0; i--)
            {
                UnityEngine.Object obj = _ownedHandResources[i];
                if (obj == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(obj);
                }
                else
                {
                    DestroyImmediate(obj);
                }
            }

            _ownedHandResources.Clear();
        }

        private string GetSelectedHotbarItemId()
        {
            if (playerInventory == null)
            {
                return string.Empty;
            }

            playerInventory.EnsureInitialized();
            InventorySlot selected = playerInventory.Model.SelectedHotbarSlot;
            return selected.IsEmpty ? string.Empty : selected.ItemId;
        }

        private void SyncRodEquippedState()
        {
            bool rodEquipped = IsRodSelectedInHotbar();
            ApplyRodEquippedState(_boundSoloFishing, rodEquipped);
            ApplyRodEquippedState(_boundNetworkFishing, rodEquipped);
        }

        private static void ApplyRodEquippedState(FishingController controller, bool rodEquipped)
        {
            if (controller == null)
            {
                return;
            }

            controller.requireEquippedRod = true;
            controller.IsFishingRodEquipped = rodEquipped;
            if (!rodEquipped)
            {
                controller.CancelChargeIfRodUnequipped();
            }
        }

        private bool IsRodSelectedInHotbar()
        {
            if (playerInventory == null)
            {
                return true;
            }

            playerInventory.EnsureInitialized();
            InventorySlot selected = playerInventory.Model.SelectedHotbarSlot;
            return !selected.IsEmpty && string.Equals(selected.ItemId, ItemIds.FishingRod, StringComparison.Ordinal);
        }

        private void SyncLocalTravelerLevel()
        {
            if (_boundLocalTraveler == null)
            {
                return;
            }

            int level = 1;
            if (playerVitals != null)
            {
                playerVitals.EnsureInitialized();
                level = playerVitals.Model.Level;
            }

            _boundLocalTraveler.SetLocalLevel(level);
        }

        private bool HandleTryConsumeCastMana()
        {
            if (playerVitals == null)
            {
                return true;
            }

            return playerVitals.TrySpendFishingCastMana();
        }

        private void HandleFishCaught(CaughtFishResult result)
        {
            if (playerInventory != null)
            {
                playerInventory.AddCaughtFish(result.Species.Id, result.SizeCm, result.IsPerfect);
            }

            if (playerVitals != null)
            {
                playerVitals.GrantFishingXp((int)result.Species.Rarity, result.IsPerfect, out _, out _);
            }
        }
    }
}
