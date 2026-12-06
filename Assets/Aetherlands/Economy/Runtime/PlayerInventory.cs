using System;
using UnityEngine;

namespace Aetherlands.Economy
{
    /// <summary>
    /// Runtime MonoBehaviour wrapper for a player's InventoryModel and authoritative ItemCatalog.
    /// Automatically initializes with a runtime default catalog and starter kit if none is assigned.
    /// </summary>
    public sealed class PlayerInventory : MonoBehaviour
    {
        [Header("Catalog")]
        [SerializeField] private ItemCatalog catalog;

        [Header("Starter Kit")]
        [SerializeField] private bool grantStarterKitOnAwake = true;
        [SerializeField, Min(0)] private int startingGold = 50;

        [Header("Catch Rewards")]
        [SerializeField, Min(0)] private int perfectCatchBonusGold = 15;
        [SerializeField, Min(0f)] private float trophySizeCmThreshold = 50f;
        [SerializeField, Min(0)] private int trophySizeBonusGold = 10;

        private readonly InventoryModel _model = new InventoryModel();
        private readonly EquipmentModel _equipment = new EquipmentModel();
        private ItemCatalog _runtimeFallbackCatalog;
        private bool _initialized;

        public event Action OnEquipmentChanged;

        public InventoryModel Model
        {
            get
            {
                EnsureInitialized();
                return _model;
            }
        }

        public EquipmentModel Equipment
        {
            get
            {
                EnsureInitialized();
                return _equipment;
            }
        }

        public ItemCatalog Catalog
        {
            get
            {
                EnsureInitialized();
                return catalog != null ? catalog : _runtimeFallbackCatalog;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            _equipment.OnEquipmentChanged -= HandleEquipmentChanged;

            if (_runtimeFallbackCatalog != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_runtimeFallbackCatalog);
                }
                else
                {
                    DestroyImmediate(_runtimeFallbackCatalog);
                }

                _runtimeFallbackCatalog = null;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _equipment.OnEquipmentChanged -= HandleEquipmentChanged;
            _equipment.OnEquipmentChanged += HandleEquipmentChanged;

            if (catalog == null && _runtimeFallbackCatalog == null)
            {
                _runtimeFallbackCatalog = ItemCatalog.CreateRuntimeDefault();
            }

            if (grantStarterKitOnAwake)
            {
                GrantStarterKit();
            }
        }

        public void SetCatalog(ItemCatalog newCatalog)
        {
            catalog = newCatalog;
            if (catalog != null && _runtimeFallbackCatalog != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_runtimeFallbackCatalog);
                }
                else
                {
                    DestroyImmediate(_runtimeFallbackCatalog);
                }

