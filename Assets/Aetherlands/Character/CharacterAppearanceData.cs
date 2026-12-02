using System;
using UnityEngine;

namespace Aetherlands.Character
{
    /// <summary>
    /// Complete serializable appearance profile for a Stardew-style procedural 32x48 Traveler.
    /// Default matches CoastalPixels.Traveler pixel-for-pixel.
    /// </summary>
    [Serializable]
    public struct CharacterAppearanceData : IEquatable<CharacterAppearanceData>
    {
        public const int BodyTypeCount = 2;
        public const int SkinToneCount = 10;
        public const int EyeStyleCount = 4;
        public const int HairStyleCount = 14;
        public const int ShirtStyleCount = 10;
        public const int PantsStyleCount = 5;
        public const int BootsStyleCount = 4;
        public const int HatStyleCount = 7;
        public const int AccessoryStyleCount = 6;

        public byte BodyType;
        public byte SkinToneIndex;
        public byte EyeStyle;
        public byte HairStyle;
        public byte ShirtStyle;
        public byte PantsStyle;
        public byte BootsStyle;
        public byte HatStyle;
        public byte AccessoryStyle;

        public Color32 EyeColor;
        public Color32 HairColor;
        public Color32 ShirtColor;
        public Color32 PantsColor;
        public Color32 BootsColor;
        public Color32 HatColor;
        public Color32 AccessoryColor;

        public static readonly string[] BodyTypeNames = { "Standard", "Slim" };
        public static readonly string[] EyeStyleNames = { "Relaxed", "Bright", "Sharp", "Gentle" };
        public static readonly string[] HairStyleNames =
        {
            "Classic", "Short Crop", "Long Wave", "Ponytail", "Twin Buns",
            "Spiky", "Curly", "Side Part", "Braids", "Messy",
            "Swept Back", "Half Up", "Bob Cut", "Bald"
        };
        public static readonly string[] ShirtStyleNames =
        {
            "Coastal Tunic", "Adventurer Vest", "Sailor Stripe", "Cloak Wrap", "Hooded Top",
            "Overalls", "Light Jerkin", "Harbor Shirt", "Poncho", "Apron Tunic"
        };
        public static readonly string[] PantsStyleNames = { "Trousers", "Shorts", "Skirt", "Breeches", "Cargo" };
        public static readonly string[] BootsStyleNames = { "Explorer", "Leather", "Tall Boots", "Sandals" };
        public static readonly string[] HatStyleNames =
        {
            "None", "Explorer Hat", "Straw Hat", "Bandana", "Beanie", "Traveler Hood", "Flower Crown"
        };
        public static readonly string[] AccessoryStyleNames =
        {
            "None", "Scarf & Satchel", "Glasses", "Beard", "Satchel Only", "Cape"
        };

        /// <summary>10 balanced skin tones (Base / Highlight pair).</summary>
        public static readonly Color32[] SkinBaseTones =
        {
            new Color32(236, 190, 158, 255),
            new Color32(228, 170, 134, 255),
            new Color32(221, 148, 110, 255), // Default CoastalPixels.Traveler (#dd946e)
            new Color32(204, 130, 92, 255),
            new Color32(180, 108, 74, 255),
            new Color32(154, 88, 58, 255),
            new Color32(126, 68, 44, 255),
            new Color32(94, 50, 34, 255),
            new Color32(220, 198, 186, 255),
            new Color32(188, 166, 152, 255)
        };

        public static readonly Color32[] SkinHighlightTones =
        {
            new Color32(255, 224, 196, 255),
            new Color32(255, 214, 174, 255),
            new Color32(255, 205, 149, 255), // Default CoastalPixels.Traveler (#ffcd95)
            new Color32(242, 180, 132, 255),
            new Color32(218, 150, 108, 255),
            new Color32(190, 124, 88, 255),
            new Color32(160, 98, 68, 255),
            new Color32(126, 74, 52, 255),
            new Color32(246, 232, 222, 255),
            new Color32(218, 198, 186, 255)
        };

