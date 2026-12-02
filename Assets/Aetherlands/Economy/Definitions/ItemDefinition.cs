using UnityEngine;

namespace Aetherlands.Economy
{
    /// <summary>
    /// Reusable ScriptableObject definition for a single economy item.
    /// Balancing values live on authored/baked assets rather than hardcoded gameplay logic.
    /// </summary>
    [CreateAssetMenu(menuName = "Aetherlands/Economy/Item Definition", fileName = "ItemDefinition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        public string id = string.Empty;
        public string displayName = string.Empty;
        public ItemCategory category = ItemCategory.Material;
        [Min(1)] public int maxStack = 99;
        [Min(0)] public int buyPrice;
        [Min(0)] public int sellPrice;
        public bool tradeable = true;
        [TextArea(2, 4)] public string description = string.Empty;

        public ItemSpec ToSpec()
        {
            return new ItemSpec(
                id,
                displayName,
                category,
                maxStack,
                buyPrice,
                sellPrice,
                tradeable,
                description);
        }

        public void ApplySpec(ItemSpec spec)
        {
            id = spec.Id;
            displayName = spec.DisplayName;
            category = spec.Category;
            maxStack = spec.MaxStack;
            buyPrice = spec.BuyPrice;
            sellPrice = spec.SellPrice;
            tradeable = spec.Tradeable;
            description = spec.Description;
        }
    }
}
