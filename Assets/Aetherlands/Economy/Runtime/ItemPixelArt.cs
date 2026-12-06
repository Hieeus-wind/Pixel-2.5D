using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Economy
{
    /// <summary>
    /// 100% code-generated 16x16 FilterMode.Point RPG pixel art for all 30 coastal, forest, and nocturnal items.
    /// Produces crisp dark-ink (#181425) outlined icons for both UGUI slots and world-space held hands.
    /// </summary>
    public static class ItemPixelArt
    {
        public const int SpriteSize = 16;
        public const float UiPixelsPerUnit = 16f;
        public const float WorldHandPixelsPerUnit = 26f;

        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Ink = new Color32(24, 20, 37, 255); // #181425
        private static readonly Color32 SlateOutline = new Color32(52, 52, 72, 255); // #343448

        // Fishing Rod (bamboo/timber rod, steel reel, line, red-white bobber)
        private static readonly string[] PatternFishingRod =
        {
            "..........KKK...",
            ".........KhhWK..",
            "........KhWKKsK.",
            ".......KhWK..s..",
            "......KhWK...s..",
            ".....KhWK....s..",
            "....KhWK.....s..",
            "...KhWK.....KKK.",
            "..KhWKK....KRRrK",
            ".KhWKSsK...KRprK",
            ".KWWKSSK...KpppK",
            "KhwWKKK....KpppK",
            "KwWK........KKK.",
            "KwwK............",
            ".KK.............",
            "................"
        };

        // Coastal Bait (curly red-pink worm/lure on gleaming silver hook)
        private static readonly string[] PatternCoastalBait =
        {
            ".......KKK......",
            "......KspSK.....",
            "......KsKSK.....",
            ".......KKsK.....",
            "....KKKKKsK.....",
            "...KlllmmK......",
            "..KlpmlmdK......",
            "..KmmddmKK......",
            "...KKKKmldK.....",
            ".....KKplmdK....",
            "...KKsKmmmdK....",
            "..KsKKKddmmK....",
            "..KsK..KmmK.....",
            "..KSSKKKddK.....",
            "...KKKKKKK......",
            "................"
        };

        // Sea Shell (warm coral-cream ribbed scallop shell with shine)
        private static readonly string[] PatternSeaShell =
        {
            "................",
            ".....KKKKKK.....",
            "...KKllmmllKK...",
            "..KlplmclmcllK..",
            ".KllcmclmclmccK.",
            ".KlmcmclmclmcdcK",
            ".KmcmcdmcmdcmcdK",
            ".KmcdcdmcmdcdcdK",
            "..KmcdcmdcmdcdK.",
            "..KmdcdmcmdcdcK.",
            "...KmdcdmdcdcK..",
            "...KKmdcdcdcKK..",
            "....KKddddcKK...",
            ".....KKdddKK....",
            "......KKKKK.....",
            "................"
        };

        // Tidal Pearl (luminous aqua-white pearl with specular gleam)
        private static readonly string[] PatternTidalPearl =
        {
            "............g...",
            "...........gpg..",
            ".....KKKKKK.g...",
            "...KKlllllaKK...",
            "..KllppplllaaK..",
            ".KllpppppllaaaK.",
            ".KllpppllllaaaK.",
            ".KlllllllaaaadK.",
            ".KlllllaaaaaddK.",
            ".KlaaaaaaaadddK.",
            ".KlaaaaaadddddK.",
            "..KaaaaddddddK..",
            ".g.KKddddddKK...",
            "gpg..KKKKKK.....",
            ".g..............",
            "................"
        };

        // Coastal Potion (glass flask, cork stopper, glowing ruby-rose liquid, highlight)
        private static readonly string[] PatternCoastalPotion =
        {
            "......KKKK......",
            ".....KccCCK.....",
            ".....KccCCK.....",
            "....KKggggKK....",
            "....KGggggGK....",
            ".....KGGGGK.....",
            "....KGG..GGK....",
            "...KGGllllGGK...",
            "..KGGpprrrlGGK..",
            "..KGpprrrrrdGK..",
            "..KGpprrrrrdGK..",
            "..KGprrrrrddGK..",
            "..KGGrrrrddGGK..",
            "...KGGddddGGK...",
            "....KKKKKKKK....",
            "................"
        };

        // Lantern Charm (ornate brass coastal lantern with glowing golden flame)
        private static readonly string[] PatternLanternCharm =
        {
            "......KKKK......",
            ".....KyKKyK.....",
            "......KBBK......",
            "....KKyBByKK....",
            "...KyyBBBBbbK...",
            "..KKKKKKKKKKKK..",
            "...KBgpooogbK...",
            "...KBgoffogbK...",
            "...KBgpfpogbK...",
            "...KBgpfpogbK...",
            "...KBgoffogbK...",
            "...KBgooogbbK...",
            "..KKKKKKKKKKKK..",
            "...KyyBBBBbbK...",
            "....KKKKKKKK....",
            "................"
        };

        // Anchovy (Slender silver-teal schooling fish)
        private static readonly string[] PatternAnchovy =
        {
            "................",
            "................",
            "................",
            "......KKKK......",
            ".....KffffK.....",
            ".KK.KKBBBBKKK...",
            "KffKBBAAAAABBK..",
            "KffKBBAAABKpwBK.",
            ".KfKBBBBBBKwwBK.",
            ".KfKllllllllllK.",
            "KffKllllllllKK..",
            "KffKKllllllK....",
            ".KK..KKKKKK.....",
            "................",
            "................",
            "................"
        };

        // Sardine (Slender teal-blue fish with bright golden lateral stripe & forked tail)
        private static readonly string[] PatternSardine =
        {
            "................",
            "................",
            "................",
            ".....KKKKK......",
            ".KK.KfffffK.....",
            "KffKKBBBBBBKK...",
            "KffKBBBBBBBBBK..",
            ".KfKAAAAAAKpwBK.",
            ".KfKBBAAAABwwBK.",
            ".KfKllllllllllK.",
            "KffKllllllllKK..",
            "KffKKllffllK....",
            ".KK..KKKKKK.....",
            "................",
            "................",
            "................"
        };

        // Coastal Bream (Tall rounded bream silhouette, mossy green dorsal accent, warm gold belly)
        private static readonly string[] PatternCoastalBream =
        {
            "................",
            ".....KKKKKK.....",
            "....KffAAffK....",
            "...KBBBBBBBBK...",
            ".KKKBBAAAABBBK..",
            "KffKBBBBBBBBBBK.",
            "KffKBBBBBBKpwBK.",
            ".KfKBBAAABKwwBK.",
            ".KfKllllllBBBBK.",
            "KffKllllllllllK.",
            "KffKllllllllKK..",
            ".KKKllffffllK...",
            "....KKffffKK....",
            "......KKKK......",
            "................",
            "................"
        };

        // Coral Snapper (Arched crimson back, spiky dorsal fin, warm cream belly, gold accent)
        private static readonly string[] PatternCoralSnapper =
        {
            "................",
            "....KK.KK.KK....",
            "...KffKffKffK...",
            "...KBBBBBBBBKK..",
            ".KKKBBAAABBBBBK.",
            "KffKBBBBBBBBBBK.",
            "KffKBBAAAABpwBK.",
            ".KfKBBBBBBKwwBK.",
            ".KfKllllllBBBBK.",
            "KffKllllllllllK.",
            "KffKllllllllKK..",
            ".KKKllffffllK...",
            "....KKKKKKKK....",
            "................",
            "................",
            "................"
        };

        // Lantern Bass (Deep slate-navy body, glowing amber bioluminescent lure & spots, crimson fins, mint belly)
        private static readonly string[] PatternLanternBass =
        {
            "............KK..",
            "...........KAAK.",
            "....KKKKKK.KApK.",
            "...KffffffK.KK..",
            ".KKKBBBBBBBBKK..",
            "KffKBBABBBAABBK.",
            "KffKBBBBBBKpwBK.",
            ".KfKBBABBBKwwBK.",
            ".KfKllllllBBBBK.",
            "KffKllAlllllllK.",
            "KffKllllllllKK..",
            ".KKKllffffllK...",
            "....KKKKKKKK....",
            "................",
            "................",
            "................"
        };

        // Aether Tuna (Broad powerful torpedo body, crescent forked tail, golden finlets, shimmering aether stripe)
        private static readonly string[] PatternAetherTuna =
        {
            "................",
            "......KKKK......",
            ".KK..KffffK.....",
            "KffKKBBBBBBKKK..",
            "KffKBBBBBBBBBBK.",
            ".KfKBBAAAAAAABBK",
            ".KfKBBBBAAKpwBBK",
            ".KfKBBAAAAKwwBBK",
            ".KfKllllllllBBBK",
            "KffKllllllllllK.",
            "KffKKllffllllK..",
            ".KK..KffffKKK...",
            "......KKKK......",
            "................",
            "................",
            "................"
        };

        // Iron Shortsword (forged steel blade, brass crossguard, leather grip)
        private static readonly string[] PatternIronShortsword =
        {
            "...........KKK..",
            "..........KppSK.",
            ".........KppsSK.",
            "........KppsSK..",
            ".......KppsSK...",
            "......KppsSK....",
            ".....KppsSK.....",
            "..KKKppsSK......",
            ".KggKppsK.......",
            "..KKggGK........",
            "....KgwGK.......",
            "....KwKKgK......",
            "..KKwK.KggK.....",
            ".KSSK...KK......",
            ".KssK...........",
            "..KK............"
        };

        // Flint Shiv (sea-flint dagger with teal-wrapped hilt)
        private static readonly string[] PatternFlintShiv =
        {
            "................",
            "...........KK...",
            "..........KplK..",
            ".........KpldK..",
            "........KplddK..",
            ".......KplddK...",
            "......KplddK....",
            ".....KplddK.....",
            "...KKpldKK......",
            "...KbbKK........",
            "....KttbK.......",
            "....KtTK........",
            "...KtTK.........",
            "..KbbK..........",
            "..KKK...........",
            "................"
        };

        // Oak Shortbow (curved coastal oak stave, silver string, nocked arrow)
        private static readonly string[] PatternOakShortbow =
        {
            ".....KKKK.......",
            "...KKhhWWK......",
            "..KhWKKsWWK.....",
            ".KhWK..s.KWK....",
            ".KWWK..s..KK....",
            "KWWK...s........",
            "KWWK...s...KK...",
            "KbbKKKKsKKKppK..",
            "KWWK...s...KK...",
            "KWWK...s........",
            ".KWWK..s..KK....",
            ".KhWK..s.KWK....",
            "..KhWKKsWWK.....",
            "...KKhhWWK......",
            ".....KKKK.......",
            "................"
        };

        // Apprentice Staff (timber staff topped with glowing cyan aether crystal)
        private static readonly string[] PatternApprenticeStaff =
        {
            "..........KKK...",
            ".........KcppK..",
            "........KccppcK.",
            "........KaccacK.",
            ".......KggccggK.",
            ".......KgGKKGgK.",
            "........KWWK....",
            ".......KhWWK....",
            "......KhWWK.....",
            ".....KhWWK......",
            "....KhWWK.......",
            "....KWWK........",
            "...KWWK.........",
            "..KwwK..........",
            ".KggK...........",
            "..KK............"
        };

        // Mana Elixir (glass flask with glowing azure-cyan mana liquid)
        private static readonly string[] PatternManaElixir =
        {
            "......KKKK......",
            ".....KccCCK.....",
            ".....KccCCK.....",
            "....KKggggKK....",
            "....KGggggGK....",
            ".....KGGGGK.....",
            "....KGG..GGK....",
            "...KGGllllGGK...",
            "..KGGppbbblGGK..",
            "..KGppbbbbbdGK..",
            "..KGppbbbbbdGK..",
            "..KGpbbbbbddGK..",
            "..KGGbbbbddGGK..",
            "...KGGddddGGK...",
            "....KKKKKKKK....",
            "................"
        };

        // Ancient Oak Wood (cut highland oak log with warm rings, bark ridges, and moss leaf)
        private static readonly string[] PatternAncientOakWood =
        {
            "................",
            ".........KK.....",
            "........KggK....",
            "......KKKggKK...",
            "....KKhWWWWbbK..",
            "...KhWWWWWbbwK..",
            "..KhWWbbWbbwwK..",
            ".KKKWWbbbbbwwK..",
            "KrrrKWWbbbbwwK..",
            "KrlrKWWbbbwwK...",
            "KrrrKWWbbwwK....",
            ".KKKWWbbwwK.....",
            "..KWWbbwwK......",
            "...KbbwwK.......",
            "....KKKK........",
            "................"
        };

        // Forest Herb (lush emerald triple-leaf herb sprig with dew highlights)
        private static readonly string[] PatternForestHerb =
        {
            "................",
            "......KKKK......",
            ".....KllggK.....",
            "....KlplggGK....",
            ".KKKKllggGKKKK..",
            "KllggKggGKggllK.",
            "KlplgKggGKglplK.",
            ".KggGKKGKKGggK..",
            "..KKGGKsKGGKK...",
            "....KKKsKKK.....",
            ".......KsK......",
            "......KsGK......",
            "......KsK.......",
            ".....KsGK.......",
            ".....KKK........",
            "................"
        };

        // Blue Crystal (faceted resonant cyan-azure crystal cluster with specular glint)
        private static readonly string[] PatternBlueCrystal =
        {
            ".......KK.......",
            "......KppK......",
            ".....KplccK.....",
            ".....KplcaK.....",
            "..KK.KplcaK.KK..",
            ".KpcKKplcaKKpcK.",
            ".KpcaKplcaKpcaK.",
            ".KpcaKplcaKpcaK.",
            ".KpadKplcdKpadK.",
            "..KpdKplcdKpdK..",
            "..KaddplcdaddK..",
            "...KddplcddKK...",
            "...KKddddKK.....",
            "....KKKKKK......",
            "................",
            "................"
        };

        // Crystal Blade (aether-forged cyan crystalline sword with silver-gold crossguard)
        private static readonly string[] PatternCrystalBlade =
        {
            "...........KKK..",
            "..........KppcK.",
            ".........KppcaK.",
            "........KppcaK..",
            ".......KppcaK...",
            "......KppcaK....",
            ".....KppcaK.....",
            "..KKKppcaK......",
            ".KggKppcK.......",
            "..KKggGK........",
            "....KgbGK.......",
            "....KbKKgK......",
            "..KKbK.KggK.....",
            ".KccK...KK......",
            ".KaaK...........",
            "..KK............"
        };

        // Oak Buckler (round iron-rimmed ancient oak shield with steel boss)
        private static readonly string[] PatternOakBuckler =
        {
            "................",
            ".....KKKKKK.....",
            "...KKssssssKK...",
            "..KsKKhWWwKKsK..",
            ".KsKhWWhWWwbKsK.",
            ".KsKWWKssKwbKsK.",
            ".KsKWWKpsKwbKsK.",
            ".KsKWWKssKwbKsK.",
            ".KsKWWKSSKwbKsK.",
            ".KsKWWbWWbwbKsK.",
            ".KsKbbWbbwbbKsK.",
            "..KSSKKbbKKSSK..",
            "...KKSSSSSSKK...",
            ".....KKKKKK.....",
            "................",
            "................"
        };

        // Reef Mail (shell-plated coastal hauberk with coral-teal scales and steel trim)
        private static readonly string[] PatternReefMail =
        {
            "................",
            "..KKKK....KKKK..",
            ".KssllKKKKllssK.",
            "KsllttKSSKttllsK",
            "KsttttKccKttttSK",
            ".KKtttctcttttKK.",
            "...KstctcttsK...",
            "...KsttttttSK...",
            "...KstctcttsK...",
            "...KsttttttSK...",
            "...KSSccccSSK...",
            "...KsttttttSK...",
            "...KstctcttsK...",
            "...KSSddddSSK...",
            "....KKKKKKKK....",
            "................"
        };

        // Tidecaller Ring (ornate silver-gold band topped with glowing aqua pearl gem)
        private static readonly string[] PatternTidecallerRing =
        {
            ".......p........",
            "......pgp.......",
            ".....KKKKK......",
            "....KllpppK.....",
            "....KlaaapK.....",
            "...KKddaaaKK....",
            "..KggKKKKKggK...",
            ".KgGK.....KGgK..",
            ".KgK.......KgK..",
            ".KgK.......KgK..",
            ".KGGK.....KGGK..",
            "..KGGK...KGGK...",
            "...KGGKKKGGK....",
            "....KKGGGKK.....",
            "......KKK.......",
            "................"
        };

        // Herbal Tonic (emerald-teal glass flask restoring HP and Mana)
        private static readonly string[] PatternHerbalTonic =
        {
            "......KKKK......",
            ".....KccCCK.....",
            ".....KccCCK.....",
            "....KKggggKK....",
            "....KGggggGK....",
            ".....KGGGGK.....",
            "....KGG..GGK....",
            "...KGGllllGGK...",
            "..KGGppeeelGGK..",
            "..KGppeeeeedGK..",
            "..KGppeeeeedGK..",
            "..KGpeeeeeedGK..",
            "..KGGeeeeedGGK..",
            "...KGGddddGGK...",
            "....KKKKKKKK....",
            "................"
        };

        // Aether Lantern (handheld brass-and-crystal lantern with warm amber-cyan aether core)
        private static readonly string[] PatternAetherLantern =
        {
            ".....KKKKKK.....",
            "....KyyKKyyK....",
            "....Kyy..yyK....",
            ".....KKBBKK.....",
            "...KKyyBByyKK...",
            "..KBBBBBBBBbbK..",
            "...KBCcffcCBK...",
            "...KBcfppfCBK...",
            "...KBcoppoCBK...",
            "...KBcoffcCBK...",
            "...KBCcoocCBK...",
            "...KBCccccCBK...",
            "..KBBBBBBBBbbK..",
            "...KyyBBBBbbK...",
            "....KKKKKKKK....",
            "................"
        };

        // Moonshard (crescent-faceted luminous violet-silver nocturnal crystal shard)
        private static readonly string[] PatternMoonshard =
        {
            "..........p.....",
            ".......KKK......",
            "......KppvK.....",
            ".....KplvvK.....",
            "....KplvvdK.....",
            "...KplvvddK.....",
            "...KplvvK.......",
            "..KplvvK........",
            "..KplvvK...p....",
            "..KplvvK..plp...",
            "..KplvvKK..p....",
            "...KplvvdKK.....",
            "...KplvvvddKK...",
            "....KKlvvvddK...",
            "......KKKKKK....",
            "................"
        };

        // Moonlight Squid (translucent violet-silver nocturnal squid with luminous eyes & tentacles)
        private static readonly string[] PatternMoonlightSquid =
        {
            "......KKKK......",
            ".....KplllK.....",
            "....KplvvlK.....",
            "...KplvvvvlK....",
            "..KflvvvvvlfK...",
            ".KfflvvvvvlffK..",
            "..KKlvvvvvvKK...",
            "...KlvvvvvvlK...",
            "...KlvKpwKvlK...",
            "...KlvKwwKvlK...",
            "....KKvvvvKK....",
            "...KfKvvvKvfK...",
            "..KfK.KvK.KvfK..",
            "..KfK.KfK..KfK..",
            "...K...K....K...",
            "................"
        };

        // Abyssal Angler (deep-indigo nocturnal hunter with glowing cyan-gold esca lure)
        private static readonly string[] PatternAbyssalAngler =
        {
            "...........KKK..",
            "..........KccCK.",
            "........KKKcpCK.",
            ".......KcK.KKK..",
            "....KKKKcK......",
            "..KKBBBBBBKK....",
            ".KffBBBBBBBBKK..",
            "KffKBBBBBBKpwBK.",
            "KffKBBccBBKwwBK.",
            ".KfKBBBBBBBBBKK.",
            "KffKBBBKKpKpKK..",
            "KffKBBBKKKpKK...",
            ".KKKBBBBBBBBK...",
            "....KKffBBKK....",
            "......KKKK......",
            "................"
        };

        // Starlight Koi (celestial midnight-blue & pearl koi with starlight golden-cyan spots)
        private static readonly string[] PatternStarlightKoi =
        {
            "................",
            ".....KKKKKK.....",
            "...KKffggffKK...",
            ".KKffBBBBBBffK..",
            "KffKBBpBBBggBBK.",
            "KffKBBBBBBKpwBK.",
            ".KfKBBggBBKwwBK.",
            ".KfKllllBBpBBBK.",
            ".KfKllllllBBBBK.",
            "KffKllglllllllK.",
            "KffKllllllpKKK..",
            ".KKKllfffflK....",
            "....KKffffK.....",
            "......KKKK......",
            "................",
            "................"
        };

        // Fallback coastal emblem for unknown item IDs
        private static readonly string[] PatternFallback =
        {
            "................",
            "................",
            "....KKKKKKKK....",
            "...KddddddddK...",
            "..KdlmmmmmmmdK..",
            "..KdmllllllmdK..",
            "..KdmlpppplmdK..",
            "..KdmlpppplmdK..",
            "..KdmllllllmdK..",
            "..KdlmmmmmmmdK..",
            "...KddddddddK...",
            "....KKKKKKKK....",
            "................",
            "................",
            "................",
            "................"
        };

        public static bool IsToolItem(string itemId)
        {
            return string.Equals(itemId, ItemIds.FishingRod, StringComparison.Ordinal);
        }

        public static Sprite CreateUiSprite(string itemId, List<UnityEngine.Object> ownedResources)
        {
            return CreateSpriteInternal(
                itemId,
                new Vector2(0.5f, 0.5f),
                UiPixelsPerUnit,
                "UI",
                ownedResources);
        }

        public static Sprite CreateWorldHandSprite(string itemId, List<UnityEngine.Object> ownedResources)
        {
            Vector2 pivot = IsToolItem(itemId)
                ? new Vector2(0.25f, 0.25f)
                : new Vector2(0.5f, 0.35f);

            return CreateSpriteInternal(
                itemId,
                pivot,
                WorldHandPixelsPerUnit,
                "Hand",
                ownedResources);
        }

        private static Sprite CreateSpriteInternal(
            string itemId,
            Vector2 pivot,
            float pixelsPerUnit,
            string variantTag,
            List<UnityEngine.Object> ownedResources)
        {
            string safeId = string.IsNullOrEmpty(itemId) ? "unknown" : itemId;
            Color32[] pixels = RenderPixels(safeId);

            var texture = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false)
            {
                name = $"ItemArt_{safeId}_{variantTag}_Tex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, SpriteSize, SpriteSize),
                pivot,
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            sprite.name = $"ItemArt_{safeId}_{variantTag}_Sprite";
            sprite.hideFlags = HideFlags.DontSave;

            if (ownedResources != null)
            {
                ownedResources.Add(texture);
                ownedResources.Add(sprite);
            }

            return sprite;
        }

        private static Color32[] RenderPixels(string itemId)
        {
            var pixels = new Color32[SpriteSize * SpriteSize];

            switch (itemId)
            {
                case ItemIds.FishingRod:
                    Stamp(pixels, PatternFishingRod, ResolveFishingRodColor);
                    break;

                case ItemIds.CoastalBait:
                    Stamp(pixels, PatternCoastalBait, ResolveCoastalBaitColor);
                    break;

                case ItemIds.SeaShell:
                    Stamp(pixels, PatternSeaShell, ResolveSeaShellColor);
                    break;

                case ItemIds.TidalPearl:
                    Stamp(pixels, PatternTidalPearl, ResolveTidalPearlColor);
                    break;

                case ItemIds.CoastalPotion:
                    Stamp(pixels, PatternCoastalPotion, ResolveCoastalPotionColor);
                    break;

                case ItemIds.LanternCharm:
                    Stamp(pixels, PatternLanternCharm, ResolveLanternCharmColor);
                    break;

                case ItemIds.Anchovy:
                    StampFish(
                        pixels,
                        PatternAnchovy,
                        body: new Color32(72, 126, 146, 255),
                        belly: new Color32(204, 224, 219, 255),
                        fin: new Color32(52, 77, 99, 255),
                        accent: new Color32(131, 199, 170, 255));
                    break;

                case ItemIds.Sardine:
                    StampFish(
                        pixels,
                        PatternSardine,
                        body: new Color32(52, 139, 137, 255),
                        belly: new Color32(226, 232, 212, 255),
                        fin: new Color32(52, 77, 99, 255),
                        accent: new Color32(240, 187, 102, 255));
                    break;

                case ItemIds.CoastalBream:
                    StampFish(
                        pixels,
                        PatternCoastalBream,
                        body: new Color32(142, 166, 152, 255),
                        belly: new Color32(238, 216, 160, 255),
                        fin: new Color32(134, 89, 68, 255),
                        accent: new Color32(114, 166, 79, 255));
                    break;

                case ItemIds.CoralSnapper:
                    StampFish(
                        pixels,
                        PatternCoralSnapper,
                        body: new Color32(191, 91, 67, 255),
                        belly: new Color32(241, 211, 170, 255),
                        fin: new Color32(116, 62, 58, 255),
                        accent: new Color32(240, 187, 102, 255));
                    break;

                case ItemIds.LanternBass:
                    StampFish(
                        pixels,
                        PatternLanternBass,
                        body: new Color32(52, 77, 99, 255),
                        belly: new Color32(131, 199, 170, 255),
                        fin: new Color32(191, 91, 67, 255),
                        accent: new Color32(255, 201, 117, 255));
                    break;

                case ItemIds.AetherTuna:
                    StampFish(
                        pixels,
                        PatternAetherTuna,
                        body: new Color32(42, 98, 128, 255),
                        belly: new Color32(180, 224, 218, 255),
                        fin: new Color32(240, 187, 102, 255),
                        accent: new Color32(131, 199, 170, 255));
                    break;

                case ItemIds.IronShortsword:
                    Stamp(pixels, PatternIronShortsword, ResolveIronShortswordColor);
                    break;

                case ItemIds.FlintShiv:
                    Stamp(pixels, PatternFlintShiv, ResolveFlintShivColor);
                    break;

                case ItemIds.OakShortbow:
                    Stamp(pixels, PatternOakShortbow, ResolveOakShortbowColor);
                    break;

                case ItemIds.ApprenticeStaff:
                    Stamp(pixels, PatternApprenticeStaff, ResolveApprenticeStaffColor);
                    break;

                case ItemIds.ManaElixir:
                    Stamp(pixels, PatternManaElixir, ResolveManaElixirColor);
                    break;

                case ItemIds.AncientOakWood:
                    Stamp(pixels, PatternAncientOakWood, ResolveAncientOakWoodColor);
                    break;

                case ItemIds.ForestHerb:
                    Stamp(pixels, PatternForestHerb, ResolveForestHerbColor);
                    break;

                case ItemIds.BlueCrystal:
                    Stamp(pixels, PatternBlueCrystal, ResolveBlueCrystalColor);
                    break;

                case ItemIds.CrystalBlade:
                    Stamp(pixels, PatternCrystalBlade, ResolveCrystalBladeColor);
                    break;

                case ItemIds.OakBuckler:
                    Stamp(pixels, PatternOakBuckler, ResolveOakBucklerColor);
                    break;

                case ItemIds.ReefMail:
                    Stamp(pixels, PatternReefMail, ResolveReefMailColor);
                    break;

                case ItemIds.TidecallerRing:
                    Stamp(pixels, PatternTidecallerRing, ResolveTidecallerRingColor);
                    break;

                case ItemIds.HerbalTonic:
                    Stamp(pixels, PatternHerbalTonic, ResolveHerbalTonicColor);
                    break;

                case ItemIds.AetherLantern:
                    Stamp(pixels, PatternAetherLantern, ResolveAetherLanternColor);
                    break;

                case ItemIds.Moonshard:
                    Stamp(pixels, PatternMoonshard, ResolveMoonshardColor);
                    break;

                case ItemIds.MoonlightSquid:
                    Stamp(pixels, PatternMoonlightSquid, ResolveMoonlightSquidColor);
                    break;

                case ItemIds.AbyssalAngler:
                    Stamp(pixels, PatternAbyssalAngler, ResolveAbyssalAnglerColor);
                    break;

                case ItemIds.StarlightKoi:
                    Stamp(pixels, PatternStarlightKoi, ResolveStarlightKoiColor);
                    break;

                default:
                    Stamp(pixels, PatternFallback, ResolveFallbackColor);
                    break;
            }

            return pixels;
        }

        private static void Stamp(Color32[] pixels, string[] rows, Func<char, Color32> resolver)
        {
            for (int row = 0; row < SpriteSize; row++)
            {
                string line = rows[row];
                int y = SpriteSize - 1 - row;
                int rowOffset = y * SpriteSize;
                for (int x = 0; x < SpriteSize; x++)
                {
                    pixels[rowOffset + x] = resolver(line[x]);
                }
            }
        }

        private static void StampFish(
            Color32[] pixels,
            string[] rows,
            Color32 body,
            Color32 belly,
            Color32 fin,
            Color32 accent)
        {
            Color32 eyeWhite = new Color32(248, 252, 255, 255);
            Color32 glint = new Color32(255, 255, 240, 255);

            for (int row = 0; row < SpriteSize; row++)
            {
                string line = rows[row];
                int y = SpriteSize - 1 - row;
                int rowOffset = y * SpriteSize;
                for (int x = 0; x < SpriteSize; x++)
                {
                    char c = line[x];
                    Color32 color;
                    switch (c)
                    {
                        case 'K': color = Ink; break;
                        case 'B': color = body; break;
                        case 'l': color = belly; break;
                        case 'f': color = fin; break;
                        case 'A': color = accent; break;
                        case 'w': color = eyeWhite; break;
                        case 'p': color = glint; break;
                        default: color = Clear; break;
                    }

                    pixels[rowOffset + x] = color;
                }
            }
        }

        private static Color32 ResolveFishingRodColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'w': return new Color32(112, 66, 40, 255);
                case 'W': return new Color32(181, 120, 69, 255);
                case 'h': return new Color32(232, 183, 120, 255);
                case 's': return new Color32(184, 200, 216, 255);
                case 'S': return new Color32(88, 106, 125, 255);
                case 'r': return new Color32(217, 65, 65, 255);
                case 'R': return new Color32(255, 110, 110, 255);
                case 'p': return new Color32(245, 250, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveCoastalBaitColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 's': return new Color32(212, 226, 238, 255);
                case 'S': return new Color32(118, 140, 158, 255);
                case 'd': return new Color32(158, 46, 70, 255);
                case 'm': return new Color32(224, 90, 109, 255);
                case 'l': return new Color32(255, 154, 168, 255);
                case 'p': return new Color32(255, 240, 243, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveSeaShellColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'd': return new Color32(158, 83, 70, 255);
                case 'c': return new Color32(217, 133, 108, 255);
                case 'm': return new Color32(242, 198, 160, 255);
                case 'l': return new Color32(255, 241, 219, 255);
                case 'p': return new Color32(255, 255, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveTidalPearlColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'd': return new Color32(76, 130, 150, 255);
                case 'a': return new Color32(140, 211, 220, 255);
                case 'l': return new Color32(212, 247, 247, 255);
                case 'p': return new Color32(255, 255, 255, 255);
                case 'g': return new Color32(255, 248, 214, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveCoastalPotionColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'c': return new Color32(184, 125, 75, 255);
                case 'C': return new Color32(122, 76, 42, 255);
                case 'g': return new Color32(156, 194, 217, 255);
                case 'G': return new Color32(216, 240, 255, 255);
                case 'd': return new Color32(140, 29, 59, 255);
                case 'r': return new Color32(219, 50, 86, 255);
                case 'l': return new Color32(255, 117, 151, 255);
                case 'p': return new Color32(255, 255, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveLanternCharmColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'b': return new Color32(120, 75, 34, 255);
                case 'B': return new Color32(201, 142, 56, 255);
                case 'y': return new Color32(242, 200, 100, 255);
                case 'o': return new Color32(240, 138, 36, 255);
                case 'f': return new Color32(255, 225, 86, 255);
                case 'p': return new Color32(255, 252, 224, 255);
                case 'g': return new Color32(74, 62, 77, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveIronShortswordColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(242, 248, 255, 255);
                case 's': return new Color32(184, 202, 220, 255);
                case 'S': return new Color32(114, 134, 156, 255);
                case 'g': return new Color32(236, 190, 92, 255);
                case 'G': return new Color32(166, 118, 46, 255);
                case 'w': return new Color32(134, 78, 48, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveFlintShivColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(228, 240, 248, 255);
                case 'l': return new Color32(148, 168, 188, 255);
                case 'd': return new Color32(82, 96, 118, 255);
                case 'b': return new Color32(176, 124, 62, 255);
                case 't': return new Color32(66, 182, 166, 255);
                case 'T': return new Color32(38, 116, 110, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveOakShortbowColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'h': return new Color32(228, 176, 112, 255);
                case 'W': return new Color32(170, 112, 62, 255);
                case 'b': return new Color32(124, 72, 42, 255);
                case 's': return new Color32(220, 232, 242, 255);
                case 'p': return new Color32(248, 252, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveApprenticeStaffColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(238, 255, 255, 255);
                case 'c': return new Color32(110, 234, 248, 255);
                case 'a': return new Color32(46, 166, 204, 255);
                case 'g': return new Color32(236, 192, 96, 255);
                case 'G': return new Color32(158, 114, 46, 255);
                case 'h': return new Color32(214, 158, 98, 255);
                case 'W': return new Color32(154, 98, 54, 255);
                case 'w': return new Color32(104, 62, 36, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveManaElixirColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'c': return new Color32(184, 125, 75, 255);
                case 'C': return new Color32(122, 76, 42, 255);
                case 'g': return new Color32(156, 194, 217, 255);
                case 'G': return new Color32(216, 240, 255, 255);
                case 'd': return new Color32(34, 84, 178, 255);
                case 'b': return new Color32(62, 150, 242, 255);
                case 'l': return new Color32(138, 224, 255, 255);
                case 'p': return new Color32(255, 255, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveAncientOakWoodColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'h': return new Color32(216, 162, 102, 255);
                case 'W': return new Color32(158, 102, 56, 255);
                case 'b': return new Color32(114, 68, 38, 255);
                case 'w': return new Color32(78, 44, 26, 255);
                case 'r': return new Color32(236, 200, 146, 255);
                case 'l': return new Color32(186, 134, 82, 255);
                case 'g': return new Color32(106, 188, 92, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveForestHerbColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'p': return new Color32(232, 255, 214, 255);
                case 'l': return new Color32(142, 224, 114, 255);
                case 'g': return new Color32(72, 176, 86, 255);
                case 'G': return new Color32(42, 122, 62, 255);
                case 's': return new Color32(118, 168, 78, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveBlueCrystalColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(240, 255, 255, 255);
                case 'l': return new Color32(148, 240, 255, 255);
                case 'c': return new Color32(72, 198, 246, 255);
                case 'a': return new Color32(42, 138, 214, 255);
                case 'd': return new Color32(28, 78, 152, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveCrystalBladeColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(238, 255, 255, 255);
                case 'c': return new Color32(106, 226, 252, 255);
                case 'a': return new Color32(44, 146, 214, 255);
                case 'g': return new Color32(240, 200, 108, 255);
                case 'G': return new Color32(168, 122, 52, 255);
                case 'b': return new Color32(58, 74, 114, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveOakBucklerColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(244, 250, 255, 255);
                case 's': return new Color32(188, 206, 222, 255);
                case 'S': return new Color32(110, 128, 148, 255);
                case 'h': return new Color32(218, 166, 106, 255);
                case 'W': return new Color32(162, 106, 58, 255);
                case 'b': return new Color32(118, 72, 40, 255);
                case 'w': return new Color32(84, 48, 28, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveReefMailColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 's': return new Color32(204, 220, 234, 255);
                case 'S': return new Color32(118, 138, 158, 255);
                case 'l': return new Color32(138, 226, 218, 255);
                case 't': return new Color32(56, 158, 164, 255);
                case 'd': return new Color32(34, 96, 112, 255);
                case 'c': return new Color32(236, 162, 132, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveTidecallerRingColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'p': return new Color32(255, 255, 255, 255);
                case 'l': return new Color32(196, 248, 248, 255);
                case 'a': return new Color32(94, 212, 224, 255);
                case 'd': return new Color32(48, 134, 162, 255);
                case 'g': return new Color32(246, 208, 114, 255);
                case 'G': return new Color32(174, 128, 54, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveHerbalTonicColor(char c)
        {
            switch (c)
            {
                case 'K': return SlateOutline;
                case 'c': return new Color32(184, 125, 75, 255);
                case 'C': return new Color32(122, 76, 42, 255);
                case 'g': return new Color32(156, 194, 217, 255);
                case 'G': return new Color32(216, 240, 255, 255);
                case 'd': return new Color32(32, 124, 92, 255);
                case 'e': return new Color32(72, 204, 138, 255);
                case 'l': return new Color32(162, 246, 196, 255);
                case 'p': return new Color32(255, 255, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveAetherLanternColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'b': return new Color32(108, 72, 36, 255);
                case 'B': return new Color32(186, 134, 58, 255);
                case 'y': return new Color32(240, 204, 114, 255);
                case 'C': return new Color32(64, 178, 214, 255);
                case 'c': return new Color32(138, 238, 248, 255);
                case 'o': return new Color32(246, 166, 62, 255);
                case 'f': return new Color32(255, 224, 116, 255);
                case 'p': return new Color32(255, 252, 232, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveMoonshardColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'p': return new Color32(248, 250, 255, 255);
                case 'l': return new Color32(212, 204, 255, 255);
                case 'v': return new Color32(154, 126, 232, 255);
                case 'd': return new Color32(92, 68, 168, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveMoonlightSquidColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'p': return new Color32(246, 252, 255, 255);
                case 'l': return new Color32(204, 218, 255, 255);
                case 'v': return new Color32(138, 122, 204, 255);
                case 'f': return new Color32(92, 82, 152, 255);
                case 'w': return new Color32(170, 244, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveAbyssalAnglerColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'B': return new Color32(48, 56, 92, 255);
                case 'f': return new Color32(34, 40, 70, 255);
                case 'C': return new Color32(62, 186, 224, 255);
                case 'c': return new Color32(138, 244, 255, 255);
                case 'p': return new Color32(255, 248, 218, 255);
                case 'w': return new Color32(240, 196, 92, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveStarlightKoiColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'B': return new Color32(62, 82, 154, 255);
                case 'l': return new Color32(228, 238, 255, 255);
                case 'f': return new Color32(148, 178, 244, 255);
                case 'g': return new Color32(255, 224, 114, 255);
                case 'p': return new Color32(255, 254, 240, 255);
                case 'w': return new Color32(180, 244, 255, 255);
                default: return Clear;
            }
        }

        private static Color32 ResolveFallbackColor(char c)
        {
            switch (c)
            {
                case 'K': return Ink;
                case 'd': return new Color32(84, 104, 124, 255);
                case 'm': return new Color32(138, 162, 184, 255);
                case 'l': return new Color32(204, 220, 232, 255);
                case 'p': return new Color32(244, 250, 255, 255);
                default: return Clear;
            }
        }
    }
}
