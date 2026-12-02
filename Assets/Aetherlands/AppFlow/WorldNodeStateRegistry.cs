using System;
using System.Collections.Generic;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Pure C# registry tracking dynamic world resource node charges by stable world key
    /// (e.g., "whispering_forest:oak_0") and deterministic network slot index (0..23).
    /// Retains depleted/harvested state across zone scene unload/reload (backtracking)
    /// and supports authoritative network charge snapshots from CoastalWorldRecord.
    /// </summary>
    public sealed class WorldNodeStateRegistry
    {
        public const int MaxNetworkSlots = 24;

        private static readonly WorldNodeStateRegistry DefaultInstance = new WorldNodeStateRegistry();
        public static WorldNodeStateRegistry Default => DefaultInstance;

        private readonly Dictionary<string, int> _chargesByKey = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, string> _slotToKey = new Dictionary<int, string>();
        private readonly Dictionary<string, int> _keyToSlot = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly byte[] _pendingSlotEncodedCharges = new byte[MaxNetworkSlots];

        public static event Action<string, int> OnNodeChargesChanged;

        public static void RegisterNode(string worldKey, int slotIndex, int maxCharges)
            => DefaultInstance.RegisterNodeInstance(worldKey, slotIndex, maxCharges);

        public static int GetRemainingCharges(string worldKey, int maxCharges)
            => DefaultInstance.GetRemainingChargesInstance(worldKey, maxCharges);

        public static bool IsDepleted(string worldKey, int maxCharges)
            => DefaultInstance.GetRemainingChargesInstance(worldKey, maxCharges) <= 0;

        public static bool TryHarvest(string worldKey, int maxCharges, out int remaining)
            => DefaultInstance.TryHarvestInstance(worldKey, maxCharges, out remaining);

        public static void SetRemainingCharges(string worldKey, int remainingCharges)
            => DefaultInstance.SetRemainingChargesInstance(worldKey, remainingCharges);

        public static void ApplyNetworkSnapshot(byte[] encodedCharges)
            => DefaultInstance.ApplyNetworkSnapshotInstance(encodedCharges);

        public static void ResetAll()
            => DefaultInstance.ResetAllInstance();

        public void RegisterNodeInstance(string worldKey, int slotIndex, int maxCharges)
        {
            if (string.IsNullOrWhiteSpace(worldKey))
            {
                return;
            }

            string cleanKey = worldKey.Trim();
            if (slotIndex >= 0 && slotIndex < MaxNetworkSlots)
            {
                _slotToKey[slotIndex] = cleanKey;
                _keyToSlot[cleanKey] = slotIndex;

                byte pendingEncoded = _pendingSlotEncodedCharges[slotIndex];
                if (pendingEncoded > 0)
                {
                    int netCharges = Math.Max(0, pendingEncoded - 1);
                    _chargesByKey[cleanKey] = netCharges;
                    return;
                }
            }

            if (!_chargesByKey.ContainsKey(cleanKey))
            {
                _chargesByKey[cleanKey] = Math.Max(0, maxCharges);
            }
        }

        public int GetRemainingChargesInstance(string worldKey, int maxCharges)
        {
            int safeMax = Math.Max(0, maxCharges);
            if (string.IsNullOrWhiteSpace(worldKey))
            {
                return safeMax;
            }

            string cleanKey = worldKey.Trim();
            if (_chargesByKey.TryGetValue(cleanKey, out int remaining))
            {
                return Math.Max(0, remaining);
            }

            return safeMax;
        }

        public bool TryHarvestInstance(string worldKey, int maxCharges, out int remaining)
        {
            int safeMax = Math.Max(0, maxCharges);
            if (string.IsNullOrWhiteSpace(worldKey) || safeMax <= 0)
            {
                remaining = 0;
                return false;
            }

            string cleanKey = worldKey.Trim();
            int current = GetRemainingChargesInstance(cleanKey, safeMax);
            if (current <= 0)
            {
                remaining = 0;
                return false;
            }

            remaining = current - 1;
            _chargesByKey[cleanKey] = remaining;

            if (_keyToSlot.TryGetValue(cleanKey, out int slotIndex) && slotIndex >= 0 && slotIndex < MaxNetworkSlots)
            {
                _pendingSlotEncodedCharges[slotIndex] = (byte)Math.Min(255, remaining + 1);
            }

            if (ReferenceEquals(this, DefaultInstance))
            {
                OnNodeChargesChanged?.Invoke(cleanKey, remaining);
            }

            return true;
        }

        public void SetRemainingChargesInstance(string worldKey, int remainingCharges)
        {
            if (string.IsNullOrWhiteSpace(worldKey))
            {
                return;
            }

            string cleanKey = worldKey.Trim();
            int clamped = Math.Max(0, remainingCharges);
            _chargesByKey[cleanKey] = clamped;

            if (_keyToSlot.TryGetValue(cleanKey, out int slotIndex) && slotIndex >= 0 && slotIndex < MaxNetworkSlots)
            {
                _pendingSlotEncodedCharges[slotIndex] = (byte)Math.Min(255, clamped + 1);
            }

            if (ReferenceEquals(this, DefaultInstance))
            {
                OnNodeChargesChanged?.Invoke(cleanKey, clamped);
            }
        }

        /// <summary>
        /// Applies an authoritative 24-slot encoded snapshot from CoastalWorldRecord.ForestNodeCharges.
        /// Encoding: 0 = untouched/default, >= 1 = (remainingCharges + 1), so 1 means depleted (0 charges).
        /// </summary>
        public void ApplyNetworkSnapshotInstance(byte[] encodedCharges)
        {
            if (encodedCharges == null)
            {
                return;
            }

            int count = Math.Min(encodedCharges.Length, MaxNetworkSlots);
            for (int slot = 0; slot < count; slot++)
            {
                byte encoded = encodedCharges[slot];
                _pendingSlotEncodedCharges[slot] = encoded;

                if (encoded == 0)
                {
                    continue;
                }

                if (_slotToKey.TryGetValue(slot, out string key))
                {
                    int charges = encoded - 1;
                    bool changed = !_chargesByKey.TryGetValue(key, out int prev) || prev != charges;
                    _chargesByKey[key] = charges;

                    if (changed && ReferenceEquals(this, DefaultInstance))
                    {
                        OnNodeChargesChanged?.Invoke(key, charges);
                    }
                }
            }
        }

        public void ResetAllInstance()
        {
            _chargesByKey.Clear();
            _slotToKey.Clear();
            _keyToSlot.Clear();
            Array.Clear(_pendingSlotEncodedCharges, 0, _pendingSlotEncodedCharges.Length);
        }
    }
}
