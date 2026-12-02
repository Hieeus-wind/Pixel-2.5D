using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Economy
{
    /// <summary>
    /// 100% code-generated 16x16 FilterMode.Point RPG pixel art for all 12 coastal items.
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
