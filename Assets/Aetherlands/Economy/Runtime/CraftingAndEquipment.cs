using System;

namespace Aetherlands.Economy
{
    /// <summary>
    /// Immutable ingredient requirement for a crafting recipe.
    /// </summary>
    public readonly struct CraftingIngredient
    {
        public readonly string ItemId;
        public readonly int Quantity;

        public CraftingIngredient(string itemId, int quantity)
        {
            ItemId = itemId ?? string.Empty;
            Quantity = quantity < 1 ? 1 : quantity;
        }

        public bool IsValid => !string.IsNullOrEmpty(ItemId) && Quantity > 0;
    }

    /// <summary>
    /// Immutable recipe definition for coastal and forest crafting.
    /// </summary>
    public sealed class CraftingRecipeDefinition
    {
        public readonly string RecipeId;
        public readonly string DisplayName;
        public readonly string OutputItemId;
        public readonly int OutputQuantity;
        public readonly CraftingIngredient[] Ingredients;
        public readonly int GoldCost;

        public CraftingRecipeDefinition(
            string recipeId,
            string displayName,
            string outputItemId,
            int outputQuantity,
            CraftingIngredient[] ingredients,
            int goldCost)
        {
            RecipeId = recipeId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            OutputItemId = outputItemId ?? string.Empty;
            OutputQuantity = outputQuantity < 1 ? 1 : outputQuantity;
            Ingredients = ingredients ?? Array.Empty<CraftingIngredient>();
            GoldCost = goldCost < 0 ? 0 : goldCost;
        }

        public bool IsValid =>
            !string.IsNullOrEmpty(RecipeId) &&
            !string.IsNullOrEmpty(OutputItemId) &&
            OutputQuantity > 0 &&
            Ingredients.Length > 0;
    }

    /// <summary>
    /// Authoritative catalog of default M5 crafting recipes.
    /// </summary>
    public static class CraftingCatalog
    {
        public static readonly CraftingRecipeDefinition[] DefaultRecipes =
        {
            new CraftingRecipeDefinition(
                recipeId: "craft_coastal_potion",
                displayName: "Coastal Potion",
                outputItemId: ItemIds.CoastalPotion,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.ForestHerb, 2),
                    new CraftingIngredient(ItemIds.SeaShell, 1)
                },
                goldCost: 5),

