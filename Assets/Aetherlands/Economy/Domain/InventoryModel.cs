using System;

namespace Aetherlands.Economy
{
    /// <summary>
    /// Pure C# 36-slot inventory model (slots 0..8 = 9-slot Hotbar, slots 9..35 = 27-slot Backpack)
    /// with gold balance, stacking, swapping/merging, and zero per-frame allocations.
    /// </summary>
    public sealed class InventoryModel
    {
        public const int HotbarSlotCount = 9;
        public const int BackpackSlotCount = 27;
        public const int TotalSlotCount = HotbarSlotCount + BackpackSlotCount;

        private readonly InventorySlot[] _slots = new InventorySlot[TotalSlotCount];

        public int SlotCount => TotalSlotCount;
        public int SelectedHotbarIndex { get; private set; }
        public int Gold { get; private set; }
        public InventorySlot SelectedHotbarSlot => _slots[SelectedHotbarIndex];

        public event Action OnChanged;
        public event Action<int> OnHotbarChanged;

        public InventorySlot GetSlot(int index)
        {
            if (index < 0 || index >= TotalSlotCount)
            {
                return InventorySlot.Empty;
            }

            return _slots[index];
        }

        public bool SetSlot(int index, string itemId, int count)
        {
            if (index < 0 || index >= TotalSlotCount)
            {
                return false;
            }

            InventorySlot next = new InventorySlot(itemId, count);
            InventorySlot current = _slots[index];
            if (current.Count == next.Count && string.Equals(current.ItemId, next.ItemId, StringComparison.Ordinal))
            {
                return true;
            }

            _slots[index] = next;
            OnChanged?.Invoke();
            return true;
        }

        public int GetCount(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < TotalSlotCount; i++)
            {
                InventorySlot slot = _slots[i];
                if (!slot.IsEmpty && string.Equals(slot.ItemId, id, StringComparison.Ordinal))
                {
                    total += slot.Count;
                }
            }

            return total;
        }

        public bool CanAddItem(string id, int count, int maxStack)
        {
            if (string.IsNullOrEmpty(id) || count <= 0 || maxStack < 1)
            {
                return false;
            }

            long capacity = 0;
            for (int i = 0; i < TotalSlotCount; i++)
            {
                InventorySlot slot = _slots[i];
                if (slot.IsEmpty)
                {
                    capacity += maxStack;
                }
                else if (string.Equals(slot.ItemId, id, StringComparison.Ordinal) && slot.Count < maxStack)
                {
                    capacity += maxStack - slot.Count;
                }

                if (capacity >= count)
                {
                    return true;
                }
            }

            return false;
        }

        public bool CanReceiveAfterRemoving(
            string removeId,
            int removeQty,
            string addId,
            int addQty,
            int addMaxStack)
        {
            if (removeQty < 0 || addQty < 0)
            {
                return false;
            }

            if (addQty == 0)
            {
                return removeQty == 0 || GetCount(removeId) >= removeQty;
            }

            if (string.IsNullOrEmpty(addId) || addMaxStack < 1)
            {
                return false;
            }

            int remainingToRemove = removeQty;
            long availableCapacity = 0;

            for (int i = TotalSlotCount - 1; i >= 0; i--)
            {
                InventorySlot slot = _slots[i];
                int postCount = slot.Count;

                if (remainingToRemove > 0 &&
                    !slot.IsEmpty &&
                    string.Equals(slot.ItemId, removeId, StringComparison.Ordinal))
                {
                    int take = postCount < remainingToRemove ? postCount : remainingToRemove;
                    remainingToRemove -= take;
                    postCount -= take;
                }

                if (postCount <= 0)
                {
                    availableCapacity += addMaxStack;
                }
                else if (string.Equals(slot.ItemId, addId, StringComparison.Ordinal) && postCount < addMaxStack)
                {
                    availableCapacity += addMaxStack - postCount;
                }
            }

            return remainingToRemove == 0 && availableCapacity >= addQty;
        }

