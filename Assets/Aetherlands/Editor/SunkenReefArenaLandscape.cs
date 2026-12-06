using System;
using System.Collections.Generic;
using UnityEngine;
using Rng = System.Random;

namespace Aetherlands.Coast.Editor
{
    /// <summary>
    /// Collider box metadata emitted by SunkenReefArenaLandscape so CoastalMultiSceneBaker
    /// can bake 13_SunkenReefArena.unity deterministically in a single call.
    /// </summary>
    public readonly struct ArenaColliderBox
    {
        public readonly string Name;
        public readonly Vector3 Center;
        public readonly Vector3 Size;
        public readonly bool IsWalkable;

        public ArenaColliderBox(string name, Vector3 center, Vector3 size, bool isWalkable)
        {
            Name = name;
            Center = center;
            Size = size;
            IsWalkable = isWalkable;
        }
    }

    /// <summary>
    /// Deterministic procedural 2.5D mesh builder for 13_SunkenReefArena (Milestone M6 Boss Arena).
    /// Shares the exact 7 coastal surface materials (<= 7 static draw calls) and constructs a dramatic
    /// circular sunken coral &amp; carved sea-stone amphitheater island (~26m x 22m walkable):
    /// - Clear central 10m-radius sunken stone battle ring with concentric inlaid rings &amp; compass spokes
    /// - Turquoise tidepool pockets and vibrant coral spires along the outer amphitheater apron
    /// - Raised perimeter reef cliffs &amp; 8 carved ancient sea-stone pillars with glowing cyan aether crystals &amp; hanging lanterns
    /// - North Aether Monolith Throne framing ReefWardenBoss
    /// - South wooden/stone Entrance Bridge &amp; Portal Archway (z = -11.5) back to 12_WhisperingForest
    /// </summary>
    public sealed class SunkenReefArenaLandscape
    {
        public const int DefaultSeed = 11423;
        public const float ArenaRadiusX = 13.0f;
        public const float ArenaRadiusZ = 11.0f;
        public const float ClearCombatRadius = 10.0f;

        public static readonly Vector3 ArrivalSpawnPosition = new Vector3(0f, 0f, -9.2f);
        public static readonly Vector3 ReturnPortalPosition = new Vector3(0f, 0f, -11.5f);
        public static readonly Vector3 BossSpawnPosition = new Vector3(0f, 0f, 4.2f);
        public static readonly Vector3[] AddSpawnPositions =
        {
            new Vector3(-5.8f, 0f, 2.2f),
            new Vector3(5.8f, 0f, 2.2f),
            new Vector3(-4.6f, 0f, -3.2f),
            new Vector3(4.6f, 0f, -3.2f)
        };

        public static readonly Vector2 CameraBoundsX = new Vector2(-12.5f, 12.5f);
        public static readonly Vector2 CameraBoundsZ = new Vector2(-11.0f, 10.5f);

        public readonly Dictionary<string, CoastalMesh> surfaces = new Dictionary<string, CoastalMesh>();
        public readonly List<ArenaColliderBox> WalkableFloorColliders = new List<ArenaColliderBox>();
        public readonly List<ArenaColliderBox> ObstacleColliders = new List<ArenaColliderBox>();
        public readonly List<Vector3> CoralAnchors = new List<Vector3>();
        public readonly List<Vector3> CrystalAnchors = new List<Vector3>();
        public readonly List<Vector3> LanternLightPositions = new List<Vector3>();

        static readonly Color TempleLimestoneLight = new Color(0.68f, 0.80f, 0.82f, 1f);
        static readonly Color TempleTealSlate = new Color(0.56f, 0.70f, 0.72f, 1f);
        static readonly Color TempleMossySlate = new Color(0.60f, 0.75f, 0.76f, 1f);
        static readonly Color RunicCyanGlow = new Color(0.35f, 1.0f, 1.0f, 1f);
        static readonly Color RunicCyanBright = new Color(0.55f, 1.0f, 1.0f, 1f);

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
        Color Tint(Color baseCol, float lo = 0.88f, float hi = 1.0f)
        {
            float s = Range(lo, hi);
            return new Color(baseCol.r * s, baseCol.g * s, baseCol.b * s, 1f);
        }

