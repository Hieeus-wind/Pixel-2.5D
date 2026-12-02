namespace Aetherlands.Economy
{
    /// <summary>
    /// Authoritative shop buy/sell transaction rules.
    /// Always derives prices strictly from the item catalog and never trusts client-supplied values.
    /// </summary>
    public static class ShopTransactionRules
    {
        public static bool TryBuy(
            InventoryModel inventory,
            IItemCatalog catalog,
            string itemId,
            int qty,
            out int totalCost)
        {
            totalCost = 0;
            if (inventory == null || catalog == null || qty <= 0)
            {
                return false;
            }

            if (!catalog.TryGetSpec(itemId, out ItemSpec spec) || !spec.IsBuyable)
            {
                return false;
            }

            long costLong = (long)spec.BuyPrice * qty;
            if (costLong <= 0 || costLong > int.MaxValue)
            {
                return false;
            }

            int cost = (int)costLong;
            if (inventory.Gold < cost || !inventory.CanAddItem(spec.Id, qty, spec.MaxStack))
            {
                return false;
            }

            if (!inventory.TrySpendGold(cost))
            {
                return false;
            }

            if (!inventory.TryAddItem(spec.Id, qty, spec.MaxStack))
            {
                inventory.AddGold(cost);
                return false;
            }

            totalCost = cost;
            return true;
        }

        public static bool TrySell(
            InventoryModel inventory,
            IItemCatalog catalog,
            string itemId,
            int qty,
            out int totalEarned)
        {
            totalEarned = 0;
            if (inventory == null || catalog == null || qty <= 0)
            {
                return false;
            }

            if (!catalog.TryGetSpec(itemId, out ItemSpec spec) || !spec.IsSellable)
            {
                return false;
            }

            long earnedLong = (long)spec.SellPrice * qty;
            if (earnedLong <= 0 || earnedLong > int.MaxValue)
            {
                return false;
            }

            if (!inventory.TryRemoveItem(spec.Id, qty))
            {
                return false;
            }

            int earned = (int)earnedLong;
            inventory.AddGold(earned);
            totalEarned = earned;
            return true;
        }

        public static bool SellAllByCategory(
            InventoryModel inventory,
            IItemCatalog catalog,
            ItemCategory category,
            out int itemsSold,
            out int totalEarned)
        {
            itemsSold = 0;
            totalEarned = 0;
            if (inventory == null || catalog == null)
            {
                return false;
            }

            long earnedLong = 0;
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                InventorySlot slot = inventory.GetSlot(i);
                if (slot.IsEmpty)
                {
                    continue;
                }

                if (!catalog.TryGetSpec(slot.ItemId, out ItemSpec spec))
                {
                    continue;
                }

                if (spec.Category != category || !spec.IsSellable)
                {
                    continue;
                }

                int count = slot.Count;
                if (!inventory.TryRemoveAtSlot(i, count))
                {
                    continue;
                }

                itemsSold += count;
                earnedLong += (long)spec.SellPrice * count;
            }

            if (itemsSold <= 0)
            {
                return false;
            }

            totalEarned = earnedLong > int.MaxValue ? int.MaxValue : (int)earnedLong;
            if (totalEarned > 0)
            {
                inventory.AddGold(totalEarned);
            }

            return true;
        }
    }
}