        /// <summary>
        /// Atomically adds the requested quantity, spilling across matching stacks and empty slots.
        /// Returns false without modifying inventory if total capacity is insufficient.
        /// </summary>
        public bool TryAddItem(string id, int count, int maxStack)
        {
            if (!CanAddItem(id, count, maxStack))
            {
                return false;
            }

            AddItemUnchecked(id, count, maxStack);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Adds up to the requested quantity into available stacks and empty slots.
        /// Returns the actual number of items added (0 if full or invalid).
        /// </summary>
        public int AddItemUpTo(string id, int count, int maxStack)
        {
            if (string.IsNullOrEmpty(id) || count <= 0 || maxStack < 1)
            {
                return 0;
            }

            int added = AddItemUnchecked(id, count, maxStack);
            if (added > 0)
            {
                OnChanged?.Invoke();
            }

            return added;
        }

        /// <summary>
        /// Atomically removes the requested quantity of an item, consuming from backpack slots
        /// before hotbar slots. Returns false without modifying inventory if count is insufficient.
        /// </summary>
        public bool TryRemoveItem(string id, int count)
        {
            if (string.IsNullOrEmpty(id) || count <= 0 || GetCount(id) < count)
            {
                return false;
            }

            int remaining = count;
            for (int i = TotalSlotCount - 1; i >= 0 && remaining > 0; i--)
            {
                InventorySlot slot = _slots[i];
                if (slot.IsEmpty || !string.Equals(slot.ItemId, id, StringComparison.Ordinal))
                {
                    continue;
                }

                int take = slot.Count < remaining ? slot.Count : remaining;
                int nextCount = slot.Count - take;
                _slots[i] = nextCount > 0 ? new InventorySlot(slot.ItemId, nextCount) : InventorySlot.Empty;
                remaining -= take;
            }

            OnChanged?.Invoke();
            return true;
        }

        public bool TryRemoveAtSlot(int index, int count)
        {
            if (index < 0 || index >= TotalSlotCount || count <= 0)
            {
                return false;
            }

            InventorySlot slot = _slots[index];
            if (slot.IsEmpty || slot.Count < count)
            {
                return false;
            }

            int nextCount = slot.Count - count;
            _slots[index] = nextCount > 0 ? new InventorySlot(slot.ItemId, nextCount) : InventorySlot.Empty;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Merges matching stacks up to maxStack, or swaps two slots when items differ or target is full.
        /// </summary>
        public bool SwapOrMergeSlots(int from, int to, int maxStack)
        {
            if (from < 0 || from >= TotalSlotCount || to < 0 || to >= TotalSlotCount || from == to || maxStack < 1)
            {
                return false;
            }

            InventorySlot src = _slots[from];
            InventorySlot dst = _slots[to];

            if (src.IsEmpty && dst.IsEmpty)
            {
                return false;
            }

            if (!src.IsEmpty &&
                !dst.IsEmpty &&
                string.Equals(src.ItemId, dst.ItemId, StringComparison.Ordinal) &&
                dst.Count < maxStack)
            {
                int space = maxStack - dst.Count;
                int transfer = src.Count < space ? src.Count : space;
                int remaining = src.Count - transfer;

                _slots[to] = new InventorySlot(dst.ItemId, dst.Count + transfer);
                _slots[from] = remaining > 0 ? new InventorySlot(src.ItemId, remaining) : InventorySlot.Empty;
                OnChanged?.Invoke();
                return true;
            }

            _slots[from] = dst;
            _slots[to] = src;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Selects a hotbar slot (0..8), wrapping out-of-range indices cleanly.
        /// </summary>
        public void SelectHotbar(int index)
        {
            int wrapped = ((index % HotbarSlotCount) + HotbarSlotCount) % HotbarSlotCount;
            if (wrapped == SelectedHotbarIndex)
            {
                return;
            }

            SelectedHotbarIndex = wrapped;
            OnHotbarChanged?.Invoke(SelectedHotbarIndex);
        }

        public void StepHotbar(int delta)
        {
            if (delta == 0)
            {
                return;
            }

            SelectHotbar(SelectedHotbarIndex + delta);
        }

        public void AddGold(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            long next = (long)Gold + amount;
            Gold = next > int.MaxValue ? int.MaxValue : (int)next;
            OnChanged?.Invoke();
        }

        public bool TrySpendGold(int amount)
        {
            if (amount <= 0 || Gold < amount)
            {
                return false;
            }

            Gold -= amount;
            OnChanged?.Invoke();
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < TotalSlotCount; i++)
            {
                _slots[i] = InventorySlot.Empty;
            }

            Gold = 0;
            bool hotbarChanged = SelectedHotbarIndex != 0;
            SelectedHotbarIndex = 0;

            OnChanged?.Invoke();
            if (hotbarChanged)
            {
                OnHotbarChanged?.Invoke(SelectedHotbarIndex);
            }
        }

        private int AddItemUnchecked(string id, int count, int maxStack)
        {
            int remaining = count;

            for (int i = 0; i < TotalSlotCount && remaining > 0; i++)
            {
                InventorySlot slot = _slots[i];
                if (slot.IsEmpty || !string.Equals(slot.ItemId, id, StringComparison.Ordinal) || slot.Count >= maxStack)
                {
                    continue;
                }

                int space = maxStack - slot.Count;
                int add = remaining < space ? remaining : space;
                _slots[i] = new InventorySlot(id, slot.Count + add);
                remaining -= add;
            }

            for (int i = 0; i < TotalSlotCount && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty)
                {
                    continue;
                }

                int add = remaining < maxStack ? remaining : maxStack;
                _slots[i] = new InventorySlot(id, add);
                remaining -= add;
            }

            return count - remaining;
        }
    }
}
