namespace Aetherlands.Economy
{
    /// <summary>
    /// High-level functional category for economy items.
    /// </summary>
    public enum ItemCategory
    {
        Tool = 0,
        Fish = 1,
        Treasure = 2,
        Consumable = 3,
        Material = 4
    }

    /// <summary>
    /// Canonical stable item IDs shared across Economy, Fishing, UI, and Networking.
    /// Fish IDs match FishingCatalogBaker.cs exactly.
    /// </summary>
    public static class ItemIds
    {
        public const string FishingRod = "fishing_rod";
        public const string CoastalBait = "coastal_bait";
        public const string SeaShell = "sea_shell";
        public const string TidalPearl = "tidal_pearl";
        public const string CoastalPotion = "coastal_potion";
        public const string LanternCharm = "lantern_charm";

        public const string Anchovy = "anchovy";
        public const string Sardine = "sardine";
        public const string CoastalBream = "coastal_bream";
        public const string CoralSnapper = "coral_snapper";
        public const string LanternBass = "lantern_bass";
        public const string AetherTuna = "aether_tuna";

        public const string IronShortsword = "iron_shortsword";
        public const string FlintShiv = "flint_shiv";
        public const string OakShortbow = "oak_shortbow";
        public const string ApprenticeStaff = "apprentice_staff";
        public const string ManaElixir = "mana_elixir";
    }

    /// <summary>
    /// Immutable value specification describing an economy item.
    /// </summary>
    public readonly struct ItemSpec
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly ItemCategory Category;
        public readonly int MaxStack;
        public readonly int BuyPrice;
        public readonly int SellPrice;
        public readonly bool Tradeable;
        public readonly string Description;

        public ItemSpec(
            string id,
            string displayName,
            ItemCategory category,
            int maxStack,
            int buyPrice,
            int sellPrice,
            bool tradeable,
            string description)
        {
            Id = id ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Category = category;
            MaxStack = maxStack < 1 ? 1 : maxStack;
            BuyPrice = buyPrice < 0 ? 0 : buyPrice;
            SellPrice = sellPrice < 0 ? 0 : sellPrice;
            Tradeable = tradeable;
            Description = description ?? string.Empty;
        }

        public bool IsValid => !string.IsNullOrEmpty(Id);
        public bool IsBuyable => IsValid && BuyPrice > 0;
        public bool IsSellable => IsValid && SellPrice > 0;
    }

    /// <summary>
    /// Lookup contract for resolving authoritative item specifications by stable ID.
    /// </summary>
    public interface IItemCatalog
    {
        bool TryGetSpec(string itemId, out ItemSpec spec);
    }

    /// <summary>
    /// Single slot state inside an InventoryModel.
    /// </summary>
    public readonly struct InventorySlot
    {
        public static readonly InventorySlot Empty = default;

        public readonly string ItemId;
        public readonly int Count;

        public InventorySlot(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0)
            {
                ItemId = string.Empty;
                Count = 0;
            }
            else
            {
                ItemId = itemId;
                Count = count;
            }
        }

        public bool IsEmpty => string.IsNullOrEmpty(ItemId) || Count <= 0;
    }
}
