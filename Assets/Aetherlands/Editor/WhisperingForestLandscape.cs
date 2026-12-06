using System;
using System.Collections.Generic;
using UnityEngine;
using Rng = System.Random;

namespace Aetherlands.Coast.Editor
{
    /// <summary>
    /// Deterministic procedural 2.5D mesh builder for 12_WhisperingForest (Milestone M3).
    /// Shares the exact 7 coastal surface materials (<= 7 static draw calls) and renders a lush
    /// highland forest island with a waterfall & turquoise pond, wooden footbridge, Waterwheel Mill,
    /// Ancient Stone Ruins with glowing cyan monument, Crystal Mine Entrance, Campfire & Tent grove,
    /// broadleaf golden-green trees with hanging lanterns, toadstools, wildflowers, and winding trails.
    /// </summary>
    public sealed class WhisperingForestLandscape
    {
        public readonly Dictionary<string, CoastalMesh> surfaces = new Dictionary<string, CoastalMesh>();
        public readonly List<Vector3> ForestTreeAnchors = new List<Vector3>();
        public readonly List<Vector3> FernAnchors = new List<Vector3>();
        public readonly List<Vector3> MushroomAnchors = new List<Vector3>();
        public readonly List<Vector3> CrystalAnchors = new List<Vector3>();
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
        Color Shade(float lo = 0.84f, float hi = 1f) { float s = Range(lo, hi); return new Color(s, s, s); }
        Color Tint(Color baseCol, float lo = 0.88f, float hi = 1.0f) { float s = Range(lo, hi); return new Color(baseCol.r * s, baseCol.g * s, baseCol.b * s, 1f); }

        public WhisperingForestLandscape(int seed = 9531)
        {
            random = new Rng(seed);
            foreach (var name in new[] { "Wood", "Stone", "Grass", "Roof", "Sand", "Plaster", "Plain" })
            {
                surfaces.Add(name, new CoastalMesh());
            }

            // Deep seabed
            sand.Face(P(-90f, -4f, -90f), P(-90f, -4f, 90f), P(90f, -4f, 90f), P(90f, -4f, -90f), Color.white);

            // Main terraced highland forest island (rx = 18.0, rz = 16.5) + 4 offshore islands
            Island(0f, 0f, 18.0f, 16.5f, 0f, scatterFoliage: true);
            Island(-26f, -11f, 4.6f, 3.6f, -0.7f, scatterFoliage: false);
            Island(27f, 10f, 5.0f, 3.8f, -0.5f, scatterFoliage: false);
            Island(26f, -12f, 4.2f, 3.2f, -1.0f, scatterFoliage: false);
            Island(-25f, 14f, 5.4f, 4.2f, 0.6f, scatterFoliage: false);

            // Winding sandy-cobble trails connecting all landmarks and portals
            BuildForestTrails();

            // Stream/waterfall ridge, turquoise pond, lily pads & wooden footbridge
            BuildWaterfallAndPond();
            BuildWoodenFootbridge();

            // West bank: Cozy Waterwheel Mill cottage + fence & barrels
            BuildWaterwheelMill(-9.8f, 3.6f);

            // East-central clearing: Ancient Stone Ruins + glowing cyan crystal monument
            BuildAncientStoneRuins(9.2f, 2.2f);

            // Southeast cliffside: Crystal Mine Entrance + crystal clusters + mine cart & crates
            BuildCrystalMineEntrance(9.6f, -8.2f);

            // Northwest grove: Adventurer campfire & canvas tent clearing
            BuildCampfireGrove(-9.6f, 10.2f);

            // South Portal Archway (back to Coastal Village) & North Boss Gate (M6)
            BuildSouthPortalArch(0f, -14.8f);
            BuildNorthBossGate(0f, 14.8f);

            // Export deterministic HD-2D PixelFoliageProp anchors for ancient forest trees, crystals & lantern lights
            BuildForestTrees();
            PopulateForestLightingAndCrystalAnchors();
        }

        void Island(float x, float z, float rx, float rz, float top, bool scatterFoliage)
        {
            int steps = 56;
            var rings = new Vector3[6, steps];
            var center = P(x, top, z);
            float[] widths = { 1.30f, 1.25f, 1.14f, 1.09f, 1.015f, 1f };
            float[] levels = { -4.4f, -2.65f, -2.42f, -1.12f, -0.96f, 0f };
            Color[] cliffTints = { C("7a6855"), C("8d765c"), C("9b8164"), C("a48a6b"), C("8e7e68") };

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
                    rock.Face(rings[k, i], rings[k + 1, i], rings[k + 1, j], rings[k, j], Tint(cliffTints[k], 0.84f, 1.0f));
                }