            new CraftingRecipeDefinition(
                recipeId: "craft_herbal_tonic",
                displayName: "Herbal Tonic",
                outputItemId: ItemIds.HerbalTonic,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.ForestHerb, 2),
                    new CraftingIngredient(ItemIds.BlueCrystal, 1)
                },
                goldCost: 10),

            new CraftingRecipeDefinition(
                recipeId: "craft_oak_buckler",
                displayName: "Oak Buckler",
                outputItemId: ItemIds.OakBuckler,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.AncientOakWood, 3),
                    new CraftingIngredient(ItemIds.SeaShell, 2)
                },
                goldCost: 15),

            new CraftingRecipeDefinition(
                recipeId: "craft_crystal_blade",
                displayName: "Crystal Blade",
                outputItemId: ItemIds.CrystalBlade,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.BlueCrystal, 3),
                    new CraftingIngredient(ItemIds.AncientOakWood, 2),
                    new CraftingIngredient(ItemIds.TidalPearl, 1)
                },
                goldCost: 35),

            new CraftingRecipeDefinition(
                recipeId: "craft_reef_mail",
                displayName: "Reef Mail",
                outputItemId: ItemIds.ReefMail,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.SeaShell, 4),
                    new CraftingIngredient(ItemIds.TidalPearl, 2),
                    new CraftingIngredient(ItemIds.AncientOakWood, 2)
                },
                goldCost: 40),

            new CraftingRecipeDefinition(
                recipeId: "craft_tidecaller_ring",
                displayName: "Tidecaller Ring",
                outputItemId: ItemIds.TidecallerRing,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.TidalPearl, 2),
                    new CraftingIngredient(ItemIds.BlueCrystal, 2)
                },
                goldCost: 30),

            new CraftingRecipeDefinition(
                recipeId: "craft_aether_lantern",
                displayName: "Aether Lantern",
                outputItemId: ItemIds.AetherLantern,
                outputQuantity: 1,
                ingredients: new[]
                {
                    new CraftingIngredient(ItemIds.AncientOakWood, 2),
                    new CraftingIngredient(ItemIds.BlueCrystal, 1)
                },
                goldCost: 20)
        };

        public static bool TryGetRecipe(string recipeId, out CraftingRecipeDefinition recipe)
        {
            if (!string.IsNullOrEmpty(recipeId))
            {
                for (int i = 0; i < DefaultRecipes.Length; i++)
                {
                    if (string.Equals(DefaultRecipes[i].RecipeId, recipeId, StringComparison.Ordinal))
                    {
                        recipe = DefaultRecipes[i];
                        return true;
                    }
                }
            }

            recipe = null;
            return false;
        }
    }

    /// <summary>
    /// Pure C# atomic crafting rules: validates gold, ingredients, and post-consumption bag capacity
    /// before mutating InventoryModel.
    /// </summary>
    public static class CraftingRules
    {
        public static bool CanCraft(InventoryModel inventory, CraftingRecipeDefinition recipe)
        {
            return CanCraft(inventory, recipe, out _, null);
        }

        public static bool CanCraft(
            InventoryModel inventory,
            CraftingRecipeDefinition recipe,
            out string reason,
            IItemCatalog catalog = null)
        {
            if (inventory == null)
            {
                reason = "Inventory is unavailable.";
                return false;
            }

            if (recipe == null || !recipe.IsValid)
            {
                reason = "Invalid crafting recipe.";
                return false;
            }

            if (recipe.GoldCost > 0 && inventory.Gold < recipe.GoldCost)
            {
                reason = $"Need {recipe.GoldCost}g (have {inventory.Gold}g).";
                return false;
            }

            CraftingIngredient[] ingredients = recipe.Ingredients;
            for (int i = 0; i < ingredients.Length; i++)
            {
                CraftingIngredient ing = ingredients[i];
                if (!ing.IsValid)
                {
                    reason = "Recipe contains an invalid ingredient.";
                    return false;
                }

                // Sum duplicate ingredient entries if any exist in custom recipes.
                int totalRequired = 0;
                for (int j = 0; j < ingredients.Length; j++)
                {
                    if (string.Equals(ingredients[j].ItemId, ing.ItemId, StringComparison.Ordinal))
                    {
                        totalRequired += ingredients[j].Quantity;
                    }
                }

                int have = inventory.GetCount(ing.ItemId);
                if (have < totalRequired)
                {
                    string displayName = ResolveDisplayName(ing.ItemId, catalog);
                    reason = $"Missing {displayName} ({have}/{totalRequired}).";
                    return false;
                }
            }

            int outputMaxStack = ResolveMaxStack(recipe.OutputItemId, catalog, fallback: 99);
            if (!HasSpaceForOutputAfterConsumption(inventory, recipe, outputMaxStack))
            {
                reason = "Inventory is full.";
                return false;
            }

            reason = "Ready to craft.";
            return true;
        }

        public static bool TryCraft(InventoryModel inventory, CraftingRecipeDefinition recipe, out string reason)
        {
            return TryCraft(inventory, recipe, out reason, null);
        }

        public static bool TryCraft(
            InventoryModel inventory,
            CraftingRecipeDefinition recipe,
            out string reason,
            IItemCatalog catalog)
        {
            if (!CanCraft(inventory, recipe, out reason, catalog))
            {
                return false;
            }

            int outputMaxStack = ResolveMaxStack(recipe.OutputItemId, catalog, fallback: 99);

            if (recipe.GoldCost > 0 && !inventory.TrySpendGold(recipe.GoldCost))
            {
                reason = $"Need {recipe.GoldCost}g.";
                return false;
            }

            CraftingIngredient[] ingredients = recipe.Ingredients;
            for (int i = 0; i < ingredients.Length; i++)
            {
                inventory.TryRemoveItem(ingredients[i].ItemId, ingredients[i].Quantity);
            }

            inventory.TryAddItem(recipe.OutputItemId, recipe.OutputQuantity, outputMaxStack);
            reason = $"Crafted {recipe.DisplayName}!";
            return true;
        }

        private static bool HasSpaceForOutputAfterConsumption(
            InventoryModel inventory,
            CraftingRecipeDefinition recipe,
            int outputMaxStack)
        {
            Span<int> postCounts = stackalloc int[InventoryModel.TotalSlotCount];
            for (int i = 0; i < InventoryModel.TotalSlotCount; i++)
            {
                postCounts[i] = inventory.GetSlot(i).Count;
            }

            CraftingIngredient[] ingredients = recipe.Ingredients;
            for (int ingIdx = 0; ingIdx < ingredients.Length; ingIdx++)
            {
                string ingId = ingredients[ingIdx].ItemId;
                int remaining = ingredients[ingIdx].Quantity;
                for (int slotIdx = InventoryModel.TotalSlotCount - 1; slotIdx >= 0 && remaining > 0; slotIdx--)
                {
                    if (postCounts[slotIdx] <= 0)
                    {
                        continue;
                    }

                    InventorySlot slot = inventory.GetSlot(slotIdx);
                    if (slot.IsEmpty || !string.Equals(slot.ItemId, ingId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int take = postCounts[slotIdx] < remaining ? postCounts[slotIdx] : remaining;
                    postCounts[slotIdx] -= take;
                    remaining -= take;
                }

                if (remaining > 0)
                {
                    return false;
                }
            }

            long availableCapacity = 0;
            for (int i = 0; i < InventoryModel.TotalSlotCount; i++)
            {
                int count = postCounts[i];
                if (count <= 0)
                {
                    availableCapacity += outputMaxStack;
                }
                else
                {
                    InventorySlot slot = inventory.GetSlot(i);
                    if (string.Equals(slot.ItemId, recipe.OutputItemId, StringComparison.Ordinal) &&
                        count < outputMaxStack)
                    {
                        availableCapacity += outputMaxStack - count;
                    }
                }

                if (availableCapacity >= recipe.OutputQuantity)
                {
                    return true;
                }
            }

            return false;
        }

        private static int ResolveMaxStack(string itemId, IItemCatalog catalog, int fallback)
        {
            if (catalog != null && catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                return spec.MaxStack;
            }

            if (DefaultItemData.TryGetDefaultSpec(itemId, out ItemSpec defaultSpec))
            {
                return defaultSpec.MaxStack;
            }

            return fallback;
        }

        private static string ResolveDisplayName(string itemId, IItemCatalog catalog)
        {
            if (catalog != null && catalog.TryGetSpec(itemId, out ItemSpec spec) && !string.IsNullOrEmpty(spec.DisplayName))
            {
                return spec.DisplayName;
            }

            if (DefaultItemData.TryGetDefaultSpec(itemId, out ItemSpec defaultSpec) && !string.IsNullOrEmpty(defaultSpec.DisplayName))
            {
                return defaultSpec.DisplayName;
            }

            return itemId ?? string.Empty;
        }
    }

    /// <summary>
    /// Pure C# 3-slot RPG equipment model (Weapon, Armor, Accessory) supporting atomic equip/swap/unequip
    /// against an InventoryModel and authoritative GearStats aggregation.
    /// </summary>
    public sealed class EquipmentModel
    {
        public string EquippedWeaponId { get; private set; } = string.Empty;
        public string EquippedArmorId { get; private set; } = string.Empty;
        public string EquippedAccessoryId { get; private set; } = string.Empty;

        public event Action OnEquipmentChanged;

        public string GetEquippedItemId(EquipmentSlotType slot)
        {
            switch (slot)
            {
                case EquipmentSlotType.Weapon: return EquippedWeaponId;
                case EquipmentSlotType.Armor: return EquippedArmorId;
                case EquipmentSlotType.Accessory: return EquippedAccessoryId;
                default: return string.Empty;
            }
        }

        public static EquipmentSlotType GetSlotTypeForItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return EquipmentSlotType.None;
            }

            switch (itemId)
            {
                case ItemIds.IronShortsword:
                case ItemIds.FlintShiv:
                case ItemIds.OakShortbow:
                case ItemIds.ApprenticeStaff:
                case ItemIds.CrystalBlade:
                    return EquipmentSlotType.Weapon;

                case ItemIds.OakBuckler:
                case ItemIds.ReefMail:
                    return EquipmentSlotType.Armor;

                case ItemIds.TidecallerRing:
                case ItemIds.LanternCharm:
                    return EquipmentSlotType.Accessory;

                default:
                    return EquipmentSlotType.None;
            }
        }

        public static GearStats GetGearStatsForItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return GearStats.Zero;
            }

            switch (itemId)
            {
                // M4 starter weapons
                case ItemIds.IronShortsword:
                    return new GearStats(atkBonus: 5, defBonus: 0, maxHpBonus: 0, maxManaBonus: 0);
                case ItemIds.FlintShiv:
                    return new GearStats(atkBonus: 4, defBonus: 0, maxHpBonus: 0, maxManaBonus: 0);
                case ItemIds.OakShortbow:
                    return new GearStats(atkBonus: 5, defBonus: 0, maxHpBonus: 0, maxManaBonus: 0);
                case ItemIds.ApprenticeStaff:
                    return new GearStats(atkBonus: 4, defBonus: 0, maxHpBonus: 0, maxManaBonus: 15);

                // M5 craftable gear
                case ItemIds.CrystalBlade:
                    return new GearStats(atkBonus: 12, defBonus: 0, maxHpBonus: 0, maxManaBonus: 0);
                case ItemIds.OakBuckler:
                    return new GearStats(atkBonus: 0, defBonus: 8, maxHpBonus: 0, maxManaBonus: 0);
                case ItemIds.ReefMail:
                    return new GearStats(atkBonus: 0, defBonus: 14, maxHpBonus: 30, maxManaBonus: 0);
                case ItemIds.TidecallerRing:
                    return new GearStats(atkBonus: 6, defBonus: 0, maxHpBonus: 0, maxManaBonus: 20);
                case ItemIds.LanternCharm:
                    return new GearStats(atkBonus: 0, defBonus: 2, maxHpBonus: 0, maxManaBonus: 10);

                default:
                    return GearStats.Zero;
            }
        }

        public GearStats GetTotalStats()
        {
            return GetGearStatsForItem(EquippedWeaponId)
                + GetGearStatsForItem(EquippedArmorId)
                + GetGearStatsForItem(EquippedAccessoryId);
        }

        public bool TryEquipFromInventory(
            InventoryModel inventory,
            int slotIndex,
            out string reason,
            IItemCatalog catalog = null)
        {
            if (inventory == null)
            {
                reason = "Inventory is unavailable.";
                return false;
            }

            if (slotIndex < 0 || slotIndex >= InventoryModel.TotalSlotCount)
            {
                reason = "Invalid inventory slot.";
                return false;
            }

            InventorySlot invSlot = inventory.GetSlot(slotIndex);
            if (invSlot.IsEmpty)
            {
                reason = "Slot is empty.";
                return false;
            }

            EquipmentSlotType targetSlot = GetSlotTypeForItem(invSlot.ItemId);
            if (targetSlot == EquipmentSlotType.None)
            {
                reason = "Item cannot be equipped.";
                return false;
            }

            string previousItemId = GetEquippedItemId(targetSlot);
            bool hasPrevious = !string.IsNullOrEmpty(previousItemId);

            if (invSlot.Count == 1)
            {
                if (hasPrevious)
                {
                    inventory.SetSlot(slotIndex, previousItemId, 1);
                }
                else
                {
                    inventory.TryRemoveAtSlot(slotIndex, 1);
                }
            }
            else
            {
                if (hasPrevious)
                {
                    int prevMaxStack = ResolveMaxStack(previousItemId, catalog);
                    if (!inventory.CanAddItem(previousItemId, 1, prevMaxStack))
                    {
                        reason = "Inventory is full to swap equipped item.";
                        return false;
                    }

                    inventory.TryRemoveAtSlot(slotIndex, 1);
                    inventory.TryAddItem(previousItemId, 1, prevMaxStack);
                }
                else
                {
                    inventory.TryRemoveAtSlot(slotIndex, 1);
                }
            }

            SetSlotInternal(targetSlot, invSlot.ItemId);
            OnEquipmentChanged?.Invoke();
            reason = $"Equipped {invSlot.ItemId}.";
            return true;
        }

        public bool TryUnequipToInventory(
            InventoryModel inventory,
            EquipmentSlotType slot,
            out string reason,
            IItemCatalog catalog = null)
        {
            if (inventory == null)
            {
                reason = "Inventory is unavailable.";
                return false;
            }

            if (slot == EquipmentSlotType.None)
            {
                reason = "Invalid equipment slot.";
                return false;
            }

            string currentId = GetEquippedItemId(slot);
            if (string.IsNullOrEmpty(currentId))
            {
                reason = "Equipment slot is empty.";
                return false;
            }

            int maxStack = ResolveMaxStack(currentId, catalog);
            if (!inventory.TryAddItem(currentId, 1, maxStack))
            {
                reason = "Inventory is full.";
                return false;
            }

            SetSlotInternal(slot, string.Empty);
            OnEquipmentChanged?.Invoke();
            reason = $"Unequipped {currentId}.";
            return true;
        }

        public void SetEquippedDirect(EquipmentSlotType slot, string itemId)
        {
            if (slot == EquipmentSlotType.None)
            {
                return;
            }

            string normalized = itemId ?? string.Empty;
            if (!string.IsNullOrEmpty(normalized) && GetSlotTypeForItem(normalized) != slot)
            {
                return;
            }

            string current = GetEquippedItemId(slot);
            if (string.Equals(current, normalized, StringComparison.Ordinal))
            {
                return;
            }

            SetSlotInternal(slot, normalized);
            OnEquipmentChanged?.Invoke();
        }

        public void Clear()
        {
            bool changed =
                !string.IsNullOrEmpty(EquippedWeaponId) ||
                !string.IsNullOrEmpty(EquippedArmorId) ||
                !string.IsNullOrEmpty(EquippedAccessoryId);

            EquippedWeaponId = string.Empty;
            EquippedArmorId = string.Empty;
            EquippedAccessoryId = string.Empty;

            if (changed)
            {
                OnEquipmentChanged?.Invoke();
            }
        }

        private void SetSlotInternal(EquipmentSlotType slot, string itemId)
        {
            switch (slot)
            {
                case EquipmentSlotType.Weapon:
                    EquippedWeaponId = itemId ?? string.Empty;
                    break;
                case EquipmentSlotType.Armor:
                    EquippedArmorId = itemId ?? string.Empty;
                    break;
                case EquipmentSlotType.Accessory:
                    EquippedAccessoryId = itemId ?? string.Empty;
                    break;
            }
        }

        private static int ResolveMaxStack(string itemId, IItemCatalog catalog)
        {
            if (catalog != null && catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                return spec.MaxStack;
            }

            if (DefaultItemData.TryGetDefaultSpec(itemId, out ItemSpec defaultSpec))
            {
                return defaultSpec.MaxStack;
            }

            return 1;
        }
    }
}
