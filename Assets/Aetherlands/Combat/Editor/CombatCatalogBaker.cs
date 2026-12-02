using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherlands.Combat.Editor
{
    /// <summary>
    /// Deterministic, idempotent Editor baker for CombatCatalog, WeaponDefinitions, and EnemyDefinitions
    /// under Assets/Aetherlands/Generated/Combat/. Preserves asset GUIDs when re-baked.
    /// </summary>
    public static class CombatCatalogBaker
    {
        public const string RootFolder = "Assets/Aetherlands/Generated/Combat";
        public const string WeaponsFolder = RootFolder + "/Weapons";
        public const string EnemiesFolder = RootFolder + "/Enemies";
        public const string CatalogAssetPath = RootFolder + "/CombatCatalog.asset";

        [MenuItem("Tools/Aetherlands/Bake Combat Assets")]
        public static void BakeMenu()
        {
            Bake();
        }

        public static CombatCatalog Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Exit Play Mode before baking combat assets.");
            }

            EnsureFolder(RootFolder);
            EnsureFolder(WeaponsFolder);
            EnsureFolder(EnemiesFolder);

            bool anyChanged = false;

            WeaponStats[] weaponDefaults = CombatCatalog.GetDefaultWeaponStats();
            List<WeaponDefinition> bakedWeapons = new List<WeaponDefinition>(weaponDefaults.Length);
            for (int i = 0; i < weaponDefaults.Length; i++)
            {
                WeaponStats stats = weaponDefaults[i];
                string path = $"{WeaponsFolder}/{stats.ItemId}.asset";
                WeaponDefinition def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<WeaponDefinition>();
                    def.ApplyStats(stats);
                    AssetDatabase.CreateAsset(def, path);
                    anyChanged = true;
                }
                else
                {
                    def.ApplyStats(stats);
                    EditorUtility.SetDirty(def);
                    anyChanged = true;
                }

                bakedWeapons.Add(def);
            }

            EnemyStats[] enemyDefaults = CombatCatalog.GetDefaultEnemyStats();
            List<EnemyDefinition> bakedEnemies = new List<EnemyDefinition>(enemyDefaults.Length);
            for (int i = 0; i < enemyDefaults.Length; i++)
            {
                EnemyStats stats = enemyDefaults[i];
                string path = $"{EnemiesFolder}/{stats.EnemyId}.asset";
                EnemyDefinition def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<EnemyDefinition>();
                    def.ApplyStats(stats);
                    AssetDatabase.CreateAsset(def, path);
                    anyChanged = true;
                }
                else
                {
                    def.ApplyStats(stats);
                    EditorUtility.SetDirty(def);
                    anyChanged = true;
                }

                bakedEnemies.Add(def);
            }

            CombatCatalog catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CombatCatalog>();
                catalog.weapons = bakedWeapons;
                catalog.enemies = bakedEnemies;
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
                anyChanged = true;
            }
            else
            {
                catalog.weapons = bakedWeapons;
                catalog.enemies = bakedEnemies;
                EditorUtility.SetDirty(catalog);
                anyChanged = true;
            }

            if (anyChanged)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"Baked combat catalog ({bakedWeapons.Count} weapons, {bakedEnemies.Count} enemies) at {CatalogAssetPath}.");
            return catalog;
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