                // Bright lime-emerald highland grass top + overhang skirt
                grass.Face(center, rings[5, j], rings[5, i], center, Tint(C("a8d868"), 0.92f, 1.0f));
                var rim = rings[5, i];
                grass.Face(rim, rings[5, j], rings[5, j] - Vector3.up * 0.14f, rim - Vector3.up * 0.20f, Tint(C("88c456"), 0.88f, 1.0f));

                Vector3 radial = (rim - center).normalized;
                if (i % 2 == 0)
                {
                    var edge = (rings[5, j] - rim) * 0.48f;
                    var lip = rim + radial * 0.04f;
                    grass.Face(lip + Vector3.up * 0.01f, lip + edge, lip + edge * 0.72f - Vector3.up * 0.34f, lip + edge * 0.25f - Vector3.up * 0.20f, C("b6e074"));
                }

                Vector3 Shoal(int index, float spread, float level)
                {
                    var p = rings[5, index];
                    return P(x + (p.x - x) * spread, level, z + (p.z - z) * spread);
                }
                sand.Face(Shoal(i, 1.12f, -2.2f), Shoal(j, 1.12f, -2.2f), Shoal(j, 1.72f, -3.64f), Shoal(i, 1.72f, -3.64f), Shade(0.72f, 0.84f), -0.55f);

                for (int n = 0; n < 2; n++)
                {
                    var foot = Vector3.Lerp(rim, rings[5, j], n * 0.49f) + radial * Range(0.14f, 0.42f);
                    rock.Tube(foot - Vector3.up * Range(1.65f, 2.25f), foot - Vector3.up * Range(0.25f, 0.8f), Range(0.30f, 0.52f), Range(0.24f, 0.44f), 6, Tint(C("8f7b65"), 0.78f, 0.98f));
                }
            }

            if (!scatterFoliage) return;

