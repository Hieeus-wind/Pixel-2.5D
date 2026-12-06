using System;
using System.Collections.Generic;
using UnityEngine;
using Rng = System.Random;

namespace Aetherlands.Coast.Editor
{
    /// <summary>
    /// Typed placement anchor for a procedural HD-2D <see cref="PixelFoliageProp"/>
    /// emitted by landscape builders and instantiated by <see cref="CoastalMultiSceneBaker"/>.
    /// </summary>
    public readonly struct PixelFoliageAnchor
    {
        public readonly PixelFoliageKind Kind;
        public readonly Vector3 Position;
        public readonly int Variant;
        public readonly float Scale;

        public PixelFoliageAnchor(PixelFoliageKind kind, Vector3 position, int variant, float scale = 1f)
        {
            Kind = kind;
            Position = position;
            Variant = variant;
            Scale = scale;
        }
    }

    /// <summary>
    /// Deterministic procedural 2.5D mesh builder for 11_CoastalVillage (Hub Map).
    /// Matches the lush 16-bit fantasy pixel-art reference: terraced warm-earth cliffs with
    /// emerald grass overhangs, teal-shingled cottages with glowing windows/flowerboxes/chimneys,
    /// red-and-white striped Market Stall, flower-ringed Stone Fountain with twin lamp post,
    /// red-and-gold portal banners, broadleaf golden-green trees, toadstools, garden plots, and lily pads.
    /// Keeps <= 7 static draw calls by sharing the 7 coastal procedural materials.
    /// </summary>
    public sealed class CoastalVillageLandscape
    {
        public readonly Dictionary<string, CoastalMesh> surfaces = new Dictionary<string, CoastalMesh>();
        public readonly List<Vector3> TreeAnchors = new List<Vector3>();
        public readonly List<Vector3> FlowerAnchors = new List<Vector3>();
        public readonly List<Vector3> MushroomAnchors = new List<Vector3>();
        public readonly List<PixelFoliageAnchor> PropAnchors = new List<PixelFoliageAnchor>();
        public readonly List<Vector3> LanternLightPositions = new List<Vector3>();
        readonly Rng random;

        CoastalMesh wood => surfaces["Wood"];
        CoastalMesh rock => surfaces["Stone"];
        CoastalMesh grass => surfaces["Grass"];
        CoastalMesh roof => surfaces["Roof"];
        CoastalMesh sand => surfaces["Sand"];
        CoastalMesh plaster => surfaces["Plaster"];
        CoastalMesh detail => surfaces["Plain"];

        static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        Color Shade(float lo = 0.86f, float hi = 1f) { float s = Range(lo, hi); return new Color(s, s, s); }