        public SunkenReefArenaLandscape(int seed = DefaultSeed)
        {
            random = new Rng(seed);
            foreach (var name in new[] { "Wood", "Stone", "Grass", "Roof", "Sand", "Plaster", "Plain" })
            {
                surfaces.Add(name, new CoastalMesh());
            }

            // Deep ocean seabed
            sand.Face(P(-95f, -4.2f, -95f), P(-95f, -4.2f, 95f), P(95f, -4.2f, 95f), P(95f, -4.2f, -95f), C("d8ccb2"));

            // Main circular amphitheater reef island (~26m x 22m walkable, rx=14.6, rz=12.6 outer rim)
            BuildMainAmphitheaterIsland(0f, 0f, 14.6f, 12.6f);

            // 4 dramatic offshore coral sea-stacks framing the boss arena
            BuildOffshoreReefStack(-23.5f, -9.5f, 4.4f, 3.4f, -0.5f, withCrystal: true);
            BuildOffshoreReefStack(24.0f, -8.8f, 4.6f, 3.6f, -0.6f, withCrystal: true);
            BuildOffshoreReefStack(-22.5f, 11.5f, 5.2f, 4.0f, 0.3f, withCrystal: true);
            BuildOffshoreReefStack(23.0f, 11.0f, 5.0f, 3.8f, 0.2f, withCrystal: true);

            // Central sunken stone battle ring with concentric inlaid runes & tidepool edges (100% flat & obstacle-free)
            BuildCentralBattleRing();
            BuildPerimeterTidepools();

            // Raised perimeter reef cliffs & stepped amphitheater ledges (outside ClearCombatRadius)
            BuildPerimeterReefCliffs();

            // 8 carved ancient sea-stone pillars with glowing cyan aether crystals & hanging lanterns
            BuildAncientSeaPillars();

            // North Aether Monolith Dais framing ReefWardenBoss
            BuildNorthBossMonolith(0f, 11.2f);

            // South wooden/stone Entrance Bridge & Portal Archway (z = -11.5) back to 12_WhisperingForest
            BuildSouthEntranceBridgeAndPortal();

            // Build deterministic walkable floor & perimeter obstacle collider metadata
            BuildColliderMetadata();
        }

        /// <summary>
        /// Convenience helper for Wave 2 CoastalMultiSceneBaker: instantiates "Walkable coast" and
        /// "Collision" collider GameObjects in the active scene from the landscape metadata.
        /// </summary>
        public static void BuildCollidersInActiveScene(SunkenReefArenaLandscape landscape)
        {
            if (landscape == null) throw new ArgumentNullException(nameof(landscape));

            var walkableRoot = new GameObject("Walkable coast");
            for (int i = 0; i < landscape.WalkableFloorColliders.Count; i++)
            {
                ArenaColliderBox box = landscape.WalkableFloorColliders[i];
                var go = new GameObject(box.Name);
                go.transform.SetParent(walkableRoot.transform, false);
                go.transform.position = box.Center;
                var col = go.AddComponent<BoxCollider>();
                col.size = box.Size;
            }

            var collisionRoot = new GameObject("Collision");
            for (int i = 0; i < landscape.ObstacleColliders.Count; i++)
            {
                ArenaColliderBox box = landscape.ObstacleColliders[i];
                var go = new GameObject(box.Name);
                go.transform.SetParent(collisionRoot.transform, false);
                go.transform.position = box.Center;
                var col = go.AddComponent<BoxCollider>();
                col.size = box.Size;
            }
        }

