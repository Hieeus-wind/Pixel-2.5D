using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherlands.Vitals.Editor
{
    /// <summary>
    /// Deterministic, idempotent Editor baker for the default VitalsConfig asset
    /// under Assets/Aetherlands/Generated/Vitals/. Preserves asset GUID when re-baked.
    /// </summary>
    public static class VitalsConfigBaker
    {
        public const string RootFolder = "Assets/Aetherlands/Generated/Vitals";
        public const string ConfigAssetPath = RootFolder + "/VitalsConfig.asset";

        [MenuItem("Tools/Aetherlands/Bake Vitals Assets")]
        public static void BakeMenu()
        {
            Bake();
        }

        public static VitalsConfig Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Exit Play Mode before baking vitals assets.");
            }

            EnsureFolder(RootFolder);

            VitalsConfig asset = AssetDatabase.LoadAssetAtPath<VitalsConfig>(ConfigAssetPath);
            bool created = false;
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<VitalsConfig>();
                created = true;
            }

            bool modified = ApplySettings(asset, VitalsSettings.Default);
            bool anyChanged = false;

            if (created)
            {
                AssetDatabase.CreateAsset(asset, ConfigAssetPath);
                anyChanged = true;
            }
            else if (modified)
            {
                EditorUtility.SetDirty(asset);
                anyChanged = true;
            }

            if (anyChanged)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log("Baked vitals config at " + ConfigAssetPath + ".");
            return asset;
        }

        private static bool ApplySettings(VitalsConfig asset, VitalsSettings defaults)
        {
            bool changed = false;
            changed |= Set(ref asset.baseMaxHp, defaults.BaseMaxHp);
            changed |= Set(ref asset.hpPerLevel, defaults.HpPerLevel);
            changed |= Set(ref asset.baseMaxMana, defaults.BaseMaxMana);
            changed |= Set(ref asset.manaPerLevel, defaults.ManaPerLevel);
            changed |= Set(ref asset.baseXpToLevel, defaults.BaseXpToLevel);
            changed |= Set(ref asset.xpGrowthPerLevel, defaults.XpGrowthPerLevel);
            changed |= Set(ref asset.manaRegenPerSecond, defaults.ManaRegenPerSecond);
            changed |= Set(ref asset.hpRegenPerSecond, defaults.HpRegenPerSecond);
            changed |= Set(ref asset.fishingCastManaCost, defaults.FishingCastManaCost);
            changed |= Set(ref asset.potionHealHp, defaults.PotionHealHp);
            changed |= Set(ref asset.potionRestoreMana, defaults.PotionRestoreMana);
            changed |= Set(ref asset.maxLevel, defaults.MaxLevel);
            return changed;
        }

        private static bool Set<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            return true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