                _runtimeFallbackCatalog = null;
            }
        }

        public void GrantStarterKit()
        {
            _model.Clear();
            _equipment.Clear();
            _model.SetSlot(0, ItemIds.FishingRod, 1);
            _model.SetSlot(1, ItemIds.CoastalBait, 5);
            _model.SetSlot(2, ItemIds.SeaShell, 3);
            _model.SetSlot(3, ItemIds.TidalPearl, 2);
            if (startingGold > 0)
            {
                _model.AddGold(startingGold);
            }
        }

        public bool TryCraft(CraftingRecipeDefinition recipe, out string reason)
        {
            return CraftingRules.TryCraft(Model, recipe, out reason, Catalog);
        }

        public bool TryCraftById(string recipeId, out string reason)
        {
            if (!CraftingCatalog.TryGetRecipe(recipeId, out CraftingRecipeDefinition recipe))
            {
                reason = "Unknown crafting recipe.";
                return false;
            }

            return CraftingRules.TryCraft(Model, recipe, out reason, Catalog);
        }

        public bool TryEquipFromSlot(int slotIndex, out string reason)
        {
            return Equipment.TryEquipFromInventory(Model, slotIndex, out reason, Catalog);
        }

        public bool TryUnequip(EquipmentSlotType slot, out string reason)
        {
            return Equipment.TryUnequipToInventory(Model, slot, out reason, Catalog);
        }

        public GearStats GetTotalEquipmentStats()
        {
            return Equipment.GetTotalStats();
        }

        private void HandleEquipmentChanged()
        {
            OnEquipmentChanged?.Invoke();
        }

        public bool TryBuy(string itemId, int quantity, out int totalCost)
        {
            return ShopTransactionRules.TryBuy(Model, Catalog, itemId, quantity, out totalCost);
        }

        public bool TrySell(string itemId, int quantity, out int totalEarned)
        {
            return ShopTransactionRules.TrySell(Model, Catalog, itemId, quantity, out totalEarned);
        }

        public bool SellAllFish(out int itemsSold, out int totalEarned)
        {
            return ShopTransactionRules.SellAllByCategory(
                Model,
                Catalog,
                ItemCategory.Fish,
                out itemsSold,
                out totalEarned);
        }

        public bool AddCaughtFish(string fishId, float sizeCm, bool isPerfect)
        {
            return AddCaughtFish(fishId, sizeCm, isPerfect, out _);
        }

        /// <summary>
        /// Adds a caught fish to the inventory and awards bonus gold for perfect or trophy catches.
        /// If the inventory is full, pays out the fish's catalog sell value as fallback gold.
        /// </summary>
        public bool AddCaughtFish(string fishId, float sizeCm, bool isPerfect, out int bonusGold)
        {
            bonusGold = 0;
            if (string.IsNullOrEmpty(fishId))
            {
                return false;
            }

            ItemCatalog activeCatalog = Catalog;
            InventoryModel activeModel = Model;

            int maxStack = 99;
            int fallbackSellValue = 0;
            if (activeCatalog != null && activeCatalog.TryGetSpec(fishId, out ItemSpec spec))
            {
                maxStack = spec.MaxStack;
                fallbackSellValue = spec.SellPrice;
            }

            bool stacked = activeModel.TryAddItem(fishId, 1, maxStack);

            if (isPerfect && perfectCatchBonusGold > 0)
            {
                bonusGold += perfectCatchBonusGold;
            }

            if (sizeCm >= trophySizeCmThreshold && trophySizeBonusGold > 0)
            {
                bonusGold += trophySizeBonusGold;
            }

            if (!stacked && fallbackSellValue > 0)
            {
                bonusGold += fallbackSellValue;
            }

            if (bonusGold > 0)
            {
                activeModel.AddGold(bonusGold);
            }

            return stacked || bonusGold > 0;
        }

        /// <summary>
        /// Applies an authoritative bilateral trade outcome to the local player's inventory.
        /// </summary>
        public bool ApplyCommittedTrade(
            bool isLocalSeller,
            string sellerItemId,
            int sellerQty,
            string buyerItemId,
            int buyerQty)
        {
            string outgoingId = isLocalSeller ? sellerItemId : buyerItemId;
            int outgoingQty = isLocalSeller ? sellerQty : buyerQty;
            string incomingId = isLocalSeller ? buyerItemId : sellerItemId;
            int incomingQty = isLocalSeller ? buyerQty : sellerQty;

            InventoryModel activeModel = Model;
            ItemCatalog activeCatalog = Catalog;

            int incomingMaxStack = 99;
            if (incomingQty > 0 && activeCatalog != null && activeCatalog.TryGetSpec(incomingId, out ItemSpec inSpec))
            {
                incomingMaxStack = inSpec.MaxStack;
            }

            if (outgoingQty > 0 && !activeModel.TryRemoveItem(outgoingId, outgoingQty))
            {
                return false;
            }

            if (incomingQty > 0 && !activeModel.TryAddItem(incomingId, incomingQty, incomingMaxStack))
            {
                // Roll back outgoing items if incoming stack couldn't fit.
                if (outgoingQty > 0)
                {
                    int outgoingMaxStack = 99;
                    if (activeCatalog != null && activeCatalog.TryGetSpec(outgoingId, out ItemSpec outSpec))
                    {
                        outgoingMaxStack = outSpec.MaxStack;
                    }

                    activeModel.TryAddItem(outgoingId, outgoingQty, outgoingMaxStack);
                }

                return false;
            }

            return true;
        }
    }
}
