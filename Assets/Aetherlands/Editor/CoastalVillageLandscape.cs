using System;
using System.Collections.Generic;
using UnityEngine;
using Rng = System.Random;

namespace Aetherlands.Coast.Editor
{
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

            // Picket Fences & Signposts
            Fence(-3.8f, 12.8f, -1.5f, 12.8f);
            Fence(1.5f, 12.8f, 3.8f, 12.8f);
            Fence(-5.8f, -12.6f, -2.0f, -12.6f);
            Fence(2.0f, -12.6f, 5.8f, -12.6f);
            Signpost(2.5f, -5.2f);
            Signpost(11.6f, -2.2f);

            // Lush Broadleaf Golden-Green Fantasy Trees (with hanging lanterns)
            BroadleafTree(P(-12.0f, 0f, -4.4f), 3.6f, hasLantern: true);
            BroadleafTree(P(-11.4f, 0f, 7.4f), 4.0f, hasLantern: false);
            BroadleafTree(P(11.8f, 0f, 6.2f), 3.9f, hasLantern: false);
            BroadleafTree(P(10.6f, 0f, -6.2f), 3.7f, hasLantern: true);
            BroadleafTree(P(4.6f, 0f, -10.2f), 3.5f, hasLantern: false);
            BroadleafTree(P(-4.8f, 0f, -10.4f), 3.6f, hasLantern: false);

            // Red-and-White Toadstool Mushrooms
            Toadstool(-10.8f, -2.8f);
            Toadstool(11.8f, 4.2f);
            Toadstool(5.8f, -8.8f);
            Toadstool(-6.2f, -8.6f);
            Toadstool(9.4f, -4.8f);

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

            Color[] wildflowerCols = { C("ffe96b"), C("ff7ea2"), C("ffffff"), C("7cd4ff") };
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
                for (int j = 0; j < 4; j++)
                {
                    var a = root + P(Range(-0.10f, 0.10f), 0f, Range(-0.10f, 0.10f));
                    float ht = Range(0.10f, 0.28f);
                    detail.Face(a, a + P(0.06f, 0f, 0f), a + P(0.10f, ht, 0.03f), a + P(0.05f, ht * 0.65f, 0f), j % 2 == 0 ? C("a3e056") : C("4a943d"));
                }
                if (i % 7 == 0)
                {
                    Color fCol = wildflowerCols[i % wildflowerCols.Length];
                    detail.Box(root + P(0f, 0.14f, 0f), P(0.14f, 0.10f, 0.14f), fCol);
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
        }

        void FlowerFountain(float cx, float cz)
        {
            // Outer stone curb + inner bright turquoise water basin
            rock.Tube(P(cx, 0f, cz), P(cx, 0.62f, cz), 1.38f, 1.42f, 14, Shade(0.92f, 1.0f));
            detail.Face(P(cx - 1.02f, 0.56f, cz - 1.02f), P(cx + 1.02f, 0.56f, cz - 1.02f), P(cx + 1.02f, 0.56f, cz + 1.02f), P(cx - 1.02f, 0.56f, cz + 1.02f), C("3cc4d8"));

            // Lush flower ring around the fountain rim (matching reference image!)
            Color[] petals = { C("ff6b7a"), C("ffd859"), C("ff9ed2"), C("8ae6ff"), C("ffffff") };
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2f * Mathf.PI / 14f;
                float fx = cx + Mathf.Cos(a) * 1.28f;
                float fz = cz + Mathf.Sin(a) * 1.28f;
                detail.Box(P(fx, 0.66f, fz), P(0.30f, 0.14f, 0.30f), C("4fa842"));
                detail.Box(P(fx, 0.76f, fz), P(0.18f, 0.14f, 0.18f), petals[i % petals.Length]);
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

            // Warm glowing golden windows + flowerboxes
            float wx1 = cx - w * 0.30f, wx2 = cx + w * 0.30f, wz = cz - d * 0.5f - 0.07f;
            wood.Box(P(wx1, 1.35f, wz), P(0.92f, 0.78f, 0.12f), Shade(0.7f, 0.75f));
            detail.Box(P(wx1, 1.35f, wz - 0.04f), P(0.72f, 0.58f, 0.08f), C("ffe885"));
            wood.Box(P(wx1, 0.86f, wz - 0.12f), P(0.92f, 0.22f, 0.24f), Shade(0.85f, 0.92f));
            detail.Box(P(wx1, 1.02f, wz - 0.12f), P(0.78f, 0.14f, 0.18f), C("ff7ea2"));

            wood.Box(P(wx2, 1.35f, wz), P(0.92f, 0.78f, 0.12f), Shade(0.7f, 0.75f));
            detail.Box(P(wx2, 1.35f, wz - 0.04f), P(0.72f, 0.58f, 0.08f), C("ffe885"));
            wood.Box(P(wx2, 0.86f, wz - 0.12f), P(0.92f, 0.22f, 0.24f), Shade(0.85f, 0.92f));
            detail.Box(P(wx2, 1.02f, wz - 0.12f), P(0.78f, 0.14f, 0.18f), C("ffd859"));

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
            wood.Box(P(cx, 0.08f, cz), P(w + 0.24f, 0.16f, d + 0.24f), Shade(0.75f, 0.84f));
            detail.Face(P(cx - w * 0.5f, 0.17f, cz - d * 0.5f), P(cx + w * 0.5f, 0.17f, cz - d * 0.5f), P(cx + w * 0.5f, 0.17f, cz + d * 0.5f), P(cx - w * 0.5f, 0.17f, cz + d * 0.5f), C("5c3a24"));
            for (int ix = -1; ix <= 1; ix++)
            {
                for (int iz = 0; iz <= 1; iz++)
                {
                    float px = cx + ix * 0.95f;
                    float pz = cz + (iz == 0 ? -0.45f : 0.45f);
                    detail.Box(P(px, 0.30f, pz), P(0.42f, 0.26f, 0.42f), C("4ea640"));
                    detail.Box(P(px, 0.44f, pz), P(0.18f, 0.14f, 0.18f), (ix + iz) % 2 == 0 ? C("ff7838") : C("ffd859"));
                }
            }
        }