        public static readonly Color32[] PresetColorSwatches =
        {
            new Color32(52, 139, 137, 255),  // Coastal Teal
            new Color32(52, 77, 99, 255),    // Slate Navy
            new Color32(191, 91, 67, 255),   // Terracotta Coral
            new Color32(103, 69, 67, 255),   // Warm Chestnut
            new Color32(181, 128, 82, 255),  // Saddle Leather
            new Color32(114, 166, 79, 255),  // Meadow Green
            new Color32(230, 184, 92, 255),  // Golden Straw
            new Color32(88, 118, 176, 255),  // Harbor Blue
            new Color32(138, 92, 154, 255),  // Twilight Plum
            new Color32(226, 234, 244, 255)  // Silver Mist
        };

        public static CharacterAppearanceData CreateDefaultTraveler()
        {
            return new CharacterAppearanceData
            {
                BodyType = 0,
                SkinToneIndex = 2,
                EyeStyle = 0,
                HairStyle = 0,
                ShirtStyle = 0,
                PantsStyle = 0,
                BootsStyle = 0,
                HatStyle = 1,       // Explorer Hat
                AccessoryStyle = 1, // Scarf & Satchel
                EyeColor = new Color32(52, 52, 72, 255),
                HairColor = new Color32(103, 69, 67, 255),
                ShirtColor = new Color32(52, 139, 137, 255),
                PantsColor = new Color32(52, 77, 99, 255),
                BootsColor = new Color32(181, 128, 82, 255),
                HatColor = new Color32(52, 139, 137, 255),
                AccessoryColor = new Color32(191, 91, 67, 255)
            };
        }

        public static CharacterAppearanceData CreateRandom(int seed)
        {
            var rng = new System.Random(seed);
            Color32[] hairPresets =
            {
                new Color32(103, 69, 67, 255),
                new Color32(56, 42, 46, 255),
                new Color32(168, 108, 62, 255),
                new Color32(226, 184, 98, 255),
                new Color32(174, 72, 58, 255),
                new Color32(82, 116, 148, 255),
                new Color32(212, 218, 228, 255)
            };

            return new CharacterAppearanceData
            {
                BodyType = (byte)rng.Next(BodyTypeCount),
                SkinToneIndex = (byte)rng.Next(8),
                EyeStyle = (byte)rng.Next(EyeStyleCount),
                HairStyle = (byte)rng.Next(HairStyleCount),
                ShirtStyle = (byte)rng.Next(ShirtStyleCount),
                PantsStyle = (byte)rng.Next(PantsStyleCount),
                BootsStyle = (byte)rng.Next(BootsStyleCount),
                HatStyle = (byte)rng.Next(HatStyleCount),
                AccessoryStyle = (byte)rng.Next(AccessoryStyleCount),
                EyeColor = new Color32(52, 52, 72, 255),
                HairColor = hairPresets[rng.Next(hairPresets.Length)],
                ShirtColor = PresetColorSwatches[rng.Next(PresetColorSwatches.Length)],
                PantsColor = PresetColorSwatches[rng.Next(PresetColorSwatches.Length)],
                BootsColor = PresetColorSwatches[rng.Next(PresetColorSwatches.Length)],
                HatColor = PresetColorSwatches[rng.Next(PresetColorSwatches.Length)],
                AccessoryColor = PresetColorSwatches[rng.Next(PresetColorSwatches.Length)]
            }.Sanitized();
        }

        public CharacterAppearanceData Sanitized()
        {
            var copy = this;
            copy.BodyType = (byte)(copy.BodyType % BodyTypeCount);
            copy.SkinToneIndex = (byte)(copy.SkinToneIndex % SkinToneCount);
            copy.EyeStyle = (byte)(copy.EyeStyle % EyeStyleCount);
            copy.HairStyle = (byte)(copy.HairStyle % HairStyleCount);
            copy.ShirtStyle = (byte)(copy.ShirtStyle % ShirtStyleCount);
            copy.PantsStyle = (byte)(copy.PantsStyle % PantsStyleCount);
            copy.BootsStyle = (byte)(copy.BootsStyle % BootsStyleCount);
            copy.HatStyle = (byte)(copy.HatStyle % HatStyleCount);
            copy.AccessoryStyle = (byte)(copy.AccessoryStyle % AccessoryStyleCount);
            copy.EyeColor.a = 255;
            copy.HairColor.a = 255;
            copy.ShirtColor.a = 255;
            copy.PantsColor.a = 255;
            copy.BootsColor.a = 255;
            copy.HatColor.a = 255;
            copy.AccessoryColor.a = 255;
            return copy;
        }

