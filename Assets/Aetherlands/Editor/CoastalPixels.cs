using UnityEngine;
using System;
using Rng = System.Random;

namespace Aetherlands.Coast.Editor
{
    public static class CoastalPixels
    {
        static Color32 Ink(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color c); return c; }

        static Color32 Mul(Color c, float factor)
        {
            return new Color(Mathf.Clamp01(c.r * factor), Mathf.Clamp01(c.g * factor), Mathf.Clamp01(c.b * factor), 1f);
        }

        /// <summary>
        /// Generates crisp, hand-crafted 64x64 point-filtered pixel-art tile textures
        /// matching the lush 16-bit HD-2D fantasy coastal aesthetic (seamed oak planks,
        /// terraced warm earth-stone blocks, sunlit clover grass tufts, scalloped teal shingles,
        /// warm cobblestone/sand paths, and timber-framed plaster).
        /// </summary>
        public static PixelCanvas Surface(string kind, int seed, Color timber)
        {
            var r = new Rng(seed);
            var p = new PixelCanvas(64, 64);

            if (kind == "Plain")
            {
                p.Box(0, 0, 64, 64, Color.white);
                return p;
            }

            if (kind == "Wood")
            {
                // Distinct 8px-tall pixel-art oak planks derived from recipe `timber` color
                Color32 plankDark = Mul(timber, 0.42f);
                Color32 plankShadow = Mul(timber, 0.78f);
                Color32 plankMid = Mul(timber, 1.00f);
                Color32 plankLight = Mul(timber, 1.18f);
                Color32 nailCol = Mul(timber, 0.30f);

                p.Box(0, 0, 64, 64, plankMid);
                for (int row = 0; row < 8; row++)
                {
                    int y = row * 8;
                    Color32 rowBase = row % 2 == 0 ? plankMid : Mul(timber, 0.93f);
                    p.Box(0, y, 64, 8, rowBase);
                    // Top pixel highlight & bottom dark seam
                    p.Box(0, y + 6, 64, 1, plankLight);
                    p.Box(0, y + 1, 64, 1, plankShadow);
                    p.Box(0, y, 64, 1, plankDark);

                    // Subtle horizontal pixel wood grain streaks
                    for (int g = 0; g < 6; g++)
                    {
                        int gx = r.Next(64);
                        int gy = y + 2 + r.Next(4);
                        int glen = r.Next(4, 14);
                        Color32 gc = g % 2 == 0 ? plankShadow : plankLight;
                        for (int k = 0; k < glen; k++) p.Dot((gx + k) & 63, gy, gc);
                    }

                    // Staggered vertical plank joint + 2 pixel nails
                    int jointX = ((row * 23 + r.Next(-3, 4)) % 64 + 64) % 64;
                    p.Box(jointX, y, 1, 8, plankDark);
                    p.Dot((jointX + 2) & 63, y + 2, nailCol);
                    p.Dot((jointX + 2) & 63, y + 5, nailCol);
                    p.Dot((jointX + 61) & 63, y + 2, nailCol);
                    p.Dot((jointX + 61) & 63, y + 5, nailCol);
                }
                return p;
            }

            if (kind == "Stone")
            {
                // Warm terraced fantasy earth-stone cliff & cobblestone blocks (matching reference)
                Color32 mortar = Ink("3d261d");
                Color32 dark = Ink("5d3c2d");
                Color32 mid = Ink("7e543e");
                Color32 warm = Ink("996a4d");
                Color32 light = Ink("b58462");

                p.Box(0, 0, 64, 64, mid);
                for (int row = 0; row < 4; row++)
                {
                    int y = row * 16;
                    int offset = (row % 2) * 8;
                    p.Box(0, y, 64, 2, mortar);
                    p.Box(0, y + 2, 64, 2, dark);
                    p.Box(0, y + 14, 64, 2, light);

                    for (int col = 0; col < 4; col++)
                    {
                        int x = (col * 16 + offset) & 63;
                        Color32 blockTone = (row + col) % 3 == 0 ? warm : ((row + col) % 2 == 0 ? mid : Ink("724a36"));
                        for (int dy = 3; dy < 14; dy++)
                            for (int dx = 2; dx < 15; dx++)
                                p.Dot((x + dx) & 63, y + dy, blockTone);

                        // Vertical crack seam + corner pixel highlight
                        p.Box(x, y, 2, 16, mortar);
                        p.Dot((x + 3) & 63, y + 13, light);
                        p.Dot((x + 4) & 63, y + 13, light);
                        p.Dot((x + 13) & 63, y + 4, dark);
                    }
                }
                // Crisp pixel rock dither speckles
                for (int i = 0; i < 180; i++)
                {
                    int x = r.Next(64), y = r.Next(64);
                    if (y % 16 < 2) continue;
                    p.Dot(x, y, i % 3 == 0 ? light : dark);
                }
                return p;
            }

            if (kind == "Grass")
            {
                // Sunlit lush 16-bit emerald & lime pixel-art meadow grass
                Color32 deep = Ink("3d7c38");
                Color32 mid = Ink("5ea844");
                Color32 bright = Ink("82cb4e");
                Color32 sunlit = Ink("a9df5b");

                p.Box(0, 0, 64, 64, mid);
                // Soft checkerboard/dithered patches
                for (int i = 0; i < 42; i++)
                {
                    int cx = r.Next(64), cy = r.Next(64);
                    int w = r.Next(4, 11), h = r.Next(3, 7);
                    Color32 patch = i % 3 == 0 ? bright : (i % 3 == 1 ? Ink("539a3f") : mid);
                    for (int dy = 0; dy < h; dy++)
                        for (int dx = 0; dx < w; dx++)
                            p.Dot((cx + dx) & 63, (cy + dy) & 63, patch);
                }
                // Crisp hand-drawn V-shaped pixel grass blades & tiny clover dots
                for (int i = 0; i < 55; i++)
                {
                    int x = r.Next(64), y = r.Next(64);
                    p.Dot(x, y, deep);
                    p.Dot((x + 1) & 63, y, deep);
                    p.Dot(x, (y + 1) & 63, bright);
                    p.Dot((x + 2) & 63, (y + 1) & 63, bright);
                    if (i % 3 == 0) p.Dot((x + 1) & 63, (y + 2) & 63, sunlit);
                }
                // Tiny pixel wildflowers woven into meadow
                Color32[] petals = { Ink("fff2a6"), Ink("ff9eb5"), Ink("ffffff") };
                for (int i = 0; i < 6; i++)
                {
                    int fx = r.Next(64), fy = r.Next(64);
                    Color32 fl = petals[i % petals.Length];
                    p.Dot(fx, fy, deep);
                    p.Dot(fx, (fy + 1) & 63, fl);
                    p.Dot((fx + 1) & 63, (fy + 1) & 63, fl);
                }
                return p;
            }

            if (kind == "Roof")
            {
                // Scalloped teal-turquoise pixel-art cottage shingles (matching user's reference image!)
                Color32 outline = Ink("193e45");
                Color32 shadow = Ink("246066");
                Color32 mid = Ink("368e8c");
                Color32 light = Ink("59bcb2");
                Color32 glint = Ink("88dcd0");

                p.Box(0, 0, 64, 64, mid);
                for (int row = 0; row < 8; row++)
                {
                    int y = row * 8;
                    int ox = (row % 2) * 4;
                    for (int col = 0; col < 8; col++)
                    {
                        int x = (col * 8 + ox) & 63;
                        Color32 tileTone = (row + col) % 3 == 0 ? Ink("3d9b97") : mid;
                        for (int dy = 1; dy < 7; dy++)
                            for (int dx = 1; dx < 7; dx++)
                                p.Dot((x + dx) & 63, y + dy, tileTone);

                        // Scalloped bottom outline & top pixel highlight
                        for (int dx = 0; dx < 8; dx++) p.Dot((x + dx) & 63, y, outline);
                        for (int dx = 1; dx < 7; dx++) p.Dot((x + dx) & 63, y + 1, shadow);
                        for (int dx = 1; dx < 7; dx++) p.Dot((x + dx) & 63, y + 6, light);
                        p.Dot((x + 2) & 63, y + 6, glint);
                        p.Box(x, y + 1, 1, 7, outline);
                    }
                }
                return p;
            }

            if (kind == "Sand")
            {
                // Warm golden-tan pixel cobblestone & sandy village path
                Color32 seam = Ink("9c7d52");
                Color32 shadow = Ink("be9e6c");
                Color32 baseCol = Ink("dec38e");
                Color32 hi = Ink("f3dfb2");

                p.Box(0, 0, 64, 64, baseCol);
                // Rounded pixel pavers / pebbles
                for (int row = 0; row < 4; row++)
                {
                    int y = row * 16;
                    int ox = (row % 2) * 8;
                    for (int col = 0; col < 4; col++)
                    {
                        int x = (col * 16 + ox) & 63;
                        Color32 stoneCol = (row + col) % 2 == 0 ? baseCol : Ink("d5b680");
                        for (int dy = 2; dy < 14; dy++)
                            for (int dx = 2; dx < 14; dx++)
                                p.Dot((x + dx) & 63, y + dy, stoneCol);
                        // Subtle top-left bevel & bottom-right shadow
                        for (int dx = 3; dx < 13; dx++) p.Dot((x + dx) & 63, y + 13, hi);
                        for (int dx = 3; dx < 13; dx++) p.Dot((x + dx) & 63, y + 2, shadow);
                        for (int dx = 4; dx < 12; dx++) p.Dot((x + dx) & 63, y + 1, seam);
                        for (int dy = 3; dy < 13; dy++) p.Dot((x + 1) & 63, y + dy, shadow);
                    }
                }
                for (int i = 0; i < 120; i++)
                {
                    p.Dot(r.Next(64), r.Next(64), i % 2 == 0 ? hi : shadow);
                }
                return p;
            }

            // Plaster: Cozy half-timbered cream cottage wall
            Color32 wallBase = Ink("f2dfb8");
            Color32 wallShade = Ink("d8bf90");
            Color32 wallHi = Ink("fbf0d4");
            Color32 beamDark = Ink("5a3826");
            Color32 beamMid = Ink("845538");
            p.Box(0, 0, 64, 64, wallBase);
            for (int i = 0; i < 240; i++)
            {
                int x = r.Next(64), y = r.Next(64);
                p.Dot(x, y, i % 3 == 0 ? wallHi : wallShade);
            }
            // Horizontal & vertical half-timber pixel framing
            p.Box(0, 0, 64, 3, beamDark);
            p.Box(0, 1, 64, 1, beamMid);
            p.Box(0, 31, 64, 3, beamDark);
            p.Box(0, 32, 64, 1, beamMid);
            p.Box(0, 0, 3, 64, beamDark);
            p.Box(1, 0, 1, 64, beamMid);
            p.Box(31, 0, 3, 64, beamDark);
            p.Box(32, 0, 1, 64, beamMid);
            return p;
        }

