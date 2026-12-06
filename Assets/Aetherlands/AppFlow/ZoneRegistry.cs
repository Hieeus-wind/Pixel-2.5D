using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.AppFlow
{
    public static class AppSceneNames
    {
        public const string Bootstrap = "00_Bootstrap";
        public const string Auth = "01_Auth";
        public const string Character = "02_Character";
        public const string ServerLobby = "03_ServerLobby";
        public const string CoastalCrossing = "10_CoastalCrossing";
        public const string CoastalVillage = "11_CoastalVillage";
        public const string WhisperingForest = "12_WhisperingForest";
        public const string SunkenReefArena = "13_SunkenReefArena";

        public const string CoastalCrossingId = "coastal_crossing";
        public const string CoastalVillageId = "coastal_village";
        public const string WhisperingForestId = "whispering_forest";
        public const string SunkenReefArenaId = "sunken_reef_arena";
    }

    [Serializable]
    public sealed class ZoneDefinition
    {
        public string ZoneId;
        public string DisplayName;
        public string SceneName;
        public string DefaultPortalId = "default";
        public bool IsUnlocked = true;
    }

    [CreateAssetMenu(menuName = "Aetherlands/Zone Registry", fileName = "ZoneRegistry")]
    public sealed class ZoneRegistry : ScriptableObject
    {
        public const string SunkenReefArrivalPortalId = "from_forest";
        public const string SunkenReefReturnZoneId = AppSceneNames.WhisperingForestId;
        public const string SunkenReefReturnPortalId = "from_boss_arena";

        public List<ZoneDefinition> Zones = new List<ZoneDefinition>
        {
            new ZoneDefinition
            {
                ZoneId = AppSceneNames.CoastalCrossingId,
                DisplayName = "Coastal Crossing",
                SceneName = AppSceneNames.CoastalCrossing,
                DefaultPortalId = "default",
                IsUnlocked = true
            },
            new ZoneDefinition
            {
                ZoneId = AppSceneNames.CoastalVillageId,
                DisplayName = "Coastal Village",
                SceneName = AppSceneNames.CoastalVillage,
                DefaultPortalId = "from_crossing",
                IsUnlocked = true
            },
            new ZoneDefinition
            {
                ZoneId = AppSceneNames.WhisperingForestId,
                DisplayName = "Whispering Forest",
                SceneName = AppSceneNames.WhisperingForest,
                DefaultPortalId = "from_village",
                IsUnlocked = true
            },
            new ZoneDefinition
            {
                ZoneId = AppSceneNames.SunkenReefArenaId,
                DisplayName = "Sunken Reef Arena",
                SceneName = AppSceneNames.SunkenReefArena,
                DefaultPortalId = SunkenReefArrivalPortalId,
                IsUnlocked = true
            }
        };

        /// <summary>
        /// Idempotently ensures all default zones (including M6 Sunken Reef Arena) exist and are unlocked
        /// on an already-serialized ZoneRegistry asset during Editor baking or runtime startup.
        /// </summary>
        public void EnsureDefaultZonesPresent()
        {
            if (Zones == null)
            {
                Zones = new List<ZoneDefinition>();
            }

            EnsureZone(AppSceneNames.CoastalCrossingId, "Coastal Crossing", AppSceneNames.CoastalCrossing, "default", true);
            EnsureZone(AppSceneNames.CoastalVillageId, "Coastal Village", AppSceneNames.CoastalVillage, "from_crossing", true);
            EnsureZone(AppSceneNames.WhisperingForestId, "Whispering Forest", AppSceneNames.WhisperingForest, "from_village", true);
            EnsureZone(AppSceneNames.SunkenReefArenaId, "Sunken Reef Arena", AppSceneNames.SunkenReefArena, SunkenReefArrivalPortalId, true);
        }

        private void EnsureZone(string zoneId, string displayName, string sceneName, string defaultPortalId, bool unlocked)
        {
            ZoneDefinition existing = FindById(zoneId);
            if (existing != null)
            {
                existing.DisplayName = displayName;
                existing.SceneName = sceneName;
                existing.DefaultPortalId = defaultPortalId;
                existing.IsUnlocked = unlocked;
                return;
            }

            Zones.Add(new ZoneDefinition
            {
                ZoneId = zoneId,
                DisplayName = displayName,
                SceneName = sceneName,
                DefaultPortalId = defaultPortalId,
                IsUnlocked = unlocked
            });
        }

        public ZoneDefinition FindById(string zoneId)
        {
            if (string.IsNullOrWhiteSpace(zoneId) || Zones == null) return null;
            for (int i = 0; i < Zones.Count; i++)
            {
                if (string.Equals(Zones[i].ZoneId, zoneId, StringComparison.OrdinalIgnoreCase))
                {
                    return Zones[i];
                }
            }
            return null;
        }

        public ZoneDefinition FindBySceneName(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName) || Zones == null) return null;
            for (int i = 0; i < Zones.Count; i++)
            {
                if (string.Equals(Zones[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    return Zones[i];
                }
            }
            return null;
        }

        public static string ResolveSceneName(string zoneId)
        {
            if (string.Equals(zoneId, AppSceneNames.CoastalVillageId, StringComparison.OrdinalIgnoreCase))
            {
                return AppSceneNames.CoastalVillage;
            }
            if (string.Equals(zoneId, AppSceneNames.WhisperingForestId, StringComparison.OrdinalIgnoreCase))
            {
                return AppSceneNames.WhisperingForest;
            }
            if (string.Equals(zoneId, AppSceneNames.SunkenReefArenaId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(zoneId, "sunken_reef_boss", StringComparison.OrdinalIgnoreCase))
            {
                return AppSceneNames.SunkenReefArena;
            }
            return AppSceneNames.CoastalCrossing;
        }

        public static string ResolveDisplayName(string zoneId)
        {
            if (string.Equals(zoneId, AppSceneNames.CoastalVillageId, StringComparison.OrdinalIgnoreCase))
            {
                return "Coastal Village";
            }
            if (string.Equals(zoneId, AppSceneNames.WhisperingForestId, StringComparison.OrdinalIgnoreCase))
            {
                return "Whispering Forest";
            }
            if (string.Equals(zoneId, AppSceneNames.SunkenReefArenaId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(zoneId, "sunken_reef_boss", StringComparison.OrdinalIgnoreCase))
            {
                return "Sunken Reef Arena";
            }
            return "Coastal Crossing";
        }
    }
}
