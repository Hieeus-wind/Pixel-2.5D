using System;

namespace Aetherlands.Economy
{
    /// <summary>
    /// Canonical default item definitions used by both runtime fallback catalogs
    /// and deterministic Editor asset baking.
    /// </summary>
    public static class DefaultItemData
    {
        public readonly struct Entry
        {
            public readonly string AssetFileName;
            public readonly ItemSpec Spec;

            public Entry(string assetFileName, ItemSpec spec)
            {
                AssetFileName = assetFileName;
                Spec = spec;
            }
        }

        public static readonly Entry[] Entries =
        {
            new Entry("FishingRod.asset", new ItemSpec(
                ItemIds.FishingRod, "Coastal Fishing Rod", ItemCategory.Tool,
                maxStack: 1, buyPrice: 0, sellPrice: 0, tradeable: false,
                description: "Sturdy timber rod suited for coastal tides. Cannot be consumed or traded.")),

            new Entry("CoastalBait.asset", new ItemSpec(
                ItemIds.CoastalBait, "Coastal Bait", ItemCategory.Consumable,
                maxStack: 99, buyPrice: 15, sellPrice: 5, tradeable: true,
                description: "Scented shoreline bait favored by harbor fish.")),

            new Entry("SeaShell.asset", new ItemSpec(
                ItemIds.SeaShell, "Sea Shell", ItemCategory.Treasure,
                maxStack: 99, buyPrice: 25, sellPrice: 12, tradeable: true,
                description: "Sun-bleached spiral shell prized by coastal collectors.")),

            new Entry("TidalPearl.asset", new ItemSpec(
                ItemIds.TidalPearl, "Tidal Pearl", ItemCategory.Treasure,
                maxStack: 99, buyPrice: 60, sellPrice: 35, tradeable: true,
                description: "Luminous pearl formed in deep reef currents.")),

            new Entry("CoastalPotion.asset", new ItemSpec(
                ItemIds.CoastalPotion, "Coastal Potion", ItemCategory.Consumable,
                maxStack: 20, buyPrice: 40, sellPrice: 18, tradeable: true,
                description: "Brisk sea-herb tonic brewed at the harbor station.")),

            new Entry("LanternCharm.asset", new ItemSpec(
                ItemIds.LanternCharm, "Lantern Charm", ItemCategory.Material,
                maxStack: 20, buyPrice: 90, sellPrice: 45, tradeable: true,
                description: "Warm amber glass talisman crafted for night crossings.")),

            new Entry("Anchovy.asset", new ItemSpec(
                ItemIds.Anchovy, "Anchovy", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 12, tradeable: true,
                description: "Common silver schooling fish caught near shallow pilings.")),

            new Entry("Sardine.asset", new ItemSpec(
                ItemIds.Sardine, "Sardine", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 16, tradeable: true,
                description: "Common coastal fish with a bright golden sheen.")),

            new Entry("CoastalBream.asset", new ItemSpec(
                ItemIds.CoastalBream, "Coastal Bream", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 32, tradeable: true,
                description: "Uncommon bottom-hugging bream with mossy green fins.")),

            new Entry("CoralSnapper.asset", new ItemSpec(
                ItemIds.CoralSnapper, "Coral Snapper", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 45, tradeable: true,
                description: "Uncommon crimson-backed snapper drawn to sunlit reefs.")),

            new Entry("LanternBass.asset", new ItemSpec(
                ItemIds.LanternBass, "Lantern Bass", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 85, tradeable: true,
                description: "Rare deep-water bass with faint amber bioluminescence.")),

            new Entry("AetherTuna.asset", new ItemSpec(
                ItemIds.AetherTuna, "Aether Tuna", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 160, tradeable: true,
                description: "Epic pelagic tuna shimmering with coastal aether.")),

            new Entry("IronShortsword.asset", new ItemSpec(
                ItemIds.IronShortsword, "Iron Shortsword", ItemCategory.Tool,
                maxStack: 1, buyPrice: 40, sellPrice: 20, tradeable: true,
                description: "Balanced forged iron blade suited for melee sweeps and whirlwind strikes.")),

            new Entry("FlintShiv.asset", new ItemSpec(
                ItemIds.FlintShiv, "Flint Shiv", ItemCategory.Tool,
                maxStack: 1, buyPrice: 35, sellPrice: 17, tradeable: true,
                description: "Keen sea-flint dagger built for rapid slashes and high critical strikes.")),

            new Entry("OakShortbow.asset", new ItemSpec(
                ItemIds.OakShortbow, "Oak Shortbow", ItemCategory.Tool,
                maxStack: 1, buyPrice: 45, sellPrice: 22, tradeable: true,
                description: "Flexible coastal oak bow firing swift arrows and triple volleys.")),

            new Entry("ApprenticeStaff.asset", new ItemSpec(
                ItemIds.ApprenticeStaff, "Apprentice Staff", ItemCategory.Tool,
                maxStack: 1, buyPrice: 50, sellPrice: 25, tradeable: true,
                description: "Aether-tipped timber staff channeling arcane orbs and tidal novas.")),

            new Entry("ManaElixir.asset", new ItemSpec(
                ItemIds.ManaElixir, "Mana Elixir", ItemCategory.Consumable,
                maxStack: 20, buyPrice: 25, sellPrice: 12, tradeable: true,
                description: "Azure crystal tonic that restores +40 Mana.")),

            new Entry("AncientOakWood.asset", new ItemSpec(
                ItemIds.AncientOakWood, "Ancient Oak Wood", ItemCategory.Material,
                maxStack: 99, buyPrice: 0, sellPrice: 14, tradeable: true,
                description: "Dense highland timber harvested from Whispering Forest oaks.")),

            new Entry("ForestHerb.asset", new ItemSpec(
                ItemIds.ForestHerb, "Forest Herb", ItemCategory.Material,
                maxStack: 99, buyPrice: 0, sellPrice: 10, tradeable: true,
                description: "Fragrant emerald leaf used to brew restorative coastal tonics.")),

            new Entry("BlueCrystal.asset", new ItemSpec(
                ItemIds.BlueCrystal, "Blue Crystal", ItemCategory.Material,
                maxStack: 99, buyPrice: 0, sellPrice: 28, tradeable: true,
                description: "Resonant azure shard mined from ancient forest ruins.")),

            new Entry("CrystalBlade.asset", new ItemSpec(
                ItemIds.CrystalBlade, "Crystal Blade", ItemCategory.Equipment,
                maxStack: 1, buyPrice: 0, sellPrice: 95, tradeable: true,
                description: "Aether-forged crystal sword granting +12 ATK.")),

            new Entry("OakBuckler.asset", new ItemSpec(
                ItemIds.OakBuckler, "Oak Buckler", ItemCategory.Equipment,
                maxStack: 1, buyPrice: 0, sellPrice: 45, tradeable: true,
                description: "Iron-rimmed ancient oak shield granting +8 DEF.")),

            new Entry("ReefMail.asset", new ItemSpec(
                ItemIds.ReefMail, "Reef Mail", ItemCategory.Equipment,
                maxStack: 1, buyPrice: 0, sellPrice: 120, tradeable: true,
                description: "Shell-plated coastal hauberk granting +14 DEF and +30 Max HP.")),

            new Entry("TidecallerRing.asset", new ItemSpec(
                ItemIds.TidecallerRing, "Tidecaller Ring", ItemCategory.Equipment,
                maxStack: 1, buyPrice: 0, sellPrice: 110, tradeable: true,
                description: "Pearl-set silver signet granting +6 ATK and +20 Max Mana.")),

            new Entry("HerbalTonic.asset", new ItemSpec(
                ItemIds.HerbalTonic, "Herbal Tonic", ItemCategory.Consumable,
                maxStack: 20, buyPrice: 0, sellPrice: 24, tradeable: true,
                description: "Concentrated forest-herb brew restoring +35 HP and +25 Mana.")),

            new Entry("AetherLantern.asset", new ItemSpec(
                ItemIds.AetherLantern, "Aether Lantern", ItemCategory.Tool,
                maxStack: 1, buyPrice: 0, sellPrice: 65, tradeable: true,
                description: "Handheld brass-and-crystal aether lantern that illuminates the coast and forest at night.")),

            new Entry("Moonshard.asset", new ItemSpec(
                ItemIds.Moonshard, "Moonshard", ItemCategory.Material,
                maxStack: 99, buyPrice: 0, sellPrice: 35, tradeable: true,
                description: "Luminous violet-silver crystal shard dropped by nocturnal forest creatures.")),

            new Entry("MoonlightSquid.asset", new ItemSpec(
                ItemIds.MoonlightSquid, "Moonlight Squid", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 65, tradeable: true,
                description: "Rare translucent nocturnal squid shimmering with silver moonbeams.")),

            new Entry("AbyssalAngler.asset", new ItemSpec(
                ItemIds.AbyssalAngler, "Abyssal Angler", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 85, tradeable: true,
                description: "Rare deep-sea nocturnal hunter with a glowing cyan-amber lure.")),

            new Entry("StarlightKoi.asset", new ItemSpec(
                ItemIds.StarlightKoi, "Starlight Koi", ItemCategory.Fish,
                maxStack: 99, buyPrice: 0, sellPrice: 110, tradeable: true,
                description: "Epic celestial nocturnal koi speckled with radiant starlight scales."))
        };

        public static bool TryGetDefaultSpec(string itemId, out ItemSpec spec)
        {
            if (!string.IsNullOrEmpty(itemId))
            {
                for (int i = 0; i < Entries.Length; i++)
                {
                    if (string.Equals(Entries[i].Spec.Id, itemId, StringComparison.Ordinal))
                    {
                        spec = Entries[i].Spec;
                        return true;
                    }
                }
            }

            spec = default;
            return false;
        }
    }
}