        public static PixelCanvas Traveler(int facing, int pose)
        {
            if (facing == 3)
            {
                var source = Traveler(2, pose); var mirrored = new PixelCanvas(32, 48);
                for (int y = 0; y < 48; y++) for (int x = 0; x < 32; x++) mirrored.Dot(31 - x, y, source.pixels[y * 32 + x]);
                return mirrored;
            }
            var p = new PixelCanvas(32, 48);
            var ink = Ink("343448"); var navy = Ink("344d63"); var teal = Ink("348b89"); var mint = Ink("83c7aa");
            var red = Ink("bf5b43"); var gold = Ink("f0bb66"); var hair = Ink("674543"); var skin = Ink("dd946e"); var light = Ink("ffcd95");
            var brown = Ink("865944"); var leather = Ink("b58052"); int bob = pose == 2 ? 1 : 0;
            // Silhouette coordinates are measured from the top of the common frame.
            void Span(int row, int x, int end, Color32 c) => p.Box(x, 47 - row + bob, end - x + 1, 1, c);
            void Shape(Color32 c, params int[] points)
            {
                int count = points.Length / 2;
                for (int row = 0; row < 48; row++)
                {
                    int left = 32, right = -1;
                    for (int i = 0; i < count; i++)
                    {
                        int j = (i + 1) % count, x = points[2 * i], y = points[2 * i + 1], xx = points[2 * j], yy = points[2 * j + 1];
                        if (y == yy || row < Mathf.Min(y, yy) || row >= Mathf.Max(y, yy)) continue;
                        float u = (row - y) / (float)(yy - y); float cut = Mathf.Lerp(x, xx, u); left = Mathf.Min(left, Mathf.CeilToInt(cut)); right = Mathf.Max(right, Mathf.FloorToInt(cut));
                    }
                    if (right >= left) Span(row, left, right, c);
                }
            }
            for (int leg = 0; leg < 2; leg++)
            {
                int x = (leg == 0 ? 10 : 17) + (facing == 2 && pose != 0 ? (leg == pose - 1 ? 2 : -2) : 0);
                int lift = pose == leg + 1 ? 2 : 0;
                Shape(ink, x, 32, x + 6, 33, x + 5, 42 - lift, x + 6, 44 - lift, x + 5, 46 - lift, x - 2, 46 - lift, x - 2, 43 - lift, x, 41 - lift);
                Shape(navy, x + 1, 33, x + 5, 33, x + 4, 40 - lift, x + 1, 40 - lift);
                Span(40 - lift, x, x + 4, leather); Span(42 - lift, x, x + 3, brown); Span(44 - lift, x - 1, x + 3, leather);
            }
            Shape(ink, 11, 22, 20, 21, 24, 25, 25, 32, 23, 35, 18, 34, 12, 36, 6, 35, 8, 30, 8, 25);
            Shape(navy, 11, 24, 21, 23, 23, 31, 21, 34, 13, 33, 8, 34);
            Shape(teal, 11, 22, 21, 23, 23, 28, 21, 30, 17, 29, 13, 31, 8, 32, 9, 27);
            Shape(mint, 11, 23, 15, 23, 13, 26, 9, 29);
            Shape(ink, 9, 26, 11, 28, 9, 32, 6, 32, 6, 30); Span(30, 7, 8, skin);
            Shape(ink, 21, 25, 24, 26, 25, 30, 24, 33, 21, 33, 20, 30); Span(30, 22, 24, light); Span(31, 22, 23, skin);
            Span(32, 12, 20, brown); Span(32, 15, 17, gold); Span(34, 10, 12, gold);
            Shape(ink, 9, 12, 19, 10, 24, 14, 24, 19, 22, 22, 18, 25, 12, 24, 8, 20);
            Shape(hair, 9, 14, 22, 13, 23, 18, 21, 23, 12, 23, 9, 20);
            if (facing == 1)
            {
                Shape(brown, 10, 15, 21, 14, 21, 18, 19, 20, 19, 17, 16, 21, 14, 18, 13, 21, 10, 19);
                Span(22, 13, 18, red);
            }
            else
            {
                int shift = facing == 2 ? 2 : 0;
                Shape(skin, 11 + shift, 15, 21 + shift, 14, 22 + shift, 19, 20 + shift, 22, 15 + shift, 23, 12 + shift, 20);
                Shape(light, 13 + shift, 16, 21 + shift, 15, 21 + shift, 20, 18 + shift, 22, 14 + shift, 20);
                Span(17, 14 + shift, 15 + shift, ink); if (facing == 0) Span(17, 20, 21, ink);
                Span(20, 17 + shift, 18 + shift, skin); Span(15, 12, 15, hair); Span(16, 11, 13, hair); Span(18, 10, 12, hair);
            }
            Shape(ink, 5, 14, 8, 12, 10, 8, 14, 6, 20, 6, 23, 9, 23, 12, 27, 13, 26, 15, 19, 16, 11, 15, 6, 16);
            Shape(teal, 7, 14, 10, 12, 11, 9, 15, 7, 20, 7, 22, 10, 21, 12, 25, 14, 18, 15, 12, 14);
            Shape(mint, 11, 10, 15, 7, 19, 7, 17, 9, 13, 10);
            Span(12, 10, 21, leather); Span(12, 15, 19, gold); Span(14, 7, 12, mint);
            Shape(red, 19, 11, 19, 7, 22, 4, 26, 2, 25, 5, 23, 8); Span(5, 22, 24, gold);
            // Scarf and satchel use the same shoulder and belt anchors in every direction.
            Shape(red, 10, 22, 15, 24, 21, 22, 21, 24, 17, 26, 12, 25, 8, 28, 5, 28, 8, 24);
            Span(23, 12, 15, gold);
            if (facing == 1)
            {
                Shape(ink, 13, 25, 19, 24, 22, 27, 21, 32, 12, 32, 11, 28);
                Shape(brown, 13, 26, 19, 25, 21, 27, 20, 31, 13, 31); Span(27, 13, 20, leather); Span(28, 16, 17, gold);
            }
            else
            {
                p.Line(20, 47 - 25 + bob, 12, 47 - 32 + bob, leather); Span(30, 11, 14, gold); Span(31, 10, 14, brown);
            }
            return p;
        }
    }
}
