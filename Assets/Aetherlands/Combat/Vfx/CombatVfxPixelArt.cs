using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Combat
{
    /// <summary>
    /// Procedural FilterMode.Point pixel-art sprite builder for all M4 enemies, boss, and combat VFX.
    /// Uses #343448 outlines matching the Aetherlands Art Bible and tracks every generated
    /// Texture2D and Sprite for leak-free cleanup in Dispose().
    /// </summary>
    public sealed class CombatVfxPixelArt : IDisposable
    {
        public const float PixelsPerUnit = 32f;

        private static readonly Color32 Outline = new Color32(0x34, 0x34, 0x48, 0xFF);
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        private readonly List<UnityEngine.Object> _ownedResources = new List<UnityEngine.Object>();
        private readonly Sprite[] _enemySprites = new Sprite[4];
        private readonly Sprite[][] _vfxFrames = new Sprite[13][];
        private Sprite _whitePixelSprite;
        private bool _disposed;

        public int OwnedResourceCount => _ownedResources.Count;
        public bool IsDisposed => _disposed;

        public Sprite GetEnemySprite(EnemyArchetype archetype)
        {
            if (_disposed)
            {
                return null;
            }

            int idx = (int)archetype;
            if (idx < 0 || idx >= _enemySprites.Length)
            {
                return null;
            }

            if (_enemySprites[idx] == null)
            {
                _enemySprites[idx] = archetype switch
                {
                    EnemyArchetype.ShoreCrab => BuildShoreCrabSprite(),
                    EnemyArchetype.SporeCreature => BuildSporeCreatureSprite(),
                    EnemyArchetype.ArmoredGuardian => BuildArmoredGuardianSprite(),
                    EnemyArchetype.ReefWardenBoss => BuildReefWardenBossSprite(),
                    _ => BuildShoreCrabSprite()
                };
            }

            return _enemySprites[idx];
        }

        public Sprite GetVfxSprite(CombatVfxKind kind)
        {
            Sprite[] frames = GetVfxFrames(kind);
            return frames != null && frames.Length > 0 ? frames[0] : null;
        }

        public Sprite[] GetVfxFrames(CombatVfxKind kind)
        {
            if (_disposed)
            {
                return null;
            }

            int idx = (int)kind;
            if (idx < 0 || idx >= _vfxFrames.Length)
            {
                return null;
            }

            if (_vfxFrames[idx] == null)
            {
                _vfxFrames[idx] = BuildVfxStrip(kind);
            }

            return _vfxFrames[idx];
        }

        public Sprite GetWhitePixelSprite()
        {
            if (_disposed)
            {
                return null;
            }

            if (_whitePixelSprite == null)
            {
                Texture2D tex = CreateTexture(2, 2, "Combat_WhitePixel");
                Color32 white = new Color32(255, 255, 255, 255);
                tex.SetPixels32(new[] { white, white, white, white });
                tex.Apply(false, false);
                _whitePixelSprite = CreateSprite(tex, new Vector2(0.5f, 0.5f), 2f, "Combat_WhitePixel_Sprite");
            }

            return _whitePixelSprite;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            for (int i = _ownedResources.Count - 1; i >= 0; i--)
            {
                UnityEngine.Object res = _ownedResources[i];
                if (res == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(res);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(res);
                }
            }

            _ownedResources.Clear();
            Array.Clear(_enemySprites, 0, _enemySprites.Length);
            Array.Clear(_vfxFrames, 0, _vfxFrames.Length);
            _whitePixelSprite = null;
        }

        private Texture2D CreateTexture(int width, int height, string name)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            _ownedResources.Add(tex);
            return tex;
        }

        private Sprite CreateSprite(Texture2D tex, Vector2 pivot, float ppu, string name)
        {
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
            sp.name = name;
            sp.hideFlags = HideFlags.DontSave;
            _ownedResources.Add(sp);
            return sp;
        }

        private Sprite FinalizeCanvas(Color32[] pixels, int w, int h, Vector2 pivot, float ppu, string name, bool addOutline)
        {
            if (addOutline)
            {
                ApplyPixelOutline(pixels, w, h, Outline);
            }

            Texture2D tex = CreateTexture(w, h, name + "_Tex");
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return CreateSprite(tex, pivot, ppu, name);
        }

        private Sprite BuildShoreCrabSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] p = new Color32[w * h];

            Color32 shellDark = new Color32(0xA6, 0x3A, 0x33, 0xFF);
            Color32 shellMid = new Color32(0xD9, 0x57, 0x45, 0xFF);
            Color32 shellHi = new Color32(0xF5, 0x8F, 0x6B, 0xFF);
            Color32 belly = new Color32(0xF2, 0xD2, 0xA9, 0xFF);
            Color32 eyeWhite = new Color32(0xF7, 0xFA, 0xFF, 0xFF);
            Color32 pupil = new Color32(0x1E, 0x1E, 0x2E, 0xFF);

            // Legs
            for (int side = -1; side <= 1; side += 2)
            {
                DrawLine(p, w, h, 16 + side * 6, 8, 16 + side * 12, 4, shellDark, 1);
                DrawLine(p, w, h, 16 + side * 7, 10, 16 + side * 13, 7, shellDark, 1);
                DrawLine(p, w, h, 16 + side * 7, 12, 16 + side * 13, 11, shellDark, 1);
            }

            // Main carapace
            FillEllipse(p, w, h, 16f, 13f, 9.5f, 6.5f, shellMid);
            FillEllipse(p, w, h, 16f, 11f, 7.5f, 3.5f, belly);
            FillEllipse(p, w, h, 15f, 15.5f, 6.5f, 3.2f, shellHi);
            FillEllipse(p, w, h, 16f, 12f, 9f, 2f, shellDark);

            // Raised pincers
            FillEllipse(p, w, h, 6.5f, 21f, 3.5f, 3.2f, shellMid);
            FillEllipse(p, w, h, 25.5f, 21f, 3.5f, 3.2f, shellMid);
            FillRect(p, w, h, 5, 22, 2, 3, Clear);
            FillRect(p, w, h, 25, 22, 2, 3, Clear);
            DrawLine(p, w, h, 9, 16, 7, 19, shellDark, 1);
            DrawLine(p, w, h, 23, 16, 25, 19, shellDark, 1);

            // Eye stalks
            FillRect(p, w, h, 12, 18, 2, 4, shellDark);
            FillRect(p, w, h, 18, 18, 2, 4, shellDark);
            FillRect(p, w, h, 11, 21, 3, 3, eyeWhite);
            FillRect(p, w, h, 18, 21, 3, 3, eyeWhite);
            SetPx(p, w, h, 12, 22, pupil);
            SetPx(p, w, h, 19, 22, pupil);

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, "Enemy_ShoreCrab", true);
        }

        private Sprite BuildSporeCreatureSprite()
        {
            const int w = 32;
            const int h = 40;
            Color32[] p = new Color32[w * h];

            Color32 stemDark = new Color32(0xC9, 0xBC, 0xA3, 0xFF);
            Color32 stemLight = new Color32(0xEC, 0xE2, 0xCD, 0xFF);
            Color32 capDark = new Color32(0x52, 0x33, 0x7A, 0xFF);
            Color32 capMid = new Color32(0x7B, 0x4B, 0xB3, 0xFF);
            Color32 capHi = new Color32(0xA6, 0x70, 0xDE, 0xFF);
            Color32 glowSpot = new Color32(0x6D, 0xF5, 0xE1, 0xFF);
            Color32 eyeGlow = new Color32(0xFF, 0xE2, 0x6B, 0xFF);

            // Feet
            FillEllipse(p, w, h, 12.5f, 5f, 2.5f, 2f, stemDark);
            FillEllipse(p, w, h, 19.5f, 5f, 2.5f, 2f, stemDark);

            // Mushroom stem body
            FillEllipse(p, w, h, 16f, 13f, 5.5f, 8.5f, stemDark);
            FillEllipse(p, w, h, 15.5f, 14f, 4.2f, 7.2f, stemLight);

            // Glowing eyes
            FillRect(p, w, h, 12, 14, 3, 2, eyeGlow);
            FillRect(p, w, h, 17, 14, 3, 2, eyeGlow);

            // Mushroom cap
            FillEllipse(p, w, h, 16f, 24f, 12f, 8.5f, capDark);
            FillEllipse(p, w, h, 16f, 26f, 11f, 7f, capMid);
            FillEllipse(p, w, h, 15f, 28.5f, 7.5f, 4f, capHi);

            // Bioluminescent spots
            FillEllipse(p, w, h, 10f, 25f, 2f, 1.8f, glowSpot);
            FillEllipse(p, w, h, 17f, 29f, 2.3f, 2f, glowSpot);
            FillEllipse(p, w, h, 22f, 24f, 1.8f, 1.8f, glowSpot);
            FillEllipse(p, w, h, 14f, 23f, 1.5f, 1.4f, glowSpot);

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, "Enemy_SporeCreature", true);
        }

        private Sprite BuildArmoredGuardianSprite()
        {
            const int w = 48;
            const int h = 48;
            Color32[] p = new Color32[w * h];

            Color32 stoneDark = new Color32(0x4C, 0x56, 0x66, 0xFF);
            Color32 stoneMid = new Color32(0x73, 0x80, 0x91, 0xFF);
            Color32 stoneHi = new Color32(0xA3, 0xB1, 0xC2, 0xFF);
            Color32 moss = new Color32(0x52, 0x9C, 0x5B, 0xFF);
            Color32 runeGlow = new Color32(0x5B, 0xE5, 0xFF, 0xFF);

            // Heavy legs
            FillRect(p, w, h, 14, 4, 7, 11, stoneDark);
            FillRect(p, w, h, 27, 4, 7, 11, stoneDark);
            FillRect(p, w, h, 15, 6, 5, 8, stoneMid);
            FillRect(p, w, h, 28, 6, 5, 8, stoneMid);

            // Broad armored torso
            FillEllipse(p, w, h, 24f, 23f, 13.5f, 12f, stoneDark);
            FillEllipse(p, w, h, 24f, 24.5f, 12f, 10f, stoneMid);
            FillEllipse(p, w, h, 23f, 28f, 8.5f, 5f, stoneHi);

            // Shoulder pauldrons + moss
            FillEllipse(p, w, h, 11f, 28f, 5.5f, 5.5f, stoneMid);
            FillEllipse(p, w, h, 37f, 28f, 5.5f, 5.5f, stoneMid);
            FillEllipse(p, w, h, 11f, 31f, 4f, 2.2f, moss);
            FillEllipse(p, w, h, 36f, 31f, 4f, 2.2f, moss);

            // Head & glowing visor
            FillRect(p, w, h, 19, 34, 10, 8, stoneMid);
            FillRect(p, w, h, 20, 39, 8, 2, stoneHi);
            FillRect(p, w, h, 21, 36, 6, 2, runeGlow);

            // Chest rune core
            FillDiamond(p, w, h, 24, 23, 4, runeGlow);

            // Stone club on right side
            FillRect(p, w, h, 39, 10, 5, 16, stoneDark);
            FillRect(p, w, h, 40, 12, 3, 12, stoneHi);

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, "Enemy_ArmoredGuardian", true);
        }

        private Sprite BuildReefWardenBossSprite()
        {
            const int w = 64;
            const int h = 64;
            Color32[] p = new Color32[w * h];

            Color32 deepTeal = new Color32(0x1D, 0x4E, 0x63, 0xFF);
            Color32 reefMid = new Color32(0x2F, 0x7A, 0x8C, 0xFF);
            Color32 reefHi = new Color32(0x5D, 0xB8, 0xC4, 0xFF);
            Color32 coral = new Color32(0xE8, 0x6A, 0x7B, 0xFF);
            Color32 crystal = new Color32(0x73, 0xF7, 0xFF, 0xFF);
            Color32 goldTrim = new Color32(0xF5, 0xCA, 0x5C, 0xFF);

            // Massive legs
            FillRect(p, w, h, 18, 4, 10, 14, deepTeal);
            FillRect(p, w, h, 36, 4, 10, 14, deepTeal);
            FillRect(p, w, h, 20, 6, 6, 10, reefMid);
            FillRect(p, w, h, 38, 6, 6, 10, reefMid);

            // Colossal armored reef torso
            FillEllipse(p, w, h, 32f, 29f, 19f, 16.5f, deepTeal);
            FillEllipse(p, w, h, 32f, 31f, 17f, 14f, reefMid);
            FillEllipse(p, w, h, 31f, 36f, 12f, 7f, reefHi);

            // Coral crown & shoulder horns
            DrawLine(p, w, h, 24, 45, 19, 58, coral, 2);
            DrawLine(p, w, h, 40, 45, 45, 58, coral, 2);
            DrawLine(p, w, h, 32, 47, 32, 60, crystal, 2);

            // Massive gauntlets
            FillEllipse(p, w, h, 10f, 24f, 7.5f, 9f, deepTeal);
            FillEllipse(p, w, h, 54f, 24f, 7.5f, 9f, deepTeal);
            FillEllipse(p, w, h, 10f, 25f, 5.5f, 6.5f, reefMid);
            FillEllipse(p, w, h, 54f, 25f, 5.5f, 6.5f, reefMid);
            FillDiamond(p, w, h, 10, 24, 3, crystal);
            FillDiamond(p, w, h, 54, 24, 3, crystal);

            // Head & ancient golden visor
            FillEllipse(p, w, h, 32f, 45f, 9f, 7.5f, reefMid);
            FillRect(p, w, h, 25, 44, 14, 3, goldTrim);
            FillRect(p, w, h, 27, 45, 4, 2, crystal);
            FillRect(p, w, h, 33, 45, 4, 2, crystal);

            // Radiant coral/crystal core on chest
            FillDiamond(p, w, h, 32, 29, 7, goldTrim);
            FillDiamond(p, w, h, 32, 29, 5, crystal);

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.06f), PixelsPerUnit, "Enemy_ReefWardenBoss", true);
        }

        private Sprite[] BuildVfxStrip(CombatVfxKind kind)
        {
            const int frameCount = 4;
            Sprite[] frames = new Sprite[frameCount];
            for (int f = 0; f < frameCount; f++)
            {
                float t = frameCount > 1 ? f / (float)(frameCount - 1) : 0f;
                frames[f] = BuildVfxFrame(kind, f, t);
            }

            return frames;
        }

        private Sprite BuildVfxFrame(CombatVfxKind kind, int frameIndex, float t)
        {
            int size = kind == CombatVfxKind.WhirlwindRing || kind == CombatVfxKind.TidalNova || kind == CombatVfxKind.TelegraphRing
                ? 48
                : 32;
            Color32[] p = new Color32[size * size];
            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;

            switch (kind)
            {
                case CombatVfxKind.SlashArc:
                    DrawArc(p, size, size, cx, cy, 8f + t * 4f, 13f + t * 2f, -65f + t * 20f, 65f + t * 20f,
                        new Color32(0xD8, 0xF1, 0xFF, 0xFF), new Color32(0x6E, 0xC4, 0xFF, 0xE0));
                    break;

                case CombatVfxKind.WhirlwindRing:
                    DrawRing(p, size, size, cx, cy, 12f + t * 7f, 17f + t * 6f,
                        new Color32(0x88, 0xDB, 0xFF, 0xFF), new Color32(0xE8, 0xF8, 0xFF, 0xFF));
                    break;

                case CombatVfxKind.CrossSlash:
                {
                    Color32 col = new Color32(0xC8, 0x8A, 0xFF, 0xFF);
                    Color32 core = new Color32(0xFF, 0xE6, 0x80, 0xFF);
                    int pad = 4 + frameIndex * 2;
                    DrawLine(p, size, size, pad, pad, size - 1 - pad, size - 1 - pad, col, 2);
                    DrawLine(p, size, size, pad, size - 1 - pad, size - 1 - pad, pad, col, 2);
                    DrawLine(p, size, size, pad + 2, pad + 2, size - 3 - pad, size - 3 - pad, core, 1);
                    DrawLine(p, size, size, pad + 2, size - 3 - pad, size - 3 - pad, pad + 2, core, 1);
                    break;
                }

                case CombatVfxKind.ArrowProjectile:
                {
                    Color32 shaft = new Color32(0xC7, 0x8F, 0x52, 0xFF);
                    Color32 tip = new Color32(0xE5, 0xF0, 0xFA, 0xFF);
                    Color32 wind = new Color32(0xA6, 0xF2, 0xD2, 0xCC);
                    DrawLine(p, size, size, 6, 16, 25, 16, shaft, 1);
                    FillDiamond(p, size, size, 26, 16, 3, tip);
                    DrawLine(p, size, size, 3 + frameIndex, 13, 11 + frameIndex, 13, wind, 1);
                    DrawLine(p, size, size, 3 + frameIndex, 19, 11 + frameIndex, 19, wind, 1);
                    break;
                }

                case CombatVfxKind.ArcaneOrb:
                {
                    float r = 6.5f + Mathf.Sin(t * Mathf.PI) * 2.5f;
                    FillEllipse(p, size, size, cx, cy, r + 2.5f, r + 2.5f, new Color32(0x47, 0xA8, 0xFF, 0xAA));
                    FillEllipse(p, size, size, cx, cy, r, r, new Color32(0x8C, 0xE8, 0xFF, 0xFF));
                    FillEllipse(p, size, size, cx, cy, r * 0.45f, r * 0.45f, new Color32(0xF5, 0xFC, 0xFF, 0xFF));
                    break;
                }

                case CombatVfxKind.TidalNova:
                    DrawRing(p, size, size, cx, cy, 8f + t * 12f, 13f + t * 10f,
                        new Color32(0x3B, 0xB8, 0xE8, 0xEE), new Color32(0xB8, 0xFA, 0xFF, 0xFF));
                    DrawRing(p, size, size, cx, cy, 4f + t * 7f, 6f + t * 7f,
                        new Color32(0x80, 0xF2, 0xFF, 0xDD), new Color32(0xFF, 0xFF, 0xFF, 0xEE));
                    break;

                case CombatVfxKind.HitSparks:
                {
                    Color32 spark = new Color32(0xFF, 0xE2, 0x8A, 0xFF);
                    Color32 white = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
                    int reach = 5 + frameIndex * 3;
                    DrawLine(p, size, size, 16, 16, 16 + reach, 16 + reach / 2, spark, 1);
                    DrawLine(p, size, size, 16, 16, 16 - reach, 16 + reach / 2, spark, 1);
                    DrawLine(p, size, size, 16, 16, 16 + reach / 2, 16 - reach, spark, 1);
                    DrawLine(p, size, size, 16, 16, 16 - reach / 2, 16 - reach, spark, 1);
                    FillDiamond(p, size, size, 16, 16, Math.Max(1, 4 - frameIndex), white);
                    break;
                }

                case CombatVfxKind.CritStarburst:
                {
                    Color32 gold = new Color32(0xFF, 0xD1, 0x5C, 0xFF);
                    Color32 hot = new Color32(0xFF, 0xFA, 0xD1, 0xFF);
                    int r = 7 + frameIndex * 2;
                    DrawLine(p, size, size, 16 - r, 16, 16 + r, 16, gold, 2);
                    DrawLine(p, size, size, 16, 16 - r, 16, 16 + r, gold, 2);
                    int d = (int)(r * 0.72f);
                    DrawLine(p, size, size, 16 - d, 16 - d, 16 + d, 16 + d, gold, 1);
                    DrawLine(p, size, size, 16 - d, 16 + d, 16 + d, 16 - d, gold, 1);
                    FillDiamond(p, size, size, 16, 16, Math.Max(2, 5 - frameIndex), hot);
                    break;
                }

                case CombatVfxKind.HealCrosses:
                {
                    Color32 green = new Color32(0x5E, 0xE8, 0x7B, 0xFF);
                    Color32 pale = new Color32(0xD8, 0xFF, 0xDF, 0xFF);
                    int lift = frameIndex * 3;
                    DrawPlus(p, size, size, 16, 10 + lift, 4, green);
                    DrawPlus(p, size, size, 9, 14 + lift, 3, pale);
                    DrawPlus(p, size, size, 23, 12 + lift, 3, green);
                    break;
                }

                case CombatVfxKind.ManaDiamonds:
                {
                    Color32 blue = new Color32(0x66, 0xC7, 0xFF, 0xFF);
                    Color32 bright = new Color32(0xD4, 0xF2, 0xFF, 0xFF);
                    int lift = frameIndex * 3;
                    FillDiamond(p, size, size, 16, 10 + lift, 4, blue);
                    FillDiamond(p, size, size, 16, 10 + lift, 2, bright);
                    FillDiamond(p, size, size, 9, 14 + lift, 2, bright);
                    FillDiamond(p, size, size, 23, 13 + lift, 2, blue);
                    break;
                }

                case CombatVfxKind.DodgeAfterimage:
                {
                    byte alpha = (byte)(200 - frameIndex * 40);
                    Color32 cyan = new Color32(0x6C, 0xE8, 0xFF, alpha);
                    Color32 core = new Color32(0xD6, 0xFA, 0xFF, alpha);
                    FillEllipse(p, size, size, 16f, 22f, 4.5f, 4.5f, cyan);
                    FillEllipse(p, size, size, 16f, 12f, 5.5f, 7.5f, cyan);
                    FillEllipse(p, size, size, 16f, 13f, 3f, 4.5f, core);
                    break;
                }

                case CombatVfxKind.RevivePillar:
                {
                    byte alpha = (byte)(235 - frameIndex * 35);
                    Color32 gold = new Color32(0xFF, 0xDA, 0x6B, alpha);
                    Color32 white = new Color32(0xFF, 0xFC, 0xE3, alpha);
                    int halfW = Math.Max(2, 7 - frameIndex);
                    FillRect(p, size, size, 16 - halfW, 2, halfW * 2, size - 4, gold);
                    FillRect(p, size, size, 16 - Math.Max(1, halfW / 2), 2, Math.Max(2, halfW), size - 4, white);
                    break;
                }

                case CombatVfxKind.TelegraphRing:
                {
                    Color32 danger = frameIndex % 2 == 0
                        ? new Color32(0xFF, 0x4A, 0x3D, 0xD8)
                        : new Color32(0xFF, 0x8F, 0x47, 0xEE);
                    Color32 fill = new Color32(0xFF, 0x4A, 0x3D, 0x48);
                    FillEllipse(p, size, size, cx, cy, 19f, 19f, fill);
                    DrawRing(p, size, size, cx, cy, 17f, 21f, danger, danger);
                    break;
                }
            }

            bool outline = kind != CombatVfxKind.TelegraphRing && kind != CombatVfxKind.DodgeAfterimage && kind != CombatVfxKind.RevivePillar;
            return FinalizeCanvas(p, size, size, new Vector2(0.5f, 0.5f), PixelsPerUnit, $"Vfx_{kind}_{frameIndex}", outline);
        }

        private static void ApplyPixelOutline(Color32[] pixels, int w, int h, Color32 outlineColor)
        {
            Color32[] copy = new Color32[pixels.Length];
            Array.Copy(pixels, copy, pixels.Length);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (copy[idx].a > 16)
                    {
                        continue;
                    }

                    bool touchesOpaque =
                        (x > 0 && copy[idx - 1].a > 128) ||
                        (x < w - 1 && copy[idx + 1].a > 128) ||
                        (y > 0 && copy[idx - w].a > 128) ||
                        (y < h - 1 && copy[idx + w].a > 128);

                    if (touchesOpaque)
                    {
                        pixels[idx] = outlineColor;
                    }
                }
            }
        }

        private static void SetPx(Color32[] p, int w, int h, int x, int y, Color32 c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h)
            {
                p[y * w + x] = c;
            }
        }

        private static void FillRect(Color32[] p, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            for (int y = y0; y < y0 + rh; y++)
            {
                for (int x = x0; x < x0 + rw; x++)
                {
                    SetPx(p, w, h, x, y, c);
                }
            }
        }

        private static void FillEllipse(Color32[] p, int w, int h, float cx, float cy, float rx, float ry, Color32 c)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - rx - 1));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + rx + 1));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - ry - 1));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + ry + 1));

            for (int y = minY; y <= maxY; y++)
            {
                float dy = (y - cy) / ry;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x - cx) / rx;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        p[y * w + x] = c;
                    }
                }
            }
        }

        private static void FillDiamond(Color32[] p, int w, int h, int cx, int cy, int radius, Color32 c)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                int span = radius - Math.Abs(dy);
                for (int dx = -span; dx <= span; dx++)
                {
                    SetPx(p, w, h, cx + dx, cy + dy, c);
                }
            }
        }

        private static void DrawPlus(Color32[] p, int w, int h, int cx, int cy, int arm, Color32 c)
        {
            FillRect(p, w, h, cx - arm, cy - 1, arm * 2 + 1, 3, c);
            FillRect(p, w, h, cx - 1, cy - arm, 3, arm * 2 + 1, c);
        }

        private static void DrawLine(Color32[] p, int w, int h, int x0, int y0, int x1, int y1, Color32 c, int thickness)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                FillRect(p, w, h, x0 - thickness / 2, y0 - thickness / 2, thickness, thickness, c);
                return;
            }

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                FillRect(p, w, h, x - thickness / 2, y - thickness / 2, Math.Max(1, thickness), Math.Max(1, thickness), c);
            }
        }

        private static void DrawRing(Color32[] p, int w, int h, float cx, float cy, float rInner, float rOuter, Color32 outerCol, Color32 innerCol)
        {
            float rInSq = rInner * rInner;
            float rOutSq = rOuter * rOuter;
            float rMidSq = ((rInner + rOuter) * 0.5f) * ((rInner + rOuter) * 0.5f);

            for (int y = 0; y < h; y++)
            {
                float dy = y - cy;
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= rInSq && d2 <= rOutSq)
                    {
                        p[y * w + x] = d2 <= rMidSq ? innerCol : outerCol;
                    }
                }
            }
        }

        private static void DrawArc(Color32[] p, int w, int h, float cx, float cy, float rInner, float rOuter, float minDeg, float maxDeg, Color32 innerCol, Color32 outerCol)
        {
            float rInSq = rInner * rInner;
            float rOutSq = rOuter * rOuter;
            float rMidSq = ((rInner + rOuter) * 0.5f) * ((rInner + rOuter) * 0.5f);

            for (int y = 0; y < h; y++)
            {
                float dy = y - cy;
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < rInSq || d2 > rOutSq)
                    {
                        continue;
                    }

                    float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (deg >= minDeg && deg <= maxDeg)
                    {
                        p[y * w + x] = d2 <= rMidSq ? innerCol : outerCol;
                    }
                }
            }
        }
    }
}