        void BuildMainAmphitheaterIsland(float x, float z, float rx, float rz)
        {
            int steps = 56;
            var rings = new Vector3[6, steps];
            var center = P(x, 0f, z);
            float[] widths = { 1.32f, 1.24f, 1.14f, 1.07f, 1.015f, 1.0f };
            float[] levels = { -4.4f, -2.7f, -2.35f, -1.15f, -0.88f, 0f };
            Color[] cliffTints =
            {
                new Color(0.48f, 0.62f, 0.65f, 1f),
                TempleTealSlate,
                TempleMossySlate,
                TempleLimestoneLight,
                new Color(0.62f, 0.76f, 0.78f, 1f)
            };

            for (int i = 0; i < steps; i++)
            {
                float a = i * 2f * Mathf.PI / steps;
                float variation = Range(0.97f, 1.03f);
                for (int k = 0; k < 6; k++)
                {
                    rings[k, i] = center + P(
                        Mathf.Cos(a) * rx * widths[k] * variation,
                        levels[k] + (k == 5 ? 0f : Range(-0.08f, 0.08f)),
                        Mathf.Sin(a) * rz * widths[k] * variation);
                }
            }

            for (int i = 0; i < steps; i++)
            {
                int j = (i + 1) % steps;
                for (int k = 0; k < 5; k++)
                {
                    rock.Face(rings[k, i], rings[k + 1, i], rings[k + 1, j], rings[k, j], Tint(cliffTints[k], 0.86f, 1.0f));
                }

                // Pale sea-sand reef apron harmonizing with sunken teal-slate temple stone
                sand.Face(center, rings[5, j], rings[5, i], center, Tint(new Color(0.76f, 0.86f, 0.85f, 1f), 0.92f, 1.0f), -0.55f);

                // Wet sea-moss & weathered teal-slate stone lip along the rim
                var rim = rings[5, i];
                rock.Face(rim, rings[5, j], rings[5, j] - Vector3.up * 0.18f, rim - Vector3.up * 0.22f, Tint(TempleTealSlate, 0.88f, 1.0f));

                // Submerged shallow reef shoal ring
                Vector3 Shoal(int index, float spread, float level)
                {
                    var p = rings[5, index];
                    return P(x + (p.x - x) * spread, level, z + (p.z - z) * spread);
                }
                sand.Face(Shoal(i, 1.10f, -2.15f), Shoal(j, 1.10f, -2.15f), Shoal(j, 1.72f, -3.72f), Shoal(i, 1.72f, -3.72f), Shade(0.72f, 0.84f), -0.55f);

                // Carved sea-stack buttresses clinging to the underwater cliff wall
                if (i % 2 == 0)
                {
                    Vector3 radial = (rim - center).normalized;
                    var foot = Vector3.Lerp(rim, rings[5, j], 0.5f) + radial * Range(0.18f, 0.48f);
                    rock.Tube(
                        foot - Vector3.up * Range(1.75f, 2.45f),
                        foot - Vector3.up * Range(0.20f, 0.72f),
                        Range(0.32f, 0.56f),
                        Range(0.22f, 0.42f),
                        6,
                        Tint(TempleTealSlate, 0.84f, 0.98f));
                }
            }
        }

        void BuildOffshoreReefStack(float x, float z, float rx, float rz, float top, bool withCrystal)
        {
            int steps = 18;
            var rings = new Vector3[4, steps];
            var center = P(x, top, z);
            float[] widths = { 1.35f, 1.16f, 1.04f, 0.88f };
            float[] levels = { -4.4f, -2.1f, -0.75f, 0f };

            for (int i = 0; i < steps; i++)
            {
                float a = i * 2f * Mathf.PI / steps;
                float v = Range(0.90f, 1.08f);
                for (int k = 0; k < 4; k++)
                {
                    rings[k, i] = center + P(Mathf.Cos(a) * rx * widths[k] * v, levels[k], Mathf.Sin(a) * rz * widths[k] * v);
                }
            }

            for (int i = 0; i < steps; i++)
            {
                int j = (i + 1) % steps;
                for (int k = 0; k < 3; k++)
                {
                    rock.Face(rings[k, i], rings[k + 1, i], rings[k + 1, j], rings[k, j], Tint(TempleTealSlate, 0.84f, 0.98f));
                }
                grass.Face(center, rings[3, j], rings[3, i], center, Tint(C("5ba37d"), 0.86f, 0.98f));
            }

            // Sea-stack rock spire + glowing reef crystal
            rock.Tube(P(x - 0.5f, top - 0.1f, z + 0.3f), P(x - 0.3f, top + 2.4f, z + 0.2f), 1.05f, 0.42f, 7, Tint(TempleLimestoneLight, 0.86f, 0.98f));
            if (withCrystal)
            {
                CrystalCluster(x + 0.8f, top, z - 0.4f, 1.25f);
            }
        }

