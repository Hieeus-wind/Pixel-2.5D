using System;
using UnityEngine;

namespace Aetherlands.Character
{
    /// <summary>
    /// Runtime procedural 32x48 pixel-art composer for customizable Travelers.
    /// Ports the exact rounded-polygon Shape/Span rasterizer from CoastalPixels.Traveler
    /// so CreateDefaultTraveler() matches the approved reference pixel-for-pixel,
    /// while supporting 2 body types, 10 skin tones, 4 eye styles, 14 hairstyles,
    /// 10 shirts, 5 pants, 4 boots, 7 hats, 6 accessories, and full HSV colors.
    /// </summary>
    public static class TravelerSpriteComposer
    {
        public const int FrameWidth = 32;
        public const int FrameHeight = 48;
        public const int FrameCount = 12; // 4 directions x 3 poses
        public const float PixelsPerUnit = 32f;

        static readonly Color32 InkOutline = new Color32(52, 52, 72, 255);      // #343448
        static readonly Color32 BeltBrown = new Color32(134, 89, 68, 255);      // #865944
        static readonly Color32 StrapLeather = new Color32(181, 128, 82, 255);  // #b58052
        static readonly Color32 AccentGold = new Color32(240, 187, 102, 255);   // #f0bb66
        static readonly Color32 FeatherRed = new Color32(191, 91, 67, 255);     // #bf5b43
        static readonly Color32 GlassesLens = new Color32(180, 224, 240, 255);

        delegate void ShapeDrawer(Color32 c, params int[] points);

        public sealed class ComposedSpriteSet : IDisposable
        {
            public Sprite[] WalkFrames;
            public Sprite Portrait64;
            public Sprite FullBodyPreview;
            public Texture2D[] OwnedTextures;
            public Sprite[] OwnedSprites;

            public void Dispose()
            {
                if (OwnedSprites != null)
                {
                    for (int i = 0; i < OwnedSprites.Length; i++)
                    {
                        if (OwnedSprites[i] != null)
                        {
                            DestroyUnityObject(OwnedSprites[i]);
                        }
                    }
                    OwnedSprites = null;
                }

                if (OwnedTextures != null)
                {
                    for (int i = 0; i < OwnedTextures.Length; i++)
                    {
                        if (OwnedTextures[i] != null)
                        {
                            DestroyUnityObject(OwnedTextures[i]);
                        }
                    }
                    OwnedTextures = null;
                }

                WalkFrames = null;
                Portrait64 = null;
                FullBodyPreview = null;
            }

            static void DestroyUnityObject(UnityEngine.Object obj)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(obj);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            }
        }