        public CoastalVillageLandscape(int seed)
        {
            random = new Rng(seed);
            foreach (var name in new[] { "Wood", "Stone", "Grass", "Roof", "Sand", "Plaster", "Plain" })
            {
                surfaces.Add(name, new CoastalMesh());
            }

            // Deep seabed
            sand.Face(P(-80, -4, -80), P(-80, -4, 80), P(80, -4, 80), P(80, -4, -80), Color.white);

            // Main Village Island + 4 decorative offshore islands
            Island(0f, 0f, 15.2f, 14.2f, 0f, scatterFoliage: true);
            Island(-22f, -9f, 3.8f, 3.1f, -0.8f, scatterFoliage: false);
            Island(23f, 9f, 4.4f, 3.4f, -0.6f, scatterFoliage: false);
            Island(24f, -10f, 3.4f, 2.8f, -1.2f, scatterFoliage: false);
            Island(-21f, 13f, 5.0f, 3.8f, 0.5f, scatterFoliage: false);

            // Central Warm Cobblestone Plaza (10m x 9m) + 4 Winding Sand Paths
            BuildPlazaAndPaths();

            // Landmarks matching user's lush fantasy pixel-art reference
            FlowerFountain(0f, 0f);
            MarketStall(-9.2f, 1.8f);
            Cottage(-7.2f, 8.2f, 5.2f, 3.8f, 2.35f, hasAwning: true);
            Cottage(7.4f, 7.6f, 4.8f, 3.6f, 2.2f, hasAwning: false);
            PortalArch(0f, -13.1f);
            SouthBridgeStub();
            EastFishingPier(13.6f, 20.4f, 0f, 2.9f);
            Noticeboard(3.8f, 3.6f);

            // Garden Crop Plots & Flowerbeds near cottages
            GardenPlot(7.4f, 3.8f, 3.4f, 2.0f);
            FlowerBed(10.6f, 2.2f, 2.0f, 1.1f);
            FlowerBed(-5.6f, -3.4f, 2.0f, 1.1f);

            // Lush garden shrubs tucked beside cottages & south fences (clear of paths/colliders)
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.GardenBush, P(-10.5f, 0f, 6.2f), 0, 0.96f));
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.GardenBush, P(4.2f, 0f, 7.8f), 1, 0.92f));
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.GardenBush, P(10.5f, 0f, 6.2f), 2, 1.02f));
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.GardenBush, P(-3.8f, 0f, -11.9f), 1, 0.90f));
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.GardenBush, P(3.8f, 0f, -11.9f), 2, 0.94f));

            // Picket Fences & Signposts
            Fence(-3.8f, 12.8f, -1.5f, 12.8f);
            Fence(1.5f, 12.8f, 3.8f, 12.8f);
            Fence(-5.8f, -12.6f, -2.0f, -12.6f);
            Fence(2.0f, -12.6f, 5.8f, -12.6f);
            Signpost(2.5f, -5.2f);
            Signpost(11.6f, -2.2f);

            // Deterministic HD-2D PixelFoliageProp anchors for Broadleaf Trees (replacing blocky cube canopies)
            TreeAnchors.Add(P(-12.0f, 0f, -4.4f));
            TreeAnchors.Add(P(-11.4f, 0f, 7.4f));
            TreeAnchors.Add(P(11.8f, 0f, 6.2f));
            TreeAnchors.Add(P(10.6f, 0f, -6.2f));
            TreeAnchors.Add(P(4.6f, 0f, -10.2f));
            TreeAnchors.Add(P(-4.8f, 0f, -10.4f));
            TreeAnchors.Add(P(-10.8f, 0f, 10.6f));
            TreeAnchors.Add(P(10.8f, 0f, 10.4f));
            TreeAnchors.Add(P(11.6f, 0f, -3.2f));

            // Deterministic HD-2D PixelFoliageProp anchors for Red-and-White Toadstool Mushrooms
            MushroomAnchors.Add(P(-10.8f, 0f, -2.8f));
            MushroomAnchors.Add(P(11.8f, 0f, 4.2f));
            MushroomAnchors.Add(P(5.8f, 0f, -8.8f));
            MushroomAnchors.Add(P(-6.2f, 0f, -8.6f));
            MushroomAnchors.Add(P(9.4f, 0f, -4.8f));
            MushroomAnchors.Add(P(-11.2f, 0f, 5.6f));
            MushroomAnchors.Add(P(11.2f, 0f, 8.2f));

            // Floating Lily Pads on turquoise water
            LilyPad(17.5f, -3.4f);
            LilyPad(18.8f, 3.2f);
            LilyPad(21.4f, -2.6f);
            LilyPad(-16.8f, -7.2f);

            // Decorative Barrels & Plaza Lanterns
            Barrel(-4.2f, 5.8f, 0.92f);
            Barrel(-3.4f, 6.2f, 0.84f);
            Barrel(10.4f, 4.8f, 0.90f);
            LanternPost(-5.2f, -4.6f);
            LanternPost(5.2f, -4.6f);
            LanternPost(-5.2f, 4.6f);
            LanternPost(5.2f, 4.6f);

            // Warm golden lantern light positions (Fountain, Portal Arch, Plaza posts, East Pier)
            LanternLightPositions.Add(P(0f, 2.15f, 0f));
            LanternLightPositions.Add(P(-1.25f, 2.28f, -13.1f));
            LanternLightPositions.Add(P(1.25f, 2.28f, -13.1f));
            LanternLightPositions.Add(P(-5.2f, 2.35f, -4.6f));
            LanternLightPositions.Add(P(5.2f, 2.35f, -4.6f));
            LanternLightPositions.Add(P(-5.2f, 2.35f, 4.6f));
            LanternLightPositions.Add(P(5.2f, 2.35f, 4.6f));
            LanternLightPositions.Add(P(20.15f, 2.35f, 1.22f));
        }

        void Island(float x, float z, float rx, float rz, float top, bool scatterFoliage)
        {
            int steps = 48;
            var rings = new Vector3[6, steps];
            var center = P(x, top, z);
            float[] widths = { 1.32f, 1.28f, 1.15f, 1.10f, 1.01f, 1f };
            float[] levels = { -4.4f, -2.65f, -2.48f, -1.14f, -1.02f, 0f };

            for (int i = 0; i < steps; i++)
            {
                float a = i * 2f * Mathf.PI / steps;
                float variation = Range(0.95f, 1.04f);
                for (int k = 0; k < 6; k++)
                {
                    rings[k, i] = center + P(
                        Mathf.Cos(a) * rx * widths[k] * variation,
                        levels[k] + (k == 5 ? 0f : Range(-0.10f, 0.10f)),
                        Mathf.Sin(a) * rz * widths[k] * variation);
                }
            }

            for (int i = 0; i < steps; i++)
            {
                int j = (i + 1) % steps;
                for (int k = 0; k < 5; k++)
                {
                    rock.Face(rings[k, i], rings[k + 1, i], rings[k + 1, j], rings[k, j], Shade(0.76f + k * 0.04f, 0.96f));
                }

                grass.Face(center, rings[5, j], rings[5, i], center, Shade(0.95f, 1f));
                var rim = rings[5, i];
                // Bright sunlit lime-emerald grass overhang lip along terraced cliff edge
                grass.Face(rim, rings[5, j], rings[5, j] - Vector3.up * 0.22f, rim - Vector3.up * 0.28f, C("9ce058"));

                Vector3 Shoal(int index, float spread, float level)
                {
                    var p = rings[5, index];
                    return P(x + (p.x - x) * spread, level, z + (p.z - z) * spread);
                }
                sand.Face(Shoal(i, 1.12f, -2.2f), Shoal(j, 1.12f, -2.2f), Shoal(j, 1.72f, -3.64f), Shoal(i, 1.72f, -3.64f), Shade(0.76f, 0.88f), -0.55f);

                Vector3 radial = (rim - center).normalized;
                for (int n = 0; n < 2; n++)
                {
                    var foot = Vector3.Lerp(rim, rings[5, j], n * 0.49f) + radial * Range(0.14f, 0.38f);
                    rock.Tube(foot - Vector3.up * Range(1.65f, 2.2f), foot - Vector3.up * Range(0.25f, 0.8f), Range(0.29f, 0.48f), Range(0.23f, 0.40f), 6, Shade(0.76f, 0.98f));
                }
            }

            if (!scatterFoliage) return;

            for (int i = 0; i < 190; i++)
            {
                float dx = Range(-1f, 1f), dz = Range(-1f, 1f);
                if (dx * dx + dz * dz > 0.88f) continue;
                float wx = dx * rx, wz = dz * rz;
                if (Mathf.Abs(wx) < 5.6f && Mathf.Abs(wz) < 5.0f) continue;
                if (Mathf.Abs(wx) < 2.2f || Mathf.Abs(wz) < 2.1f) continue;
                if (wz > 4.6f && Mathf.Abs(wx) > 3.6f && Mathf.Abs(wx) < 10.8f) continue;
                if (wx < -6.4f && wx > -12.0f && wz > -0.6f && wz < 4.2f) continue;

                var root = P(wx, 0.02f, wz);
                for (int j = 0; j < 3; j++)
                {
                    var a = root + P(Range(-0.10f, 0.10f), 0f, Range(-0.10f, 0.10f));
                    float ht = Range(0.10f, 0.24f);
                    detail.Face(a, a + P(0.06f, 0f, 0f), a + P(0.10f, ht, 0.03f), a + P(0.05f, ht * 0.65f, 0f), j % 2 == 0 ? C("a3e056") : C("4a943d"));
                }
                if (i % 6 == 0 && FlowerAnchors.Count < 26)
                {
                    FlowerAnchors.Add(P(wx, 0f, wz));
                }
            }
        }

        void BuildPlazaAndPaths()
        {
            // Warm cobblestone plaza using Sand pixel-paver texture tinted slightly stone-warm
            for (int ix = -5; ix < 5; ix += 2)
            {
                for (int iz = -4; iz < 4; iz += 2)
                {
                    sand.Face(P(ix, 0.018f, iz), P(ix + 2, 0.018f, iz), P(ix + 2, 0.018f, iz + 2), P(ix, 0.018f, iz + 2), Shade(0.90f, 0.98f));
                }
            }

            // 4 Sandy-cobble paths (N, S, W, E)
            sand.Face(P(-1.5f, 0.012f, -13.6f), P(1.5f, 0.012f, -13.6f), P(1.5f, 0.012f, -4.0f), P(-1.5f, 0.012f, -4.0f), Shade(0.94f, 1.0f));
            sand.Face(P(-1.5f, 0.012f, 4.0f), P(1.5f, 0.012f, 4.0f), P(1.5f, 0.012f, 13.0f), P(-1.5f, 0.012f, 13.0f), Shade(0.94f, 1.0f));
            sand.Face(P(-10.2f, 0.012f, -1.4f), P(-5.0f, 0.012f, -1.4f), P(-5.0f, 0.012f, 1.4f), P(-10.2f, 0.012f, 1.4f), Shade(0.94f, 1.0f));
            sand.Face(P(5.0f, 0.012f, -1.4f), P(14.2f, 0.012f, -1.4f), P(14.2f, 0.012f, 1.4f), P(5.0f, 0.012f, 1.4f), Shade(0.94f, 1.0f));

            // Warm crafted stone curb border trim along the plaza perimeter and all 4 cobblestone roads
            // Plaza South & North borders (leaving openings for S/N roads at x = -1.5..+1.5)
            StoneCurbRun(P(-5.05f, 0f, -4.05f), P(-1.60f, 0f, -4.05f));
            StoneCurbRun(P(1.60f, 0f, -4.05f), P(5.05f, 0f, -4.05f));
            StoneCurbRun(P(-5.05f, 0f, 4.05f), P(-1.60f, 0f, 4.05f));
            StoneCurbRun(P(1.60f, 0f, 4.05f), P(5.05f, 0f, 4.05f));

            // Plaza West & East borders (leaving openings for W/E roads at z = -1.4..+1.4)
            StoneCurbRun(P(-5.05f, 0f, -4.05f), P(-5.05f, 0f, -1.50f));
            StoneCurbRun(P(-5.05f, 0f, 1.50f), P(-5.05f, 0f, 4.05f));
            StoneCurbRun(P(5.05f, 0f, -4.05f), P(5.05f, 0f, -1.50f));
            StoneCurbRun(P(5.05f, 0f, 1.50f), P(5.05f, 0f, 4.05f));

            // South & North road curbs
            StoneCurbRun(P(-1.58f, 0f, -13.2f), P(-1.58f, 0f, -4.15f));
            StoneCurbRun(P(1.58f, 0f, -13.2f), P(1.58f, 0f, -4.15f));
            StoneCurbRun(P(-1.58f, 0f, 4.15f), P(-1.58f, 0f, 12.6f));
            StoneCurbRun(P(1.58f, 0f, 4.15f), P(1.58f, 0f, 12.6f));

            // West & East road curbs
            StoneCurbRun(P(-9.8f, 0f, -1.48f), P(-5.15f, 0f, -1.48f));
            StoneCurbRun(P(-9.8f, 0f, 1.48f), P(-5.15f, 0f, 1.48f));
            StoneCurbRun(P(5.15f, 0f, -1.48f), P(13.4f, 0f, -1.48f));
            StoneCurbRun(P(5.15f, 0f, 1.48f), P(13.4f, 0f, 1.48f));
        }

        void StoneCurbRun(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.25f) return;
            Vector3 dir = delta / len;
            bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
            int stones = Mathf.Max(2, Mathf.RoundToInt(len / 0.85f));
            Color warmCurb = C("cec2ab");
            for (int i = 0; i < stones; i++)
            {
                float t0 = i / (float)stones;
                float t1 = (i + 1) / (float)stones;
                Vector3 mid = Vector3.Lerp(start, end, (t0 + t1) * 0.5f);
                float segLen = (len / stones) * Range(0.84f, 0.96f);
                float thickness = Range(0.24f, 0.34f);
                float jitter = Range(-0.04f, 0.04f);
                float h = Range(0.065f, 0.095f);
                Vector3 pos = alongX ? P(mid.x, h * 0.5f, mid.z + jitter) : P(mid.x + jitter, h * 0.5f, mid.z);
                Vector3 size = alongX ? P(segLen, h, thickness) : P(thickness, h, segLen);
                float shade = Range(0.88f, 1.0f);
                rock.Box(pos, size, new Color(warmCurb.r * shade, warmCurb.g * shade, warmCurb.b * shade, 1f));
            }
        }

        void FlowerFountain(float cx, float cz)
        {
            // Outer stone curb + inner bright turquoise water basin
            rock.Tube(P(cx, 0f, cz), P(cx, 0.62f, cz), 1.38f, 1.42f, 14, Shade(0.92f, 1.0f));
            detail.Face(P(cx - 1.02f, 0.56f, cz - 1.02f), P(cx + 1.02f, 0.56f, cz - 1.02f), P(cx + 1.02f, 0.56f, cz + 1.02f), P(cx - 1.02f, 0.56f, cz + 1.02f), C("3cc4d8"));

            // Lush HD-2D pixel-art flower ring around the fountain rim
            const int bouquetCount = 10;
            for (int i = 0; i < bouquetCount; i++)
            {
                float a = i * 2f * Mathf.PI / bouquetCount;
                float fx = cx + Mathf.Cos(a) * 1.26f;
                float fz = cz + Mathf.Sin(a) * 1.26f;
                PropAnchors.Add(new PixelFoliageAnchor(
                    PixelFoliageKind.FlowerbedBouquet,
                    P(fx, 0.58f, fz),
                    i % 3,
                    Range(0.78f, 0.88f)));
            }

            // Central twin glowing streetlamp post rising from the fountain
            wood.Box(P(cx, 1.35f, cz), P(0.18f, 2.1f, 0.18f), Color.white);
            wood.Box(P(cx, 2.28f, cz), P(1.20f, 0.14f, 0.16f), Color.white);
            detail.Box(P(cx - 0.48f, 2.04f, cz), P(0.24f, 0.34f, 0.24f), C("ffe885"));
            detail.Box(P(cx + 0.48f, 2.04f, cz), P(0.24f, 0.34f, 0.24f), C("ffe885"));
        }

        void MarketStall(float cx, float cz)
        {
            wood.Box(P(cx, 0.55f, cz), P(3.8f, 1.1f, 1.5f), Shade(0.92f, 0.98f));
            wood.Box(P(cx - 1.85f, 1.25f, cz - 0.95f), P(0.18f, 2.5f, 0.18f), Color.white);
            wood.Box(P(cx + 1.85f, 1.25f, cz - 0.95f), P(0.18f, 2.5f, 0.18f), Color.white);
            wood.Box(P(cx - 1.85f, 1.45f, cz + 0.95f), P(0.18f, 2.9f, 0.18f), Color.white);
            wood.Box(P(cx + 1.85f, 1.45f, cz + 0.95f), P(0.18f, 2.9f, 0.18f), Color.white);

            // Red-and-white striped canvas awning (matching reference image!)
            int stripes = 7;
            for (int s = 0; s < stripes; s++)
            {
                float x0 = Mathf.Lerp(cx - 2.15f, cx + 2.15f, s / (float)stripes);
                float x1 = Mathf.Lerp(cx - 2.15f, cx + 2.15f, (s + 1) / (float)stripes);
                Color col = s % 2 == 0 ? C("d6453a") : C("faf0dc");
                detail.Face(P(x0, 2.85f, cz + 1.25f), P(x1, 2.85f, cz + 1.25f), P(x1, 2.15f, cz - 1.35f), P(x0, 2.15f, cz - 1.35f), col);
            }

            // Produce / fish display on counter
            detail.Box(P(cx - 1.1f, 1.18f, cz), P(0.7f, 0.22f, 0.7f), C("ff6b4a"));
            detail.Box(P(cx, 1.18f, cz), P(0.7f, 0.22f, 0.7f), C("7ad656"));
            detail.Box(P(cx + 1.1f, 1.18f, cz), P(0.7f, 0.22f, 0.7f), C("6bc5e8"));

            Barrel(cx - 2.4f, cz - 0.3f, 0.92f);
            Barrel(cx + 2.35f, cz - 0.4f, 0.78f);
            FishCrate(cx - 2.55f, cz - 1.05f);
            FishCrate(cx + 2.45f, cz - 1.10f);
        }

        void FishCrate(float cx, float cz)
        {
            wood.Box(P(cx, 0.28f, cz), P(0.72f, 0.52f, 0.56f), Shade(0.84f, 0.94f));
            detail.Box(P(cx, 0.56f, cz), P(0.56f, 0.12f, 0.42f), C("68b8d6"));
        }

        void Cottage(float cx, float cz, float w, float d, float wallH, bool hasAwning)
        {
            plaster.Box(P(cx, wallH * 0.5f, cz), P(w, wallH, d), Color.white);
            float hx = w * 0.5f + 0.06f, hz = d * 0.5f + 0.06f;
            wood.Box(P(cx - hx, wallH * 0.5f, cz - hz), P(0.24f, wallH, 0.24f), Color.white);
            wood.Box(P(cx + hx, wallH * 0.5f, cz - hz), P(0.24f, wallH, 0.24f), Color.white);
            wood.Box(P(cx - hx, wallH * 0.5f, cz + hz), P(0.24f, wallH, 0.24f), Color.white);
            wood.Box(P(cx + hx, wallH * 0.5f, cz + hz), P(0.24f, wallH, 0.24f), Color.white);

            // Cozy timber door
            wood.Box(P(cx, 0.9f, cz - d * 0.5f - 0.06f), P(1.1f, 1.8f, 0.14f), Shade(0.82f, 0.88f));

            // Warm glowing golden windows + wooden flowerboxes with pixel-art bouquets
            float wx1 = cx - w * 0.30f, wx2 = cx + w * 0.30f, wz = cz - d * 0.5f - 0.07f;
            Color soilDark = C("4d301e");
            wood.Box(P(wx1, 1.35f, wz), P(0.92f, 0.78f, 0.12f), Shade(0.7f, 0.75f));
            detail.Box(P(wx1, 1.35f, wz - 0.04f), P(0.72f, 0.58f, 0.08f), C("ffe885"));
            wood.Box(P(wx1, 0.86f, wz - 0.12f), P(0.92f, 0.22f, 0.24f), Shade(0.85f, 0.92f));
            detail.Box(P(wx1, 0.97f, wz - 0.12f), P(0.80f, 0.04f, 0.16f), soilDark);
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.FlowerbedBouquet, P(wx1 - 0.20f, 0.96f, wz - 0.14f), 0, Range(0.52f, 0.58f)));
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.FlowerbedBouquet, P(wx1 + 0.20f, 0.96f, wz - 0.14f), 2, Range(0.52f, 0.58f)));

            wood.Box(P(wx2, 1.35f, wz), P(0.92f, 0.78f, 0.12f), Shade(0.7f, 0.75f));
            detail.Box(P(wx2, 1.35f, wz - 0.04f), P(0.72f, 0.58f, 0.08f), C("ffe885"));
            wood.Box(P(wx2, 0.86f, wz - 0.12f), P(0.92f, 0.22f, 0.24f), Shade(0.85f, 0.92f));
            detail.Box(P(wx2, 0.97f, wz - 0.12f), P(0.80f, 0.04f, 0.16f), soilDark);
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.FlowerbedBouquet, P(wx2 - 0.20f, 0.96f, wz - 0.14f), 1, Range(0.52f, 0.58f)));
            PropAnchors.Add(new PixelFoliageAnchor(PixelFoliageKind.FlowerbedBouquet, P(wx2 + 0.20f, 0.96f, wz - 0.14f), 0, Range(0.52f, 0.58f)));

            // Stone chimney
            rock.Box(P(cx + w * 0.32f, wallH + 1.55f, cz + d * 0.18f), P(0.68f, 1.6f, 0.68f), Shade(0.86f, 0.94f));

            // Scalloped teal shingle roof (uses updated CoastalPixels Roof texture!)
            float rx = w * 0.5f + 0.45f, rz = d * 0.5f + 0.45f, peakY = wallH + 1.95f;
            roof.Face(P(cx - rx, wallH - 0.12f, cz - rz), P(cx, peakY, cz - rz), P(cx, peakY, cz + rz), P(cx - rx, wallH - 0.12f, cz + rz), Color.white);
            roof.Face(P(cx, peakY, cz - rz), P(cx + rx, wallH - 0.12f, cz - rz), P(cx + rx, wallH - 0.12f, cz + rz), P(cx, peakY, cz + rz), Shade(0.88f, 0.94f));
            plaster.Face(P(cx - w * 0.5f, wallH, cz - d * 0.5f), P(cx + w * 0.5f, wallH, cz - d * 0.5f), P(cx, peakY - 0.15f, cz - d * 0.5f), P(cx, peakY - 0.15f, cz - d * 0.5f), Color.white);
            wood.Box(P(cx, peakY + 0.04f, cz), P(0.24f, 0.2f, d + 0.95f), Color.white);

            // Red-and-gold crest banner on right wall corner
            HangingBanner(cx + hx + 0.02f, 1.45f, cz - hz - 0.06f);

            if (hasAwning)
            {
                int stripes = 6;
                for (int s = 0; s < stripes; s++)
                {
                    float x0 = Mathf.Lerp(cx - w * 0.46f, cx + w * 0.46f, s / (float)stripes);
                    float x1 = Mathf.Lerp(cx - w * 0.46f, cx + w * 0.46f, (s + 1) / (float)stripes);
                    Color col = s % 2 == 0 ? C("d6453a") : C("faf0dc");
                    detail.Face(P(x0, 2.15f, cz - d * 0.5f - 0.05f), P(x1, 2.15f, cz - d * 0.5f - 0.05f), P(x1, 1.65f, cz - d * 0.5f - 1.15f), P(x0, 1.65f, cz - d * 0.5f - 1.15f), col);
                }
            }
        }

        void HangingBanner(float x, float y, float z)
        {
            detail.Box(P(x, y, z), P(0.42f, 0.78f, 0.06f), C("c83e37"));
            detail.Box(P(x, y + 0.04f, z - 0.02f), P(0.18f, 0.36f, 0.04f), C("f5c445"));
        }

        void PortalArch(float cx, float cz)
        {
            wood.Box(P(cx - 1.75f, 1.45f, cz), P(0.28f, 2.9f, 0.28f), Color.white);
            wood.Box(P(cx + 1.75f, 1.45f, cz), P(0.28f, 2.9f, 0.28f), Color.white);
            wood.Box(P(cx, 2.75f, cz), P(4.1f, 0.28f, 0.34f), Color.white);
            detail.Box(P(cx - 1.25f, 2.28f, cz), P(0.28f, 0.38f, 0.28f), C("ffe885"));
            detail.Box(P(cx + 1.25f, 2.28f, cz), P(0.28f, 0.38f, 0.28f), C("ffe885"));

            // Red-and-gold hanging banners on portal posts (matching reference image!)
            HangingBanner(cx - 1.75f, 1.55f, cz - 0.16f);
            HangingBanner(cx + 1.75f, 1.55f, cz - 0.16f);

            // Festive bunting flags across top
            Color[] flagColors = { C("d6453a"), C("f5c445"), C("368e8c"), C("faf0dc"), C("d6453a"), C("f5c445") };
            for (int f = 0; f < 6; f++)
            {
                float t0 = (f + 0.15f) / 6f;
                float t1 = (f + 0.85f) / 6f;
                float tm = (t0 + t1) * 0.5f;
                float x0 = Mathf.Lerp(cx - 1.55f, cx + 1.55f, t0);
                float x1 = Mathf.Lerp(cx - 1.55f, cx + 1.55f, t1);
                float xm = Mathf.Lerp(cx - 1.55f, cx + 1.55f, tm);
                float sag = Mathf.Sin(tm * Mathf.PI) * 0.22f;
                float topY = 2.60f - sag;
                detail.Face(P(x0, topY, cz - 0.04f), P(x1, topY, cz - 0.04f), P(xm, topY - 0.36f, cz - 0.04f), P(xm, topY - 0.36f, cz - 0.04f), flagColors[f % flagColors.Length]);
            }
        }

        void GardenPlot(float cx, float cz, float w, float d)
        {
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            float railThick = 0.14f;
            float railH = 0.22f;

            // Neat wooden-bordered raised bed (4 perimeter timber rails + 4 corner pegs)
            wood.Box(P(cx, railH * 0.5f, cz - hd - railThick * 0.5f), P(w + railThick * 2f, railH, railThick), Shade(0.78f, 0.86f));
            wood.Box(P(cx, railH * 0.5f, cz + hd + railThick * 0.5f), P(w + railThick * 2f, railH, railThick), Shade(0.74f, 0.82f));
            wood.Box(P(cx - hw - railThick * 0.5f, railH * 0.5f, cz), P(railThick, railH, d), Shade(0.76f, 0.84f));
            wood.Box(P(cx + hw + railThick * 0.5f, railH * 0.5f, cz), P(railThick, railH, d), Shade(0.76f, 0.84f));

            float pegX = hw + railThick * 0.5f;
            float pegZ = hd + railThick * 0.5f;
            wood.Box(P(cx - pegX, 0.14f, cz - pegZ), P(0.18f, 0.28f, 0.18f), Shade(0.70f, 0.78f));
            wood.Box(P(cx + pegX, 0.14f, cz - pegZ), P(0.18f, 0.28f, 0.18f), Shade(0.70f, 0.78f));
            wood.Box(P(cx - pegX, 0.14f, cz + pegZ), P(0.18f, 0.28f, 0.18f), Shade(0.70f, 0.78f));
            wood.Box(P(cx + pegX, 0.14f, cz + pegZ), P(0.18f, 0.28f, 0.18f), Shade(0.70f, 0.78f));

            // Dark tilled earth trough base inside frame
            Color soilTrough = C("472c1b");
            Color soilSlope = C("5b3923");
            Color soilCrest = C("69432a");
            detail.Box(P(cx, 0.075f, cz), P(w, 0.15f, d), soilTrough);

            // 3 sculpted dark tilled-soil furrow ridges running along X
            float ridgeLen = w - 0.16f;
            float ridgeHalfX = ridgeLen * 0.5f;
            float ridgeBaseY = 0.145f;
            float ridgeTopY = 0.225f;
            float ridgeHalfW = 0.24f;
            float ridgeTopHalfW = 0.12f;

            for (int row = -1; row <= 1; row++)
            {
                float rz = cz + row * (d * 0.305f);
                // Top crest
                detail.Face(
                    P(cx - ridgeHalfX, ridgeTopY, rz - ridgeTopHalfW),
                    P(cx - ridgeHalfX, ridgeTopY, rz + ridgeTopHalfW),
                    P(cx + ridgeHalfX, ridgeTopY, rz + ridgeTopHalfW),
                    P(cx + ridgeHalfX, ridgeTopY, rz - ridgeTopHalfW),
                    soilCrest);
                // South slope
                detail.Face(
                    P(cx - ridgeHalfX, ridgeBaseY, rz - ridgeHalfW),
                    P(cx - ridgeHalfX, ridgeTopY, rz - ridgeTopHalfW),
                    P(cx + ridgeHalfX, ridgeTopY, rz - ridgeTopHalfW),
                    P(cx + ridgeHalfX, ridgeBaseY, rz - ridgeHalfW),
                    soilSlope);
                // North slope
                detail.Face(
                    P(cx + ridgeHalfX, ridgeBaseY, rz + ridgeHalfW),
                    P(cx + ridgeHalfX, ridgeTopY, rz + ridgeTopHalfW),
                    P(cx - ridgeHalfX, ridgeTopY, rz + ridgeTopHalfW),
                    P(cx - ridgeHalfX, ridgeBaseY, rz + ridgeHalfW),
                    soilTrough);
                // End caps
                detail.Face(
                    P(cx - ridgeHalfX, ridgeBaseY, rz + ridgeHalfW),
                    P(cx - ridgeHalfX, ridgeTopY, rz + ridgeTopHalfW),
                    P(cx - ridgeHalfX, ridgeTopY, rz - ridgeTopHalfW),
                    P(cx - ridgeHalfX, ridgeBaseY, rz - ridgeHalfW),
                    soilSlope);
                detail.Face(
                    P(cx + ridgeHalfX, ridgeBaseY, rz - ridgeHalfW),
                    P(cx + ridgeHalfX, ridgeTopY, rz - ridgeTopHalfW),
                    P(cx + ridgeHalfX, ridgeTopY, rz + ridgeTopHalfW),
                    P(cx + ridgeHalfX, ridgeBaseY, rz + ridgeHalfW),
                    soilSlope);

                // Pixel-art crops alternating CropPumpkin and CropCabbage along each furrow
                for (int col = -1; col <= 1; col++)
                {
                    int idx = (row + 1) * 3 + (col + 1);
                    float px = cx + col * (w * 0.30f) + Range(-0.06f, 0.06f);
                    float pz = rz + Range(-0.04f, 0.04f);
                    PixelFoliageKind cropKind = (idx % 2 == 0)
                        ? PixelFoliageKind.CropPumpkin
                        : PixelFoliageKind.CropCabbage;
                    PropAnchors.Add(new PixelFoliageAnchor(
                        cropKind,
                        P(px, ridgeTopY - 0.02f, pz),
                        (idx + row + 3) % 3,
                        Range(0.92f, 1.08f)));
                }
            }
        }

        void FlowerBed(float cx, float cz, float w, float d)
        {
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            float railThick = 0.12f;
            float railH = 0.24f;

            // Wooden-framed planter box (4 border rails + 4 corner posts)
            wood.Box(P(cx, railH * 0.5f, cz - hd - railThick * 0.5f), P(w + railThick * 2f, railH, railThick), Shade(0.80f, 0.88f));
            wood.Box(P(cx, railH * 0.5f, cz + hd + railThick * 0.5f), P(w + railThick * 2f, railH, railThick), Shade(0.75f, 0.84f));
            wood.Box(P(cx - hw - railThick * 0.5f, railH * 0.5f, cz), P(railThick, railH, d), Shade(0.78f, 0.86f));
            wood.Box(P(cx + hw + railThick * 0.5f, railH * 0.5f, cz), P(railThick, railH, d), Shade(0.78f, 0.86f));

            float pegX = hw + railThick * 0.5f;
            float pegZ = hd + railThick * 0.5f;
            wood.Box(P(cx - pegX, 0.145f, cz - pegZ), P(0.16f, 0.29f, 0.16f), Shade(0.72f, 0.80f));
            wood.Box(P(cx + pegX, 0.145f, cz - pegZ), P(0.16f, 0.29f, 0.16f), Shade(0.72f, 0.80f));
            wood.Box(P(cx - pegX, 0.145f, cz + pegZ), P(0.16f, 0.29f, 0.16f), Shade(0.72f, 0.80f));
            wood.Box(P(cx + pegX, 0.145f, cz + pegZ), P(0.16f, 0.29f, 0.16f), Shade(0.72f, 0.80f));

            // Rich dark planter soil bed
            detail.Box(P(cx, 0.095f, cz), P(w, 0.19f, d), C("4d301e"));
            detail.Box(P(cx, 0.195f, cz), P(w - 0.14f, 0.03f, d - 0.14f), C("5d3b25"));

            // 4 overflowing pixel-art flower bouquets
            for (int i = 0; i < 4; i++)
            {
                float fx = Mathf.Lerp(cx - w * 0.34f, cx + w * 0.34f, i / 3f);
                float fz = cz + ((i % 2 == 0) ? -0.14f : 0.14f) + Range(-0.04f, 0.04f);
                PropAnchors.Add(new PixelFoliageAnchor(
                    PixelFoliageKind.FlowerbedBouquet,
                    P(fx, 0.19f, fz),
                    i % 3,
                    Range(0.94f, 1.08f)));
            }
        }

        void LilyPad(float cx, float cz)
        {
            detail.Box(P(cx, -1.94f, cz), P(0.75f, 0.06f, 0.75f), C("4ea642"));
            detail.Box(P(cx + 0.12f, -1.89f, cz), P(0.20f, 0.08f, 0.20f), C("ff9ed2"));
        }

        void Signpost(float cx, float cz)
        {
            wood.Box(P(cx, 0.55f, cz), P(0.14f, 1.1f, 0.14f), Color.white);
            wood.Box(P(cx + 0.22f, 0.86f, cz), P(0.72f, 0.26f, 0.10f), Shade(0.92f, 1.0f));
        }

        void SouthBridgeStub()
        {
            wood.Box(P(0f, -0.06f, -15.6f), P(3.3f, 0.22f, 4.8f), Color.white);
            wood.Tube(P(-1.55f, -3.0f, -17.6f), P(-1.55f, 0.85f, -17.6f), 0.18f, 0.16f, 6, Shade(0.75f, 0.85f));
            wood.Tube(P(1.55f, -3.0f, -17.6f), P(1.55f, 0.85f, -17.6f), 0.18f, 0.16f, 6, Shade(0.75f, 0.85f));
        }

        void EastFishingPier(float startX, float endX, float cz, float width)
        {
            float len = endX - startX;
            wood.Box(P(startX + len * 0.5f, -0.06f, cz), P(len, 0.22f, width), Color.white);
            for (float x = startX + 0.8f; x <= endX - 0.2f; x += 1.8f)
            {
                wood.Tube(P(x, -3.0f, cz - width * 0.46f), P(x, 0.85f, cz - width * 0.46f), 0.16f, 0.14f, 6, Shade(0.75f, 0.85f));
                wood.Tube(P(x, -3.0f, cz + width * 0.46f), P(x, 0.85f, cz + width * 0.46f), 0.16f, 0.14f, 6, Shade(0.75f, 0.85f));
            }
            LanternPost(endX - 0.25f, cz + width * 0.42f);
            HangingBanner(startX + 0.8f, 1.35f, cz + width * 0.46f);
        }

        void Noticeboard(float cx, float cz)
        {
            wood.Box(P(cx, 0.95f, cz), P(1.4f, 1.1f, 0.16f), Color.white);
            detail.Box(P(cx - 0.28f, 1.02f, cz - 0.09f), P(0.36f, 0.42f, 0.04f), C("faf0dc"));
            detail.Box(P(cx + 0.26f, 0.94f, cz - 0.09f), P(0.34f, 0.36f, 0.04f), C("ffe885"));
            wood.Box(P(cx - 0.5f, 0.5f, cz), P(0.14f, 1.0f, 0.14f), Color.white);
            wood.Box(P(cx + 0.5f, 0.5f, cz), P(0.14f, 1.0f, 0.14f), Color.white);
        }

        void Fence(float x0, float z0, float x1, float z1)
        {
            float dx = x1 - x0, dz = z1 - z0;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            int posts = Mathf.Max(2, Mathf.FloorToInt(len / 1.1f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float t = i / (float)(posts - 1);
                wood.Box(P(x0 + dx * t, 0.48f, z0 + dz * t), P(0.14f, 0.96f, 0.14f), Color.white);
            }
            wood.Box(P((x0 + x1) * 0.5f, 0.68f, (z0 + z1) * 0.5f), P(Mathf.Abs(dx) + 0.12f, 0.12f, Mathf.Abs(dz) + 0.12f), Color.white);
            wood.Box(P((x0 + x1) * 0.5f, 0.36f, (z0 + z1) * 0.5f), P(Mathf.Abs(dx) + 0.12f, 0.12f, Mathf.Abs(dz) + 0.12f), Color.white);
        }

        void Barrel(float cx, float cz, float h)
        {
            const float rBot = 0.36f;
            const float rTop = 0.34f;
            wood.Tube(P(cx, 0f, cz), P(cx, h, cz), rBot, rTop, 8, Shade(0.85f, 0.95f));

            // Two crisp dark-iron hoop bands around lower & upper thirds
            Color ironHoop = C("2d313d");
            const float bandH = 0.065f;
            float yLow = h * 0.24f;
            float yHigh = h * 0.72f;
            float rLow = Mathf.Lerp(rBot, rTop, 0.28f) + 0.016f;
            float rHigh = Mathf.Lerp(rBot, rTop, 0.76f) + 0.016f;
            detail.Tube(P(cx, yLow, cz), P(cx, yLow + bandH, cz), rLow, rLow, 8, ironHoop);
            detail.Tube(P(cx, yHigh, cz), P(cx, yHigh + bandH, cz), rHigh, rHigh, 8, ironHoop);
        }

        void LanternPost(float cx, float cz)
        {
            wood.Box(P(cx, 1.15f, cz), P(0.16f, 2.3f, 0.16f), Color.white);
            detail.Box(P(cx, 2.28f, cz), P(0.28f, 0.36f, 0.28f), C("ffe885"));
        }
    }
}