        void BuildCentralBattleRing()
        {
            // Flat sunken sea-temple stone amphitheater floor (weathered pale teal-slate & mossy coastal limestone)
            const int segs = 48;
            AddFlatStoneDisk(0f, 0f, 10.2f, 0.012f, segs, TempleLimestoneLight);

            // Concentric inlaid battle rings (outer runic border, mid combat circle, inner sanctum seal)
            AddFlatRing(0f, 0f, 9.45f, 10.15f, 0.022f, segs, rock, TempleTealSlate);
            AddFlatRing(0f, 0f, 9.15f, 9.45f, 0.026f, segs, detail, RunicCyanGlow); // Luminous cyan inlaid channel
            AddFlatRing(0f, 0f, 6.05f, 6.55f, 0.022f, segs, rock, TempleMossySlate);
            AddFlatRing(0f, 0f, 2.55f, 2.95f, 0.024f, 32, rock, TempleTealSlate);
            AddFlatRing(0f, 0f, 2.28f, 2.55f, 0.028f, 32, detail, RunicCyanBright); // Inner aether seal ring
            AddFlatStoneDisk(0f, 0f, 2.28f, 0.020f, 32, TempleMossySlate);

            // 8 radial compass spoke inlays from inner seal (r=2.95) to outer border (r=9.15)
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * 0.26f;
                Vector3 p0 = dir * 2.95f + Vector3.up * 0.022f;
                Vector3 p1 = dir * 9.15f + Vector3.up * 0.022f;
                rock.Face(p0 + side, p1 + side, p1 - side, p0 - side, TempleTealSlate, -0.55f);

                // Luminous cyan-turquoise accent strip along cardinal spokes
                if (i % 2 == 0)
                {
                    Vector3 glowSide = new Vector3(-dir.z, 0f, dir.x) * 0.09f;
                    Vector3 g0 = dir * 3.1f + Vector3.up * 0.028f;
                    Vector3 g1 = dir * 8.95f + Vector3.up * 0.028f;
                    detail.Face(g0 + glowSide, g1 + glowSide, g1 - glowSide, g0 - glowSide, RunicCyanGlow);
                }
            }

            // South arrival stone paving connecting battle ring (z=-9.5) to south bridge (z=-11.5)
            rock.Face(P(-2.1f, 0.018f, -11.4f), P(-2.1f, 0.018f, -9.2f), P(2.1f, 0.018f, -9.2f), P(2.1f, 0.018f, -11.4f), TempleLimestoneLight, -0.55f);
        }

