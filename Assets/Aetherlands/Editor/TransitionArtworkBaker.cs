using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherlands.Coast.Editor
{
    /// <summary>
    /// Deterministically bakes procedural 16-bit HD-2D transition artwork (scenic coastal panorama
    /// background and glowing Aether rune spinner) into Assets/Aetherlands/UI/Resources/.
    /// </summary>
    public static class TransitionArtworkBaker
    {
        public const string ResourcesFolder = "Assets/Aetherlands/UI/Resources";
        public const string BackgroundAssetPath = ResourcesFolder + "/AetherlandsTransitionBg.png";
        public const string SpinnerAssetPath = ResourcesFolder + "/AetherlandsSpinner.png";

        private const int BackgroundWidth = 640;
        private const int BackgroundHeight = 360;
        private const int SpinnerSize = 64;
        private const int DeterministicSeed = 20261213;

        private static readonly float[,] Bayer4x4 =
        {
            { 0f / 16f,  8f / 16f,  2f / 16f, 10f / 16f },
            { 12f / 16f, 4f / 16f, 14f / 16f,  6f / 16f },
            { 3f / 16f, 11f / 16f,  1f / 16f,  9f / 16f },
            { 15f / 16f, 7f / 16f, 13f / 16f,  5f / 16f }
        };

        [MenuItem("Tools/Aetherlands/Bake Transition Artwork")]
        public static void Bake()
        {
            EnsureFolder(ResourcesFolder);

            Color32[] backgroundPixels = GenerateTransitionBackground(BackgroundWidth, BackgroundHeight, DeterministicSeed);
            WriteAndImportSprite(
                BackgroundAssetPath,
                BackgroundWidth,
                BackgroundHeight,
                backgroundPixels,
                FilterMode.Point,
                pixelsPerUnit: 100f);

            Color32[] spinnerPixels = GenerateAetherSpinner(SpinnerSize);
            WriteAndImportSprite(
                SpinnerAssetPath,
                SpinnerSize,
                SpinnerSize,
                spinnerPixels,
                FilterMode.Bilinear,
                pixelsPerUnit: 100f);

            AssetDatabase.SaveAssets();
            Debug.Log("[TransitionArtworkBaker] Baked transition artwork to " + ResourcesFolder);
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static void WriteAndImportSprite(
            string assetPath,
            int width,
            int height,
            Color32[] pixels,
            FilterMode filterMode,
            float pixelsPerUnit)
        {
            byte[] pngBytes;
            Texture2D tempTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                tempTexture.SetPixels32(pixels);
                tempTexture.Apply(false, false);
                pngBytes = tempTexture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTexture);
            }

            bool fileChanged = !File.Exists(assetPath) || !BytesEqual(File.ReadAllBytes(assetPath), pngBytes);
            if (fileChanged)
            {
                File.WriteAllBytes(assetPath, pngBytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }

            if (importer == null)
            {
                throw new InvalidOperationException("Failed to obtain TextureImporter for " + assetPath);
            }

            bool needsReimport =
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                importer.filterMode != filterMode ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.npotScale != TextureImporterNPOTScale.None ||
                importer.wrapMode != TextureWrapMode.Clamp ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit);

            if (needsReimport)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = filterMode;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        // =====================================================================
        // 1. Scenic 16-bit HD-2D Twilight Coastal Panorama (640 x 360)
        // =====================================================================

        private static Color32[] GenerateTransitionBackground(int width, int height, int seed)
        {
            Color32[] buffer = new Color32[width * height];
            const int horizonY = 156;
            const float moonX = 478f;
            const float moonY = 294f;
            const float moonRadius = 21f;

            // 1. Twilight indigo-to-teal sky with 4x4 Bayer dithering
            DrawTwilightSky(buffer, width, height, horizonY);

            // 2. Crisp starfield + 4-point sparkle stars
            DrawStarfield(buffer, width, height, horizonY, seed);

            // 3. Crescent moon with soft twilight halo
            DrawCrescentMoon(buffer, width, height, moonX, moonY, moonRadius, seed);

            // 4. Drifting moonlit pixel clouds
            DrawPixelClouds(buffer, width, height, moonX, moonY);

            // 5. Distant layered misty coastal cliffs & headlands
            DrawDistantCliffs(buffer, width, height, horizonY, seed);

            // 6. Mid-distance pine/broadleaf silhouettes + warm-lit lighthouse & village
            DrawHorizonVillageAndLighthouse(buffer, width, height, horizonY);
            DrawRidgeTrees(buffer, width, height, horizonY, seed);

            // 7. Shimmering turquoise-sapphire tidal water with moonlit ripples
            DrawTidalWater(buffer, width, height, horizonY, moonX, seed);

            // 8. Midground arched timber coastal bridge with glowing amber lanterns & water reflections
            DrawCoastalBridgeAndLanterns(buffer, width, height, horizonY);

            // 9. Rocky foreground shoreline cliffs + overhanging foliage framing left & right edges
            DrawForegroundShoreCliffs(buffer, width, height, seed);

            // 10. Luminous cyan Aether crystal formations along the shore rocks
            DrawAetherCrystals(buffer, width, height);

            // 11. Floating warm fireflies & cyan Aether motes
            DrawFirefliesAndAetherMotes(buffer, width, height, seed);

            // 12. Atmospheric dark-navy gradient over bottom 28% + subtle edge vignette for high-contrast UI
            ApplyBottomUiGradientAndVignette(buffer, width, height);

            return buffer;
        }

        private static void DrawTwilightSky(Color32[] buffer, int width, int height, int horizonY)
        {
            Color[] skyStops =
            {
                Hex(0x4A8A94), // Horizon sea-mist teal
                Hex(0x2F667C), // Low twilight teal
                Hex(0x1E4268), // Dusk cerulean
                Hex(0x14274C), // Deep twilight indigo
                Hex(0x0B132B), // Midnight indigo
                Hex(0x070B1C)  // Zenith deep night
            };

            float skySpan = height - 1 - horizonY;
            for (int y = horizonY; y < height; y++)
            {
                float t = Mathf.Clamp01((y - horizonY) / skySpan);
                float curved = Mathf.Pow(t, 0.82f);
                float scaled = curved * (skyStops.Length - 1);
                int idx = Mathf.Min((int)scaled, skyStops.Length - 2);
                float frac = scaled - idx;

                for (int x = 0; x < width; x++)
                {
                    float bayer = Bayer4x4[y & 3, x & 3];
                    // Quantize subtly with Bayer dithering for authentic 16-bit sky banding
                    float dithered = Mathf.Clamp01(frac + (bayer - 0.5f) * 0.28f);
                    float stepped = Mathf.Floor(dithered * 5f + 0.5f) / 5f;
                    Color c = Color.Lerp(skyStops[idx], skyStops[idx + 1], stepped);

                    // Subtle warm-teal glow right above the central bay horizon
                    float centerGlow = Mathf.Exp(-Mathf.Pow((x - width * 0.52f) / 220f, 2f)) * Mathf.Exp(-t * 6.5f);
                    c = Color.Lerp(c, Hex(0x63A9AE), centerGlow * 0.30f);

                    SetPixel(buffer, width, height, x, y, ToColor32(c));
                }
            }
        }

        private static void DrawStarfield(Color32[] buffer, int width, int height, int horizonY, int seed)
        {
            System.Random rng = new System.Random(seed ^ 0x13572468);
            int starCount = 135;
            for (int i = 0; i < starCount; i++)
            {
                int sx = rng.Next(4, width - 4);
                int sy = rng.Next(horizonY + 34, height - 4);
                float heightFactor = Mathf.Clamp01((sy - (horizonY + 28f)) / (height - horizonY - 32f));
                float roll = (float)rng.NextDouble();

                if (roll > 0.90f && heightFactor > 0.35f)
                {
                    // 4-point 16-bit sparkle star
                    Color core = Hex(0xF0FBFF);
                    Color arm = Hex(0x7CC7E6);
                    BlendPixel(buffer, width, height, sx, sy, core, 0.95f * heightFactor);
                    BlendPixel(buffer, width, height, sx - 1, sy, arm, 0.55f * heightFactor);
                    BlendPixel(buffer, width, height, sx + 1, sy, arm, 0.55f * heightFactor);
                    BlendPixel(buffer, width, height, sx, sy - 1, arm, 0.55f * heightFactor);
                    BlendPixel(buffer, width, height, sx, sy + 1, arm, 0.55f * heightFactor);
                    if (roll > 0.965f)
                    {
                        BlendPixel(buffer, width, height, sx - 2, sy, arm, 0.25f * heightFactor);
                        BlendPixel(buffer, width, height, sx + 2, sy, arm, 0.25f * heightFactor);
                        BlendPixel(buffer, width, height, sx, sy - 2, arm, 0.25f * heightFactor);
                        BlendPixel(buffer, width, height, sx, sy + 2, arm, 0.25f * heightFactor);
                    }
                }
                else if (roll > 0.55f)
                {
                    Color c = (i % 4 == 0) ? Hex(0xFFF3D4) : Hex(0xD2EEFF);
                    BlendPixel(buffer, width, height, sx, sy, c, (0.45f + 0.45f * heightFactor));
                }
                else
                {
                    BlendPixel(buffer, width, height, sx, sy, Hex(0x7DA8CC), 0.35f * heightFactor);
                }
            }
        }

        private static void DrawCrescentMoon(
            Color32[] buffer,
            int width,
            int height,
            float moonX,
            float moonY,
            float radius,
            int seed)
        {
            // Soft dithered halo
            int haloR = 78;
            int minX = Mathf.Max(0, Mathf.FloorToInt(moonX - haloR));
            int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(moonX + haloR));
            int minY = Mathf.Max(0, Mathf.FloorToInt(moonY - haloR));
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(moonY + haloR));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - moonX;
                    float dy = y - moonY;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > haloR)
                    {
                        continue;
                    }

                    float norm = 1f - dist / haloR;
                    float glow = norm * norm * norm;
                    float bayer = Bayer4x4[y & 3, x & 3];
                    float ditherGlow = Mathf.Clamp01(glow + (bayer - 0.5f) * 0.04f);
                    Color haloColor = Color.Lerp(Hex(0x3B7D96), Hex(0xBCEEFF), norm);
                    BlendPixel(buffer, width, height, x, y, haloColor, ditherGlow * 0.42f);
                }
            }

            // Crescent body (circle minus offset shadow circle)
            float cutX = moonX + radius * 0.44f;
            float cutY = moonY + radius * 0.22f;
            float cutR = radius * 0.90f;

            int cMinX = Mathf.Max(0, Mathf.FloorToInt(moonX - radius - 1));
            int cMaxX = Mathf.Min(width - 1, Mathf.CeilToInt(moonX + radius + 1));
            int cMinY = Mathf.Max(0, Mathf.FloorToInt(moonY - radius - 1));
            int cMaxY = Mathf.Min(height - 1, Mathf.CeilToInt(moonY + radius + 1));

            for (int y = cMinY; y <= cMaxY; y++)
            {
                for (int x = cMinX; x <= cMaxX; x++)
                {
                    float dMain = Mathf.Sqrt((x - moonX) * (x - moonX) + (y - moonY) * (y - moonY));
                    if (dMain > radius)
                    {
                        continue;
                    }

                    float dCut = Mathf.Sqrt((x - cutX) * (x - cutX) + (y - cutY) * (y - cutY));
                    if (dCut < cutR)
                    {
                        // Very faint earthshine inside dark side of moon
                        BlendPixel(buffer, width, height, x, y, Hex(0x274B6E), 0.14f);
                        continue;
                    }

                    float edgeFade = Mathf.Clamp01((dCut - cutR) / 4.5f);
                    float rimBright = Mathf.Clamp01((dMain / radius) * 0.6f + 0.4f);
                    float craterNoise = ValueNoise2D(x * 0.22f, y * 0.22f, seed ^ 0x55AA);

                    Color moonColor = Color.Lerp(Hex(0xC9E3EE), Hex(0xFAF7E8), edgeFade * 0.85f + rimBright * 0.15f);
                    if (craterNoise > 0.66f)
                    {
                        moonColor = Color.Lerp(moonColor, Hex(0xA8C8D8), 0.35f);
                    }

                    SetPixel(buffer, width, height, x, y, ToColor32(moonColor));
                }
            }
        }

        private static void DrawPixelClouds(Color32[] buffer, int width, int height, float moonX, float moonY)
        {
            // Hand-composed cloud banks leaving center upper sky clear for the floating game logo
            DrawCloudBank(buffer, width, height, 84, 290, 92, 18, moonX, moonY, 0.72f);
            DrawCloudBank(buffer, width, height, 212, 326, 74, 13, moonX, moonY, 0.50f);
            DrawCloudBank(buffer, width, height, 562, 314, 78, 16, moonX, moonY, 0.78f);
            DrawCloudBank(buffer, width, height, 134, 240, 108, 15, moonX, moonY, 0.62f);
            DrawCloudBank(buffer, width, height, 408, 256, 86, 13, moonX, moonY, 0.66f);
            DrawCloudBank(buffer, width, height, 548, 248, 98, 15, moonX, moonY, 0.72f);
            DrawCloudBank(buffer, width, height, 312, 214, 118, 11, moonX, moonY, 0.40f);
        }

        private static void DrawCloudBank(
            Color32[] buffer,
            int width,
            int height,
            int cx,
            int cy,
            int spanX,
            int spanY,
            float moonX,
            float moonY,
            float opacity)
        {
            // Compose 5 overlapping puffs with a flattened atmospheric base
            float[] puffOffsetsX = { -0.34f, -0.16f, 0.02f, 0.20f, 0.36f };
            float[] puffOffsetsY = { -0.08f, 0.18f, 0.28f, 0.14f, -0.06f };
            float[] puffScale = { 0.56f, 0.76f, 0.92f, 0.72f, 0.52f };

            int minX = Mathf.Max(0, cx - spanX);
            int maxX = Mathf.Min(width - 1, cx + spanX);
            int minY = Mathf.Max(0, cy - spanY);
            int maxY = Mathf.Min(height - 1, cy + spanY * 2);

            Color shadowCol = Hex(0x16294B);
            Color midCol = Hex(0x28496E);
            Color rimCol = Hex(0x88C6D6);

            for (int y = minY; y <= maxY; y++)
            {
                if (y < cy - spanY * 0.38f)
                {
                    continue;
                }

                for (int x = minX; x <= maxX; x++)
                {
                    float bestField = 0f;
                    for (int p = 0; p < puffOffsetsX.Length; p++)
                    {
                        float px = cx + puffOffsetsX[p] * spanX;
                        float py = cy + puffOffsetsY[p] * spanY;
                        float rx = spanX * 0.34f * puffScale[p];
                        float ry = spanY * 0.95f * puffScale[p];
                        float dx = (x - px) / rx;
                        float dy = (y - py) / ry;
                        float field = 1f - (dx * dx + dy * dy);
                        if (field > bestField)
                        {
                            bestField = field;
                        }
                    }

                    if (bestField <= 0.02f)
                    {
                        continue;
                    }

                    // Flatten cloud underside slightly
                    float baseFade = Mathf.Clamp01((y - (cy - spanY * 0.38f)) / (spanY * 0.45f));
                    float density = Mathf.Clamp01(bestField * 1.4f) * baseFade;
                    float bayer = Bayer4x4[y & 3, x & 3];
                    if (density < bayer * 0.35f)
                    {
                        continue;
                    }

                    // Lighting relative to moon direction
                    float toMoonX = moonX - x;
                    float toMoonY = moonY - y;
                    float moonDist = Mathf.Sqrt(toMoonX * toMoonX + toMoonY * toMoonY) + 1f;
                    float moonProximity = Mathf.Clamp01(1f - moonDist / 290f);
                    float topRim = Mathf.Clamp01((y - cy) / (float)Mathf.Max(1, spanY));

                    Color col = Color.Lerp(shadowCol, midCol, Mathf.Clamp01(topRim * 0.8f + 0.25f));
                    float highlight = Mathf.Clamp01((1f - bestField * 0.9f) * (0.4f + moonProximity * 0.9f) * Mathf.Clamp01(topRim + 0.3f));
                    if (highlight > 0.36f + bayer * 0.22f)
                    {
                        col = Color.Lerp(col, rimCol, 0.55f + moonProximity * 0.35f);
                    }

                    BlendPixel(buffer, width, height, x, y, col, opacity * Mathf.Clamp01(density * 1.15f));
                }
            }
        }

        private static void DrawDistantCliffs(Color32[] buffer, int width, int height, int horizonY, int seed)
        {
            // Far misty mountain/headland range
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)width;
                // Higher on left and right edges, dipping into open coastal bay near center
                float bayDip = 1f - 0.72f * Mathf.Exp(-Mathf.Pow((nx - 0.47f) / 0.26f, 2f));
                float n1 = ValueNoise1D(x * 0.015f, seed ^ 0x101);
                float n2 = ValueNoise1D(x * 0.048f, seed ^ 0x202);
                int ridgeH = Mathf.RoundToInt((16f + n1 * 48f + n2 * 14f) * bayDip);
                // Stepped cliff quantization
                ridgeH = (ridgeH / 3) * 3;
                int topY = horizonY + ridgeH;

                for (int y = horizonY; y <= topY && y < height; y++)
                {
                    float t = (y - horizonY) / (float)Mathf.Max(1, ridgeH);
                    Color baseCol = Color.Lerp(Hex(0x28566D), Hex(0x142A48), Mathf.Pow(t, 0.65f));
                    // Subtle vertical rock strata
                    if (((x + (y / 6)) % 11) == 0 && t > 0.25f)
                    {
                        baseCol = Color.Lerp(baseCol, Hex(0x0E1F38), 0.35f);
                    }
                    if (y == topY && nx > 0.42f)
                    {
                        baseCol = Color.Lerp(baseCol, Hex(0x52889E), 0.35f);
                    }

                    SetPixel(buffer, width, height, x, y, ToColor32(baseCol));
                }
            }

            // Mid-distance coastal cliffs flanking the bay
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)width;
                float leftHeadland = Mathf.Clamp01(1f - (nx - 0.06f) / 0.32f);
                float rightHeadland = Mathf.Clamp01((nx - 0.56f) / 0.30f);
                float mask = Mathf.Max(leftHeadland * leftHeadland, rightHeadland * rightHeadland);
                if (mask <= 0.02f)
                {
                    continue;
                }

                float n1 = ValueNoise1D(x * 0.028f, seed ^ 0x303);
                float n2 = ValueNoise1D(x * 0.085f, seed ^ 0x404);
                int h = Mathf.RoundToInt((8f + n1 * 28f + n2 * 8f) * mask);
                h = (h / 2) * 2;
                int topY = horizonY + h;

                for (int y = horizonY; y <= topY && y < height; y++)
                {
                    float t = (y - horizonY) / (float)Mathf.Max(1, h);
                    Color c = Color.Lerp(Hex(0x16314C), Hex(0x0D1D36), Mathf.Pow(t, 0.6f));
                    if (y >= topY - 1)
                    {
                        c = Color.Lerp(c, Hex(0x2B5770), 0.45f);
                    }

                    SetPixel(buffer, width, height, x, y, ToColor32(c));
                }
            }
        }

        private static void DrawHorizonVillageAndLighthouse(Color32[] buffer, int width, int height, int horizonY)
        {
            // Warm-lit coastal lighthouse perched on the right-mid headland
            int lhBaseX = 438;
            int lhBaseY = horizonY + 10;
            int lhHeight = 36;

            // Lighthouse cliff plinth
            FillRect(buffer, width, height, lhBaseX - 8, horizonY, 24, 12, Hex(0x0D1C34));

            // Tapered stone tower
            for (int dy = 0; dy < lhHeight; dy++)
            {
                int halfW = dy < 14 ? 5 : (dy < 28 ? 4 : 3);
                int y = lhBaseY + dy;
                for (int dx = -halfW; dx <= halfW; dx++)
                {
                    Color col = (dx >= halfW - 1) ? Hex(0x3B5E78) : ((dy / 5) % 2 == 0 ? Hex(0x182D47) : Hex(0x223E5C));
                    SetPixel(buffer, width, height, lhBaseX + dx, y, ToColor32(col));
                }
            }

            // Lantern gallery & domed cap
            FillRect(buffer, width, height, lhBaseX - 5, lhBaseY + lhHeight, 11, 2, Hex(0x122238));
            FillRect(buffer, width, height, lhBaseX - 3, lhBaseY + lhHeight + 2, 7, 5, Hex(0xFFE9A3));
            FillRect(buffer, width, height, lhBaseX - 4, lhBaseY + lhHeight + 7, 9, 2, Hex(0x101E33));
            FillRect(buffer, width, height, lhBaseX - 2, lhBaseY + lhHeight + 9, 5, 2, Hex(0x101E33));
            SetPixel(buffer, width, height, lhBaseX, lhBaseY + lhHeight + 11, ToColor32(Hex(0x101E33)));

            // Warm beacon halo + subtle diagonal twilight searchlight beams
            float beaconX = lhBaseX;
            float beaconY = lhBaseY + lhHeight + 4f;
            AddRadialGlow(buffer, width, height, beaconX, beaconY, 26f, Hex(0xFFD275), 0.55f);
            AddRadialGlow(buffer, width, height, beaconX, beaconY, 9f, Hex(0xFFF6CC), 0.85f);

            // Subtle left-sweeping light beam
            for (int step = 6; step < 92; step++)
            {
                float bx = beaconX - step;
                float by = beaconY + step * 0.14f;
                float spread = 2.0f + step * 0.13f;
                float fade = Mathf.Pow(1f - step / 92f, 1.5f) * 0.16f;
                int y0 = Mathf.FloorToInt(by - spread);
                int y1 = Mathf.CeilToInt(by + spread);
                for (int y = y0; y <= y1; y++)
                {
                    float wy = 1f - Mathf.Abs(y - by) / spread;
                    if (wy > 0f)
                    {
                        BlendPixel(buffer, width, height, Mathf.RoundToInt(bx), y, Hex(0xFFE7A8), fade * wy);
                    }
                }
            }

            // Cozy coastal village cottage silhouettes along the right headland
            int[] houseX = { 458, 474, 492, 512, 530 };
            int[] houseW = { 13, 15, 16, 14, 15 };
            int[] houseH = { 9, 11, 10, 12, 9 };
            int[] houseY = { horizonY + 12, horizonY + 14, horizonY + 15, horizonY + 17, horizonY + 16 };

            for (int i = 0; i < houseX.Length; i++)
            {
                int x0 = houseX[i];
                int y0 = houseY[i];
                int w = houseW[i];
                int h = houseH[i];

                // Cottage silhouette body
                FillRect(buffer, width, height, x0, y0, w, h, Hex(0x101E34));
                // Pitched roof
                int roofH = 5;
                for (int ry = 0; ry < roofH; ry++)
                {
                    int inset = ry;
                    FillRect(buffer, width, height, x0 - 1 + inset, y0 + h + ry, w + 2 - inset * 2, 1, Hex(0x1A2E47));
                }

                // Warm lit pixel windows
                int winY = y0 + 3;
                FillRect(buffer, width, height, x0 + 3, winY, 2, 3, Hex(0xFFCA66));
                AddRadialGlow(buffer, width, height, x0 + 3.5f, winY + 1f, 7f, Hex(0xFFA940), 0.25f);
                if (w >= 14)
                {
                    FillRect(buffer, width, height, x0 + w - 5, winY, 2, 3, Hex(0xFFE296));
                    AddRadialGlow(buffer, width, height, x0 + w - 4.5f, winY + 1f, 6f, Hex(0xFFB347), 0.22f);
                }
            }
        }

        private static void DrawRidgeTrees(Color32[] buffer, int width, int height, int horizonY, int seed)
        {
            System.Random rng = new System.Random(seed ^ 0x77112233);
            Color pineCol = Hex(0x0B192E);
            Color pineRim = Hex(0x1D3F59);

            // Left headland pine & broadleaf silhouettes
            for (int x = 8; x < 205; x += 9)
            {
                int jitter = rng.Next(-3, 4);
                int tx = x + jitter;
                float nx = tx / (float)width;
                float mask = Mathf.Clamp01(1f - (nx - 0.04f) / 0.30f);
                if (mask < 0.15f)
                {
                    continue;
                }

                int baseY = horizonY + Mathf.RoundToInt(10f + 22f * mask * mask);
                int treeH = rng.Next(10, 21);
                if (rng.NextDouble() < 0.65)
                {
                    DrawPineSilhouette(buffer, width, height, tx, baseY, treeH, pineCol, pineRim);
                }
                else
                {
                    DrawBroadleafSilhouette(buffer, width, height, tx, baseY, treeH / 2 + 2, pineCol, pineRim);
                }
            }

            // Right headland trees behind the village
            for (int x = 548; x < width - 6; x += 10)
            {
                int tx = x + rng.Next(-3, 4);
                int baseY = horizonY + rng.Next(16, 26);
                int treeH = rng.Next(11, 22);
                DrawPineSilhouette(buffer, width, height, tx, baseY, treeH, pineCol, pineRim);
            }
        }

        private static void DrawTidalWater(Color32[] buffer, int width, int height, int horizonY, float moonX, int seed)
        {
            Color horizonWater = Hex(0x163959);
            Color midTurquoise = Hex(0x1B5E73);
            Color deepForeground = Hex(0x0A1B33);
            Color moonSilver = Hex(0xC9F1FA);
            Color moonCyan = Hex(0x63C9D9);

            for (int y = 0; y < horizonY; y++)
            {
                // depth = 0 at horizon, 1 at bottom of frame
                float depth = (horizonY - 1 - y) / (float)Mathf.Max(1, horizonY - 1);
                Color baseCol = depth < 0.38f
                    ? Color.Lerp(horizonWater, midTurquoise, depth / 0.38f)
                    : Color.Lerp(midTurquoise, deepForeground, (depth - 0.38f) / 0.62f);

                // Wave frequency scales with perspective depth
                float perspectiveScale = 0.03f + (1f - depth) * 0.14f;
                int rowBand = y / (depth > 0.55f ? 2 : 1);

                for (int x = 0; x < width; x++)
                {
                    float bayer = Bayer4x4[y & 3, x & 3];
                    float wave = ValueNoise2D(x * perspectiveScale, rowBand * 0.45f, seed ^ 0x6060);
                    Color c = baseCol;

                    // Subtle horizontal pixel ripple bands
                    if (wave > 0.60f + (bayer - 0.5f) * 0.16f)
                    {
                        c = Color.Lerp(c, Hex(0x2B7E91), 0.34f * (1f - depth * 0.55f));
                    }
                    else if (wave < 0.34f)
                    {
                        c = Color.Lerp(c, Hex(0x081529), 0.28f);
                    }

                    // Moonlit horizontal specular reflection column
                    float halfColWidth = 10f + depth * 54f;
                    float dxMoon = Mathf.Abs(x - moonX);
                    if (dxMoon < halfColWidth)
                    {
                        float colProfile = 1f - dxMoon / halfColWidth;
                        float rippleMask = Mathf.Sin(y * (0.85f - depth * 0.35f) + ValueNoise1D(x * 0.08f, seed) * 5f);
                        float shimmerThreshold = 0.28f - colProfile * 0.55f;
                        if (rippleMask > shimmerThreshold)
                        {
                            float specStrength = colProfile * colProfile * (1f - depth * 0.45f);
                            Color specCol = (colProfile > 0.68f && rippleMask > 0.55f) ? moonSilver : moonCyan;
                            c = Color.Lerp(c, specCol, Mathf.Clamp01(specStrength * 0.85f));
                        }
                    }

                    // Subtle warm reflection from the distant village/lighthouse on the water near horizon
                    if (x > 430 && x < 542 && depth < 0.28f)
                    {
                        float vWave = ValueNoise2D(x * 0.22f, y * 0.8f, seed ^ 0x7171);
                        if (vWave > 0.66f)
                        {
                            float vFade = 1f - depth / 0.28f;
                            c = Color.Lerp(c, Hex(0xFFBE63), 0.30f * vFade);
                        }
                    }

                    SetPixel(buffer, width, height, x, y, ToColor32(c));
                }
            }

            // Crisp horizon shimmer line
            for (int x = 140; x < 520; x++)
            {
                float fade = 1f - Mathf.Abs(x - 330f) / 190f;
                BlendPixel(buffer, width, height, x, horizonY - 1, Hex(0x6EBBC4), 0.28f * Mathf.Clamp01(fade));
            }
        }

        private static void DrawCoastalBridgeAndLanterns(Color32[] buffer, int width, int height, int horizonY)
        {
            const int bridgeStartX = 96;
            const int bridgeEndX = 544;
            const float bridgeCenterX = 320f;
            const float halfSpan = 224f;
            const int baseDeckY = 122;
            const float archRise = 18f;

            Color outline = Hex(0x181524);
            Color woodDark = Hex(0x362426);
            Color woodMid = Hex(0x573B33);
            Color woodLight = Hex(0x825A45);
            Color ropeCol = Hex(0x9C7858);

            // 1. Timber support piers & pilings descending into tidal water
            int[] pierXs = { 148, 212, 276, 364, 428, 492 };
            for (int i = 0; i < pierXs.Length; i++)
            {
                int px = pierXs[i];
                int deckY = GetBridgeDeckY(px, bridgeCenterX, halfSpan, baseDeckY, archRise);
                int waterLineY = 104 - (Mathf.Abs(px - 320) / 36);

                // Twin pilings with cross-brace
                FillRect(buffer, width, height, px - 4, waterLineY, 3, deckY - waterLineY, woodDark);
                FillRect(buffer, width, height, px - 3, waterLineY, 1, deckY - waterLineY, woodMid);
                FillRect(buffer, width, height, px + 2, waterLineY, 3, deckY - waterLineY, woodDark);
                FillRect(buffer, width, height, px + 3, waterLineY, 1, deckY - waterLineY, woodMid);

                // Dark shadow reflection + pale shoreline foam at pier base
                for (int ry = waterLineY - 1; ry >= waterLineY - 14 && ry >= 0; ry--)
                {
                    float rf = 1f - (waterLineY - ry) / 14f;
                    BlendPixel(buffer, width, height, px - 3, ry, Hex(0x091324), 0.55f * rf);
                    BlendPixel(buffer, width, height, px + 3, ry, Hex(0x091324), 0.55f * rf);
                }

                for (int fx = px - 7; fx <= px + 7; fx++)
                {
                    float fFade = 1f - Mathf.Abs(fx - px) / 8f;
                    BlendPixel(buffer, width, height, fx, waterLineY, Hex(0x6CD9D9), 0.50f * fFade);
                    BlendPixel(buffer, width, height, fx, waterLineY - 1, Hex(0x3D9AA8), 0.30f * fFade);
                }
            }

            // 2. Arched timber deck, underside arch ribs, and plank rhythm
            for (int x = bridgeStartX; x <= bridgeEndX; x++)
            {
                int deckY = GetBridgeDeckY(x, bridgeCenterX, halfSpan, baseDeckY, archRise);

                // Underside arch rib
                SetPixel(buffer, width, height, x, deckY - 5, ToColor32(outline));
                SetPixel(buffer, width, height, x, deckY - 4, ToColor32(woodDark));
                SetPixel(buffer, width, height, x, deckY - 3, ToColor32(woodDark));

                // Main timber beam & plank end cuts
                bool plankSeam = (x % 7 == 0);
                SetPixel(buffer, width, height, x, deckY - 2, ToColor32(plankSeam ? woodDark : woodMid));
                SetPixel(buffer, width, height, x, deckY - 1, ToColor32(plankSeam ? woodDark : woodMid));
                SetPixel(buffer, width, height, x, deckY, ToColor32(plankSeam ? woodMid : woodLight));
                SetPixel(buffer, width, height, x, deckY + 1, ToColor32(outline));
            }

            // 3. Railing posts & sagging rope spans between posts
            int postStep = 32;
            for (int x = bridgeStartX + 20; x <= bridgeEndX - 20; x += postStep)
            {
                int deckY = GetBridgeDeckY(x, bridgeCenterX, halfSpan, baseDeckY, archRise);
                FillRect(buffer, width, height, x - 1, deckY + 1, 3, 10, outline);
                FillRect(buffer, width, height, x, deckY + 1, 1, 9, woodMid);
                SetPixel(buffer, width, height, x, deckY + 10, ToColor32(woodLight));

                // Rope sag to next post
                int nextX = x + postStep;
                if (nextX <= bridgeEndX - 20)
                {
                    int nextDeckY = GetBridgeDeckY(nextX, bridgeCenterX, halfSpan, baseDeckY, archRise);
                    for (int rx = x + 1; rx < nextX; rx++)
                    {
                        float t = (rx - x) / (float)postStep;
                        float sag = Mathf.Sin(t * Mathf.PI) * 2.6f;
                        int ry = Mathf.RoundToInt(Mathf.Lerp(deckY + 8, nextDeckY + 8, t) - sag);
                        SetPixel(buffer, width, height, rx, ry, ToColor32(ropeCol));
                        SetPixel(buffer, width, height, rx, ry - 1, ToColor32(outline));
                    }
                }
            }

            // 4. Warm glowing amber lanterns on the 6 main bridge piers + shimmering reflections
            for (int i = 0; i < pierXs.Length; i++)
            {
                int lx = pierXs[i];
                int deckY = GetBridgeDeckY(lx, bridgeCenterX, halfSpan, baseDeckY, archRise);
                int postTopY = deckY + 18;

                // Tall lantern post & iron arm
                FillRect(buffer, width, height, lx - 1, deckY + 1, 2, 18, outline);
                FillRect(buffer, width, height, lx, deckY + 1, 1, 17, woodLight);
                FillRect(buffer, width, height, lx, postTopY, 4, 1, outline);

                // Hanging amber lantern housing
                int lampX = lx + 3;
                int lampY = postTopY - 3;
                FillRect(buffer, width, height, lampX - 1, lampY - 1, 3, 4, Hex(0x221A26));
                FillRect(buffer, width, height, lampX - 1, lampY, 3, 2, Hex(0xFFB74A));
                SetPixel(buffer, width, height, lampX, lampY + 1, ToColor32(Hex(0xFFF5C2)));

                // Soft warm amber glow halo
                AddRadialGlow(buffer, width, height, lampX, lampY + 0.5f, 24f, Hex(0xFF9E3D), 0.38f);
                AddRadialGlow(buffer, width, height, lampX, lampY + 0.5f, 10f, Hex(0xFFE394), 0.55f);

                // Warm shimmering reflection column in the tidal water below
                int waterTop = Mathf.Min(horizonY - 2, deckY - 12);
                int waterBottom = Mathf.Max(28, waterTop - 52);
                for (int ry = waterTop; ry >= waterBottom; ry--)
                {
                    float rt = (waterTop - ry) / (float)Mathf.Max(1, waterTop - waterBottom);
                    float waveWobble = Mathf.Sin(ry * 0.72f + i * 1.9f) * (1.2f + rt * 3.5f);
                    float halfW = 2.0f + rt * 5.0f;
                    if (Mathf.Sin(ry * 1.15f + i * 2.3f) < -0.15f)
                    {
                        continue;
                    }

                    int rxCenter = Mathf.RoundToInt(lampX + waveWobble);
                    int hw = Mathf.CeilToInt(halfW);
                    for (int dx = -hw; dx <= hw; dx++)
                    {
                        float wx = 1f - Mathf.Abs(dx) / (halfW + 0.5f);
                        if (wx <= 0f)
                        {
                            continue;
                        }

                        Color reflCol = (wx > 0.6f && rt < 0.45f) ? Hex(0xFFE49C) : Hex(0xE88B38);
                        BlendPixel(buffer, width, height, rxCenter + dx, ry, reflCol, wx * (1f - rt) * 0.52f);
                    }
                }
            }
        }

        private static int GetBridgeDeckY(int x, float centerX, float halfSpan, int baseDeckY, float archRise)
        {
            float norm = Mathf.Clamp((x - centerX) / halfSpan, -1f, 1f);
            float arch = 1f - norm * norm;
            return baseDeckY + Mathf.RoundToInt(arch * archRise);
        }

        private static void DrawForegroundShoreCliffs(Color32[] buffer, int width, int height, int seed)
        {
            Color rockOutline = Hex(0x0B1120);
            Color rockDark = Hex(0x141F36);
            Color rockMid = Hex(0x243654);
            Color rockLight = Hex(0x436785);
            Color grassDark = Hex(0x123338);
            Color grassMid = Hex(0x1E5452);
            Color grassRim = Hex(0x428C7E);

            // Left rocky cliff & grassy landing (x = 0..176)
            for (int x = 0; x < 176; x++)
            {
                float t = x / 176f;
                float n = ValueNoise1D(x * 0.06f, seed ^ 0x901);
                float cliffProfile = Mathf.Pow(1f - t, 1.35f);
                int topY = Mathf.RoundToInt(54f + cliffProfile * 114f + n * 16f);
                // Flatten slightly around bridge landing (x = 85..135)
                if (x > 80 && x < 140)
                {
                    topY = Mathf.Min(topY, 125 + Mathf.RoundToInt(n * 6f));
                }

                // Stepped ledge quantization
                topY = (topY / 4) * 4;
                int shoreY = Mathf.RoundToInt(30f + t * 52f + ValueNoise1D(x * 0.09f, seed ^ 0x902) * 8f);
                if (topY <= shoreY)
                {
                    continue;
                }

                for (int y = shoreY; y <= topY && y < height; y++)
                {
                    int distFromTop = topY - y;
                    Color c;
                    if (distFromTop <= 5)
                    {
                        c = (distFromTop == 0) ? grassRim : (distFromTop <= 2 ? grassMid : grassDark);
                    }
                    else
                    {
                        float strata = ValueNoise2D(x * 0.09f, y * 0.16f, seed ^ 0x903);
                        bool verticalCrack = ((x + (y / 9) * 3) % 17 == 0);
                        c = verticalCrack ? rockOutline : (strata > 0.62f ? rockMid : rockDark);
                        if (distFromTop == 6 || (strata > 0.78f && x > 60))
                        {
                            c = Color.Lerp(c, rockLight, 0.55f);
                        }
                    }

                    SetPixel(buffer, width, height, x, y, ToColor32(c));
                }

                // Water foam at cliff shoreline
                BlendPixel(buffer, width, height, x, shoreY - 1, Hex(0x5BCFD4), 0.42f);
                BlendPixel(buffer, width, height, x, shoreY - 2, Hex(0x2D7E8F), 0.25f);
            }

            // Right rocky cliff & grassy landing (x = 464..639)
            for (int x = 464; x < width; x++)
            {
                float t = (width - 1 - x) / 176f;
                float n = ValueNoise1D(x * 0.06f, seed ^ 0x911);
                float cliffProfile = Mathf.Pow(1f - t, 1.35f);
                int topY = Mathf.RoundToInt(52f + cliffProfile * 116f + n * 16f);
                if (x > 500 && x < 560)
                {
                    topY = Mathf.Min(topY, 125 + Mathf.RoundToInt(n * 6f));
                }

                topY = (topY / 4) * 4;
                int shoreY = Mathf.RoundToInt(28f + t * 54f + ValueNoise1D(x * 0.09f, seed ^ 0x912) * 8f);
                if (topY <= shoreY)
                {
                    continue;
                }

                for (int y = shoreY; y <= topY && y < height; y++)
                {
                    int distFromTop = topY - y;
                    Color c;
                    if (distFromTop <= 5)
                    {
                        c = (distFromTop == 0) ? grassRim : (distFromTop <= 2 ? grassMid : grassDark);
                    }
                    else
                    {
                        float strata = ValueNoise2D(x * 0.09f, y * 0.16f, seed ^ 0x913);
                        bool verticalCrack = ((x + (y / 9) * 3) % 17 == 0);
                        c = verticalCrack ? rockOutline : (strata > 0.58f ? rockMid : rockDark);
                        if (distFromTop == 6 || (strata > 0.74f && x < 580))
                        {
                            c = Color.Lerp(c, rockLight, 0.65f);
                        }
                    }

                    SetPixel(buffer, width, height, x, y, ToColor32(c));
                }

                BlendPixel(buffer, width, height, x, shoreY - 1, Hex(0x5BCFD4), 0.42f);
                BlendPixel(buffer, width, height, x, shoreY - 2, Hex(0x2D7E8F), 0.25f);
            }

            // Framing coastal pine/broadleaf trees on extreme left & right cliff edges
            Color fgTreeDark = Hex(0x091424);
            Color fgTreeRim = Hex(0x1D4858);
            DrawPineSilhouette(buffer, width, height, 18, 152, 54, fgTreeDark, fgTreeRim);
            DrawPineSilhouette(buffer, width, height, 44, 140, 42, fgTreeDark, fgTreeRim);
            DrawBroadleafSilhouette(buffer, width, height, 72, 132, 18, fgTreeDark, fgTreeRim);

            DrawPineSilhouette(buffer, width, height, 622, 154, 56, fgTreeDark, fgTreeRim);
            DrawPineSilhouette(buffer, width, height, 594, 142, 44, fgTreeDark, fgTreeRim);
            DrawBroadleafSilhouette(buffer, width, height, 564, 130, 17, fgTreeDark, fgTreeRim);
        }

        private static void DrawAetherCrystals(Color32[] buffer, int width, int height)
        {
            // Left shore Aether crystal clusters
            DrawCrystalCluster(buffer, width, height, 62, 92, 1.0f);
            DrawCrystalCluster(buffer, width, height, 118, 82, 0.78f);

            // Right shore Aether crystal clusters
            DrawCrystalCluster(buffer, width, height, 524, 82, 0.82f);
            DrawCrystalCluster(buffer, width, height, 578, 94, 1.05f);
        }

        private static void DrawCrystalCluster(Color32[] buffer, int width, int height, int cx, int cy, float scale)
        {
            // Ambient cyan crystal glow illuminating nearby shore rock
            AddRadialGlow(buffer, width, height, cx, cy + 8f * scale, 28f * scale, Hex(0x32DCE8), 0.34f);

            // Three faceted crystal shards angled outward
            DrawCrystalShard(buffer, width, height, cx - Mathf.RoundToInt(7 * scale), cy, -0.34f, Mathf.RoundToInt(14 * scale), Mathf.RoundToInt(4 * scale));
            DrawCrystalShard(buffer, width, height, cx + Mathf.RoundToInt(6 * scale), cy, 0.30f, Mathf.RoundToInt(13 * scale), Mathf.RoundToInt(4 * scale));
            DrawCrystalShard(buffer, width, height, cx, cy, 0.04f, Mathf.RoundToInt(21 * scale), Mathf.RoundToInt(5 * scale));

            AddRadialGlow(buffer, width, height, cx, cy + 10f * scale, 11f * scale, Hex(0xB8FFFF), 0.45f);
        }

        private static void DrawCrystalShard(
            Color32[] buffer,
            int width,
            int height,
            int baseX,
            int baseY,
            float tilt,
            int shardHeight,
            int halfWidth)
        {
            Color outline = Hex(0x10283D);
            Color deepCyan = Hex(0x197C99);
            Color brightCyan = Hex(0x4FE3E8);
            Color coreWhite = Hex(0xDEFFFF);

            for (int dy = 0; dy <= shardHeight; dy++)
            {
                float t = dy / (float)Mathf.Max(1, shardHeight);
                float tipTaper = t < 0.70f ? 1f : (1f - (t - 0.70f) / 0.30f);
                int hw = Mathf.Max(0, Mathf.RoundToInt(halfWidth * tipTaper));
                int rowX = baseX + Mathf.RoundToInt(dy * tilt);
                int y = baseY + dy;

                for (int dx = -hw - 1; dx <= hw + 1; dx++)
                {
                    int px = rowX + dx;
                    if (dx == -hw - 1 || dx == hw + 1 || dy == shardHeight)
                    {
                        SetPixel(buffer, width, height, px, y, ToColor32(outline));
                        continue;
                    }

                    Color c;
                    if (dx < 0)
                    {
                        c = Color.Lerp(deepCyan, brightCyan, t * 0.75f + 0.25f);
                    }
                    else if (dx == 0 && t > 0.22f)
                    {
                        c = coreWhite;
                    }
                    else
                    {
                        c = Color.Lerp(brightCyan, coreWhite, t * 0.55f);
                    }

                    SetPixel(buffer, width, height, px, y, ToColor32(c));
                }
            }
        }

        private static void DrawFirefliesAndAetherMotes(Color32[] buffer, int width, int height, int seed)
        {
            System.Random rng = new System.Random(seed ^ 0x42424242);
            int moteCount = 34;
            for (int i = 0; i < moteCount; i++)
            {
                int mx = rng.Next(18, width - 18);
                int my = rng.Next(78, 224);
                bool isCyanMote = (i % 2 == 0);
                Color core = isCyanMote ? Hex(0xD8FFFF) : Hex(0xFFF6C2);
                Color halo = isCyanMote ? Hex(0x4CE3EB) : Hex(0xFFB94E);

                AddRadialGlow(buffer, width, height, mx, my, 6.5f, halo, 0.38f);
                BlendPixel(buffer, width, height, mx, my, core, 0.95f);
                if (i % 5 == 0)
                {
                    BlendPixel(buffer, width, height, mx + 1, my, core, 0.65f);
                }
            }
        }

        private static void ApplyBottomUiGradientAndVignette(Color32[] buffer, int width, int height)
        {
            Color deepNavy = Hex(0x060A16);
            int bottomBand = Mathf.RoundToInt(height * 0.29f); // ~104 px (bottom 28%+)

            for (int y = 0; y < height; y++)
            {
                float bottomBlend = 0f;
                if (y < bottomBand)
                {
                    float t = 1f - y / (float)bottomBand;
                    bottomBlend = t * t * 0.84f;
                }

                // Very gentle top-edge darkening for framing
                float topBlend = 0f;
                if (y > height - 48)
                {
                    float tt = (y - (height - 48)) / 48f;
                    topBlend = tt * tt * 0.24f;
                }

                for (int x = 0; x < width; x++)
                {
                    float nx = (x - width * 0.5f) / (width * 0.5f);
                    float ny = (y - height * 0.5f) / (height * 0.5f);
                    float radial = Mathf.Clamp01((nx * nx * 0.65f + ny * ny * 0.45f) - 0.38f);
                    float vignette = radial * 0.24f;

                    float totalDarken = Mathf.Clamp01(Mathf.Max(bottomBlend, topBlend) + vignette * (1f - bottomBlend * 0.5f));
                    if (totalDarken <= 0.001f)
                    {
                        continue;
                    }

                    int idx = x + y * width;
                    Color existing = FromColor32(buffer[idx]);
                    Color blended = Color.Lerp(existing, deepNavy, totalDarken);
                    blended.a = 1f;
                    buffer[idx] = ToColor32(blended);
                }
            }
        }

        private static void DrawPineSilhouette(
            Color32[] buffer,
            int width,
            int height,
            int cx,
            int baseY,
            int treeH,
            Color darkCol,
            Color rimCol)
        {
            int tiers = Mathf.Max(3, treeH / 8);
            for (int dy = 0; dy < treeH; dy++)
            {
                float t = dy / (float)Mathf.Max(1, treeH);
                float tierWave = ((dy % Mathf.Max(3, treeH / tiers)) / (float)Mathf.Max(3, treeH / tiers));
                int halfW = Mathf.RoundToInt((1f - t * 0.85f) * (treeH * 0.26f) * (0.68f + (1f - tierWave) * 0.42f));
                int y = baseY + dy;

                for (int dx = -halfW; dx <= halfW; dx++)
                {
                    Color col = (dx == halfW && halfW > 0) ? rimCol : darkCol;
                    SetPixel(buffer, width, height, cx + dx, y, ToColor32(col));
                }
            }
        }

        private static void DrawBroadleafSilhouette(
            Color32[] buffer,
            int width,
            int height,
            int cx,
            int baseY,
            int radius,
            Color darkCol,
            Color rimCol)
        {
            FillRect(buffer, width, height, cx - 1, baseY, 3, radius / 2 + 2, darkCol);
            int canopyY = baseY + radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy * 1.15f);
                    if (d > radius)
                    {
                        continue;
                    }

                    bool isRim = d > radius - 1.4f && dy > -1 && dx >= -1;
                    SetPixel(buffer, width, height, cx + dx, canopyY + dy, ToColor32(isRim ? rimCol : darkCol));
                }
            }
        }

        // =====================================================================
        // 2. Glowing Aether Rune / Crystal Ring Spinner (64 x 64, Transparent)
        // =====================================================================

        private static Color32[] GenerateAetherSpinner(int size)
        {
            Color32[] buffer = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            const float ringRadius = 21.8f;
            const float innerRuneRadius = 15.8f;
            const float tickOrbitRadius = 27.2f;
            const float arcSweepDeg = 270f;
            const int supersample = 4;

            Color tailCerulean = Hex(0x1873A6);
            Color midCyan = Hex(0x3FD6E8);
            Color brightAqua = Hex(0x88F7FF);
            Color headWhite = Hex(0xF5FFFF);
            Color goldCore = Hex(0xFFF0B0);
            Color goldRim = Hex(0xD9A243);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float accumR = 0f;
                    float accumG = 0f;
                    float accumB = 0f;
                    float accumA = 0f;

                    for (int sy = 0; sy < supersample; sy++)
                    {
                        for (int sx = 0; sx < supersample; sx++)
                        {
                            float px = x + (sx + 0.5f) / supersample - 0.5f;
                            float py = y + (sy + 0.5f) / supersample - 0.5f;
                            float dx = px - center;
                            float dy = py - center;
                            float dist = Mathf.Sqrt(dx * dx + dy * dy);

                            // Angle in degrees where 0 deg is 12 o'clock (top) and increases counter-clockwise.
                            // When rotated clockwise (-Z in Unity UI), the bright head at 0 deg leads smoothly!
                            float angleRad = Mathf.Atan2(dy, dx);
                            float angleDeg = angleRad * Mathf.Rad2Deg - 90f;
                            while (angleDeg < 0f)
                            {
                                angleDeg += 360f;
                            }
                            while (angleDeg >= 360f)
                            {
                                angleDeg -= 360f;
                            }

                            float sr = 0f;
                            float sg = 0f;
                            float sb = 0f;
                            float sa = 0f;

                            // A. 270-degree segmented tapered glowing comet-trail arc
                            if (angleDeg <= arcSweepDeg)
                            {
                                // progress = 1 at bright leading head (angleDeg=0), 0 at fading tail (angleDeg=270)
                                float progress = 1f - angleDeg / arcSweepDeg;
                                float halfThick = Mathf.Lerp(0.75f, 2.35f, Mathf.Pow(progress, 0.72f));
                                float radialDist = Mathf.Abs(dist - ringRadius);

                                // Subtle rune-segment notches along the arc (keeps the head solid)
                                float segMod = 1f;
                                if (progress > 0.08f && progress < 0.90f)
                                {
                                    float segPhase = (angleDeg % 45f) / 45f;
                                    if (segPhase < 0.09f)
                                    {
                                        segMod = Mathf.SmoothStep(0.35f, 1f, segPhase / 0.09f);
                                    }
                                    else if (segPhase > 0.91f)
                                    {
                                        segMod = Mathf.SmoothStep(0.35f, 1f, (1f - segPhase) / 0.09f);
                                    }
                                }

                                // Soft outer glow halo around the arc
                                float glowSpread = halfThick + 4.4f;
                                if (radialDist < glowSpread)
                                {
                                    float glowFalloff = 1f - radialDist / glowSpread;
                                    float glowAlpha = glowFalloff * glowFalloff * Mathf.Pow(progress, 1.05f) * 0.44f * segMod;
                                    Color glowCol = Color.Lerp(tailCerulean, brightAqua, progress);
                                    CompositePremul(ref sr, ref sg, ref sb, ref sa, glowCol, glowAlpha);
                                }

                                // Crisp tapered luminous ring body
                                if (radialDist < halfThick + 0.75f)
                                {
                                    float edgeAlpha = Mathf.Clamp01((halfThick + 0.5f - radialDist) / 1.0f);
                                    float tailFade = Mathf.Pow(progress, 0.65f);
                                    float bodyAlpha = edgeAlpha * tailFade * segMod;
                                    Color arcCol = progress < 0.55f
                                        ? Color.Lerp(tailCerulean, midCyan, progress / 0.55f)
                                        : Color.Lerp(midCyan, headWhite, (progress - 0.55f) / 0.45f);
                                    CompositePremul(ref sr, ref sg, ref sb, ref sa, arcCol, bodyAlpha);
                                }
                            }

                            // B. Leading crystal diamond starburst right at the head (top: dx=0, dy=ringRadius)
                            {
                                float hdx = dx;
                                float hdy = dy - ringRadius;
                                float diamondDist = Mathf.Abs(hdx) * 0.85f + Mathf.Abs(hdy) * 0.85f;
                                if (diamondDist < 5.6f)
                                {
                                    float halo = 1f - diamondDist / 5.6f;
                                    CompositePremul(ref sr, ref sg, ref sb, ref sa, brightAqua, halo * halo * 0.65f);
                                }
                                if (diamondDist < 3.1f)
                                {
                                    float core = Mathf.Clamp01((3.1f - diamondDist) / 1.1f);
                                    CompositePremul(ref sr, ref sg, ref sb, ref sa, headWhite, core);
                                }
                            }

                            // C. Faint inner arcane hairline ring for magical balance
                            float innerDist = Mathf.Abs(dist - innerRuneRadius);
                            if (innerDist < 0.85f)
                            {
                                float innerEdge = 1f - innerDist / 0.85f;
                                float innerArcBoost = angleDeg <= arcSweepDeg
                                    ? (0.14f + 0.16f * (1f - angleDeg / arcSweepDeg))
                                    : 0.08f;
                                CompositePremul(ref sr, ref sg, ref sb, ref sa, midCyan, innerEdge * innerArcBoost);
                            }

                            // D. 8 small golden-diamond rune ticks evenly spaced around the rim
                            for (int tick = 0; tick < 8; tick++)
                            {
                                float tickAngleRad = (tick * 45f + 90f) * Mathf.Deg2Rad;
                                float tx = Mathf.Cos(tickAngleRad) * tickOrbitRadius;
                                float ty = Mathf.Sin(tickAngleRad) * tickOrbitRadius;
                                float tdx = dx - tx;
                                float tdy = dy - ty;
                                float manhattan = Mathf.Abs(tdx) + Mathf.Abs(tdy);

                                float tickRadius = (tick % 2 == 0) ? 2.55f : 1.95f;
                                if (manhattan < tickRadius + 1.6f)
                                {
                                    float tickGlow = 1f - manhattan / (tickRadius + 1.6f);
                                    CompositePremul(ref sr, ref sg, ref sb, ref sa, goldRim, tickGlow * tickGlow * 0.34f);
                                }
                                if (manhattan < tickRadius)
                                {
                                    float tEdge = Mathf.Clamp01((tickRadius - manhattan) / 0.7f);
                                    Color tCol = Color.Lerp(goldRim, goldCore, Mathf.Clamp01(1f - manhattan / tickRadius));
                                    CompositePremul(ref sr, ref sg, ref sb, ref sa, tCol, tEdge * 0.92f);
                                }
                            }

                            accumR += sr;
                            accumG += sg;
                            accumB += sb;
                            accumA += sa;
                        }
                    }

                    float invSamples = 1f / (supersample * supersample);
                    float finalA = Mathf.Clamp01(accumA * invSamples);
                    if (finalA <= 0.002f)
                    {
                        buffer[x + y * size] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        // Un-premultiply for straight RGBA PNG output
                        float r = Mathf.Clamp01((accumR * invSamples) / finalA);
                        float g = Mathf.Clamp01((accumG * invSamples) / finalA);
                        float b = Mathf.Clamp01((accumB * invSamples) / finalA);
                        buffer[x + y * size] = new Color32(
                            (byte)Mathf.RoundToInt(r * 255f),
                            (byte)Mathf.RoundToInt(g * 255f),
                            (byte)Mathf.RoundToInt(b * 255f),
                            (byte)Mathf.RoundToInt(finalA * 255f));
                    }
                }
            }

            return buffer;
        }

        private static void CompositePremul(
            ref float dstR,
            ref float dstG,
            ref float dstB,
            ref float dstA,
            Color src,
            float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (alpha <= 0.0001f)
            {
                return;
            }

            float invA = 1f - alpha;
            dstR = src.r * alpha + dstR * invA;
            dstG = src.g * alpha + dstG * invA;
            dstB = src.b * alpha + dstB * invA;
            dstA = alpha + dstA * invA;
        }

        // =====================================================================
        // Pixel & Deterministic Noise Utilities
        // =====================================================================

        private static void SetPixel(Color32[] buffer, int width, int height, int x, int y, Color32 color)
        {
            if (x >= 0 && x < width && y >= 0 && y < height)
            {
                buffer[x + y * width] = color;
            }
        }

        private static void BlendPixel(Color32[] buffer, int width, int height, int x, int y, Color src, float alpha)
        {
            if (x < 0 || x >= width || y < 0 || y >= height || alpha <= 0.001f)
            {
                return;
            }

            alpha = Mathf.Clamp01(alpha);
            int idx = x + y * width;
            Color dst = FromColor32(buffer[idx]);
            Color outCol = Color.Lerp(dst, src, alpha);
            outCol.a = 1f;
            buffer[idx] = ToColor32(outCol);
        }

        private static void FillRect(Color32[] buffer, int width, int height, int x, int y, int w, int h, Color color)
        {
            Color32 c32 = ToColor32(color);
            for (int py = y; py < y + h; py++)
            {
                for (int px = x; px < x + w; px++)
                {
                    SetPixel(buffer, width, height, px, py, c32);
                }
            }
        }

        private static void AddRadialGlow(
            Color32[] buffer,
            int width,
            int height,
            float cx,
            float cy,
            float radius,
            Color glowColor,
            float intensity)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
            int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(cx + radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius));
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(cy + radius));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= radius)
                    {
                        continue;
                    }

                    float falloff = 1f - dist / radius;
                    float add = falloff * falloff * intensity;
                    int idx = x + y * width;
                    Color dst = FromColor32(buffer[idx]);
                    Color outCol = new Color(
                        Mathf.Clamp01(dst.r + glowColor.r * add),
                        Mathf.Clamp01(dst.g + glowColor.g * add),
                        Mathf.Clamp01(dst.b + glowColor.b * add),
                        1f);
                    buffer[idx] = ToColor32(outCol);
                }
            }
        }

        private static float ValueNoise1D(float x, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            float f = x - xi;
            float u = f * f * (3f - 2f * f);
            return Mathf.Lerp(HashToFloat(xi, 0, seed), HashToFloat(xi + 1, 0, seed), u);
        }

        private static float ValueNoise2D(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = x - xi;
            float fy = y - yi;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            float v00 = HashToFloat(xi, yi, seed);
            float v10 = HashToFloat(xi + 1, yi, seed);
            float v01 = HashToFloat(xi, yi + 1, seed);
            float v11 = HashToFloat(xi + 1, yi + 1, seed);

            float a = Mathf.Lerp(v00, v10, ux);
            float b = Mathf.Lerp(v01, v11, ux);
            return Mathf.Lerp(a, b, uy);
        }

        private static float HashToFloat(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= (uint)x * 374761393u;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 668265263u;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static Color Hex(uint rgb)
        {
            return new Color(
                ((rgb >> 16) & 0xFF) / 255f,
                ((rgb >> 8) & 0xFF) / 255f,
                (rgb & 0xFF) / 255f,
                1f);
        }

        private static Color32 ToColor32(Color c)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f));
        }

        private static Color FromColor32(Color32 c)
        {
            return new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        }
    }
}
