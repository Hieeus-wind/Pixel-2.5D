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
        public List<ZoneDefinition> Zones = new List<ZoneDefinition>
        {
            new ZoneDefinition
            {
                ZoneId = "coastal_crossing",
                DisplayName = "Coastal Crossing",
                SceneName = AppSceneNames.CoastalCrossing,
                DefaultPortalId = "default",
                IsUnlocked = true
            },
            new ZoneDefinition
            {
                ZoneId = "coastal_village",
                DisplayName = "Coastal Village",
                SceneName = AppSceneNames.CoastalVillage,
                DefaultPortalId = "from_crossing",
                IsUnlocked = true
            },
            new ZoneDefinition
            {
                ZoneId = "whispering_forest",
                DisplayName = "Whispering Forest",
                SceneName = AppSceneNames.WhisperingForest,
                DefaultPortalId = "from_village",
                IsUnlocked = true
            }
        };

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
            if (string.Equals(zoneId, "coastal_village", StringComparison.OrdinalIgnoreCase))
            {
                return AppSceneNames.CoastalVillage;
            }
            if (string.Equals(zoneId, "whispering_forest", StringComparison.OrdinalIgnoreCase))
            {
                return AppSceneNames.WhisperingForest;
            }
            return AppSceneNames.CoastalCrossing;
        }

        public static string ResolveDisplayName(string zoneId)
        {
            if (string.Equals(zoneId, "coastal_village", StringComparison.OrdinalIgnoreCase))
            {
                return "Coastal Village";
            }
            if (string.Equals(zoneId, "whispering_forest", StringComparison.OrdinalIgnoreCase))
            {
                return "Whispering Forest";
            }
            return "Coastal Crossing";
        }
    }
}