        /// <summary>
        /// Renders a single 32x48 frame into a Color32 buffer (bottom-left origin, matching Texture2D).
        /// </summary>
        public static Color32[] RenderFramePixels(CharacterAppearanceData raw, int facing, int pose)
        {
            var data = raw.Sanitized();
            if (facing == 3)
            {
                Color32[] east = RenderFramePixels(data, 2, pose);
                Color32[] west = new Color32[FrameWidth * FrameHeight];
                for (int y = 0; y < FrameHeight; y++)
                {
                    int row = y * FrameWidth;
                    for (int x = 0; x < FrameWidth; x++)
                    {
                        west[row + (FrameWidth - 1 - x)] = east[row + x];
                    }
                }
                return west;
            }

            var buf = new Color32[FrameWidth * FrameHeight];
            int bob = pose == 2 ? 1 : 0;
            bool isSlim = data.BodyType == 1;
            int slimIn = isSlim ? 1 : 0;

            Color32 skin = CharacterAppearanceData.SkinBaseTones[data.SkinToneIndex];
            Color32 skinLight = CharacterAppearanceData.SkinHighlightTones[data.SkinToneIndex];
            Color32 hair = data.HairColor;
            Color32 hairShadow = CharacterAppearanceData.DeriveShadow(hair);
            Color32 hairLight = CharacterAppearanceData.DeriveHighlight(hair);
            Color32 shirt = data.ShirtColor;
            Color32 shirtLight = CharacterAppearanceData.DeriveHighlight(shirt);
            Color32 shirtShadow = CharacterAppearanceData.DeriveShadow(shirt);
            Color32 pants = data.PantsColor;
            Color32 pantsShadow = CharacterAppearanceData.DeriveShadow(pants);
            Color32 boots = data.BootsColor;
            Color32 bootsShadow = CharacterAppearanceData.DeriveShadow(boots);
            Color32 hat = data.HatColor;
            Color32 hatLight = CharacterAppearanceData.DeriveHighlight(hat);
            Color32 hatShadow = CharacterAppearanceData.DeriveShadow(hat);
            Color32 acc = data.AccessoryColor;
            Color32 accLight = CharacterAppearanceData.DeriveHighlight(acc);
            Color32 eyeCol = data.EyeColor;

            // Preserve exact CoastalPixels.Traveler highlight tones for default teal/brown combos
            if (shirt.r == 52 && shirt.g == 139 && shirt.b == 137)
                shirtLight = new Color32(131, 199, 170, 255); // #83c7aa
            if (hat.r == 52 && hat.g == 139 && hat.b == 137)
                hatLight = new Color32(131, 199, 170, 255);
            if (boots.r == 181 && boots.g == 128 && boots.b == 82)
                bootsShadow = BeltBrown;

            void Dot(int x, int y, Color32 c)
            {
                if (x >= 0 && x < FrameWidth && y >= 0 && y < FrameHeight)
                    buf[y * FrameWidth + x] = c;
            }

            void Box(int x, int y, int w, int h, Color32 c)
            {
                for (int dy = 0; dy < h; dy++)
                    for (int dx = 0; dx < w; dx++)
                        Dot(x + dx, y + dy, c);
            }

            void Line(int x0, int y0, int x1, int y1, Color32 c)
            {
                int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
                if (steps == 0) { Dot(x0, y0, c); return; }
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    Dot(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), c);
                }
            }

            // Silhouette coordinates measured from top of frame (matching CoastalPixels.Traveler)
            void Span(int row, int x, int end, Color32 c)
            {
                if (end >= x) Box(x, 47 - row + bob, end - x + 1, 1, c);
            }

            void Shape(Color32 c, params int[] points)
            {
                int count = points.Length / 2;
                for (int row = 0; row < FrameHeight; row++)
                {
                    int left = FrameWidth, right = -1;
                    for (int i = 0; i < count; i++)
                    {
                        int j = (i + 1) % count;
                        int x0 = points[2 * i], y0 = points[2 * i + 1];
                        int x1 = points[2 * j], y1 = points[2 * j + 1];
                        if (y0 == y1 || row < Math.Min(y0, y1) || row >= Math.Max(y0, y1)) continue;
                        float u = (row - y0) / (float)(y1 - y0);
                        float cut = Mathf.Lerp(x0, x1, u);
                        left = Math.Min(left, Mathf.CeilToInt(cut));
                        right = Math.Max(right, Mathf.FloorToInt(cut));
                    }
                    if (right >= left) Span(row, left, right, c);
                }
            }

            // 1. Back Cape (when facing South/East)
            if (data.AccessoryStyle == 5 && facing != 1)
            {
                Shape(InkOutline, 7, 23, 24, 23, 26, 39, 16, 41, 5, 39);
                Shape(acc, 8, 24, 23, 24, 24, 38, 16, 40, 7, 38);
            }

            // 2. Back Long Hair layer (facing South/East)
            if (facing != 1 && (data.HairStyle == 2 || data.HairStyle == 8 || data.HairStyle == 11))
            {
                Shape(InkOutline, 7, 16, 24, 16, 25, 29, 21, 30, 10, 30, 6, 28);
                Shape(hairShadow, 8, 17, 23, 17, 24, 28, 20, 29, 11, 29, 7, 27);
            }

            // 3. Legs, Pants & Boots
            for (int leg = 0; leg < 2; leg++)
            {
                int x = (leg == 0 ? 10 : 17) + (facing == 2 && pose != 0 ? (leg == pose - 1 ? 2 : -2) : 0);
                int lift = pose == leg + 1 ? 2 : 0;
                Shape(InkOutline, x, 32, x + 6, 33, x + 5, 42 - lift, x + 6, 44 - lift, x + 5, 46 - lift, x - 2, 46 - lift, x - 2, 43 - lift, x, 41 - lift);

                // Pants fill
                if (data.PantsStyle == 1) // Shorts
                {
                    Shape(pants, x + 1, 33, x + 5, 33, x + 4, 37 - lift, x + 1, 37 - lift);
                    Shape(skin, x + 1, 37 - lift, x + 4, 37 - lift, x + 4, 40 - lift, x + 1, 40 - lift);
                }
                else
                {
                    Shape(pants, x + 1, 33, x + 5, 33, x + 4, 40 - lift, x + 1, 40 - lift);
                    if (data.PantsStyle == 4) Span(36 - lift, x + 1, x + 4, pantsShadow); // Cargo pocket band
                }

                // Boots styles
                if (data.BootsStyle == 2) // Tall Boots
                {
                    Shape(boots, x + 1, 37 - lift, x + 5, 37 - lift, x + 4, 44 - lift, x, 44 - lift);
                    Span(39 - lift, x, x + 4, bootsShadow);
                    Span(44 - lift, x - 1, x + 3, boots);
                }
                else if (data.BootsStyle == 3) // Sandals
                {
                    Shape(skin, x + 1, 40 - lift, x + 4, 40 - lift, x + 4, 43 - lift, x, 43 - lift);
                    Span(42 - lift, x, x + 4, boots);
                    Span(44 - lift, x - 1, x + 3, bootsShadow);
                }
                else // Default Explorer / Leather Boots (exact CoastalPixels.Traveler)
                {
                    Span(40 - lift, x, x + 4, boots);
                    Span(42 - lift, x, x + 3, bootsShadow);
                    Span(44 - lift, x - 1, x + 3, boots);
                }
            }

            // Skirt overlay (PantsStyle == 2)
            if (data.PantsStyle == 2)
            {
                Shape(InkOutline, 9, 32, 22, 32, 24, 39, 16, 40, 7, 39);
                Shape(pants, 10, 33, 21, 33, 22, 38, 16, 39, 9, 38);
                Span(37, 10, 21, pantsShadow);
            }

            // 4. Torso, Tunic / Shirt & Arms (exact CoastalPixels.Traveler silhouette)
            Shape(InkOutline, 11 + slimIn, 22, 20 - slimIn, 21, 24 - slimIn, 25, 25 - slimIn, 32, 23 - slimIn, 35, 18, 34, 12, 36, 6 + slimIn, 35, 8 + slimIn, 30, 8 + slimIn, 25);
            Shape(pants, 11 + slimIn, 24, 21 - slimIn, 23, 23 - slimIn, 31, 21 - slimIn, 34, 13, 33, 8 + slimIn, 34);
            Shape(shirt, 11 + slimIn, 22, 21 - slimIn, 23, 23 - slimIn, 28, 21 - slimIn, 30, 17, 29, 13, 31, 8 + slimIn, 32, 9 + slimIn, 27);
            Shape(shirtLight, 11 + slimIn, 23, 15, 23, 13, 26, 9 + slimIn, 29);

            // Shirt style details
            switch (data.ShirtStyle)
            {
                case 1: // Adventurer Vest
                    Span(24, 14, 17, shirtLight);
                    Span(25, 14, 17, shirtLight);
                    Span(26, 14, 17, shirtLight);
                    Span(27, 14, 17, shirtLight);
                    break;
                case 2: // Sailor Stripe
                    Span(25, 10, 21, new Color32(236, 240, 246, 255));
                    Span(28, 10, 21, new Color32(236, 240, 246, 255));
                    break;
                case 3: // Cloak Wrap
                    Shape(shirtShadow, 9, 23, 22, 23, 23, 30, 9, 30);
                    Span(24, 11, 20, shirtLight);
                    break;
                case 5: // Overalls
                    Span(24, 11, 13, pants); Span(24, 18, 20, pants);
                    Span(25, 11, 13, pants); Span(25, 18, 20, pants);
                    Span(26, 11, 13, pants); Span(26, 18, 20, pants);
                    Shape(pants, 11, 27, 20, 27, 21, 32, 10, 32);
                    break;
                case 6: // Light Jerkin
                    Span(24, 15, 16, AccentGold);
                    Span(26, 15, 16, AccentGold);
                    Span(28, 15, 16, AccentGold);
                    break;
                case 8: // Poncho
                    Shape(shirt, 7, 23, 24, 23, 25, 31, 16, 33, 6, 31);
                    Span(29, 9, 22, AccentGold);
                    break;
                case 9: // Apron Tunic
                    Shape(new Color32(236, 226, 204, 255), 12, 26, 19, 26, 20, 34, 11, 34);
                    break;
            }

            // Hands / Sleeves
            Shape(InkOutline, 9, 26, 11, 28, 9, 32, 6, 32, 6, 30);
            Span(30, 7, 8, skin);
            Shape(InkOutline, 21, 25, 24, 26, 25, 30, 24, 33, 21, 33, 20, 30);
            Span(30, 22, 24, skinLight);
            Span(31, 22, 23, skin);

            // Belt & Gold Buckle
            Span(32, 12, 20, BeltBrown);
            Span(32, 15, 17, AccentGold);
            Span(34, 10, 12, AccentGold);

            // 5. Head, Hair Base & Face
            Shape(InkOutline, 9, 12, 19, 10, 24, 14, 24, 19, 22, 22, 18, 25, 12, 24, 8, 20);
            if (data.HairStyle != 13) // Not Bald
            {
                Shape(hair, 9, 14, 22, 13, 23, 18, 21, 23, 12, 23, 9, 20);
            }
            else
            {
                Shape(skin, 9, 14, 22, 13, 23, 18, 21, 23, 12, 23, 9, 20);
            }

            if (facing == 1) // North (Back of head)
            {
                if (data.HairStyle != 13)
                {
                    Shape(hairShadow, 10, 15, 21, 14, 21, 18, 19, 20, 19, 17, 16, 21, 14, 18, 13, 21, 10, 19);
                    DrawHairStyleBack(data.HairStyle, hair, hairShadow, hairLight, Shape, Span);
                }
                if (data.AccessoryStyle == 1) Span(22, 13, 18, acc);
            }
            else // South / East face
            {
                int shift = facing == 2 ? 2 : 0;
                Shape(skin, 11 + shift, 15, 21 + shift, 14, 22 + shift, 19, 20 + shift, 22, 15 + shift, 23, 12 + shift, 20);
                Shape(skinLight, 13 + shift, 16, 21 + shift, 15, 21 + shift, 20, 18 + shift, 22, 14 + shift, 20);

                // Eyes (Style 0 = exact CoastalPixels 2x1 sleek relaxed eyes)
                DrawEyes(data.EyeStyle, facing, shift, eyeCol, Span, Dot);

                // Subtle nose/mouth pixel
                Span(20, 17 + shift, 18 + shift, skin);

                // Glasses (AccessoryStyle == 2)
                if (data.AccessoryStyle == 2)
                {
                    Span(16, 13 + shift, 16 + shift, acc);
                    Span(18, 13 + shift, 16 + shift, acc);
                    Dot(14 + shift, 47 - 17 + bob, GlassesLens);
                    if (facing == 0)
                    {
                        Span(16, 19, 22, acc);
                        Span(18, 19, 22, acc);
                        Span(17, 17, 18, acc);
                        Dot(20, 47 - 17 + bob, GlassesLens);
                    }
                }

                // Beard (AccessoryStyle == 3)
                if (data.AccessoryStyle == 3)
                {
                    Shape(hair, 12 + shift, 20, 21 + shift, 20, 20 + shift, 24, 14 + shift, 24);
                    Span(21, 15 + shift, 19 + shift, hairShadow);
                }

                // Front Hair / Bangs
                if (data.HairStyle != 13)
                {
                    DrawHairStyleFront(data.HairStyle, facing, hair, hairShadow, hairLight, Shape, Span);
                }
            }

            // 6. Hat Layer
            DrawHat(data.HatStyle, hat, hatLight, hatShadow, acc, Shape, Span);

            // 7. Scarf, Satchel & Back Cape (on North facing)
            if (data.AccessoryStyle == 1) // Default Scarf & Satchel (exact CoastalPixels.Traveler)
            {
                Shape(acc, 10, 22, 15, 24, 21, 22, 21, 24, 17, 26, 12, 25, 8, 28, 5, 28, 8, 24);
                Span(23, 12, 15, AccentGold);
                DrawSatchel(facing, bob, Shape, Span, Line);
            }
            else if (data.AccessoryStyle == 4) // Satchel Only
            {
                DrawSatchel(facing, bob, Shape, Span, Line);
            }
            else if (data.AccessoryStyle == 5 && facing == 1) // Cape on back
            {
                Shape(InkOutline, 8, 22, 23, 22, 25, 39, 16, 41, 6, 39);
                Shape(acc, 9, 23, 22, 23, 23, 38, 16, 40, 8, 38);
                Span(24, 11, 20, accLight);
            }

            return buf;
        }

        static void DrawEyes(byte eyeStyle, int facing, int shift, Color32 eyeCol, Action<int, int, int, Color32> span, Action<int, int, Color32> dot)
        {
            // Default style 0: exact CoastalPixels.Traveler 2x1 relaxed eyes
            span(17, 14 + shift, 15 + shift, eyeCol);
            if (facing == 0) span(17, 20, 21, eyeCol);

            if (eyeStyle == 1) // Bright (2x2 with white glint)
            {
                span(18, 14 + shift, 15 + shift, eyeCol);
                if (facing == 0) span(18, 20, 21, eyeCol);
            }
            else if (eyeStyle == 2) // Sharp (angled brow pixel)
            {
                span(16, 13 + shift, 14 + shift, InkOutline);
                if (facing == 0) span(16, 21, 22, InkOutline);
            }
            else if (eyeStyle == 3) // Gentle (soft lower cheek tint)
            {
                span(18, 13 + shift, 14 + shift, FeatherRed);
                if (facing == 0) span(18, 21, 22, FeatherRed);
            }
        }

        static void DrawHairStyleFront(byte style, int facing, Color32 hair, Color32 shadow, Color32 light, ShapeDrawer shape, Action<int, int, int, Color32> span)
        {
            // Base side bangs (exact CoastalPixels.Traveler for style 0)
            span(15, 12, 15, hair);
            span(16, 11, 13, hair);
            span(18, 10, 12, hair);

            // Top crown when hat is off (drawn cleanly under hat if hat is on)
            shape(InkOutline, 8, 11, 13, 8, 19, 8, 24, 11, 24, 15, 8, 15);
            shape(hair, 9, 11, 13, 9, 19, 9, 23, 11, 23, 14, 9, 14);
            span(11, 12, 19, light);

            switch (style)
            {
                case 1: // Short Crop
                    span(14, 11, 21, hair);
                    break;
                case 2: // Long Wave
                    shape(hair, 8, 15, 11, 15, 11, 25, 8, 24);
                    if (facing == 0) shape(hair, 21, 15, 24, 15, 24, 25, 21, 24);
                    break;
                case 3: // Ponytail
                    shape(InkOutline, 22, 13, 27, 15, 27, 23, 23, 22);
                    shape(hair, 23, 14, 26, 16, 26, 22, 23, 21);
                    break;
                case 4: // Twin Buns
                    shape(InkOutline, 5, 10, 10, 10, 10, 15, 5, 15);
                    shape(hair, 6, 11, 9, 11, 9, 14, 6, 14);
                    shape(InkOutline, 22, 10, 27, 10, 27, 15, 22, 15);
                    shape(hair, 23, 11, 26, 11, 26, 14, 23, 14);
                    break;
                case 5: // Spiky
                    shape(InkOutline, 8, 10, 11, 5, 15, 8, 18, 5, 22, 8, 25, 10, 23, 14, 9, 14);
                    shape(hair, 9, 10, 12, 6, 15, 9, 18, 6, 21, 9, 24, 11, 22, 14, 10, 14);
                    break;
                case 6: // Curly
                    shape(InkOutline, 7, 11, 12, 7, 20, 7, 25, 11, 25, 19, 22, 21, 9, 21, 7, 18);
                    shape(hair, 8, 12, 12, 8, 20, 8, 24, 12, 24, 18, 22, 15, 10, 15, 8, 18);
                    break;
                case 7: // Side Part
                    span(14, 12, 19, hair);
                    span(15, 14, 20, shadow);
                    break;
                case 8: // Braids
                    shape(hair, 8, 17, 11, 17, 10, 27, 8, 27);
                    span(25, 8, 10, AccentGold);
                    if (facing == 0)
                    {
                        shape(hair, 21, 17, 24, 17, 24, 27, 22, 27);
                        span(25, 22, 24, AccentGold);
                    }
                    break;
                case 9: // Messy
                    span(9, 11, 13, hair); span(9, 17, 20, hair);
                    span(14, 11, 16, hair); span(15, 18, 22, hair);
                    break;
                case 10: // Swept Back
                    shape(hair, 9, 10, 22, 9, 24, 13, 9, 13);
                    span(10, 13, 21, light);
                    break;
                case 11: // Half Up
                    shape(InkOutline, 13, 6, 19, 6, 19, 10, 13, 10);
                    shape(hair, 14, 7, 18, 7, 18, 10, 14, 10);
                    break;
                case 12: // Bob Cut
                    shape(hair, 8, 14, 11, 14, 11, 22, 8, 21);
                    if (facing == 0) shape(hair, 21, 14, 24, 14, 24, 22, 21, 21);
                    break;
            }
        }

        static void DrawHairStyleBack(byte style, Color32 hair, Color32 shadow, Color32 light, ShapeDrawer shape, Action<int, int, int, Color32> span)
        {
            shape(InkOutline, 8, 11, 13, 8, 19, 8, 24, 11, 24, 16, 8, 16);
            shape(hair, 9, 11, 13, 9, 19, 9, 23, 11, 23, 16, 9, 16);
            span(11, 12, 19, light);

            if (style == 2 || style == 8 || style == 11) // Long back hair
            {
                shape(InkOutline, 8, 17, 23, 17, 24, 28, 16, 30, 8, 28);
                shape(hair, 9, 18, 22, 18, 23, 27, 16, 29, 9, 27);
                span(24, 11, 20, shadow);
            }
            else if (style == 3) // Ponytail back
            {
                shape(InkOutline, 13, 16, 19, 16, 20, 27, 12, 27);
                shape(hair, 14, 17, 18, 17, 19, 26, 13, 26);
                span(18, 14, 18, AccentGold);
            }
            else if (style == 4) // Twin Buns
            {
                shape(InkOutline, 5, 10, 10, 10, 10, 15, 5, 15);
                shape(hair, 6, 11, 9, 11, 9, 14, 6, 14);
                shape(InkOutline, 22, 10, 27, 10, 27, 15, 22, 15);
                shape(hair, 23, 11, 26, 11, 26, 14, 23, 14);
            }
        }

        static void DrawHat(byte hatStyle, Color32 hat, Color32 hatLight, Color32 hatShadow, Color32 acc, ShapeDrawer shape, Action<int, int, int, Color32> span)
        {
            switch (hatStyle)
            {
                case 0: // None
                    return;
                case 1: // Explorer Hat (exact CoastalPixels.Traveler)
                    shape(InkOutline, 5, 14, 8, 12, 10, 8, 14, 6, 20, 6, 23, 9, 23, 12, 27, 13, 26, 15, 19, 16, 11, 15, 6, 16);
                    shape(hat, 7, 14, 10, 12, 11, 9, 15, 7, 20, 7, 22, 10, 21, 12, 25, 14, 18, 15, 12, 14);
                    shape(hatLight, 11, 10, 15, 7, 19, 7, 17, 9, 13, 10);
                    span(12, 10, 21, StrapLeather);
                    span(12, 15, 19, AccentGold);
                    span(14, 7, 12, hatLight);
                    shape(FeatherRed, 19, 11, 19, 7, 22, 4, 26, 2, 25, 5, 23, 8);
                    span(5, 22, 24, AccentGold);
                    break;
                case 2: // Straw Hat
                    shape(InkOutline, 3, 13, 9, 11, 11, 7, 21, 7, 23, 11, 29, 13, 27, 15, 5, 15);
                    shape(hat, 5, 13, 10, 11, 12, 8, 20, 8, 22, 11, 27, 13, 25, 14, 7, 14);
                    span(9, 13, 19, hatLight);
                    span(12, 10, 22, acc);
                    break;
                case 3: // Bandana
                    shape(InkOutline, 8, 10, 24, 10, 25, 14, 7, 14);
                    shape(hat, 9, 11, 23, 11, 23, 13, 9, 13);
                    span(12, 11, 20, hatLight);
                    break;
                case 4: // Beanie
                    shape(InkOutline, 8, 13, 10, 7, 16, 5, 22, 7, 24, 13, 22, 15, 10, 15);
                    shape(hat, 9, 13, 11, 8, 16, 6, 21, 8, 23, 13, 9, 13);
                    span(13, 9, 23, hatShadow);
                    span(9, 13, 19, hatLight);
                    break;
                case 5: // Traveler Hood
                    shape(InkOutline, 7, 14, 10, 7, 16, 6, 22, 7, 25, 14, 24, 22, 21, 22, 21, 14, 11, 14, 11, 22, 8, 22);
                    shape(hat, 8, 14, 11, 8, 16, 7, 21, 8, 24, 14, 23, 21, 22, 21, 22, 13, 10, 13, 10, 21, 9, 21);
                    span(10, 13, 19, hatLight);
                    break;
                case 6: // Flower Crown
                    shape(InkOutline, 8, 10, 24, 10, 24, 14, 8, 14);
                    span(12, 9, 23, new Color32(114, 166, 79, 255));
                    span(11, 10, 12, hat); span(12, 15, 17, AccentGold); span(11, 20, 22, hatLight);
                    break;
            }
        }

        static void DrawSatchel(int facing, int bob, ShapeDrawer shape, Action<int, int, int, Color32> span, Action<int, int, int, int, Color32> line)
        {
            if (facing == 1)
            {
                shape(InkOutline, 13, 25, 19, 24, 22, 27, 21, 32, 12, 32, 11, 28);
                shape(BeltBrown, 13, 26, 19, 25, 21, 27, 20, 31, 13, 31);
                span(27, 13, 20, StrapLeather);
                span(28, 16, 17, AccentGold);
            }
            else
            {
                line(20, 47 - 25 + bob, 12, 47 - 32 + bob, StrapLeather);
                span(30, 11, 14, AccentGold);
                span(31, 10, 14, BeltBrown);
            }
        }

        /// <summary>
        /// Builds all 12 directional walk sprites (32x48, BottomCenter pivot, 32 PPU) plus
        /// a crisp 64x64 portrait and full-body preview sprite for UI panels.
        /// </summary>
        public static ComposedSpriteSet BuildSpriteSet(CharacterAppearanceData appearance)
        {
            var sanitized = appearance.Sanitized();
            var walkFrames = new Sprite[FrameCount];
            var textures = new Texture2D[FrameCount + 1];
            var allSprites = new Sprite[FrameCount + 2];

            for (int i = 0; i < FrameCount; i++)
            {
                int facing = i / 3;
                int pose = i % 3;
                Color32[] pixels = RenderFramePixels(sanitized, facing, pose);
                var tex = new Texture2D(FrameWidth, FrameHeight, TextureFormat.RGBA32, false)
                {
                    name = $"TravelerFrame_{i}",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                tex.SetPixels32(pixels);
                tex.Apply(false, false);

                var sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, FrameWidth, FrameHeight),
                    new Vector2(0.5f, 0f),
                    PixelsPerUnit);
                sprite.name = tex.name;

                textures[i] = tex;
                walkFrames[i] = sprite;
                allSprites[i] = sprite;
            }

            // Build 64x64 close-up portrait from South Idle frame (head + shoulders zoomed 2x)
            Color32[] southIdle = RenderFramePixels(sanitized, 0, 0);
            var portraitTex = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                name = "TravelerPortrait64",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var portraitPixels = new Color32[64 * 64];
            for (int py = 0; py < 64; py++)
            {
                // Crop rows 16..47 (upper 32px of 48px sprite) at 2x scale
                int srcY = 16 + (py / 2);
                for (int px = 0; px < 64; px++)
                {
                    int srcX = px / 2;
                    portraitPixels[py * 64 + px] = southIdle[srcY * FrameWidth + srcX];
                }
            }
            portraitTex.SetPixels32(portraitPixels);
            portraitTex.Apply(false, false);

            var portraitSprite = Sprite.Create(
                portraitTex,
                new Rect(0f, 0f, 64f, 64f),
                new Vector2(0.5f, 0.5f),
                64f);
            portraitSprite.name = "TravelerPortrait64";

            var fullBodyPreview = Sprite.Create(
                textures[0],
                new Rect(0f, 0f, FrameWidth, FrameHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            fullBodyPreview.name = "TravelerFullBodyPreview";

            textures[FrameCount] = portraitTex;
            allSprites[FrameCount] = portraitSprite;
            allSprites[FrameCount + 1] = fullBodyPreview;

            return new ComposedSpriteSet
            {
                WalkFrames = walkFrames,
                Portrait64 = portraitSprite,
                FullBodyPreview = fullBodyPreview,
                OwnedTextures = textures,
                OwnedSprites = allSprites
            };
        }
    }
}
