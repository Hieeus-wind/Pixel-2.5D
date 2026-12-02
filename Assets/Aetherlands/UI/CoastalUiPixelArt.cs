using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Procedural point-filtered pixel-art generator for the Aetherlands RPG UI.
    /// Unified Silver-Steel & Deep Slate-Navy pixel-art aesthetic:
    /// crisp 1px dark ink outlines (#181425), polished silver-steel bevel frames,
    /// deep slate-navy recessed slots, ice-white selection frames with corner ticks,
    /// ornate winged hotbar brackets, diamond clasps, portrait crest, Traveler portrait
    /// & full-body preview, equipment silhouettes, stat/tab icons, and all 12 coastal items.
    /// Every generated Texture2D and Sprite is tracked in ownedResources for OnDestroy disposal.
    /// </summary>
    public static class CoastalUiPixelArt
    {
        // Unified Silver-Steel & Deep Slate-Navy RPG Palette
        public static readonly Color32 InkOutline = new Color32(24, 20, 37, 255);      // #181425
        public static readonly Color32 SilverBright = new Color32(226, 234, 244, 255); // #E2EAF4
        public static readonly Color32 SilverHighlight = new Color32(200, 212, 227, 255); // #C8D4E3
        public static readonly Color32 SilverMid = new Color32(139, 155, 180, 255);    // #8B9BB4
        public static readonly Color32 SilverShadow = new Color32(90, 105, 136, 255);  // #5A6988
        public static readonly Color32 SilverDark = new Color32(62, 74, 99, 255);      // #3E4A63

        public static readonly Color32 SlateNavyDeep = new Color32(31, 42, 62, 255);   // #1F2A3E
        public static readonly Color32 SlateNavy = new Color32(38, 51, 74, 255);       // #26334A
        public static readonly Color32 SlotFill = new Color32(45, 61, 88, 255);        // #2D3D58
        public static readonly Color32 SlotInnerShadow = new Color32(22, 30, 46, 255); // #161E2E
        public static readonly Color32 SlotBevelLight = new Color32(70, 90, 120, 255); // #465A78

        public static readonly Color32 EquipSlotFill = new Color32(154, 168, 188, 255);   // #9AA8BC
        public static readonly Color32 EquipSlotLight = new Color32(184, 197, 214, 255);  // #B8C5D6
        public static readonly Color32 EquipSlotShadow = new Color32(109, 124, 148, 255); // #6D7C94
        public static readonly Color32 SilhouetteGrey = new Color32(113, 128, 150, 255);  // #718096
        public static readonly Color32 SelectIceWhite = new Color32(244, 247, 252, 255);  // #F4F7FC
        public static readonly Color32 MutedText = new Color32(168, 182, 204, 255);

        // Vitals Bars
        public static readonly Color32 HpRedDark = new Color32(158, 31, 46, 255);
        public static readonly Color32 HpRed = new Color32(217, 56, 72, 255);          // #D93848
        public static readonly Color32 HpRedLight = new Color32(242, 92, 102, 255);    // #F25C66

        public static readonly Color32 ManaBlueDark = new Color32(27, 91, 163, 255);
        public static readonly Color32 ManaBlue = new Color32(46, 140, 230, 255);      // #2E8CE6
        public static readonly Color32 ManaBlueLight = new Color32(92, 179, 255, 255); // #5CB3FF

        public static readonly Color32 XpGreenDark = new Color32(36, 138, 50, 255);
        public static readonly Color32 XpGreen = new Color32(59, 196, 75, 255);        // #3BC44B
        public static readonly Color32 XpGreenLight = new Color32(108, 230, 110, 255); // #6CE66E

        // Coastal Item & Accent Tokens (also preserved for compatibility)
        public static readonly Color32 InkDeep = InkOutline;
        public static readonly Color32 Ink = new Color32(52, 58, 82, 255);
        public static readonly Color32 NavyDark = SlateNavyDeep;
        public static readonly Color32 Navy = SlateNavy;
        public static readonly Color32 NavyLight = SlotBevelLight;
        public static readonly Color32 DeepWater = new Color32(30, 82, 102, 255);
        public static readonly Color32 MidTeal = new Color32(52, 139, 137, 255);
        public static readonly Color32 MintFoam = new Color32(131, 199, 170, 255);

        public static readonly Color32 TimberShadow = new Color32(74, 48, 36, 255);
        public static readonly Color32 TimberDark = new Color32(107, 71, 52, 255);
        public static readonly Color32 TimberMid = new Color32(161, 108, 68, 255);
        public static readonly Color32 TimberLight = new Color32(198, 148, 98, 255);

        public static readonly Color32 ParchmentDark = new Color32(180, 192, 210, 255);
        public static readonly Color32 Parchment = new Color32(210, 220, 234, 255);
        public static readonly Color32 Cream = SelectIceWhite;

        public static readonly Color32 CoralDark = new Color32(142, 42, 48, 255);
        public static readonly Color32 Coral = new Color32(196, 68, 72, 255);
        public static readonly Color32 CoralLight = new Color32(240, 120, 118, 255);

        public static readonly Color32 GoldDark = new Color32(184, 125, 36, 255);
        public static readonly Color32 Gold = new Color32(245, 196, 69, 255);
        public static readonly Color32 LanternGlow = new Color32(255, 232, 133, 255);

        public static readonly Color32 CatchGreenDark = XpGreenDark;
        public static readonly Color32 CatchGreen = XpGreen;
        public static readonly Color32 CatchGreenLight = XpGreenLight;

        public static readonly Color32 PearlWhite = new Color32(244, 248, 252, 255);
        public static readonly Color32 PearlTint = new Color32(190, 220, 234, 255);
        public static readonly Color32 PotionRed = new Color32(217, 56, 72, 255);
        public static readonly Color32 PotionHighlight = new Color32(246, 146, 154, 255);
        public static readonly Color32 HpDark = HpRedDark;
        public static readonly Color32 HpFill = HpRed;
        public static readonly Color32 HpHighlight = HpRedLight;
        public static readonly Color32 ManaDark = ManaBlueDark;
        public static readonly Color32 ManaFill = ManaBlue;
        public static readonly Color32 ManaHighlight = ManaBlueLight;
        public static readonly Color32 SteelLight = SilverHighlight;
        public static readonly Color32 SteelDark = SilverShadow;

        public static readonly Color32 SlotInterior = SlotFill;
        public static readonly Color32 SlotShadow = SlotInnerShadow;
        public static readonly Color32 SlotHighlight = SlotBevelLight;
        public static readonly Color32 DimBackdrop = new Color32(12, 16, 26, 178);

        // Traveler Character Art Colors (matching CoastalPixels.Traveler)
        static readonly Color32 TravHair = new Color32(103, 69, 67, 255);
        static readonly Color32 TravHairLight = new Color32(138, 96, 82, 255);
        static readonly Color32 TravSkin = new Color32(221, 148, 110, 255);
        static readonly Color32 TravSkinLight = new Color32(255, 205, 149, 255);
        static readonly Color32 TravScarf = new Color32(191, 91, 67, 255);
        static readonly Color32 TravScarfLight = new Color32(226, 128, 98, 255);
        static readonly Color32 TravLeather = new Color32(181, 128, 82, 255);
        static readonly Color32 TravBrown = new Color32(134, 89, 68, 255);

        sealed class PixelGrid
        {
            public readonly int Width;
            public readonly int Height;
            public readonly Color32[] Pixels;

            public PixelGrid(int width, int height)
            {
                Width = width;
                Height = height;
                Pixels = new Color32[width * height];
            }

            public void Set(int x, int y, Color32 color)
            {
                if (x < 0 || x >= Width || y < 0 || y >= Height) return;
                Pixels[y * Width + x] = color;
            }

            public void Rect(int x, int y, int w, int h, Color32 color)
            {
                for (int j = y; j < y + h; j++)
                {
                    for (int i = x; i < x + w; i++)
                    {
                        Set(i, j, color);
                    }
                }
            }

            public void Line(int x0, int y0, int x1, int y1, Color32 color)
            {
                int dx = Mathf.Abs(x1 - x0);
                int dy = Mathf.Abs(y1 - y0);
                int sx = x0 < x1 ? 1 : -1;
                int sy = y0 < y1 ? 1 : -1;
                int err = dx - dy;

                while (true)
                {
                    Set(x0, y0, color);
                    if (x0 == x1 && y0 == y1) break;
                    int e2 = 2 * err;
                    if (e2 > -dy)
                    {
                        err -= dy;
                        x0 += sx;
                    }
                    if (e2 < dx)
                    {
                        err += dx;
                        y0 += sy;
                    }
                }
            }

            public void Outline(Color32 outlineColor)
            {
                var copy = new Color32[Pixels.Length];
                System.Array.Copy(Pixels, copy, Pixels.Length);

                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < Width; x++)
                    {
                        if (copy[y * Width + x].a != 0) continue;
                        bool touchesOpaque =
                            (x > 0 && copy[y * Width + (x - 1)].a > 0) ||
                            (x < Width - 1 && copy[y * Width + (x + 1)].a > 0) ||
                            (y > 0 && copy[(y - 1) * Width + x].a > 0) ||
                            (y < Height - 1 && copy[(y + 1) * Width + x].a > 0);
                        if (touchesOpaque)
                        {
                            Pixels[y * Width + x] = outlineColor;
                        }
                    }
                }
            }
        }

        static Sprite BuildSprite(PixelGrid grid, float pixelsPerUnit, Vector4 border, List<Object> ownedResources)
        {
            var tex = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(grid.Pixels);
            tex.Apply(false, false);

            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, grid.Width, grid.Height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                border);

            if (ownedResources != null)
            {
                ownedResources.Add(tex);
                ownedResources.Add(sprite);
            }

            return sprite;
        }

        // ------------------------------------------------------------------
        // 9-Slice Silver-Steel & Deep Slate-Navy Frames, Slots & Buttons
        // ------------------------------------------------------------------

        public static Sprite CreateSolidSprite(Color32 color, List<Object> ownedResources)
        {
            var g = new PixelGrid(4, 4);
            g.Rect(0, 0, 4, 4, color);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        // 9-slice PPU constants:
        // CanvasScaler.referencePixelsPerUnit is 100.
        // Using 50 PPU renders every texel as an exact crisp 2x2 reference pixel block
        // (so a 2-texel border = 4px and a 3-texel border = 6px, never bloated 18-37px slabs).
        const float SlicedPpu = 50f;
        const float ThinSlicedPpu = 100f;

        /// <summary>
        /// Main RPG window frame: 1-texel dark ink outline (2px), 1-texel polished silver-steel bevel (2px),
        /// 1-texel inner ink line (2px), and deep slate-navy (#1F2A3E) interior.
        /// Total 9-slice border = 3 texels = crisp 6px at 50 PPU.
        /// </summary>
        public static Sprite CreateSilverFramePanel(List<Object> ownedResources)
        {
            const int s = 20;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            // Cut 1px outer corners transparent for crisp pixel-rounded RPG corners.
            Color32 clear = new Color32(0, 0, 0, 0);
            g.Set(0, 0, clear);
            g.Set(s - 1, 0, clear);
            g.Set(0, s - 1, clear);
            g.Set(s - 1, s - 1, clear);

            // Silver metallic outer bevel ring (1 texel = 2px).
            g.Rect(1, 1, s - 2, s - 2, SilverMid);
            g.Rect(2, s - 2, s - 4, 1, SilverBright);
            g.Rect(1, 2, 1, s - 4, SilverHighlight);
            g.Rect(2, 1, s - 4, 1, SilverShadow);
            g.Rect(s - 2, 2, 1, s - 4, SilverShadow);
            // Crisp corner rivets.
            g.Set(1, s - 2, SilverBright);
            g.Set(s - 2, s - 2, SilverHighlight);
            g.Set(1, 1, SilverDark);
            g.Set(s - 2, 1, SilverDark);

            // Inner dark ink line (1 texel = 2px) & deep slate-navy interior.
            g.Rect(2, 2, s - 4, s - 4, InkOutline);
            g.Rect(3, 3, s - 6, s - 6, SlateNavyDeep);
            return BuildSprite(g, SlicedPpu, new Vector4(3f, 3f, 3f, 3f), ownedResources);
        }

        /// <summary>
        /// Recessed dark slate-navy inner box with crisp silver-slate border (for character preview,
        /// stat footers, cards, and inner content wells).
        /// Total 9-slice border = 2 texels = crisp 4px at 50 PPU.
        /// </summary>
        public static Sprite CreateSlateInnerBox(List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, SilverShadow);
            g.Rect(1, s - 2, s - 2, 1, SilverHighlight);
            g.Rect(1, 1, 1, s - 2, SilverMid);
            g.Rect(2, 2, s - 4, s - 4, SlateNavy);
            return BuildSprite(g, SlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        /// <summary>
        /// Polished dark slate-navy header bar for modals and status pills.
        /// Total 9-slice border = 2 texels = crisp 4px at 50 PPU.
        /// </summary>
        public static Sprite CreateSilverHeaderPanel(List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, SlateNavy);
            g.Rect(1, s - 2, s - 2, 1, SlotBevelLight);
            g.Rect(1, 1, s - 2, 1, SlotInnerShadow);
            return BuildSprite(g, SlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        /// <summary>
        /// Recessed dark slate-navy inventory/hotbar slot (#2D3D58 fill, #161E2E top-left shadow,
        /// #465A78 bottom-right bevel, 1-texel #181425 ink outline).
        /// Total 9-slice border = 2 texels = crisp 4px at 50 PPU.
        /// </summary>
        public static Sprite CreateRecessedSlotSprite(List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, SlotFill);
            // Top & left recessed inner shadow.
            g.Rect(1, s - 2, s - 2, 1, SlotInnerShadow);
            g.Rect(1, 1, 1, s - 2, SlotInnerShadow);
            // Bottom & right bevel catch-light.
            g.Rect(2, 1, s - 3, 1, SlotBevelLight);
            g.Rect(s - 2, 1, 1, s - 3, SlotBevelLight);
            return BuildSprite(g, SlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        /// <summary>
        /// Light silver-grey recessed equipment/accessory slot (matching the left pane of the reference).
        /// Total 9-slice border = 2 texels = crisp 4px at 50 PPU.
        /// </summary>
        public static Sprite CreateEquipmentSlotSprite(List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, EquipSlotFill);
            // Top & left bevel highlight, bottom & right recessed border.
            g.Rect(1, s - 2, s - 2, 1, EquipSlotLight);
            g.Rect(1, 1, 1, s - 2, EquipSlotLight);
            g.Rect(1, 1, s - 2, 1, EquipSlotShadow);
            g.Rect(s - 2, 1, 1, s - 2, EquipSlotShadow);
            return BuildSprite(g, SlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        /// <summary>
        /// Bright white/ice-silver selected slot border (#F4F7FC) with crisp pixel corner ticks.
        /// Total 9-slice border = 3 texels = crisp 6px at 50 PPU.
        /// </summary>
        public static Sprite CreateActiveSlotFrameSprite(List<Object> ownedResources)
        {
            const int s = 18;
            var g = new PixelGrid(s, s);
            // Outer ink edge for contrast.
            g.Rect(0, 0, s, 1, InkOutline);
            g.Rect(0, s - 1, s, 1, InkOutline);
            g.Rect(0, 0, 1, s, InkOutline);
            g.Rect(s - 1, 0, 1, s, InkOutline);
            // Crisp bright ice-white frame.
            g.Rect(1, 1, s - 2, 1, SelectIceWhite);
            g.Rect(1, s - 2, s - 2, 1, SelectIceWhite);
            g.Rect(1, 1, 1, s - 2, SelectIceWhite);
            g.Rect(s - 2, 1, 1, s - 2, SelectIceWhite);
            // Inner subtle silver edge + corner ticks inside the 3-texel corner slice.
            g.Rect(2, 2, s - 4, 1, SilverHighlight);
            g.Rect(2, s - 3, s - 4, 1, SilverHighlight);
            g.Rect(2, 2, 1, s - 4, SilverHighlight);
            g.Rect(s - 3, 2, 1, s - 4, SilverHighlight);
            g.Set(2, 2, SelectIceWhite);
            g.Set(s - 3, 2, SelectIceWhite);
            g.Set(2, s - 3, SelectIceWhite);
            g.Set(s - 3, s - 3, SelectIceWhite);
            // Subtle ice-white tint in interior.
            g.Rect(3, 3, s - 6, s - 6, new Color32(244, 247, 252, 22));
            return BuildSprite(g, SlicedPpu, new Vector4(3f, 3f, 3f, 3f), ownedResources);
        }

        public static Sprite CreateButtonSprite(Color32 fill, Color32 highlight, Color32 shadow, List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, fill);
            g.Rect(1, s - 2, s - 2, 1, highlight);
            g.Rect(1, 2, 1, s - 3, highlight);
            g.Rect(1, 1, s - 2, 1, shadow);
            g.Rect(s - 2, 1, 1, s - 3, shadow);
            return BuildSprite(g, SlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        public static Sprite CreateSilverButton(List<Object> ownedResources)
            => CreateButtonSprite(SilverMid, SilverBright, SilverShadow, ownedResources);

        public static Sprite CreateSlateButton(List<Object> ownedResources)
            => CreateButtonSprite(SlotFill, SlotBevelLight, SlotInnerShadow, ownedResources);

        public static Sprite CreateTealButton(List<Object> ownedResources)
            => CreateButtonSprite(ManaBlue, ManaBlueLight, ManaBlueDark, ownedResources);

        public static Sprite CreateGoldButton(List<Object> ownedResources)
            => CreateButtonSprite(Gold, LanternGlow, GoldDark, ownedResources);

        public static Sprite CreateCoralButton(List<Object> ownedResources)
            => CreateButtonSprite(HpRed, HpRedLight, HpRedDark, ownedResources);

        public static Sprite CreateTabActiveButton(List<Object> ownedResources)
            => CreateButtonSprite(SilverBright, SelectIceWhite, SilverHighlight, ownedResources);

        public static Sprite CreateTabInactiveButton(List<Object> ownedResources)
            => CreateButtonSprite(SlateNavy, SlotBevelLight, SlotInnerShadow, ownedResources);

        public static Sprite CreateInputFieldSprite(List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, SlotInnerShadow);
            g.Rect(2, 2, s - 4, s - 4, SlateNavyDeep);
            g.Rect(1, 1, s - 2, 1, SlotBevelLight);
            g.Rect(s - 2, 1, 1, s - 2, SlotBevelLight);
            return BuildSprite(g, SlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        public static Sprite CreateCloseBadgeSprite(List<Object> ownedResources)
        {
            const int s = 16;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, HpRed);
            g.Rect(1, s - 2, s - 2, 1, HpRedLight);
            g.Rect(1, 1, s - 2, 1, HpRedDark);
            for (int i = 4; i <= 11; i++)
            {
                g.Set(i, i, SelectIceWhite);
                g.Set(i, s - 1 - i, SelectIceWhite);
                if (i < 11)
                {
                    g.Set(i + 1, i, SelectIceWhite);
                    g.Set(i + 1, s - 1 - i, SelectIceWhite);
                }
            }
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        // ------------------------------------------------------------------
        // Ornamental RPG Elements: Winged Hotbar Endcaps, Diamond Clasp, Portrait Frame
        // ------------------------------------------------------------------

        /// <summary>
        /// Ornate silver winged metallic bracket for the left or right end of the top-center hotbar.
        /// </summary>
        public static Sprite CreateHotbarWingSprite(bool isRight, List<Object> ownedResources)
        {
            const int w = 22;
            const int h = 34;
            var g = new PixelGrid(w, h);

            void Plot(int x, int y, Color32 c)
            {
                int px = isRight ? (w - 1 - x) : x;
                g.Set(px, y, c);
            }

            // Upper wing flare (sweeping outward to the left).
            for (int y = 20; y <= 31; y++)
            {
                int startX = y >= 28 ? 2 : (y >= 24 ? 5 : 9);
                for (int x = startX; x < w - 1; x++)
                {
                    Color32 c = SilverMid;
                    if (y >= 29 || x == startX) c = SilverBright;
                    else if (y <= 22) c = SilverShadow;
                    Plot(x, y, c);
                }
            }

            // Central metallic bracket body with recessed rivet.
            for (int y = 7; y <= 26; y++)
            {
                int startX = y < 11 ? 11 + (11 - y) : 10;
                for (int x = startX; x < w - 1; x++)
                {
                    Color32 c = SilverMid;
                    if (x <= startX + 1) c = SilverHighlight;
                    else if (y <= 9) c = SilverShadow;
                    Plot(x, y, c);
                }
            }

            // Lower curved scroll tip.
            for (int y = 2; y <= 8; y++)
            {
                int startX = 14 + (8 - y) / 2;
                for (int x = startX; x < w - 1; x++)
                {
                    Plot(x, y, y <= 4 ? SilverShadow : SilverHighlight);
                }
            }

            // Recessed dark slate decorative diamond eye inside wing.
            Plot(15, 19, SlotInnerShadow);
            Plot(14, 18, SlotInnerShadow);
            Plot(15, 18, SlateNavy);
            Plot(16, 18, SlotInnerShadow);
            Plot(15, 17, SlotInnerShadow);
            Plot(15, 20, SilverBright);

            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        /// <summary>
        /// Hanging / crowning silver diamond clasp ornament (used at bottom-center of hotbar
        /// and top-center of inventory right pane).
        /// </summary>
        public static Sprite CreateDiamondClaspSprite(List<Object> ownedResources)
        {
            const int s = 18;
            var g = new PixelGrid(s, s);
            int cx = 8;
            int cy = 8;
            // Diamond shape radius 6.
            for (int y = 2; y <= 14; y++)
            {
                int dy = Mathf.Abs(y - cy);
                int halfW = 6 - dy;
                for (int x = cx - halfW; x <= cx + halfW; x++)
                {
                    Color32 c = SilverMid;
                    if (x < cx && y > cy) c = SilverBright;
                    else if (y >= cy) c = SilverHighlight;
                    else if (x > cx) c = SilverShadow;
                    g.Set(x, y, c);
                }
            }
            // Inner dark jewel recess.
            g.Set(cx, cy + 1, SlotInnerShadow);
            g.Set(cx - 1, cy, SlotInnerShadow);
            g.Set(cx, cy, SlateNavy);
            g.Set(cx + 1, cy, SlotInnerShadow);
            g.Set(cx, cy - 1, SlotInnerShadow);
            g.Set(cx, cy + 2, SilverBright);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        /// <summary>
        /// Ornate square portrait frame with a small metallic crown crest at top-center,
        /// silver bevel border, and deep slate-navy inner well.
        /// </summary>
        public static Sprite CreatePortraitFrameSprite(List<Object> ownedResources)
        {
            const int w = 36;
            const int h = 40;
            var g = new PixelGrid(w, h);

            // Square silver frame (y = 1..34, x = 1..34).
            g.Rect(1, 1, 34, 34, SilverMid);
            g.Rect(2, 33, 32, 2, SilverBright);
            g.Rect(1, 2, 2, 32, SilverHighlight);
            g.Rect(2, 1, 32, 2, SilverShadow);
            g.Rect(33, 2, 2, 32, SilverShadow);

            // Inner dark ink border & slate-navy portrait backing.
            g.Rect(4, 4, 28, 28, InkOutline);
            g.Rect(5, 5, 26, 26, SlateNavyDeep);
            // Subtle sky/coastal horizon glow inside portrait well.
            g.Rect(5, 19, 26, 12, SlateNavy);
            g.Rect(5, 26, 26, 5, SlotFill);

            // Top metallic crown crest (y = 35..38).
            g.Rect(12, 35, 12, 2, SilverMid);
            g.Rect(14, 36, 8, 2, SilverHighlight);
            g.Rect(16, 37, 4, 2, SilverBright);
            // Side crest flourishes.
            g.Rect(9, 34, 3, 2, SilverHighlight);
            g.Rect(24, 34, 3, 2, SilverHighlight);
            // Small center crest gem.
            g.Set(17, 36, ManaBlueLight);
            g.Set(18, 36, ManaBlueLight);

            // Bottom-center tiny notch accent.
            g.Rect(16, 1, 4, 2, SilverHighlight);

            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        // ------------------------------------------------------------------
        // Procedural Pixel-Art Traveler Portrait & Full-Body Preview
        // ------------------------------------------------------------------

        /// <summary>
        /// 26x26 pixel-art head & shoulders portrait of our Aetherlands Coastal Traveler
        /// (teal wide-brim hat with coral feather, warm brown hair, bright eyes, coral scarf).
        /// </summary>
        public static Sprite CreateTravelerPortraitSprite(List<Object> ownedResources)
        {
            var g = new PixelGrid(26, 26);

            // Shoulders & teal tunic.
            g.Rect(5, 1, 16, 6, MidTeal);
            g.Rect(7, 2, 12, 4, MintFoam);
            g.Rect(6, 1, 14, 2, DeepWater);

            // Coral-red coastal scarf with gold clasp.
            g.Rect(6, 6, 14, 3, TravScarf);
            g.Rect(8, 7, 10, 2, TravScarfLight);
            g.Rect(12, 6, 2, 2, Gold);

            // Neck & face.
            g.Rect(11, 8, 4, 2, TravSkin);
            g.Rect(8, 9, 10, 8, TravSkin);
            g.Rect(9, 10, 8, 6, TravSkinLight);
            // Warm hair framing sides.
            g.Rect(7, 9, 2, 7, TravHair);
            g.Rect(17, 9, 2, 7, TravHair);
            g.Rect(8, 14, 10, 3, TravHair);
            g.Rect(9, 15, 4, 1, TravHairLight);

            // Expressive pixel eyes & subtle smile.
            g.Rect(10, 12, 2, 2, InkOutline);
            g.Set(10, 13, SelectIceWhite);
            g.Rect(15, 12, 2, 2, InkOutline);
            g.Set(15, 13, SelectIceWhite);
            g.Rect(12, 10, 2, 1, TravBrown);

            // Wide-brim teal adventurer hat.
            g.Rect(3, 16, 20, 2, DeepWater);
            g.Rect(4, 17, 18, 2, MidTeal);
            g.Rect(7, 18, 12, 4, MidTeal);
            g.Rect(9, 20, 8, 2, MintFoam);
            // Leather hatband + gold buckle.
            g.Rect(7, 18, 12, 1, TravLeather);
            g.Rect(12, 18, 3, 1, Gold);
            // Iconic coral-red feather tucked on the right side.
            g.Rect(18, 19, 2, 3, TravScarf);
            g.Rect(19, 21, 3, 2, TravScarfLight);
            g.Set(21, 23, Gold);

            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        /// <summary>
        /// 32x48 full-body pixel-art preview of the Aetherlands Coastal Traveler
        /// for the left pane of the Character & Inventory modal.
        /// </summary>
        public static Sprite CreateTravelerFullBodySprite(List<Object> ownedResources)
        {
            var g = new PixelGrid(32, 48);

            // Subtle ground shadow beneath boots.
            g.Rect(9, 2, 14, 2, SlotInnerShadow);
            g.Rect(11, 1, 10, 1, SlotInnerShadow);

            // Boots & navy trousers.
            g.Rect(10, 3, 5, 4, TravLeather);
            g.Rect(10, 3, 5, 2, TravBrown);
            g.Rect(17, 3, 5, 4, TravLeather);
            g.Rect(17, 3, 5, 2, TravBrown);
            g.Rect(11, 7, 4, 8, SlateNavy);
            g.Rect(17, 7, 4, 8, SlateNavy);

            // Teal coastal tunic & mint highlight.
            g.Rect(9, 14, 14, 11, MidTeal);
            g.Rect(10, 18, 10, 6, MintFoam);
            g.Rect(9, 14, 14, 3, DeepWater);
            // Leather belt & gold buckle + satchel strap.
            g.Rect(9, 16, 14, 2, TravBrown);
            g.Rect(14, 16, 4, 2, Gold);
            g.Line(11, 24, 19, 17, TravLeather);

            // Arms & hands.
            g.Rect(6, 17, 3, 6, MidTeal);
            g.Rect(6, 15, 3, 2, TravSkin);
            g.Rect(23, 17, 3, 6, MidTeal);
            g.Rect(23, 15, 3, 2, TravSkinLight);

            // Flowing coral-red scarf.
            g.Rect(8, 23, 16, 3, TravScarf);
            g.Rect(10, 24, 12, 2, TravScarfLight);
            g.Rect(7, 20, 3, 4, TravScarf);
            g.Rect(14, 23, 3, 2, Gold);

            // Head, hair & face.
            g.Rect(10, 26, 12, 9, TravSkin);
            g.Rect(11, 27, 10, 7, TravSkinLight);
            g.Rect(9, 27, 2, 7, TravHair);
            g.Rect(21, 27, 2, 7, TravHair);
            g.Rect(10, 32, 12, 3, TravHair);
            // Eyes & smile.
            g.Rect(12, 29, 2, 2, InkOutline);
            g.Set(12, 30, SelectIceWhite);
            g.Rect(18, 29, 2, 2, InkOutline);
            g.Set(18, 30, SelectIceWhite);
            g.Rect(15, 27, 2, 1, TravBrown);

            // Iconic teal adventurer hat + coral feather.
            g.Rect(5, 34, 22, 2, DeepWater);
            g.Rect(6, 35, 20, 2, MidTeal);
            g.Rect(9, 37, 14, 5, MidTeal);
            g.Rect(11, 39, 10, 3, MintFoam);
            g.Rect(9, 37, 14, 1, TravLeather);
            g.Rect(14, 37, 4, 1, Gold);
            // Coral feather.
            g.Rect(21, 38, 2, 4, TravScarf);
            g.Rect(22, 41, 3, 3, TravScarfLight);
            g.Set(24, 44, Gold);

            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        // ------------------------------------------------------------------
        // Equipment Slot Silhouettes, Stat Icons & Bottom Tab Icons
        // ------------------------------------------------------------------

        public static Sprite CreateSilhouetteIcon(string kind, List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            Color32 s = SilhouetteGrey;
            Color32 hi = SilverMid;

            switch (kind)
            {
                case "hat":
                    g.Rect(2, 5, 12, 2, s);
                    g.Rect(4, 7, 8, 5, s);
                    g.Rect(5, 11, 6, 1, hi);
                    break;
                case "tunic":
                    g.Rect(5, 3, 6, 10, s);
                    g.Rect(2, 8, 3, 4, s);
                    g.Rect(11, 8, 3, 4, s);
                    g.Rect(6, 11, 4, 2, EquipSlotFill);
                    break;
                case "legs":
                    g.Rect(4, 9, 8, 4, s);
                    g.Rect(4, 3, 3, 7, s);
                    g.Rect(9, 3, 3, 7, s);
                    break;
                case "boots":
                    g.Rect(3, 4, 4, 8, s);
                    g.Rect(2, 3, 5, 2, s);
                    g.Rect(9, 4, 4, 8, s);
                    g.Rect(9, 3, 5, 2, s);
                    break;
                case "rod":
                    g.Line(3, 3, 12, 13, s);
                    g.Line(4, 3, 12, 12, s);
                    g.Line(12, 13, 12, 6, hi);
                    g.Rect(11, 4, 3, 2, s);
                    break;
                default: // ring / charm
                    for (int y = 4; y <= 11; y++)
                    {
                        for (int x = 4; x <= 11; x++)
                        {
                            float dx = x - 7.5f;
                            float dy = y - 7.5f;
                            float d2 = dx * dx + dy * dy;
                            if (d2 <= 14.5f && d2 >= 5.5f)
                            {
                                g.Set(x, y, s);
                            }
                        }
                    }
                    g.Rect(6, 11, 4, 2, hi);
                    break;
            }
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateSwordIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            // Diagonal steel blade.
            g.Line(5, 5, 13, 13, SilverBright);
            g.Line(6, 5, 13, 12, SilverMid);
            g.Line(5, 6, 12, 13, SelectIceWhite);
            // Golden crossguard.
            g.Line(3, 7, 7, 3, Gold);
            g.Set(4, 6, LanternGlow);
            // Leather hilt & pommel.
            g.Line(2, 2, 4, 4, TimberMid);
            g.Set(2, 2, Gold);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateShieldIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(3, 8, 10, 5, SilverMid);
            g.Rect(4, 5, 8, 3, SilverMid);
            g.Rect(5, 3, 6, 2, SilverShadow);
            g.Rect(6, 2, 4, 1, SilverShadow);
            // Inner blue heraldic field & gold crest.
            g.Rect(5, 6, 6, 5, ManaBlue);
            g.Rect(6, 7, 4, 3, ManaBlueLight);
            g.Rect(7, 8, 2, 2, Gold);
            // Metallic top highlight.
            g.Rect(3, 12, 10, 1, SilverBright);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateLightningIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(7, 11, 4, 3, LanternGlow);
            g.Rect(5, 8, 6, 3, Gold);
            g.Rect(7, 6, 5, 2, Gold);
            g.Rect(6, 4, 4, 2, GoldDark);
            g.Rect(5, 2, 3, 2, GoldDark);
            g.Set(8, 12, SelectIceWhite);
            g.Set(6, 9, LanternGlow);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateDollarCoinIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            // Crisp golden '$' emblem like the reference footer!
            g.Rect(7, 2, 2, 12, GoldDark);
            g.Rect(5, 11, 6, 2, LanternGlow);
            g.Rect(4, 9, 3, 2, Gold);
            g.Rect(5, 7, 6, 2, Gold);
            g.Rect(9, 5, 3, 2, Gold);
            g.Rect(5, 3, 6, 2, GoldDark);
            g.Set(6, 12, SelectIceWhite);
            g.Set(7, 13, Gold);
            g.Set(7, 2, GoldDark);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateBackpackTabIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(18, 18);
            // Top leather handle.
            g.Rect(7, 14, 4, 2, TimberDark);
            // Main pack body.
            g.Rect(4, 3, 10, 11, TimberMid);
            g.Rect(3, 4, 12, 8, TimberMid);
            // Top flap.
            g.Rect(4, 10, 10, 4, TimberLight);
            g.Rect(5, 12, 8, 1, TravLeather);
            // Front pocket + brass buckles.
            g.Rect(5, 4, 8, 5, TimberDark);
            g.Rect(6, 5, 6, 3, TimberMid);
            g.Rect(6, 9, 2, 2, Gold);
            g.Rect(10, 9, 2, 2, Gold);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateAnvilTabIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(18, 18);
            // Anvil top horn & face.
            g.Rect(3, 10, 12, 3, SilverMid);
            g.Rect(2, 11, 4, 2, SilverHighlight);
            g.Rect(5, 12, 10, 1, SilverBright);
            // Anvil waist & base.
            g.Rect(6, 6, 6, 4, SilverShadow);
            g.Rect(4, 3, 10, 3, SilverMid);
            g.Rect(4, 3, 10, 1, SilverDark);
            // Small hammer resting diagonally across top.
            g.Line(7, 12, 12, 16, TimberMid);
            g.Rect(11, 14, 4, 2, SilverBright);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateSocialTabIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(18, 18);
            // Crisp pixel speech/trade bubble.
            g.Rect(3, 6, 12, 9, SilverBright);
            g.Rect(4, 7, 10, 7, ManaBlueLight);
            g.Rect(5, 5, 3, 2, SilverBright);
            g.Set(5, 4, SilverMid);
            // Three chat dots inside.
            g.Rect(6, 10, 2, 2, SelectIceWhite);
            g.Rect(9, 10, 2, 2, SelectIceWhite);
            g.Rect(12, 10, 1, 2, SelectIceWhite);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        // ------------------------------------------------------------------
        // 16x16 Crisp Pixel-Art Icons (Gold Coin + All 12 Coastal Items)
        // ------------------------------------------------------------------

        public static Sprite CreateGoldCoinIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            for (int y = 3; y <= 12; y++)
            {
                for (int x = 3; x <= 12; x++)
                {
                    float dx = (x - 7.5f) / 4.8f;
                    float dy = (y - 7.5f) / 4.8f;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= 1f)
                    {
                        Color32 c = Gold;
                        if (d2 > 0.62f) c = GoldDark;
                        if (x <= 7 && y >= 8 && d2 <= 0.72f) c = LanternGlow;
                        g.Set(x, y, c);
                    }
                }
            }
            g.Rect(7, 5, 2, 6, GoldDark);
            g.Set(7, 9, LanternGlow);
            g.Set(6, 10, SelectIceWhite);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateItemIcon(string itemId, List<Object> ownedResources)
        {
            switch (itemId)
            {
                case "fishing_rod": return CreateFishingRodIcon(ownedResources);
                case "coastal_bait": return CreateCoastalBaitIcon(ownedResources);
                case "sea_shell": return CreateSeaShellIcon(ownedResources);
                case "tidal_pearl": return CreateTidalPearlIcon(ownedResources);
                case "coastal_potion": return CreateCoastalPotionIcon(ownedResources);
                case "lantern_charm": return CreateLanternCharmIcon(ownedResources);
                case "anchovy":
                    return CreateFishIcon(
                        new Color32(72, 126, 146, 255), new Color32(204, 224, 219, 255),
                        new Color32(52, 77, 99, 255), new Color32(131, 199, 170, 255),
                        FishIconShape.Slender, ownedResources);
                case "sardine":
                    return CreateFishIcon(
                        new Color32(52, 139, 137, 255), new Color32(226, 232, 212, 255),
                        new Color32(52, 77, 99, 255), new Color32(240, 187, 102, 255),
                        FishIconShape.Slender, ownedResources);
                case "coastal_bream":
                    return CreateFishIcon(
                        new Color32(142, 166, 152, 255), new Color32(238, 216, 160, 255),
                        new Color32(134, 89, 68, 255), new Color32(114, 166, 79, 255),
                        FishIconShape.Bream, ownedResources);
                case "coral_snapper":
                    return CreateFishIcon(
                        new Color32(191, 91, 67, 255), new Color32(241, 211, 170, 255),
                        new Color32(116, 62, 58, 255), new Color32(240, 187, 102, 255),
                        FishIconShape.Snapper, ownedResources);
                case "lantern_bass":
                    return CreateFishIcon(
                        new Color32(52, 77, 99, 255), new Color32(131, 199, 170, 255),
                        new Color32(191, 91, 67, 255), new Color32(255, 201, 117, 255),
                        FishIconShape.Lantern, ownedResources);
                case "aether_tuna":
                    return CreateFishIcon(
                        new Color32(42, 98, 128, 255), new Color32(180, 224, 218, 255),
                        new Color32(240, 187, 102, 255), new Color32(131, 199, 170, 255),
                        FishIconShape.Tuna, ownedResources);
                default:
                    return CreateFallbackIcon(ownedResources);
            }
        }

        static Sprite CreateFishingRodIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Line(2, 2, 12, 13, TimberMid);
            g.Line(3, 2, 12, 12, TimberDark);
            g.Set(2, 2, TimberShadow);
            g.Set(3, 3, TimberLight);
            g.Set(6, 7, TimberLight);
            g.Set(9, 10, TimberLight);
            g.Rect(4, 3, 2, 2, Gold);
            g.Set(5, 4, LanternGlow);
            g.Line(12, 13, 12, 6, SelectIceWhite);
            g.Rect(11, 4, 3, 2, HpRed);
            g.Rect(11, 3, 3, 1, SelectIceWhite);
            g.Set(12, 5, LanternGlow);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        static Sprite CreateCoastalBaitIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(4, 9, 4, 2, Coral);
            g.Rect(6, 7, 4, 2, CoralLight);
            g.Rect(5, 5, 5, 2, Coral);
            g.Rect(8, 3, 3, 2, CoralDark);
            g.Set(5, 10, SelectIceWhite);
            g.Set(8, 8, SelectIceWhite);
            g.Line(8, 13, 8, 10, SilverBright);
            g.Set(9, 13, SilverShadow);
            g.Set(7, 13, SilverBright);
            g.Set(10, 11, SilverBright);
            g.Set(11, 10, SilverShadow);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        static Sprite CreateSeaShellIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            for (int y = 4; y <= 12; y++)
            {
                int halfSpan = y < 6 ? 2 : (y < 9 ? 4 : (y < 11 ? 5 : 4));
                for (int x = 8 - halfSpan; x <= 7 + halfSpan; x++)
                {
                    Color32 c = (x + y) % 2 == 0 ? new Color32(238, 216, 160, 255) : SelectIceWhite;
                    if (y >= 10) c = CoralLight;
                    if (y <= 5) c = TimberLight;
                    g.Set(x, y, c);
                }
            }
            g.Line(7, 4, 5, 11, Coral);
            g.Line(8, 4, 10, 11, Coral);
            g.Rect(6, 3, 4, 2, TimberMid);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        static Sprite CreateTidalPearlIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Set(3, 12, MintFoam);
            g.Set(12, 11, MintFoam);
            g.Set(11, 3, MidTeal);
            for (int y = 3; y <= 12; y++)
            {
                for (int x = 3; x <= 12; x++)
                {
                    float dx = (x - 7.5f) / 4.6f;
                    float dy = (y - 7.5f) / 4.6f;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= 1f)
                    {
                        Color32 c = PearlTint;
                        if (d2 < 0.55f) c = PearlWhite;
                        if (dy < -0.35f) c = MidTeal;
                        g.Set(x, y, c);
                    }
                }
            }
            g.Rect(5, 9, 2, 2, Color.white);
            g.Set(6, 11, PearlWhite);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        static Sprite CreateCoastalPotionIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(6, 12, 4, 2, TimberMid);
            g.Rect(7, 13, 2, 1, TimberLight);
            g.Rect(6, 10, 4, 2, PearlTint);
            for (int y = 2; y <= 9; y++)
            {
                for (int x = 3; x <= 12; x++)
                {
                    float dx = (x - 7.5f) / 4.5f;
                    float dy = (y - 5.5f) / 4.0f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        Color32 c = y >= 8 ? PearlTint : PotionRed;
                        if (y <= 3) c = HpRedDark;
                        g.Set(x, y, c);
                    }
                }
            }
            g.Rect(5, 6, 2, 2, PotionHighlight);
            g.Set(9, 4, LanternGlow);
            g.Set(6, 8, PearlWhite);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        static Sprite CreateLanternCharmIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(7, 13, 2, 2, Gold);
            g.Rect(5, 11, 6, 2, GoldDark);
            g.Rect(6, 12, 4, 1, Gold);
            g.Rect(5, 5, 6, 6, Gold);
            g.Rect(6, 6, 4, 4, LanternGlow);
            g.Rect(7, 7, 2, 2, SelectIceWhite);
            g.Line(5, 5, 5, 11, GoldDark);
            g.Line(10, 5, 10, 11, GoldDark);
            g.Rect(4, 3, 8, 2, TimberDark);
            g.Rect(5, 4, 6, 1, Gold);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        enum FishIconShape { Slender, Bream, Snapper, Lantern, Tuna }

        static Sprite CreateFishIcon(
            Color32 body, Color32 belly, Color32 fin, Color32 accent,
            FishIconShape shape, List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            int tailSpread = shape == FishIconShape.Tuna ? 3 : 2;
            for (int x = 2; x <= 4; x++)
            {
                int span = 1 + (4 - x);
                for (int y = 8 - span; y <= 8 + span; y++)
                {
                    if (x == 2 && Mathf.Abs(y - 8) < tailSpread - 1) continue;
                    g.Set(x, y, fin);
                }
            }

            float rx = shape == FishIconShape.Tuna ? 4.8f : shape == FishIconShape.Slender ? 4.6f : 4.2f;
            float ry = shape == FishIconShape.Slender ? 2.4f : shape == FishIconShape.Bream ? 4.0f : 3.3f;
            float cx = 9.0f;
            float cy = 8.0f;

            int dorsalY = Mathf.Clamp(Mathf.RoundToInt(cy + ry), 9, 13);
            g.Rect(7, dorsalY, 4, 2, fin);
            int ventralY = Mathf.Clamp(Mathf.RoundToInt(cy - ry) - 1, 2, 6);
            g.Rect(8, ventralY, 2, 2, fin);

            for (int y = 2; y <= 13; y++)
            {
                for (int x = 4; x <= 14; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        Color32 c = dy < -0.15f ? belly : body;
                        if (Mathf.Abs(dy - 0.15f) < 0.28f && x >= 6 && x <= 11) c = accent;
                        if (shape == FishIconShape.Snapper && x % 2 == 0 && y > cy) c = accent;
                        g.Set(x, y, c);
                    }
                }
            }

            if (shape == FishIconShape.Lantern)
            {
                g.Set(11, 12, fin);
                g.Set(12, 13, Gold);
                g.Set(13, 12, LanternGlow);
            }

            g.Set(10, 8, InkOutline);
            g.Set(12, 9, SelectIceWhite);
            g.Set(13, 9, InkOutline);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        static Sprite CreateFallbackIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(3, 3, 10, 10, SilverMid);
            g.Rect(4, 4, 8, 8, SlateNavy);
            g.Rect(6, 6, 4, 4, Gold);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        // ------------------------------------------------------------------
        // Procedural Pixel-Art Vitals Icons & Status Bars
        // ------------------------------------------------------------------

        public static Sprite CreateHeartIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(3, 9, 4, 3, HpRed);
            g.Rect(9, 9, 4, 3, HpRed);
            g.Rect(2, 7, 12, 3, HpRed);
            g.Rect(3, 5, 10, 2, HpRed);
            g.Rect(4, 4, 8, 1, HpRed);
            g.Rect(5, 3, 6, 1, HpRedDark);
            g.Rect(6, 2, 4, 1, HpRedDark);
            g.Rect(7, 1, 2, 1, HpRedDark);
            g.Rect(11, 5, 2, 2, HpRedDark);
            g.Rect(10, 4, 2, 1, HpRedDark);
            g.Rect(4, 10, 2, 1, HpRedLight);
            g.Set(3, 9, HpRedLight);
            g.Set(4, 9, SelectIceWhite);
            g.Set(10, 10, HpRedLight);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateManaIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(7, 13, 2, 1, ManaBlueLight);
            g.Rect(6, 11, 4, 2, ManaBlue);
            g.Rect(5, 9, 6, 2, ManaBlue);
            g.Rect(4, 6, 8, 3, ManaBlue);
            g.Rect(5, 4, 6, 2, ManaBlue);
            g.Rect(6, 2, 4, 2, ManaBlueDark);
            g.Rect(7, 1, 2, 1, ManaBlueDark);
            g.Rect(5, 7, 2, 3, ManaBlueLight);
            g.Set(6, 10, SelectIceWhite);
            g.Set(5, 8, SelectIceWhite);
            g.Rect(10, 6, 2, 2, ManaBlueDark);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateLevelCrestIcon(List<Object> ownedResources)
        {
            var g = new PixelGrid(16, 16);
            g.Rect(7, 2, 2, 12, Gold);
            g.Rect(2, 7, 12, 2, Gold);
            g.Rect(5, 5, 6, 6, Gold);
            g.Rect(6, 4, 4, 8, Gold);
            g.Rect(4, 6, 8, 4, Gold);
            g.Rect(8, 3, 1, 4, GoldDark);
            g.Rect(9, 7, 4, 1, GoldDark);
            g.Rect(6, 9, 1, 4, LanternGlow);
            g.Rect(3, 8, 4, 1, LanternGlow);
            g.Rect(7, 7, 2, 2, SelectIceWhite);
            g.Outline(InkOutline);
            return BuildSprite(g, 16f, Vector4.zero, ownedResources);
        }

        public static Sprite CreateVitalsBarFrameSprite(List<Object> ownedResources)
        {
            const int s = 14;
            var g = new PixelGrid(s, s);
            // Crisp 3px border at 100 PPU: 1px ink + 1px silver rim + 1px inner shadow.
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, SilverMid);
            g.Rect(1, s - 2, s - 2, 1, SilverBright);
            g.Rect(1, 1, s - 2, 1, SilverShadow);
            g.Rect(2, 2, s - 4, s - 4, SlotInnerShadow);
            g.Rect(2, 2, s - 4, s - 5, SlateNavyDeep);
            return BuildSprite(g, ThinSlicedPpu, new Vector4(3f, 3f, 3f, 3f), ownedResources);
        }

        public static Sprite CreateVitalsBarFillSprite(
            Color32 fill, Color32 highlight, Color32 shadow, List<Object> ownedResources)
        {
            const int s = 10;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, fill);
            g.Rect(0, s - 2, s, 2, highlight);
            g.Rect(0, 0, s, 2, shadow);
            return BuildSprite(g, ThinSlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        public static Sprite CreateLevelBadgeSprite(List<Object> ownedResources)
        {
            const int s = 14;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, SilverMid);
            g.Rect(1, s - 2, s - 2, 1, SilverBright);
            g.Rect(1, 1, s - 2, 1, SilverShadow);
            g.Rect(2, 2, s - 4, s - 4, SlateNavyDeep);
            return BuildSprite(g, ThinSlicedPpu, new Vector4(2f, 2f, 2f, 2f), ownedResources);
        }

        public static Sprite CreateLevelUpBannerSprite(List<Object> ownedResources)
        {
            const int s = 18;
            var g = new PixelGrid(s, s);
            g.Rect(0, 0, s, s, InkOutline);
            g.Rect(1, 1, s - 2, s - 2, Gold);
            g.Rect(1, s - 2, s - 2, 1, LanternGlow);
            g.Rect(1, 1, s - 2, 1, GoldDark);
            g.Rect(2, 2, s - 4, s - 4, InkOutline);
            g.Rect(3, 3, s - 6, s - 6, SlateNavyDeep);
            return BuildSprite(g, SlicedPpu, new Vector4(3f, 3f, 3f, 3f), ownedResources);
        }
    }
}
