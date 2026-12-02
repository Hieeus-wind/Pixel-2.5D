using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Economy
{
    /// <summary>
    /// Authoritative catalog of economy items with zero-allocation runtime lookups
    /// and a deterministic runtime fallback for scenes without a baked catalog assigned.
    /// </summary>
    [CreateAssetMenu(menuName = "Aetherlands/Economy/Item Catalog", fileName = "ItemCatalog")]
    public sealed class ItemCatalog : ScriptableObject, IItemCatalog
    {
        public List<ItemDefinition> items = new List<ItemDefinition>();

        private readonly Dictionary<string, ItemSpec> _specById = new Dictionary<string, ItemSpec>(StringComparer.Ordinal);
        private readonly List<ItemSpec> _allItems = new List<ItemSpec>();
        private readonly List<ItemSpec> _shopBuyableItems = new List<ItemSpec>();
        private bool _cacheBuilt;
        private bool _ownsRuntimeDefinitions;

        public IReadOnlyList<ItemSpec> AllItems
        {
            get
            {
                EnsureCache();
                return _allItems;
            }
        }

        public IReadOnlyList<ItemSpec> ShopBuyableItems
        {
            get
            {
                EnsureCache();
                return _shopBuyableItems;
            }
        }

        public bool TryGetSpec(string itemId, out ItemSpec spec)
        {
            EnsureCache();
            if (string.IsNullOrEmpty(itemId))
            {
                spec = default;
                return false;
            }

            return _specById.TryGetValue(itemId, out spec);
        }

        public ItemSpec GetById(string itemId)
        {
            return TryGetSpec(itemId, out ItemSpec spec) ? spec : default;
        }

        public void InvalidateCache()
        {
            _cacheBuilt = false;
        }

        public static ItemCatalog CreateRuntimeDefault()
        {
            ItemCatalog catalog = CreateInstance<ItemCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            catalog._ownsRuntimeDefinitions = true;
            catalog.items = new List<ItemDefinition>(DefaultItemData.Entries.Length);

            for (int i = 0; i < DefaultItemData.Entries.Length; i++)
            {
                ItemDefinition def = CreateInstance<ItemDefinition>();
                def.hideFlags = HideFlags.HideAndDontSave;
                def.ApplySpec(DefaultItemData.Entries[i].Spec);
                catalog.items.Add(def);
            }

            catalog.RebuildCache();
            return catalog;
        }

        private void OnEnable()
        {
            _cacheBuilt = false;
        }

        private void OnValidate()
        {
            _cacheBuilt = false;
        }

        private void OnDestroy()
        {
            if (!_ownsRuntimeDefinitions || items == null)
            {
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(items[i]);
                    }
                    else
                    {
                        DestroyImmediate(items[i]);
                    }
                }
            }

            items.Clear();
            _ownsRuntimeDefinitions = false;
        }

        private void EnsureCache()
        {
            if (!_cacheBuilt)
            {
                RebuildCache();
            }
        }

        private void RebuildCache()
        {
            _specById.Clear();
            _allItems.Clear();
            _shopBuyableItems.Clear();

            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDefinition def = items[i];
                    if (def == null || string.IsNullOrEmpty(def.id))
                    {
                        continue;
                    }

                    ItemSpec spec = def.ToSpec();
                    if (_specById.ContainsKey(spec.Id))
                    {
                        continue;
                    }

                    _specById.Add(spec.Id, spec);
                    _allItems.Add(spec);
                    if (spec.IsBuyable)
                    {
                        _shopBuyableItems.Add(spec);
                    }
                }
            }

            _cacheBuilt = true;
        }
    }
}