        void FlowerBed(float cx, float cz, float w, float d)
        {
            wood.Box(P(cx, 0.08f, cz), P(w + 0.2f, 0.16f, d + 0.2f), Shade(0.8f, 0.88f));
            detail.Box(P(cx, 0.18f, cz), P(w, 0.08f, d), C("4fa842"));
            Color[] cols = { C("ff6b7a"), C("ffd859"), C("ffffff"), C("ff9ed2") };
            for (int i = 0; i < 4; i++)
            {
                float fx = Mathf.Lerp(cx - w * 0.35f, cx + w * 0.35f, i / 3f);
                detail.Box(P(fx, 0.28f, cz), P(0.22f, 0.16f, 0.22f), cols[i]);
            }
        }

        void BroadleafTree(Vector3 basePos, float h, bool hasLantern)
        {
            // Gnarled warm oak trunk
            wood.Tube(basePos, basePos + Vector3.up * (h * 0.52f), 0.34f, 0.22f, 7, Shade(0.80f, 0.90f));
            // Multi-tiered lush pixel canopy (deep shade -> mid emerald -> sunlit golden-lime crown)
            Vector3 c = basePos + Vector3.up * (h * 0.68f);
            detail.Box(c + P(0f, -0.15f, 0f), P(2.55f, 1.15f, 2.35f), C("2f6e38"));
            detail.Box(c + P(-0.35f, 0.35f, 0.15f), P(2.15f, 1.05f, 1.95f), C("4fa642"));
            detail.Box(c + P(0.40f, 0.25f, -0.20f), P(1.85f, 0.95f, 1.75f), C("68bd46"));
            detail.Box(c + P(0.05f, 0.85f, 0.05f), P(1.45f, 0.72f, 1.35f), C("a8de54"));
            if (hasLantern)
            {
                wood.Box(c + P(1.1f, -0.55f, -0.6f), P(0.10f, 0.45f, 0.10f), Color.white);
                detail.Box(c + P(1.1f, -0.82f, -0.6f), P(0.24f, 0.32f, 0.24f), C("ffe885"));
            }
        }

        void Toadstool(float cx, float cz)
        {
            detail.Box(P(cx, 0.10f, cz), P(0.14f, 0.20f, 0.14f), C("faf0dc"));
            detail.Box(P(cx, 0.24f, cz), P(0.32f, 0.16f, 0.32f), C("d6453a"));
            detail.Box(P(cx - 0.08f, 0.33f, cz), P(0.08f, 0.04f, 0.08f), C("ffffff"));
            detail.Box(P(cx + 0.07f, 0.33f, cz - 0.05f), P(0.08f, 0.04f, 0.08f), C("ffffff"));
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
            wood.Tube(P(cx, 0f, cz), P(cx, h, cz), 0.36f, 0.34f, 8, Shade(0.85f, 0.95f));
        }

        void LanternPost(float cx, float cz)
        {
            wood.Box(P(cx, 1.15f, cz), P(0.16f, 2.3f, 0.16f), Color.white);
            detail.Box(P(cx, 2.28f, cz), P(0.28f, 0.36f, 0.28f), C("ffe885"));
        }
    }
}
