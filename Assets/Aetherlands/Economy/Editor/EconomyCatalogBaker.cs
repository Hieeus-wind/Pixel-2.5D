using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherlands.Economy.Editor
{
    /// <summary>
    /// Deterministic, idempotent Editor baker for default coastal ItemCatalog
    /// and 12 ItemDefinition assets under Assets/Aetherlands/Generated/Economy/.
    /// Preserves asset GUIDs when re-baked.
    /// </summary>
    public static class EconomyCatalogBaker
    {
        public const string RootFolder = "Assets/Aetherlands/Generated/Economy";
        public const string ItemsFolder = RootFolder + "/Items";
        public const string CatalogAssetPath = RootFolder + "/ItemCatalog.asset";

        [MenuItem("Tools/Aetherlands/Bake Economy Assets")]
        public static void BakeMenu()
        {
            Bake();
        }

        public static ItemCatalog Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Exit Play Mode before baking economy assets.");
            }

            EnsureFolder(RootFolder);
            EnsureFolder(ItemsFolder);

            DefaultItemData.Entry[] entries = DefaultItemData.Entries;
            var bakedItems = new List<ItemDefinition>(entries.Length);
            bool anyChanged = false;

            for (int i = 0; i < entries.Length; i++)
            {
                DefaultItemData.Entry entry = entries[i];
                string assetPath = ItemsFolder + "/" + entry.AssetFileName;
                ItemDefinition asset = AssetDatabase.LoadAssetAtPath<ItemDefinition>(assetPath);
                bool created = false;

                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<ItemDefinition>();
                    created = true;
                }

                bool modified = ApplySpec(asset, entry.Spec);
                if (created)
                {
                    AssetDatabase.CreateAsset(asset, assetPath);
                    anyChanged = true;
                }
                else if (modified)
                {
                    EditorUtility.SetDirty(asset);
                    anyChanged = true;
                }

                bakedItems.Add(asset);
            }

            ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogAssetPath);
            bool catalogCreated = false;
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ItemCatalog>();
                catalogCreated = true;
            }

            bool catalogModified = ApplyCatalogItems(catalog, bakedItems);
            if (catalogCreated)
            {
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
                anyChanged = true;
            }
            else if (catalogModified)
            {
                EditorUtility.SetDirty(catalog);
                anyChanged = true;
            }

            catalog.InvalidateCache();

            if (anyChanged)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log("Baked economy assets at " + CatalogAssetPath + " (" + bakedItems.Count + " items).");
            return catalog;
        }

        private static bool ApplySpec(ItemDefinition asset, ItemSpec spec)
        {
            bool changed = false;
            changed |= Set(ref asset.id, spec.Id);
            changed |= Set(ref asset.displayName, spec.DisplayName);
            changed |= Set(ref asset.category, spec.Category);
            changed |= Set(ref asset.maxStack, spec.MaxStack);
            changed |= Set(ref asset.buyPrice, spec.BuyPrice);
            changed |= Set(ref asset.sellPrice, spec.SellPrice);
            changed |= Set(ref asset.tradeable, spec.Tradeable);
            changed |= Set(ref asset.description, spec.Description);
            return changed;
        }

        private static bool ApplyCatalogItems(ItemCatalog catalog, List<ItemDefinition> bakedItems)
        {
            if (catalog.items == null)
            {
                catalog.items = new List<ItemDefinition>(bakedItems);
                return true;
            }

            if (catalog.items.Count != bakedItems.Count)
            {
                catalog.items.Clear();
                catalog.items.AddRange(bakedItems);
                return true;
            }

            bool changed = false;
            for (int i = 0; i < bakedItems.Count; i++)
            {
                if (catalog.items[i] != bakedItems[i])
                {
                    catalog.items[i] = bakedItems[i];
                    changed = true;
                }
            }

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