        public ulong ComputeStableHash()
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong h = offsetBasis;

            void Mix(byte b)
            {
                h ^= b;
                h *= prime;
            }

            void MixColor(Color32 c)
            {
                Mix(c.r);
                Mix(c.g);
                Mix(c.b);
            }

            Mix(BodyType);
            Mix(SkinToneIndex);
            Mix(EyeStyle);
            Mix(HairStyle);
            Mix(ShirtStyle);
            Mix(PantsStyle);
            Mix(BootsStyle);
            Mix(HatStyle);
            Mix(AccessoryStyle);
            MixColor(EyeColor);
            MixColor(HairColor);
            MixColor(ShirtColor);
            MixColor(PantsColor);
            MixColor(BootsColor);
            MixColor(HatColor);
            MixColor(AccessoryColor);
            return h;
        }

        public static ushort PackRgb565(Color32 c)
        {
            int r = (c.r >> 3) & 0x1F;
            int g = (c.g >> 2) & 0x3F;
            int b = (c.b >> 3) & 0x1F;
            return (ushort)((r << 11) | (g << 5) | b);
        }

        public static Color32 UnpackRgb565(ushort packed)
        {
            int r = (packed >> 11) & 0x1F;
            int g = (packed >> 5) & 0x3F;
            int b = packed & 0x1F;
            return new Color32(
                (byte)((r << 3) | (r >> 2)),
                (byte)((g << 2) | (g >> 4)),
                (byte)((b << 3) | (b >> 2)),
                255);
        }

        public static Color32 DeriveHighlight(Color32 baseColor)
        {
            Color.RGBToHSV(baseColor, out float h, out float s, out float v);
            s = Mathf.Clamp01(s * 0.72f);
            v = Mathf.Clamp01(v + 0.24f);
            Color c = Color.HSVToRGB(h, s, v);
            return new Color32(
                (byte)Mathf.RoundToInt(c.r * 255f),
                (byte)Mathf.RoundToInt(c.g * 255f),
                (byte)Mathf.RoundToInt(c.b * 255f),
                255);
        }

        public static Color32 DeriveShadow(Color32 baseColor)
        {
            Color.RGBToHSV(baseColor, out float h, out float s, out float v);
            s = Mathf.Clamp01(s * 1.12f);
            v = Mathf.Clamp01(v * 0.68f);
            Color c = Color.HSVToRGB(h, s, v);
            return new Color32(
                (byte)Mathf.RoundToInt(c.r * 255f),
                (byte)Mathf.RoundToInt(c.g * 255f),
                (byte)Mathf.RoundToInt(c.b * 255f),
                255);
        }

        public bool Equals(CharacterAppearanceData other)
        {
            return BodyType == other.BodyType
                && SkinToneIndex == other.SkinToneIndex
                && EyeStyle == other.EyeStyle
                && HairStyle == other.HairStyle
                && ShirtStyle == other.ShirtStyle
                && PantsStyle == other.PantsStyle
                && BootsStyle == other.BootsStyle
                && HatStyle == other.HatStyle
                && AccessoryStyle == other.AccessoryStyle
                && ColorEquals(EyeColor, other.EyeColor)
                && ColorEquals(HairColor, other.HairColor)
                && ColorEquals(ShirtColor, other.ShirtColor)
                && ColorEquals(PantsColor, other.PantsColor)
                && ColorEquals(BootsColor, other.BootsColor)
                && ColorEquals(HatColor, other.HatColor)
                && ColorEquals(AccessoryColor, other.AccessoryColor);
        }

        static bool ColorEquals(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        public override bool Equals(object obj) => obj is CharacterAppearanceData other && Equals(other);

        public override int GetHashCode()
        {
            ulong h = ComputeStableHash();
            return (int)(h ^ (h >> 32));
        }
    }
}