            // Scatter subtle grass tufts + export deterministic PixelFoliageProp fern & toadstool anchors
            for (int i = 0; i < 240; i++)
            {
                float dx = Range(-1f, 1f), dz = Range(-1f, 1f);
                if (dx * dx + dz * dz > 0.86f) continue;
                float wx = dx * rx, wz = dz * rz;

                // Keep central pond, trails, and landmark pads clean
                if (Mathf.Abs(wx) < 2.2f) continue;
                if (wx > -5.5f && wx < 3.5f && wz > 1.2f && wz < 10.6f) continue;
                if (wx < -6.5f && wx > -13.2f && wz > 0.8f && wz < 6.4f) continue;
                if (wx > 5.4f && wx < 13.0f && wz > -1.4f && wz < 5.8f) continue;
                if (wx > 6.2f && wx < 13.2f && wz > -11.4f && wz < -5.2f) continue;
                if (wx < -6.6f && wx > -13.2f && wz > 7.4f && wz < 13.2f) continue;

                var root = P(wx, 0.02f, wz);
                for (int j = 0; j < 3; j++)
                {
                    var a = root + P(Range(-0.10f, 0.10f), 0f, Range(-0.10f, 0.10f));
                    float ht = Range(0.10f, 0.24f);
                    detail.Face(a, a + P(0.06f, 0f, 0f), a + P(0.095f, ht, 0.035f), a + P(0.05f, ht * 0.65f, 0f), j % 2 == 0 ? C("a6d660") : C("4e9450"));
                }

                if (i % 6 == 0 && FernAnchors.Count < 26)
                {
                    FernAnchors.Add(P(wx, 0f, wz));
                }
                else if (i % 11 == 0 && MushroomAnchors.Count < 14)
                {
                    MushroomAnchors.Add(P(wx, 0f, wz));
                }
            }
        }

        void BuildForestTrails()
        {
            // Main south-to-bridge trail
            TrailStrip(P(0f, 0.014f, -14.8f), P(0f, 0.014f, 1.8f), 2.7f, 12);
            // North trail from footbridge around waterfall east flank to North Boss Gate
            TrailStrip(P(0f, 0.014f, 6.4f), P(2.4f, 0.014f, 9.6f), 2.4f, 5);
            TrailStrip(P(2.4f, 0.014f, 9.6f), P(0f, 0.014f, 14.8f), 2.5f, 6);
            // West branch to Waterwheel Mill & Northwest Campfire Grove
            TrailStrip(P(0f, 0.014f, -3.5f), P(-9.2f, 0.014f, 0.8f), 2.2f, 8);
            TrailStrip(P(-9.2f, 0.014f, 0.8f), P(-8.6f, 0.014f, 8.8f), 1.9f, 7);
            // East branch to Ancient Stone Ruins
            TrailStrip(P(0f, 0.014f, -3.5f), P(6.6f, 0.014f, 1.6f), 2.2f, 7);
            // Southeast branch to Crystal Mine Entrance
            TrailStrip(P(0f, 0.014f, -3.5f), P(8.4f, 0.014f, -7.2f), 2.1f, 7);

            // Mossy stone flagstones & border curbing around central crossroads (0, -3.5)
            Color mossyStone = C("94a692");
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2f * Mathf.PI / 14f;
                float r = Range(0.55f, 1.75f);
                float sx = Mathf.Cos(a) * r;
                float sz = -3.5f + Mathf.Sin(a) * r;
                rock.Box(P(sx, 0.020f, sz), P(Range(0.42f, 0.68f), 0.045f, Range(0.36f, 0.58f)), Tint(mossyStone, 0.86f, 1.0f));
            }
            // Outer stone curb ring framing the crossroads hub (with openings along trails)
            for (int i = 0; i < 20; i++)
            {
                float a = i * 2f * Mathf.PI / 20f;
                float cx = Mathf.Cos(a) * 2.55f;
                float cz = -3.5f + Mathf.Sin(a) * 2.45f;
                // Leave openings for the main N/S and E/W branches
                if (Mathf.Abs(cx) < 1.25f) continue;
                if (Mathf.Abs(cz - (-3.5f)) < 0.85f && cx > 0f) continue;
                rock.Box(P(cx, 0.042f, cz), P(Range(0.38f, 0.56f), 0.085f, Range(0.32f, 0.48f)), Tint(C("8a9c88"), 0.84f, 0.98f));
            }
            // Staggered mossy stone border curbing along the main south-to-bridge trail
            for (float z = -13.8f; z <= 1.0f; z += 1.25f)
            {
                if (z > -5.6f && z < -1.2f) continue; // crossroads clearing
                float jL = Range(-0.10f, 0.10f);
                float jR = Range(-0.10f, 0.10f);
                rock.Box(P(-1.52f + jL, 0.042f, z), P(0.32f, 0.085f, Range(0.68f, 0.94f)), Tint(mossyStone, 0.85f, 0.98f));
                rock.Box(P(1.52f + jR, 0.042f, z), P(0.32f, 0.085f, Range(0.68f, 0.94f)), Tint(mossyStone, 0.85f, 0.98f));
            }
        }

        void TrailStrip(Vector3 start, Vector3 end, float width, int segs)
        {
            Vector3 dir = (end - start).normalized;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x) * (width * 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float sway0 = Mathf.Sin(t0 * Mathf.PI * 2f) * 0.22f;
                float sway1 = Mathf.Sin(t1 * Mathf.PI * 2f) * 0.22f;
                Vector3 c0 = Vector3.Lerp(start, end, t0) + side * sway0;
                Vector3 c1 = Vector3.Lerp(start, end, t1) + side * sway1;
                sand.Face(c0 + side, c1 + side, c1 - side, c0 - side, Shade(0.90f, 0.98f), -0.55f);
            }
        }

        void BuildWaterfallAndPond()
        {
            // Raised rocky waterfall cliff ridge at north-central-west (-2.2, z=8.0..10.4)
            rock.Box(P(-2.2f, 1.25f, 9.2f), P(5.2f, 2.5f, 2.4f), Tint(C("8a7c6e"), 0.85f, 0.95f));
            rock.Tube(P(-4.6f, 0f, 8.8f), P(-4.5f, 2.1f, 8.8f), 0.95f, 0.72f, 7, Tint(C("827568")));
            rock.Tube(P(0.4f, 0f, 9.0f), P(0.3f, 2.25f, 9.0f), 0.90f, 0.68f, 7, Tint(C("827568")));
            grass.Box(P(-2.2f, 2.55f, 9.2f), P(5.4f, 0.22f, 2.6f), C("8fd05b"));

            // Upper stream trough feeding the waterfall
            detail.Face(P(-3.1f, 2.68f, 8.0f), P(-3.1f, 2.68f, 10.4f), P(-1.3f, 2.68f, 10.4f), P(-1.3f, 2.68f, 8.0f), C("4cc7c9"));

            // Vertical waterfall cascade + white foam ribbons
            detail.Face(P(-3.0f, 0.04f, 7.92f), P(-3.0f, 2.65f, 7.96f), P(-1.4f, 2.65f, 7.96f), P(-1.4f, 0.04f, 7.92f), C("5cd8de"));
            detail.Face(P(-2.8f, 0.06f, 7.88f), P(-2.8f, 2.62f, 7.92f), P(-2.45f, 2.62f, 7.92f), P(-2.45f, 0.06f, 7.88f), C("e8fbff"));
            detail.Face(P(-1.95f, 0.06f, 7.88f), P(-1.95f, 2.62f, 7.92f), P(-1.62f, 2.62f, 7.92f), P(-1.62f, 0.06f, 7.88f), C("e8fbff"));

            // Waterfall splash foam cloud at base
            for (int i = 0; i < 6; i++)
            {
                float fx = -3.1f + i * 0.36f;
                detail.Tube(P(fx, 0.03f, 7.65f), P(fx, 0.28f + (i % 2) * 0.14f, 7.65f), 0.32f, 0.18f, 6, C("eefcff"));
            }

            // Turquoise pond & mill-race stream channel
            detail.Face(P(-4.6f, 0.03f, 2.2f), P(-4.6f, 0.03f, 7.9f), P(2.4f, 0.03f, 7.9f), P(2.4f, 0.03f, 2.2f), C("38b2b8"));
            detail.Face(P(-3.6f, 0.036f, 3.0f), P(-3.6f, 0.036f, 7.2f), P(1.6f, 0.036f, 7.2f), P(1.6f, 0.036f, 3.0f), C("2d95a1"));
            // Stream channel extending west toward the Waterwheel Mill
            detail.Face(P(-7.2f, 0.03f, 2.6f), P(-7.2f, 0.03f, 4.7f), P(-4.5f, 0.03f, 4.7f), P(-4.5f, 0.03f, 2.6f), C("3cb5bb"));

            // Rocky pond bank boulders
            Vector3[] bankRocks =
            {
                P(-4.7f, 0f, 2.3f), P(-4.8f, 0f, 5.4f), P(-4.4f, 0f, 7.4f),
                P(2.5f, 0f, 2.6f), P(2.6f, 0f, 5.2f), P(2.2f, 0f, 7.4f),
                P(-2.2f, 0f, 2.1f), P(1.8f, 0f, 2.1f)
            };
            for (int i = 0; i < bankRocks.Length; i++)
            {
                float h = Range(0.28f, 0.56f);
                rock.Tube(bankRocks[i], bankRocks[i] + Vector3.up * h, Range(0.32f, 0.52f), Range(0.20f, 0.36f), 6, Shade(0.76f, 0.92f));
            }

            // Floating lily pads & lotus blossoms on the turquoise pond
            Vector3[] pads =
            {
                P(-3.4f, 0.048f, 3.4f), P(-2.8f, 0.048f, 4.2f), P(-3.8f, 0.048f, 5.8f),
                P(-2.5f, 0.048f, 6.4f), P(1.6f, 0.048f, 3.6f), P(1.8f, 0.048f, 5.8f)
            };
            for (int i = 0; i < pads.Length; i++)
            {
                detail.Tube(pads[i], pads[i] + Vector3.up * 0.025f, 0.28f, 0.28f, 7, i % 2 == 0 ? C("54a84e") : C("6cc258"));
                if (i % 2 == 0)
                {
                    detail.Tube(pads[i] + Vector3.up * 0.025f, pads[i] + Vector3.up * 0.11f, 0.09f, 0.03f, 5, C("f9b4c8"));
                }
            }
        }

        void BuildWoodenFootbridge()
        {
            // Arched wooden footbridge spanning the pond at x = -1.45..+1.45, z = 1.8..6.6
            int planks = 18;
            for (int i = 0; i < planks; i++)
            {
                float t = i / (float)(planks - 1);
                float z = Mathf.Lerp(1.8f, 6.6f, t);
                float archY = 0.06f + Mathf.Sin(t * Mathf.PI) * 0.20f;
                wood.Box(P(0f, archY, z), P(2.9f, 0.12f, 0.24f), Shade(0.84f, 0.98f));
            }

            // Side posts and wooden railings
            foreach (float side in new[] { -1.42f, 1.42f })
            {
                for (int i = 0; i <= 4; i++)
                {
                    float t = i / 4f;
                    float z = Mathf.Lerp(1.85f, 6.55f, t);
                    float baseY = 0.05f + Mathf.Sin(t * Mathf.PI) * 0.20f;
                    wood.Box(P(side, baseY + 0.42f, z), P(0.14f, 0.90f, 0.14f), Color.white);
                    if (i < 4)
                    {
                        float tNext = (i + 1) / 4f;
                        float zNext = Mathf.Lerp(1.85f, 6.55f, tNext);
                        float nextY = 0.05f + Mathf.Sin(tNext * Mathf.PI) * 0.20f;
                        wood.Beam(P(side, baseY + 0.72f, z), P(side, nextY + 0.72f, zNext), 0.10f, 0.10f, Color.white);
                        wood.Beam(P(side, baseY + 0.36f, z), P(side, nextY + 0.36f, zNext), 0.08f, 0.08f, Shade(0.85f, 0.94f));
                    }
                }
            }

            // Warm lantern posts at south bridgehead
            LanternPost(-1.75f, 1.45f);
            LanternPost(1.75f, 1.45f);
        }

        void BuildWaterwheelMill(float cx, float cz)
        {
            float w = 5.0f, d = 3.8f, wallH = 2.45f;
            plaster.Box(P(cx, wallH * 0.5f, cz), P(w, wallH, d), Color.white);

            // Timber corner framing
            float hx = w * 0.5f + 0.06f, hz = d * 0.5f + 0.06f;
            wood.Box(P(cx - hx, wallH * 0.5f, cz - hz), P(0.24f, wallH, 0.24f), Color.white);
            wood.Box(P(cx + hx, wallH * 0.5f, cz - hz), P(0.24f, wallH, 0.24f), Color.white);
            wood.Box(P(cx - hx, wallH * 0.5f, cz + hz), P(0.24f, wallH, 0.24f), Color.white);
            wood.Box(P(cx + hx, wallH * 0.5f, cz + hz), P(0.24f, wallH, 0.24f), Color.white);

            // Front door & warm glowing windows
            wood.Box(P(cx, 0.92f, cz - d * 0.5f - 0.06f), P(1.05f, 1.84f, 0.14f), Shade(0.75f, 0.84f));
            detail.Box(P(cx - 1.55f, 1.42f, cz - d * 0.5f - 0.07f), P(0.78f, 0.72f, 0.10f), C("ffe07d"));
            detail.Box(P(cx + 1.55f, 1.42f, cz - d * 0.5f - 0.07f), P(0.78f, 0.72f, 0.10f), C("ffe07d"));
            wood.Box(P(cx - 1.55f, 1.42f, cz - d * 0.5f - 0.11f), P(0.84f, 0.08f, 0.08f), Color.white);
            wood.Box(P(cx + 1.55f, 1.42f, cz - d * 0.5f - 0.11f), P(0.84f, 0.08f, 0.08f), Color.white);

            // Teal shingle roof
            float rx = w * 0.5f + 0.48f, rz = d * 0.5f + 0.48f, peakY = wallH + 2.05f;
            roof.Face(P(cx - rx, wallH - 0.12f, cz - rz), P(cx, peakY, cz - rz), P(cx, peakY, cz + rz), P(cx - rx, wallH - 0.12f, cz + rz), C("469b98"));
            roof.Face(P(cx, peakY, cz - rz), P(cx + rx, wallH - 0.12f, cz - rz), P(cx + rx, wallH - 0.12f, cz + rz), P(cx, peakY, cz + rz), C("367d7b"));
            plaster.Face(P(cx - w * 0.5f, wallH, cz - d * 0.5f), P(cx + w * 0.5f, wallH, cz - d * 0.5f), P(cx, peakY - 0.15f, cz - d * 0.5f), P(cx, peakY - 0.15f, cz - d * 0.5f), Color.white);
            wood.Box(P(cx, peakY + 0.05f, cz), P(0.24f, 0.22f, d + 1.0f), Color.white);

            // Stone chimney
            rock.Box(P(cx - 1.4f, peakY - 0.15f, cz + 0.9f), P(0.68f, 1.85f, 0.68f), Shade(0.80f, 0.90f));

            // Wooden Waterwheel mounted on the east stream-facing wall
            float wheelX = cx + w * 0.5f + 0.36f;
            float wheelY = 1.18f;
            float wheelR = 1.15f;
            wood.Tube(P(cx + w * 0.5f, wheelY, cz), P(wheelX + 0.26f, wheelY, cz), 0.14f, 0.14f, 8, Shade(0.74f, 0.84f));
            int spokes = 8;
            for (int i = 0; i < spokes; i++)
            {
                float a0 = i * 2f * Mathf.PI / spokes;
                float a1 = (i + 1) * 2f * Mathf.PI / spokes;
                Vector3 r0 = P(wheelX, wheelY + Mathf.Sin(a0) * wheelR, cz + Mathf.Cos(a0) * wheelR);
                Vector3 r1 = P(wheelX, wheelY + Mathf.Sin(a1) * wheelR, cz + Mathf.Cos(a1) * wheelR);
                wood.Beam(P(wheelX, wheelY, cz), r0, 0.09f, 0.09f, Shade(0.84f, 0.94f));
                wood.Beam(r0, r1, 0.14f, 0.22f, Shade(0.80f, 0.90f));
                // Paddle blade
                wood.Box(r0 + P(0.06f, 0f, 0f), P(0.36f, 0.14f, 0.24f), Shade(0.75f, 0.85f));
            }

            // Mill yard wooden fence & barrels
            Fence(cx - 3.0f, cz - 2.4f, cx - 1.1f, cz - 2.4f);
            Barrel(cx - 2.85f, cz - 1.55f, 0.88f);
            Barrel(cx - 2.85f, cz - 0.72f, 0.76f);
            Barrel(cx + 1.85f, cz - 2.35f, 0.84f);
        }

        void BuildAncientStoneRuins(float cx, float cz)
        {
            // Stepped mossy stone dais
            rock.Box(P(cx, 0.08f, cz), P(6.0f, 0.16f, 5.4f), Tint(C("9ca89c"), 0.90f, 0.98f));
            rock.Box(P(cx, 0.20f, cz), P(4.4f, 0.14f, 3.8f), Tint(C("a8b4a6"), 0.90f, 0.98f));

            // 4 broken stone pillars around the dais corners
            Vector3[] pillars =
            {
                P(cx - 2.2f, 0.16f, cz - 1.9f),
                P(cx + 2.2f, 0.16f, cz - 1.9f),
                P(cx - 2.2f, 0.16f, cz + 1.9f),
                P(cx + 2.2f, 0.16f, cz + 1.9f)
            };
            float[] heights = { 2.4f, 1.55f, 1.95f, 2.75f };
            for (int i = 0; i < pillars.Length; i++)
            {
                rock.Box(pillars[i] + Vector3.up * 0.14f, P(0.72f, 0.28f, 0.72f), Shade(0.84f, 0.92f));
                rock.Tube(pillars[i] + Vector3.up * 0.28f, pillars[i] + Vector3.up * heights[i], 0.28f, 0.25f, 8, Shade(0.86f, 0.96f));
                if (i == 0 || i == 3)
                {
                    rock.Box(pillars[i] + Vector3.up * (heights[i] + 0.10f), P(0.68f, 0.20f, 0.68f), Shade(0.82f, 0.90f));
                }
            }

            // Fallen stone column segment on the east side
            rock.Tube(P(cx + 2.6f, 0.24f, cz - 0.3f), P(cx + 3.5f, 0.24f, cz + 0.4f), 0.24f, 0.24f, 8, Shade(0.80f, 0.90f));

            // Glowing Cyan Crystal Monument at center of ruins
            rock.Box(P(cx, 0.56f, cz), P(1.35f, 0.58f, 1.35f), Tint(C("88968f")));
            detail.Tube(P(cx, 0.84f, cz), P(cx, 2.45f, cz), 0.38f, 0.05f, 6, C("58ecff"));
            detail.Tube(P(cx - 0.34f, 0.84f, cz - 0.16f), P(cx - 0.50f, 1.72f, cz - 0.24f), 0.18f, 0.03f, 5, C("38c8e8"));
            detail.Tube(P(cx + 0.32f, 0.84f, cz + 0.18f), P(cx + 0.48f, 1.66f, cz + 0.26f), 0.17f, 0.03f, 5, C("7ef6ff"));
        }

        void BuildCrystalMineEntrance(float cx, float cz)
        {
            // Rocky cliff mound behind the mine tunnel
            rock.Box(P(cx + 0.4f, 1.55f, cz - 0.8f), P(4.8f, 3.1f, 3.2f), Tint(C("7e7268"), 0.82f, 0.94f));
            rock.Tube(P(cx - 2.1f, 0f, cz - 0.7f), P(cx - 1.9f, 2.5f, cz - 0.7f), 1.0f, 0.68f, 7, Tint(C("786c62")));
            rock.Tube(P(cx + 2.6f, 0f, cz - 0.6f), P(cx + 2.4f, 2.6f, cz - 0.6f), 1.05f, 0.70f, 7, Tint(C("786c62")));
            grass.Box(P(cx + 0.4f, 3.12f, cz - 0.8f), P(4.6f, 0.24f, 3.0f), C("80be52"));

            // Dark tunnel recess + sturdy timber support frame facing northwest/north
            detail.Box(P(cx, 1.15f, cz + 0.72f), P(2.0f, 2.25f, 0.24f), C("191c26"));
            wood.Box(P(cx - 1.10f, 1.20f, cz + 0.88f), P(0.28f, 2.4f, 0.30f), Color.white);
            wood.Box(P(cx + 1.10f, 1.20f, cz + 0.88f), P(0.28f, 2.4f, 0.30f), Color.white);
            wood.Box(P(cx, 2.36f, cz + 0.88f), P(2.65f, 0.30f, 0.36f), Color.white);
            detail.Box(P(cx, 2.02f, cz + 1.02f), P(0.24f, 0.30f, 0.24f), C("ffe885"));

            // Export GlowingCrystalSpire anchors flanking the mine entrance (rendered via PixelFoliageProp)
            CrystalAnchors.Add(P(cx - 1.85f, 0f, cz + 1.10f));
            CrystalAnchors.Add(P(cx + 1.75f, 0f, cz + 1.15f));

            // Wooden mine cart & supply crates on short rail ties
            for (int i = 0; i < 4; i++)
            {
                wood.Box(P(cx - 0.4f, 0.03f, cz + 1.3f + i * 0.48f), P(1.05f, 0.06f, 0.12f), Shade(0.75f, 0.85f));
            }
            wood.Box(P(cx - 0.4f, 0.46f, cz + 2.25f), P(0.95f, 0.56f, 1.25f), Shade(0.84f, 0.94f));
            detail.Tube(P(cx - 0.45f, 0.74f, cz + 2.15f), P(cx - 0.30f, 1.08f, cz + 2.25f), 0.18f, 0.04f, 5, C("58d8ff"));
            wood.Box(P(cx + 1.15f, 0.32f, cz + 2.05f), P(0.68f, 0.64f, 0.68f), Shade(0.86f, 0.95f));
        }

        void BuildCampfireGrove(float cx, float cz)
        {
            // Canvas A-frame tent at (-10.8, 10.8)
            float tx = cx - 1.2f, tz = cz + 0.6f;
            wood.Box(P(tx, 0.85f, tz - 1.05f), P(0.12f, 1.7f, 0.12f), Color.white);
            wood.Box(P(tx, 0.85f, tz + 1.05f), P(0.12f, 1.7f, 0.12f), Color.white);
            detail.Face(P(tx - 1.25f, 0.02f, tz - 1.05f), P(tx, 1.72f, tz - 1.05f), P(tx, 1.72f, tz + 1.05f), P(tx - 1.25f, 0.02f, tz + 1.05f), C("eed8a0"));
            detail.Face(P(tx, 1.72f, tz - 1.05f), P(tx + 1.25f, 0.02f, tz - 1.05f), P(tx + 1.25f, 0.02f, tz + 1.05f), P(tx, 1.72f, tz + 1.05f), C("3b8e8b"));
            detail.Face(P(tx - 1.20f, 0.02f, tz + 1.05f), P(tx + 1.20f, 0.02f, tz + 1.05f), P(tx, 1.70f, tz + 1.05f), P(tx, 1.70f, tz + 1.05f), C("d9c28a"));

            // Stone-ringed campfire at (-8.4, 9.6)
            float fx = cx + 1.2f, fz = cz - 0.6f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 2f * Mathf.PI / 8f;
                rock.Box(P(fx + Mathf.Cos(a) * 0.52f, 0.10f, fz + Mathf.Sin(a) * 0.52f), P(0.24f, 0.20f, 0.24f), Shade(0.78f, 0.92f));
            }
            wood.Beam(P(fx - 0.32f, 0.10f, fz - 0.18f), P(fx + 0.32f, 0.16f, fz + 0.18f), 0.12f, 0.12f, Shade(0.55f, 0.68f));
            wood.Beam(P(fx - 0.28f, 0.10f, fz + 0.22f), P(fx + 0.28f, 0.16f, fz - 0.22f), 0.12f, 0.12f, Shade(0.55f, 0.68f));
            detail.Tube(P(fx, 0.14f, fz), P(fx, 0.72f, fz), 0.24f, 0.03f, 6, C("ff8c38"));
            detail.Tube(P(fx, 0.18f, fz), P(fx + 0.05f, 0.56f, fz - 0.04f), 0.14f, 0.02f, 5, C("ffe570"));

            // Sitting log bench
            wood.Tube(P(fx + 0.85f, 0.22f, fz - 0.65f), P(fx + 1.45f, 0.22f, fz + 0.55f), 0.20f, 0.19f, 7, Shade(0.80f, 0.90f));
        }

        void BuildSouthPortalArch(float cx, float cz)
        {
            wood.Box(P(cx - 1.85f, 1.50f, cz), P(0.30f, 3.0f, 0.30f), Color.white);
            wood.Box(P(cx + 1.85f, 1.50f, cz), P(0.30f, 3.0f, 0.30f), Color.white);
            wood.Box(P(cx, 2.85f, cz), P(4.3f, 0.30f, 0.36f), Color.white);
            detail.Box(P(cx - 1.32f, 2.34f, cz), P(0.28f, 0.38f, 0.28f), C("ffe885"));
            detail.Box(P(cx + 1.32f, 2.34f, cz), P(0.28f, 0.38f, 0.28f), C("ffe885"));
        }

        void BuildNorthBossGate(float cx, float cz)
        {
            // Imposing mossy stone gate for Milestone M6 Sunken Reef Boss Arena
            rock.Box(P(cx - 2.15f, 1.75f, cz), P(0.85f, 3.5f, 0.85f), Tint(C("849188")));
            rock.Box(P(cx + 2.15f, 1.75f, cz), P(0.85f, 3.5f, 0.85f), Tint(C("849188")));
            rock.Box(P(cx, 3.45f, cz), P(5.4f, 0.65f, 0.95f), Tint(C("7b8980")));
            detail.Tube(P(cx, 3.78f, cz), P(cx, 4.45f, cz), 0.28f, 0.04f, 6, C("58ecff"));
            // Locked timber crossbar
            wood.Box(P(cx, 1.35f, cz - 0.15f), P(3.6f, 0.24f, 0.20f), Shade(0.75f, 0.85f));
        }

        void BuildForestTrees()
        {
            Vector3[] treeSpots =
            {
                P(-14.6f, 0f, -5.8f), P(-13.8f, 0f, -9.8f), P(-9.8f, 0f, -12.6f), P(-5.4f, 0f, -13.6f),
                P(5.6f, 0f, -13.4f), P(10.8f, 0f, -12.2f), P(14.8f, 0f, -7.8f), P(15.2f, 0f, -1.8f),
                P(14.8f, 0f, 3.6f), P(13.4f, 0f, 8.8f), P(9.4f, 0f, 12.2f), P(4.8f, 0f, 13.4f),
                P(-4.6f, 0f, 13.8f), P(-13.8f, 0f, 9.6f), P(-14.8f, 0f, 4.4f), P(-15.0f, 0f, -0.4f),
                P(-6.6f, 0f, -3.6f), P(4.4f, 0f, -2.6f), P(6.6f, 0f, 9.4f), P(-2.8f, 0f, -10.8f)
            };

            for (int i = 0; i < treeSpots.Length; i++)
            {
                ForestTreeAnchors.Add(treeSpots[i]);
            }

            // Lush HD-2D berry/leaf shrubs flanking the South entrance, Mill yard, and forest clearings
            Vector3[] bushSpots =
            {
                P(-2.9f, 0f, -13.2f), P(2.9f, 0f, -13.2f),
                P(-4.2f, 0f, -9.8f), P(3.8f, 0f, -9.6f),
                P(-12.6f, 0f, 1.4f), P(-6.8f, 0f, 5.4f),
                P(5.2f, 0f, 3.8f), P(12.8f, 0f, 1.8f)
            };
            for (int i = 0; i < bushSpots.Length; i++)
            {
                PropAnchors.Add(new PixelFoliageAnchor(
                    PixelFoliageKind.GardenBush,
                    bushSpots[i],
                    i % 3,
                    Range(0.90f, 1.08f)));
            }
        }

        void PopulateForestLightingAndCrystalAnchors()
        {
            // GlowingCrystalSpire anchors around Ancient Stone Ruins & North Boss Gate
            CrystalAnchors.Add(P(7.4f, 0f, 3.6f));
            CrystalAnchors.Add(P(11.0f, 0f, 0.6f));
            CrystalAnchors.Add(P(-3.1f, 0f, 14.3f));
            CrystalAnchors.Add(P(3.1f, 0f, 14.3f));

            // Warm golden lantern light positions (South Portal, Footbridge lanterns, Campfire, Crystal Mine, Mill)
            LanternLightPositions.Add(P(0f, 2.34f, -14.8f));
            LanternLightPositions.Add(P(-1.75f, 2.35f, 1.45f));
            LanternLightPositions.Add(P(1.75f, 2.35f, 1.45f));
            LanternLightPositions.Add(P(-8.4f, 0.85f, 9.6f));
            LanternLightPositions.Add(P(9.6f, 2.02f, -7.18f));
            LanternLightPositions.Add(P(-9.8f, 1.85f, 1.4f));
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