        void BuildPerimeterTidepools()
        {
            // Shallow turquoise tidepool pockets around the outer apron (strictly outside r=10.2 and clear of south bridge)
            Vector3[] poolCenters =
            {
                P(-11.4f, 0.016f, -4.2f),
                P(11.4f, 0.016f, -4.0f),
                P(-11.8f, 0.016f, 3.6f),
                P(11.8f, 0.016f, 3.8f),
                P(-6.8f, 0.016f, 9.8f),
                P(6.8f, 0.016f, 9.8f)
            };

            for (int i = 0; i < poolCenters.Length; i++)
            {
                Vector3 c = poolCenters[i];
                AddFlatEllipticalPool(c.x, c.z, 1.55f, 1.15f, 0.016f, C("38b8c4"));
                AddFlatEllipticalPool(c.x, c.z, 1.05f, 0.78f, 0.022f, C("2a98aa"));
                // Sea-foam pebbles around tidepool edge
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 2f * Mathf.PI / 5f + i * 0.7f;
                    Vector3 rp = P(c.x + Mathf.Cos(a) * 1.45f, 0f, c.z + Mathf.Sin(a) * 1.08f);
                    rock.Tube(rp, rp + Vector3.up * Range(0.18f, 0.34f), Range(0.22f, 0.34f), Range(0.14f, 0.24f), 6, Tint(TempleLimestoneLight));
                }
            }
        }

        void BuildPerimeterReefCliffs()
        {
            // Raised semicircular amphitheater reef cliffs around West, North, East rim (outside ClearCombatRadius)
            // Angles in degrees: -32 deg (SE) counter-clockwise through 90 deg (N) to 212 deg (SW)
            int segments = 24;
            float startDeg = -32f;
            float endDeg = 212f;

            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)(segments - 1);
                float deg = Mathf.Lerp(startDeg, endDeg, t);
                float rad = deg * Mathf.Deg2Rad;

                // Keep a small scenic gap right behind the North Monolith so it stands proud
                float cliffRx = 13.5f;
                float cliffRz = 11.7f;
                float cx = Mathf.Cos(rad) * cliffRx;
                float cz = Mathf.Sin(rad) * cliffRz;

                float baseH = 1.25f + Mathf.Sin(t * Mathf.PI) * 1.15f + Range(-0.22f, 0.28f);
                float rBottom = Range(1.15f, 1.55f);
                float rTop = rBottom * Range(0.68f, 0.84f);

                rock.Tube(P(cx, -0.15f, cz), P(cx, baseH, cz), rBottom, rTop, 7, Tint(TempleTealSlate, 0.86f, 1.0f));

                // Mossy sea-grass cap on alternating ledges
                if (i % 2 == 0)
                {
                    grass.Tube(P(cx, baseH - 0.04f, cz), P(cx, baseH + 0.14f, cz), rTop * 1.02f, rTop * 0.88f, 7, Tint(C("5da67c"), 0.88f, 1.0f));
                }

                // Export deterministic HD-2D coral prop anchors perched along the reef cliffs
                if (i % 3 == 1)
                {
                    Vector3 inward = new Vector3(-Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                    Vector3 coralPos = P(cx, 0f, cz) + inward * 1.15f;
                    CoralAnchors.Add(coralPos);
                }
            }

            // Flanking South-West and South-East weathered temple reef rocks & coral anchors framing the South entrance bridge
            rock.Tube(P(-4.6f, -0.1f, -10.8f), P(-4.5f, 1.45f, -10.8f), 1.15f, 0.78f, 7, Tint(TempleTealSlate));
            rock.Tube(P(4.6f, -0.1f, -10.8f), P(4.5f, 1.45f, -10.8f), 1.15f, 0.78f, 7, Tint(TempleTealSlate));
            CoralAnchors.Add(P(-3.4f, 0f, -10.4f));
            CoralAnchors.Add(P(3.4f, 0f, -10.4f));
        }

        void BuildAncientSeaPillars()
        {
            // 8 symmetric carved ancient sea-stone pillars around the amphitheater perimeter (outside r=10.6m)
            float[] pillarAnglesDeg = { -22f, 18f, 54f, 76f, 104f, 126f, 162f, 202f };
            float pillarRx = 11.45f;
            float pillarRz = 10.55f;

            for (int i = 0; i < pillarAnglesDeg.Length; i++)
            {
                float rad = pillarAnglesDeg[i] * Mathf.Deg2Rad;
                float px = Mathf.Cos(rad) * pillarRx;
                float pz = Mathf.Sin(rad) * pillarRz;
                float height = (i == 3 || i == 4) ? 3.85f : (i % 2 == 0 ? 3.25f : 2.95f);

                CarvedSeaPillar(px, pz, height, rad, withLantern: i % 2 == 0);
            }
        }

        void CarvedSeaPillar(float cx, float cz, float height, float angleRad, bool withLantern)
        {
            // Stepped octagonal/square plinth (weathered pale teal-slate & mossy coastal limestone)
            rock.Box(P(cx, 0.16f, cz), P(1.24f, 0.32f, 1.24f), Tint(TempleTealSlate, 0.90f, 1.0f));
            rock.Box(P(cx, 0.42f, cz), P(0.96f, 0.22f, 0.96f), Tint(TempleLimestoneLight, 0.90f, 1.0f));

            // Carved fluted column shaft
            rock.Tube(P(cx, 0.52f, cz), P(cx, height, cz), 0.36f, 0.31f, 8, Tint(TempleLimestoneLight, 0.92f, 1.0f));

            // Luminous cyan-turquoise rune band halfway up the column
            detail.Tube(P(cx, height * 0.54f, cz), P(cx, height * 0.54f + 0.16f, cz), 0.37f, 0.37f, 8, RunicCyanGlow);

            // Carved capital slab
            rock.Box(P(cx, height + 0.14f, cz), P(0.98f, 0.28f, 0.98f), Tint(TempleTealSlate, 0.90f, 1.0f));

            // Glowing cyan aether crystal crown atop the pillar
            detail.Tube(P(cx, height + 0.28f, cz), P(cx, height + 1.22f, cz), 0.26f, 0.04f, 6, RunicCyanGlow);
            detail.Tube(P(cx - 0.18f, height + 0.28f, cz + 0.10f), P(cx - 0.30f, height + 0.84f, cz + 0.16f), 0.12f, 0.025f, 5, RunicCyanBright);
            detail.Tube(P(cx + 0.18f, height + 0.28f, cz - 0.10f), P(cx + 0.28f, height + 0.78f, cz - 0.14f), 0.11f, 0.025f, 5, RunicCyanGlow);

            // Export GlowingCrystalSpire prop anchor nestled beside pillar base
            Vector3 inward = new Vector3(-Mathf.Cos(angleRad), 0f, -Mathf.Sin(angleRad));
            Vector3 tangent = new Vector3(-inward.z, 0f, inward.x);
            CrystalAnchors.Add(P(cx, 0f, cz) + tangent * 0.95f + inward * 0.20f);

            // Warm hanging lantern on timber/iron bracket facing inward toward the arena
            if (withLantern)
            {
                Vector3 anchor = P(cx, height - 0.52f, cz) + inward * 0.32f;
                Vector3 tip = anchor + inward * 0.62f;
                wood.Beam(anchor, tip, 0.10f, 0.10f, Shade(0.75f, 0.86f));
                detail.Tube(tip, tip - Vector3.up * 0.24f, 0.022f, 0.022f, 4, C("3b424d"));
                Vector3 lanternPos = tip - Vector3.up * 0.42f;
                detail.Box(lanternPos, P(0.28f, 0.38f, 0.28f), C("ffe885"));
                LanternLightPositions.Add(lanternPos);
            }
        }

        void BuildNorthBossMonolith(float cx, float cz)
        {
            // Stepped ceremonial sea-temple dais at north rim (z = 11.2, outside ClearCombatRadius)
            rock.Box(P(cx, 0.22f, cz), P(5.8f, 0.44f, 2.6f), Tint(TempleTealSlate));
            rock.Box(P(cx, 0.56f, cz + 0.2f), P(4.2f, 0.28f, 1.8f), Tint(TempleLimestoneLight));

            // Twin carved stone monolith slabs framing a colossal cyan aether crystal
            rock.Box(P(cx - 1.65f, 2.25f, cz + 0.35f), P(1.05f, 3.8f, 0.92f), Tint(TempleTealSlate));
            rock.Box(P(cx + 1.65f, 2.25f, cz + 0.35f), P(1.05f, 3.8f, 0.92f), Tint(TempleTealSlate));
            rock.Box(P(cx, 4.15f, cz + 0.35f), P(4.8f, 0.62f, 1.05f), Tint(TempleLimestoneLight));

            // Towering glowing cyan Aether Core Crystal
            detail.Tube(P(cx, 0.70f, cz + 0.25f), P(cx, 3.55f, cz + 0.25f), 0.52f, 0.06f, 6, RunicCyanGlow);
            detail.Tube(P(cx - 0.52f, 0.70f, cz + 0.10f), P(cx - 0.78f, 2.35f, cz + 0.05f), 0.24f, 0.04f, 5, RunicCyanBright);
            detail.Tube(P(cx + 0.52f, 0.70f, cz + 0.10f), P(cx + 0.78f, 2.25f, cz + 0.05f), 0.24f, 0.04f, 5, RunicCyanGlow);

            // Flanking coral & crystal anchors + warm brazier lanterns
            CoralAnchors.Add(P(cx - 2.95f, 0f, cz - 0.45f));
            CoralAnchors.Add(P(cx + 2.95f, 0f, cz - 0.45f));
            CrystalAnchors.Add(P(cx - 3.65f, 0f, cz - 0.95f));
            CrystalAnchors.Add(P(cx + 3.65f, 0f, cz - 0.95f));
            Vector3 leftBrazier = P(cx - 1.65f, 2.75f, cz - 0.18f);
            Vector3 rightBrazier = P(cx + 1.65f, 2.75f, cz - 0.18f);
            detail.Box(leftBrazier, P(0.32f, 0.42f, 0.32f), C("ffe885"));
            detail.Box(rightBrazier, P(0.32f, 0.42f, 0.32f), C("ffe885"));
            LanternLightPositions.Add(leftBrazier);
            LanternLightPositions.Add(rightBrazier);
        }

        void BuildSouthEntranceBridgeAndPortal()
        {
            // South wooden & stone entrance bridge extending from z = -10.2 to z = -14.8 (width 3.6m)
            const int planks = 14;
            for (int i = 0; i < planks; i++)
            {
                float t = i / (float)(planks - 1);
                float z = Mathf.Lerp(-10.4f, -14.8f, t);
                wood.Box(P(0f, 0.02f, z), P(3.5f, 0.14f, 0.28f), Shade(0.84f, 0.98f));
            }

            // Bridge support pilings down into the water
            foreach (float side in new[] { -1.62f, 1.62f })
            {
                wood.Tube(P(side, -3.8f, -11.4f), P(side, 0.95f, -11.4f), 0.18f, 0.16f, 6, Shade(0.74f, 0.86f));
                wood.Tube(P(side, -3.8f, -13.0f), P(side, 0.95f, -13.0f), 0.18f, 0.16f, 6, Shade(0.74f, 0.86f));
                wood.Tube(P(side, -3.8f, -14.6f), P(side, 0.95f, -14.6f), 0.18f, 0.16f, 6, Shade(0.74f, 0.86f));

                // Side railings
                wood.Beam(P(side, 0.78f, -11.4f), P(side, 0.78f, -14.6f), 0.11f, 0.11f, Color.white);
                wood.Beam(P(side, 0.42f, -11.4f), P(side, 0.42f, -14.6f), 0.09f, 0.09f, Shade(0.84f, 0.94f));
            }

            // Grand South Portal Archway at z = -11.5 (back to 12_WhisperingForest)
            const float archZ = -11.5f;
            rock.Box(P(-2.15f, 1.65f, archZ), P(0.86f, 3.3f, 0.86f), Tint(TempleLimestoneLight));
            rock.Box(P(2.15f, 1.65f, archZ), P(0.86f, 3.3f, 0.86f), Tint(TempleLimestoneLight));
            rock.Box(P(0f, 3.32f, archZ), P(5.35f, 0.62f, 0.96f), Tint(TempleTealSlate));

            // Timber accent crossbar & glowing cyan crystal finials
            wood.Box(P(0f, 2.94f, archZ), P(4.15f, 0.24f, 0.34f), Color.white);
            detail.Tube(P(-2.15f, 3.62f, archZ), P(-2.15f, 4.35f, archZ), 0.22f, 0.035f, 6, RunicCyanGlow);
            detail.Tube(P(2.15f, 3.62f, archZ), P(2.15f, 4.35f, archZ), 0.22f, 0.035f, 6, RunicCyanGlow);
            detail.Tube(P(0f, 3.62f, archZ), P(0f, 4.52f, archZ), 0.26f, 0.04f, 6, RunicCyanBright);

            // Warm portal lanterns & teal/gold banners
            Vector3 leftLantern = P(-1.42f, 2.48f, archZ);
            Vector3 rightLantern = P(1.42f, 2.48f, archZ);
            detail.Box(leftLantern, P(0.28f, 0.38f, 0.28f), C("ffe885"));
            detail.Box(rightLantern, P(0.28f, 0.38f, 0.28f), C("ffe885"));
            LanternLightPositions.Add(leftLantern);
            LanternLightPositions.Add(rightLantern);
            detail.Face(P(-2.02f, 1.35f, archZ - 0.45f), P(-2.28f, 1.35f, archZ - 0.45f), P(-2.28f, 2.65f, archZ - 0.45f), P(-2.02f, 2.65f, archZ - 0.45f), C("369e9c"));
            detail.Face(P(2.28f, 1.35f, archZ - 0.45f), P(2.02f, 1.35f, archZ - 0.45f), P(2.02f, 2.65f, archZ - 0.45f), P(2.28f, 2.65f, archZ - 0.45f), C("369e9c"));
        }

        void CrystalCluster(float cx, float baseY, float cz, float scale)
        {
            detail.Tube(P(cx, baseY, cz), P(cx + 0.08f * scale, baseY + 1.35f * scale, cz - 0.05f * scale), 0.26f * scale, 0.035f, 6, RunicCyanGlow);
            detail.Tube(P(cx - 0.24f * scale, baseY, cz + 0.12f * scale), P(cx - 0.40f * scale, baseY + 0.88f * scale, cz + 0.18f * scale), 0.16f * scale, 0.025f, 5, RunicCyanBright);
            detail.Tube(P(cx + 0.24f * scale, baseY, cz + 0.10f * scale), P(cx + 0.38f * scale, baseY + 0.76f * scale, cz + 0.16f * scale), 0.15f * scale, 0.025f, 5, RunicCyanGlow);
        }

        void AddFlatStoneDisk(float cx, float cz, float radius, float y, int segs, Color tint)
        {
            Vector3 center = P(cx, y, cz);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * 2f * Mathf.PI / segs;
                float a1 = (i + 1) * 2f * Mathf.PI / segs;
                Vector3 p0 = P(cx + Mathf.Cos(a0) * radius, y, cz + Mathf.Sin(a0) * radius);
                Vector3 p1 = P(cx + Mathf.Cos(a1) * radius, y, cz + Mathf.Sin(a1) * radius);
                rock.Face(center, p1, p0, center, Tint(tint, 0.94f, 1.0f), -0.55f);
            }
        }

        void AddFlatRing(float cx, float cz, float innerR, float outerR, float y, int segs, CoastalMesh mesh, Color tint)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * 2f * Mathf.PI / segs;
                float a1 = (i + 1) * 2f * Mathf.PI / segs;
                Vector3 in0 = P(cx + Mathf.Cos(a0) * innerR, y, cz + Mathf.Sin(a0) * innerR);
                Vector3 in1 = P(cx + Mathf.Cos(a1) * innerR, y, cz + Mathf.Sin(a1) * innerR);
                Vector3 out0 = P(cx + Mathf.Cos(a0) * outerR, y, cz + Mathf.Sin(a0) * outerR);
                Vector3 out1 = P(cx + Mathf.Cos(a1) * outerR, y, cz + Mathf.Sin(a1) * outerR);
                mesh.Face(in0, out0, out1, in1, Tint(tint, 0.94f, 1.0f), -0.55f);
            }
        }

        void AddFlatEllipticalPool(float cx, float cz, float rx, float rz, float y, Color tint)
        {
            const int segs = 14;
            Vector3 center = P(cx, y, cz);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * 2f * Mathf.PI / segs;
                float a1 = (i + 1) * 2f * Mathf.PI / segs;
                Vector3 p0 = P(cx + Mathf.Cos(a0) * rx, y, cz + Mathf.Sin(a0) * rz);
                Vector3 p1 = P(cx + Mathf.Cos(a1) * rx, y, cz + Mathf.Sin(a1) * rz);
                detail.Face(center, p1, p0, center, tint);
            }
        }

        void BuildColliderMetadata()
        {
            // Stepped elliptical floor colliders (~26m x 22m walkable arena) + south bridge deck
            WalkableFloorColliders.Add(new ArenaColliderBox("Ground_Center", new Vector3(0f, -0.5f, 0f), new Vector3(22.0f, 1.0f, 17.6f), true));
            WalkableFloorColliders.Add(new ArenaColliderBox("Ground_WideBand", new Vector3(0f, -0.5f, 0f), new Vector3(25.6f, 1.0f, 12.0f), true));
            WalkableFloorColliders.Add(new ArenaColliderBox("Ground_NorthSouthBand", new Vector3(0f, -0.5f, 0f), new Vector3(14.0f, 1.0f, 21.6f), true));
            WalkableFloorColliders.Add(new ArenaColliderBox("Ground_SouthBridge", new Vector3(0f, -0.5f, -12.4f), new Vector3(3.6f, 1.0f, 4.8f), true));

            // Perimeter boundary walls (keeping players safely inside the amphitheater & clear of cliffs)
            ObstacleColliders.Add(new ArenaColliderBox("Wall_North", new Vector3(0f, 1.5f, 11.4f), new Vector3(26.0f, 3.0f, 1.4f), false));
            ObstacleColliders.Add(new ArenaColliderBox("Wall_West", new Vector3(-13.2f, 1.5f, 0f), new Vector3(1.4f, 3.0f, 22.0f), false));
            ObstacleColliders.Add(new ArenaColliderBox("Wall_East", new Vector3(13.2f, 1.5f, 0f), new Vector3(1.4f, 3.0f, 22.0f), false));
            ObstacleColliders.Add(new ArenaColliderBox("Wall_SouthWest", new Vector3(-7.6f, 1.5f, -11.2f), new Vector3(11.6f, 3.0f, 1.4f), false));
            ObstacleColliders.Add(new ArenaColliderBox("Wall_SouthEast", new Vector3(7.6f, 1.5f, -11.2f), new Vector3(11.6f, 3.0f, 1.4f), false));

            // South bridge side rails & south end stop
            ObstacleColliders.Add(new ArenaColliderBox("Bridge_RailWest", new Vector3(-1.9f, 1.0f, -12.8f), new Vector3(0.4f, 2.0f, 4.2f), false));
            ObstacleColliders.Add(new ArenaColliderBox("Bridge_RailEast", new Vector3(1.9f, 1.0f, -12.8f), new Vector3(0.4f, 2.0f, 4.2f), false));
            ObstacleColliders.Add(new ArenaColliderBox("Bridge_SouthStop", new Vector3(0f, 1.0f, -14.8f), new Vector3(4.2f, 2.0f, 0.5f), false));

            // North Boss Monolith collider (behind z >= 10.2 so central 10m arena stays unobstructed)
            ObstacleColliders.Add(new ArenaColliderBox("Obstacle_NorthMonolith", new Vector3(0f, 1.8f, 11.2f), new Vector3(5.6f, 3.6f, 2.4f), false));

            // 8 perimeter ancient sea-stone pillar colliders (all outside r=10.5m)
            float[] pillarAnglesDeg = { -22f, 18f, 54f, 76f, 104f, 126f, 162f, 202f };
            for (int i = 0; i < pillarAnglesDeg.Length; i++)
            {
                float rad = pillarAnglesDeg[i] * Mathf.Deg2Rad;
                float px = Mathf.Cos(rad) * 11.45f;
                float pz = Mathf.Sin(rad) * 10.55f;
                ObstacleColliders.Add(new ArenaColliderBox(
                    $"Obstacle_SeaPillar_{i}",
                    new Vector3(px, 1.6f, pz),
                    new Vector3(1.25f, 3.2f, 1.25f),
                    false));
            }
        }
    }
}
