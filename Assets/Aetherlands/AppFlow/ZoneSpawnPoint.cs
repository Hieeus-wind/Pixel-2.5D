using System;
using UnityEngine;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Marks a deterministic arrival point in a gameplay scene for a given portal ID.
    /// </summary>
    public sealed class ZoneSpawnPoint : MonoBehaviour
    {
        public string portalId = "default";
        [Tooltip("0 = South, 1 = North, 2 = East, 3 = West")]
        public int facingDirection = 1;

        public static ZoneSpawnPoint FindBest(string requestedPortalId)
        {
            var all = FindObjectsByType<ZoneSpawnPoint>(FindObjectsSortMode.None);
            if (all == null || all.Length == 0) return null;

            if (!string.IsNullOrWhiteSpace(requestedPortalId))
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (string.Equals(all[i].portalId, requestedPortalId, StringComparison.OrdinalIgnoreCase))
                    {
                        return all[i];
                    }
                }
            }

            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].portalId, "default", StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }

            return all[0];
        }
    }
}
