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

        private const int VfxKindCount = 17;

        private readonly List<UnityEngine.Object> _ownedResources = new List<UnityEngine.Object>();
        private readonly Sprite[] _enemySprites = new Sprite[4];
        private readonly Sprite[][] _vfxFrames = new Sprite[VfxKindCount][];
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

        private static void GetVfxCanvasSize(CombatVfxKind kind, out int w, out int h)
        {
            switch (kind)
            {
                case CombatVfxKind.WhirlwindRing:
                case CombatVfxKind.TidalNova:
                case CombatVfxKind.TelegraphRing:
                case CombatVfxKind.CritStarburst:
                case CombatVfxKind.BossShockwave:
                case CombatVfxKind.ReviveRuneRing:
                    w = 48;
                    h = 48;
                    return;

                case CombatVfxKind.SlashArc:
                case CombatVfxKind.CrossSlash:
                    w = 40;
                    h = 40;
                    return;

                case CombatVfxKind.ArrowProjectile:
                    w = 40;
                    h = 32;
                    return;

                case CombatVfxKind.ArcaneOrb:
                case CombatVfxKind.HitSparks:
                    w = 36;
                    h = 36;
                    return;

                case CombatVfxKind.DodgeAfterimage:
                case CombatVfxKind.RevivePillar:
                    w = 32;
                    h = 48;
                    return;

                case CombatVfxKind.DustPuff:
                    w = 24;
                    h = 24;
                    return;

                default:
                    w = 32;
                    h = 32;
                    return;
            }
        }

        private Sprite BuildVfxFrame(CombatVfxKind kind, int frameIndex, float t)
        {
            GetVfxCanvasSize(kind, out int w, out int h);
            Color32[] p = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;

            switch (kind)
            {
                case CombatVfxKind.SlashArc:
                    BuildSlashArcFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.WhirlwindRing:
                    BuildWhirlwindRingFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.CrossSlash:
                    BuildCrossSlashFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.ArrowProjectile:
                    BuildArrowProjectileFrame(p, w, h, frameIndex);
                    break;

                case CombatVfxKind.ArcaneOrb:
                    BuildArcaneOrbFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.TidalNova:
                    BuildTidalNovaFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.HitSparks:
                    BuildHitSparksFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.CritStarburst:
                    BuildCritStarburstFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.HealCrosses:
                    BuildHealCrossesFrame(p, w, h, frameIndex);
                    break;

                case CombatVfxKind.ManaDiamonds:
                    BuildManaDiamondsFrame(p, w, h, frameIndex);
                    break;

                case CombatVfxKind.DodgeAfterimage:
                    BuildDodgeAfterimageFrame(p, w, h, frameIndex);
                    break;

                case CombatVfxKind.RevivePillar:
                    BuildRevivePillarFrame(p, w, h, frameIndex, t);
                    break;

                case CombatVfxKind.TelegraphRing:
                    BuildTelegraphRingFrame(p, w, h, cx, cy, frameIndex);
                    break;

                case CombatVfxKind.BossShockwave:
                    BuildBossShockwaveFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.DustPuff:
                    BuildDustPuffFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.DeathSoulWisp:
                    BuildDeathSoulWispFrame(p, w, h, cx, cy, frameIndex, t);
                    break;

                case CombatVfxKind.ReviveRuneRing:
                    BuildReviveRuneRingFrame(p, w, h, cx, cy, frameIndex, t);
                    break;
            }

            bool outline = kind != CombatVfxKind.TelegraphRing
                           && kind != CombatVfxKind.DodgeAfterimage
                           && kind != CombatVfxKind.RevivePillar;
            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.5f), PixelsPerUnit, $"Vfx_{kind}_{frameIndex}", outline);
        }

        private static void BuildSlashArcFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 wakeDeep = new Color32(0x2F, 0x67, 0xA8, 0xD8);
            Color32 steelMid = new Color32(0x63, 0xC5, 0xF5, 0xF5);
            Color32 brightCyan = new Color32(0xB8, 0xF2, 0xFF, 0xFF);
            Color32 leadGold = new Color32(0xFF, 0xF5, 0xC2, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            float minDeg = -84f + t * 24f;
            float maxDeg = 76f + t * 22f;
            float outerR = 14.5f + t * 3.0f;
            float maxThickness = Mathf.Lerp(7.2f, 4.0f, t);

            DrawTaperedCrescentArc(p, w, h, cx - 2f, cy, outerR, maxThickness, minDeg, maxDeg,
                wakeDeep, steelMid, brightCyan, leadGold, whiteHot);

            // Crisp trailing spark pixels peeling off the slash wake
            int sparkCount = 6;
            for (int i = 0; i < sparkCount; i++)
            {
                float frac = (i + 0.5f) / sparkCount;
                float deg = Mathf.Lerp(minDeg + 8f, maxDeg - 10f, frac) - frameIndex * 6f;
                float rad = deg * Mathf.Deg2Rad;
                float sr = outerR - maxThickness * 0.65f - (i % 2 == 0 ? 2.2f : 0.8f) - frameIndex * 0.6f;
                int sx = Mathf.RoundToInt((cx - 2f) + Mathf.Cos(rad) * sr);
                int sy = Mathf.RoundToInt(cy + Mathf.Sin(rad) * sr);
                Color32 scol = (i + frameIndex) % 2 == 0 ? leadGold : brightCyan;
                SetPx(p, w, h, sx, sy, scol);
                if (i % 2 == 0 && frameIndex < 3)
                {
                    SetPx(p, w, h, sx + 1, sy, whiteHot);
                }
            }
        }

        private static void BuildWhirlwindRingFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 wakeDeep = new Color32(0x2B, 0x6E, 0xB8, 0xD8);
            Color32 steelMid = new Color32(0x5B, 0xC6, 0xFA, 0xF5);
            Color32 brightCyan = new Color32(0xB3, 0xF4, 0xFF, 0xFF);
            Color32 leadGold = new Color32(0xFF, 0xF2, 0xB8, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            float rot = frameIndex * 38f;
            float outerR = 16.5f + t * 4.5f;
            float thickness = Mathf.Lerp(6.2f, 3.8f, t);

            // Inner subtle wind-shear ring
            DrawRing(p, w, h, cx, cy, outerR - thickness - 2.6f, outerR - thickness - 1.2f,
                new Color32(0x4E, 0xA8, 0xE8, 0x90), new Color32(0x9E, 0xEC, 0xFF, 0xB0));

            // Twin opposing sweeping crescent blades
            DrawTaperedCrescentArc(p, w, h, cx, cy, outerR, thickness, rot - 82f, rot + 82f,
                wakeDeep, steelMid, brightCyan, leadGold, whiteHot);
            DrawTaperedCrescentArc(p, w, h, cx, cy, outerR, thickness, rot + 98f, rot + 262f,
                wakeDeep, steelMid, brightCyan, leadGold, whiteHot);

            // 8 orbiting spark pixels around the blade trail
            for (int i = 0; i < 8; i++)
            {
                float rad = (rot + i * 45f + 18f) * Mathf.Deg2Rad;
                float sr = outerR + (i % 2 == 0 ? 1.5f : -thickness * 0.7f);
                int sx = Mathf.RoundToInt(cx + Mathf.Cos(rad) * sr);
                int sy = Mathf.RoundToInt(cy + Mathf.Sin(rad) * sr);
                SetPx(p, w, h, sx, sy, i % 2 == 0 ? leadGold : whiteHot);
            }
        }

        private static void BuildCrossSlashFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 violetEdge = new Color32(0x8E, 0x6B, 0xE8, 0xE8);
            Color32 iceCyan = new Color32(0x78, 0xEC, 0xFF, 0xFF);
            Color32 silverCore = new Color32(0xE8, 0xFA, 0xFF, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
            Color32 speedLine = new Color32(0xB8, 0xF5, 0xFF, 0xC8);

            float halfLen = Mathf.Lerp(12.5f, 16.5f, t);
            float maxHalfW = Mathf.Lerp(3.2f, 1.8f, t);

            // Twin X-cross tapered razor slashes
            DrawTaperedBladeLine(p, w, h, cx - halfLen, cy - halfLen, cx + halfLen, cy + halfLen,
                maxHalfW, violetEdge, iceCyan, silverCore, whiteHot);
            DrawTaperedBladeLine(p, w, h, cx - halfLen, cy + halfLen, cx + halfLen, cy - halfLen,
                maxHalfW, violetEdge, iceCyan, silverCore, whiteHot);

            // Parallel speed lines flanking the blades
            int slShift = 2 + frameIndex;
            DrawLine(p, w, h, 5 + slShift, 12, 13 + slShift, 20, speedLine, 1);
            DrawLine(p, w, h, w - 1 - (5 + slShift), h - 13, w - 1 - (13 + slShift), h - 21, speedLine, 1);
            DrawLine(p, w, h, 5 + slShift, h - 13, 13 + slShift, h - 21, speedLine, 1);
            DrawLine(p, w, h, w - 1 - (5 + slShift), 12, w - 1 - (13 + slShift), 20, speedLine, 1);

            // Center flash diamond & corner glints
            int coreR = Math.Max(1, 4 - frameIndex);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR + 1, iceCyan);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR, whiteHot);

            int tipOff = Mathf.RoundToInt(halfLen) + 1;
            SetPx(p, w, h, Mathf.RoundToInt(cx) + tipOff, Mathf.RoundToInt(cy) + tipOff, whiteHot);
            SetPx(p, w, h, Mathf.RoundToInt(cx) - tipOff, Mathf.RoundToInt(cy) - tipOff, whiteHot);
            SetPx(p, w, h, Mathf.RoundToInt(cx) + tipOff, Mathf.RoundToInt(cy) - tipOff, iceCyan);
            SetPx(p, w, h, Mathf.RoundToInt(cx) - tipOff, Mathf.RoundToInt(cy) + tipOff, iceCyan);
        }

        private static void BuildArrowProjectileFrame(Color32[] p, int w, int h, int frameIndex)
        {
            Color32 shaftHi = new Color32(0xD4, 0x99, 0x57, 0xFF);
            Color32 shaftLo = new Color32(0x8C, 0x59, 0x2B, 0xFF);
            Color32 fletchMain = new Color32(0xF5, 0xF2, 0xE6, 0xFF);
            Color32 fletchTip = new Color32(0x52, 0xD6, 0xC8, 0xFF);
            Color32 headDark = new Color32(0x28, 0x9E, 0xD4, 0xFF);
            Color32 headBright = new Color32(0x78, 0xF2, 0xFF, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
            Color32 slipstream = new Color32(0x9C, 0xF5, 0xEC, 0xC8);
            Color32 slipFade = new Color32(0x5C, 0xD4, 0xE8, 0x80);

            int cy = h / 2;

            // Animated wind slipstream trails scrolling left across frames
            int shift = frameIndex * 2;
            DrawLine(p, w, h, Math.Max(1, 9 - shift), cy - 6, Math.Max(5, 22 - shift), cy - 6, slipFade, 1);
            DrawLine(p, w, h, Math.Max(2, 14 - shift), cy - 5, Math.Max(7, 26 - shift), cy - 5, slipstream, 1);
            DrawLine(p, w, h, Math.Max(1, 9 - shift), cy + 6, Math.Max(5, 22 - shift), cy + 6, slipFade, 1);
            DrawLine(p, w, h, Math.Max(2, 14 - shift), cy + 5, Math.Max(7, 26 - shift), cy + 5, slipstream, 1);
            DrawLine(p, w, h, Math.Max(1, 4 - frameIndex), cy, Math.Max(3, 9 - frameIndex), cy, slipFade, 1);

            // Feathered fletching at tail (x = 7..14)
            for (int i = 0; i < 6; i++)
            {
                int fx = 7 + i;
                int wingH = i < 4 ? (i + 2) : (6 - i + 1);
                for (int dy = 1; dy <= wingH; dy++)
                {
                    Color32 fc = (dy == wingH || i < 2) ? fletchTip : fletchMain;
                    SetPx(p, w, h, fx - dy / 2, cy + dy, fc);
                    SetPx(p, w, h, fx - dy / 2, cy - dy, fc);
                }
            }

            // Wooden arrow shaft (x = 8..28)
            FillRect(p, w, h, 8, cy, 21, 1, shaftHi);
            FillRect(p, w, h, 8, cy - 1, 21, 1, shaftLo);

            // Glowing cyan barbed arrowhead (x = 27..36)
            for (int dx = 0; dx <= 9; dx++)
            {
                int halfH = dx < 2 ? dx + 2 : Math.Max(0, (9 - dx) / 2);
                for (int dy = -halfH; dy <= halfH; dy++)
                {
                    Color32 hc = Math.Abs(dy) == halfH ? headDark : (dx >= 5 && dy == 0 ? whiteHot : headBright);
                    SetPx(p, w, h, 27 + dx, cy + dy, hc);
                }
            }
            SetPx(p, w, h, 36, cy, whiteHot);
            SetPx(p, w, h, 35, cy, whiteHot);

            // Trailing cyan spark pixels
            SetPx(p, w, h, 20 - shift, cy - 4, whiteHot);
            SetPx(p, w, h, 16 - shift, cy + 4, headBright);
        }

        private static void BuildArcaneOrbFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 auraOuter = new Color32(0x3D, 0x6F, 0xE8, 0x99);
            Color32 orbMid = new Color32(0x4F, 0xC3, 0xFF, 0xF0);
            Color32 orbBright = new Color32(0xA6, 0xF4, 0xFF, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
            Color32 moteGold = new Color32(0xFF, 0xEB, 0x99, 0xFF);

            float pulse = Mathf.Sin(t * Mathf.PI) * 1.4f;
            float r = 6.8f + pulse;

            // Layered luminous orb
            FillEllipse(p, w, h, cx, cy, r + 3.2f, r + 3.2f, auraOuter);
            FillEllipse(p, w, h, cx, cy, r + 0.8f, r + 0.8f, orbMid);
            FillEllipse(p, w, h, cx, cy, r * 0.72f, r * 0.72f, orbBright);

            // Crisp 4-point star-core flare inside orb
            int arm = Mathf.RoundToInt(r + 2.5f);
            int cxi = Mathf.RoundToInt(cx);
            int cyi = Mathf.RoundToInt(cy);
            DrawTaperedBladeLine(p, w, h, cxi - arm, cyi, cxi + arm, cyi, 1.8f, orbMid, orbBright, whiteHot, whiteHot);
            DrawTaperedBladeLine(p, w, h, cxi, cyi - arm, cxi, cyi + arm, 1.8f, orbMid, orbBright, whiteHot, whiteHot);
            FillDiamond(p, w, h, cxi, cyi, 3, whiteHot);

            // 4 orbiting pixel motes
            float baseAng = frameIndex * 28f;
            for (int i = 0; i < 4; i++)
            {
                float rad = (baseAng + i * 90f) * Mathf.Deg2Rad;
                float mr = 12.2f + (i % 2 == 0 ? 1.5f : -0.5f);
                int mx = Mathf.RoundToInt(cx + Mathf.Cos(rad) * mr);
                int my = Mathf.RoundToInt(cy + Mathf.Sin(rad) * mr);
                Color32 mc = i % 2 == 0 ? whiteHot : moteGold;
                FillDiamond(p, w, h, mx, my, 1, orbBright);
                SetPx(p, w, h, mx, my, mc);
            }
        }

        private static void BuildTidalNovaFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 deepArcane = new Color32(0x28, 0x8F, 0xD4, 0xE8);
            Color32 brightCyan = new Color32(0x73, 0xEE, 0xFF, 0xFF);
            Color32 iceWhite = new Color32(0xEB, 0xFD, 0xFF, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            float outerR = 13.5f + t * 8.0f;
            float innerR = outerR - 4.2f;
            float rotDeg = frameIndex * 11.25f;

            // Outer & inner concentric arcane rings
            DrawRing(p, w, h, cx, cy, outerR - 2.2f, outerR, deepArcane, brightCyan);
            DrawRing(p, w, h, cx, cy, Math.Max(2f, innerR - 1.6f), innerR, brightCyan, iceWhite);

            // Intricate 8-point arcane rune star (2 rotated overlapping squares)
            float starR = outerR - 1.0f;
            for (int sq = 0; sq < 2; sq++)
            {
                float offset = rotDeg + sq * 45f;
                for (int i = 0; i < 4; i++)
                {
                    float a0 = (offset + i * 90f) * Mathf.Deg2Rad;
                    float a1 = (offset + (i + 1) * 90f) * Mathf.Deg2Rad;
                    int x0 = Mathf.RoundToInt(cx + Mathf.Cos(a0) * starR);
                    int y0 = Mathf.RoundToInt(cy + Mathf.Sin(a0) * starR);
                    int x1 = Mathf.RoundToInt(cx + Mathf.Cos(a1) * starR);
                    int y1 = Mathf.RoundToInt(cy + Mathf.Sin(a1) * starR);
                    DrawLine(p, w, h, x0, y0, x1, y1, brightCyan, 1);
                }
            }

            // 8 radial rune nodes at the star vertices
            for (int i = 0; i < 8; i++)
            {
                float rad = (rotDeg + i * 45f) * Mathf.Deg2Rad;
                int nx = Mathf.RoundToInt(cx + Mathf.Cos(rad) * outerR);
                int ny = Mathf.RoundToInt(cy + Mathf.Sin(rad) * outerR);
                FillDiamond(p, w, h, nx, ny, 2, brightCyan);
                SetPx(p, w, h, nx, ny, whiteHot);
            }

            // Central luminous star-core (fades in size as nova expands)
            int coreR = Math.Max(1, 4 - frameIndex);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR + 1, brightCyan);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR, whiteHot);
        }

        private static void BuildHitSparksFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 ember = new Color32(0xFF, 0x7A, 0x33, 0xFF);
            Color32 warmGold = new Color32(0xFF, 0xD9, 0x5E, 0xFF);
            Color32 paleGold = new Color32(0xFF, 0xF5, 0xB8, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            float cardReach = 9.5f + t * 6.5f;
            float diagReach = cardReach * 0.72f;
            float rayW = Mathf.Lerp(2.1f, 1.1f, t);

            // 8-pointed starburst rays
            for (int i = 0; i < 8; i++)
            {
                bool cardinal = (i % 2) == 0;
                float rad = (i * 45f) * Mathf.Deg2Rad;
                float reach = cardinal ? cardReach : diagReach;
                float start = frameIndex >= 2 ? 2.5f : 0f;
                float x0 = cx + Mathf.Cos(rad) * start;
                float y0 = cy + Mathf.Sin(rad) * start;
                float x1 = cx + Mathf.Cos(rad) * reach;
                float y1 = cy + Mathf.Sin(rad) * reach;
                DrawTaperedBladeLine(p, w, h, x0, y0, x1, y1, cardinal ? rayW : rayW * 0.8f,
                    ember, warmGold, paleGold, whiteHot);
            }

            // White-hot central core diamond
            int coreR = Math.Max(1, 4 - frameIndex);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR + 1, warmGold);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR, whiteHot);

            // Outer ember pixels flying outward
            for (int i = 0; i < 8; i++)
            {
                float rad = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                float er = 7.5f + frameIndex * 2.8f + (i % 2 == 0 ? 1.2f : 0f);
                int ex = Mathf.RoundToInt(cx + Mathf.Cos(rad) * er);
                int ey = Mathf.RoundToInt(cy + Mathf.Sin(rad) * er);
                SetPx(p, w, h, ex, ey, i % 2 == 0 ? ember : warmGold);
            }
        }

        private static void BuildCritStarburstFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 coralEmber = new Color32(0xFF, 0x5E, 0x36, 0xFF);
            Color32 richGold = new Color32(0xFF, 0xC8, 0x3D, 0xFF);
            Color32 lemonGlow = new Color32(0xFF, 0xF3, 0xA3, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            // Expanding thin golden shock ring
            float ringR = 9f + t * 10.5f;
            DrawRing(p, w, h, cx, cy, ringR - 1.5f, ringR, coralEmber, richGold);

            float cardReach = 14.5f + t * 7.5f;
            float diagReach = cardReach * 0.74f;
            float rayW = Mathf.Lerp(3.0f, 1.5f, t);

            // Bold 8-pointed golden-white starburst
            for (int i = 0; i < 8; i++)
            {
                bool cardinal = (i % 2) == 0;
                float rad = (i * 45f) * Mathf.Deg2Rad;
                float reach = cardinal ? cardReach : diagReach;
                float x1 = cx + Mathf.Cos(rad) * reach;
                float y1 = cy + Mathf.Sin(rad) * reach;
                DrawTaperedBladeLine(p, w, h, cx, cy, x1, y1, cardinal ? rayW : rayW * 0.75f,
                    coralEmber, richGold, lemonGlow, whiteHot);
            }

            // Large white-hot core
            int coreR = Math.Max(2, 6 - frameIndex);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR + 2, richGold);
            FillDiamond(p, w, h, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), coreR, whiteHot);

            // 12 scattered outer ember pixels
            for (int i = 0; i < 12; i++)
            {
                float rad = (i * 30f + 15f) * Mathf.Deg2Rad;
                float er = 12f + frameIndex * 3.2f + (i % 3);
                int ex = Mathf.RoundToInt(cx + Mathf.Cos(rad) * er);
                int ey = Mathf.RoundToInt(cy + Mathf.Sin(rad) * er);
                SetPx(p, w, h, ex, ey, i % 3 == 0 ? whiteHot : (i % 2 == 0 ? richGold : coralEmber));
            }
        }

        private static void BuildHealCrossesFrame(Color32[] p, int w, int h, int frameIndex)
        {
            Color32 deepGreen = new Color32(0x2A, 0xB3, 0x57, 0xFF);
            Color32 mintGreen = new Color32(0x6C, 0xF5, 0x8D, 0xFF);
            Color32 whiteMint = new Color32(0xF0, 0xFF, 0xF4, 0xFF);

            int lift = frameIndex * 3;
            DrawShadedPlus(p, w, h, 16, 11 + lift, 5, deepGreen, mintGreen, whiteMint);
            DrawShadedPlus(p, w, h, 8, 15 + lift, 3, deepGreen, mintGreen, whiteMint);
            DrawShadedPlus(p, w, h, 24, 13 + lift, 3, deepGreen, mintGreen, whiteMint);

            SetPx(p, w, h, 12, 8 + lift * 2, whiteMint);
            SetPx(p, w, h, 21, 9 + lift * 2, mintGreen);
        }

        private static void BuildManaDiamondsFrame(Color32[] p, int w, int h, int frameIndex)
        {
            Color32 deepSapphire = new Color32(0x30, 0x82, 0xE6, 0xFF);
            Color32 skyCyan = new Color32(0x78, 0xE2, 0xFF, 0xFF);
            Color32 whiteHot = new Color32(0xF5, 0xFD, 0xFF, 0xFF);

            int lift = frameIndex * 3;
            FillDiamond(p, w, h, 16, 11 + lift, 5, deepSapphire);
            FillDiamond(p, w, h, 16, 12 + lift, 3, skyCyan);
            FillDiamond(p, w, h, 15, 13 + lift, 1, whiteHot);

            FillDiamond(p, w, h, 8, 15 + lift, 3, deepSapphire);
            FillDiamond(p, w, h, 8, 16 + lift, 1, whiteHot);

            FillDiamond(p, w, h, 24, 13 + lift, 3, deepSapphire);
            FillDiamond(p, w, h, 24, 14 + lift, 1, skyCyan);

            SetPx(p, w, h, 12, 8 + lift * 2, whiteHot);
            SetPx(p, w, h, 21, 10 + lift * 2, skyCyan);
        }

        private static void BuildDodgeAfterimageFrame(Color32[] p, int w, int h, int frameIndex)
        {
            byte outerA = (byte)(210 - frameIndex * 42);
            byte midA = (byte)(230 - frameIndex * 44);
            byte coreA = (byte)(245 - frameIndex * 48);

            Color32 tealRim = new Color32(0x28, 0xB8, 0xD4, outerA);
            Color32 cyanBody = new Color32(0x6E, 0xEE, 0xFF, midA);
            Color32 whiteCore = new Color32(0xE6, 0xFC, 0xFF, coreA);
            Color32 streak = new Color32(0x78, 0xF0, 0xFF, (byte)(outerA * 0.7f));

            // Stylized cyan-teal traveler silhouette (32x48 proportions)
            // Striding boots & legs
            DrawLine(p, w, h, 14, 18, 10, 7, tealRim, 4);
            DrawLine(p, w, h, 18, 18, 22, 8, tealRim, 4);
            DrawLine(p, w, h, 14, 18, 11, 8, cyanBody, 2);
            DrawLine(p, w, h, 18, 18, 21, 9, cyanBody, 2);

            // Flowing cloak & torso
            FillEllipse(p, w, h, 16.5f, 25f, 6.5f, 9.2f, tealRim);
            FillEllipse(p, w, h, 17f, 25.5f, 4.8f, 7.6f, cyanBody);
            FillEllipse(p, w, h, 17.5f, 26f, 2.4f, 5.2f, whiteCore);

            // Wind-swept scarf tail streaming left
            DrawLine(p, w, h, 13, 30, 5 + frameIndex, 27, tealRim, 3);
            DrawLine(p, w, h, 13, 30, 6 + frameIndex, 28, cyanBody, 1);

            // Traveler head / hood silhouette
            FillEllipse(p, w, h, 17f, 37.5f, 5.2f, 5.5f, tealRim);
            FillEllipse(p, w, h, 17.5f, 38f, 3.8f, 4.2f, cyanBody);
            FillEllipse(p, w, h, 18.2f, 38.5f, 1.8f, 2.2f, whiteCore);

            // Crisp horizontal dash speed-lines trailing behind
            int sx = 2 + frameIndex;
            DrawLine(p, w, h, sx, 36, sx + 7, 36, streak, 1);
            DrawLine(p, w, h, sx - 1, 24, sx + 8, 24, streak, 1);
            DrawLine(p, w, h, sx + 1, 13, sx + 6, 13, streak, 1);
        }

        private static void BuildRevivePillarFrame(Color32[] p, int w, int h, int frameIndex, float t)
        {
            byte auraA = (byte)(155 - frameIndex * 24);
            byte goldA = (byte)(225 - frameIndex * 32);
            byte coreA = (byte)(250 - frameIndex * 34);

            Color32 cyanAura = new Color32(0x4C, 0xE6, 0xF5, auraA);
            Color32 warmGold = new Color32(0xFF, 0xD8, 0x66, goldA);
            Color32 paleGold = new Color32(0xFF, 0xF5, 0xC4, coreA);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, coreA);

            int cx = w / 2;
            int outerHalfW = Math.Max(4, Mathf.RoundToInt(Mathf.Lerp(10f, 6.5f, t)));
            int goldHalfW = Math.Max(3, outerHalfW - 3);
            int coreHalfW = Math.Max(1, goldHalfW - 2);

            // Vertical cyan-gold radiant light column
            FillRect(p, w, h, cx - outerHalfW, 3, outerHalfW * 2, h - 5, cyanAura);
            FillRect(p, w, h, cx - goldHalfW, 2, goldHalfW * 2, h - 4, warmGold);
            FillRect(p, w, h, cx - coreHalfW - 1, 2, (coreHalfW + 1) * 2, h - 4, paleGold);
            FillRect(p, w, h, cx - coreHalfW, 2, coreHalfW * 2, h - 4, whiteHot);

            // Grounded radiant flare base
            FillEllipse(p, w, h, cx, 5f, outerHalfW + 3f, 3.2f, cyanAura);
            FillEllipse(p, w, h, cx, 5f, goldHalfW + 2f, 2.2f, warmGold);
            FillEllipse(p, w, h, cx, 5f, coreHalfW + 1.5f, 1.4f, whiteHot);

            // Rising horizontal light band
            int bandY = 10 + frameIndex * 9;
            FillRect(p, w, h, cx - outerHalfW - 1, bandY, (outerHalfW + 1) * 2, 2, paleGold);

            // Upward floating golden-white sparkle pixels
            for (int i = 0; i < 8; i++)
            {
                int sx = cx + ((i % 2 == 0 ? -1 : 1) * (3 + (i * 3) % (outerHalfW + 2)));
                int sy = (6 + i * 5 + frameIndex * 4) % (h - 4);
                SetPx(p, w, h, sx, sy, i % 2 == 0 ? whiteHot : warmGold);
                if (i % 3 == 0)
                {
                    SetPx(p, w, h, sx, sy + 1, paleGold);
                }
            }
        }

        private static void BuildTelegraphRingFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex)
        {
            bool pulseOn = (frameIndex % 2) == 1;
            Color32 dangerFill = new Color32(0xFF, 0x3B, 0x30, pulseOn ? (byte)0x58 : (byte)0x40);
            Color32 dangerRim = pulseOn
                ? new Color32(0xFF, 0x7A, 0x3D, 0xF5)
                : new Color32(0xF0, 0x38, 0x30, 0xE8);
            Color32 dangerHot = new Color32(0xFF, 0xD2, 0x7A, 0xFF);
            Color32 darkRim = new Color32(0x6E, 0x18, 0x22, 0xE8);

            // Translucent danger interior wash
            FillEllipse(p, w, h, cx, cy, 20.5f, 20.5f, dangerFill);

            // Crisp outer danger ring with dark edge definition
            DrawRing(p, w, h, cx, cy, 21.0f, 22.3f, darkRim, darkRim);
            DrawRing(p, w, h, cx, cy, 18.4f, 21.0f, dangerRim, dangerHot);
            DrawRing(p, w, h, cx, cy, 17.2f, 18.4f, darkRim, darkRim);

            // Segmented inner tick marks (16 ticks around perimeter, 8 bold cardinal/diagonal notches)
            for (int i = 0; i < 16; i++)
            {
                float rad = (i * 22.5f) * Mathf.Deg2Rad;
                bool major = (i % 2) == 0;
                float rIn = major ? 12.0f : 14.5f;
                float rOut = 17.0f;
                int x0 = Mathf.RoundToInt(cx + Mathf.Cos(rad) * rIn);
                int y0 = Mathf.RoundToInt(cy + Mathf.Sin(rad) * rIn);
                int x1 = Mathf.RoundToInt(cx + Mathf.Cos(rad) * rOut);
                int y1 = Mathf.RoundToInt(cy + Mathf.Sin(rad) * rOut);
                DrawLine(p, w, h, x0, y0, x1, y1, major ? dangerHot : dangerRim, 1);
            }

            // Inner dashed warning circle
            for (int deg = 0; deg < 360; deg += 4)
            {
                if ((deg / 15) % 2 != 0)
                {
                    continue;
                }
                float rad = deg * Mathf.Deg2Rad;
                int rx = Mathf.RoundToInt(cx + Mathf.Cos(rad) * 10.0f);
                int ry = Mathf.RoundToInt(cy + Mathf.Sin(rad) * 10.0f);
                SetPx(p, w, h, rx, ry, dangerRim);
            }
        }

        private static void BuildBossShockwaveFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 crimsonOuter = new Color32(0xE8, 0x35, 0x5C, 0xF5);
            Color32 seafoamMid = new Color32(0x42, 0xED, 0xE2, 0xFF);
            Color32 brightFoam = new Color32(0xB3, 0xFF, 0xFA, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            float baseR = 11.0f + t * 8.5f;
            float bandW = Mathf.Lerp(5.2f, 3.2f, t);
            float phase = frameIndex * 0.55f;

            // Jagged sea-foam & crimson-cyan shockwave ring
            for (int y = 0; y < h; y++)
            {
                float dy = y - cy;
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float jag = Mathf.Sin(ang * 8f + phase) * 2.1f + Mathf.Cos(ang * 12f - phase * 1.3f) * 1.2f;
                    float rOut = baseR + jag;
                    float rIn = rOut - bandW;

                    if (dist >= rIn && dist <= rOut)
                    {
                        float u = (dist - rIn) / Mathf.Max(0.01f, bandW);
                        if (u > 0.72f)
                        {
                            p[y * w + x] = crimsonOuter;
                        }
                        else if (u > 0.36f)
                        {
                            p[y * w + x] = seafoamMid;
                        }
                        else if (u > 0.16f)
                        {
                            p[y * w + x] = brightFoam;
                        }
                        else
                        {
                            p[y * w + x] = whiteHot;
                        }
                    }
                }
            }

            // Secondary inner echo ring
            float echoR = Math.Max(3.5f, baseR - bandW - 3.2f);
            DrawRing(p, w, h, cx, cy, echoR - 1.2f, echoR, crimsonOuter, brightFoam);

            // Outer jagged energy spray sparks
            for (int i = 0; i < 10; i++)
            {
                float rad = (i * 36f + frameIndex * 14f) * Mathf.Deg2Rad;
                float sr = baseR + 2.8f + (i % 2 == 0 ? 1.5f : 0f);
                int sx = Mathf.RoundToInt(cx + Mathf.Cos(rad) * sr);
                int sy = Mathf.RoundToInt(cy + Mathf.Sin(rad) * sr);
                SetPx(p, w, h, sx, sy, i % 2 == 0 ? whiteHot : crimsonOuter);
            }
        }

        private static void BuildDustPuffFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            byte alpha = (byte)(240 - frameIndex * 38);
            Color32 shadowTaupe = new Color32(0x8C, 0x7B, 0x6C, alpha);
            Color32 midSand = new Color32(0xC9, 0xB7, 0xA1, alpha);
            Color32 creamHi = new Color32(0xF0, 0xE6, 0xD6, alpha);

            float spread = 1.5f + t * 3.8f;
            float lobeR = Mathf.Lerp(5.4f, 3.0f, t);

            // 3-tone overlapping soft dust cloud lobes
            FillEllipse(p, w, h, cx - spread * 0.9f, cy - 0.8f + t * 1.2f, lobeR * 0.95f, lobeR * 0.85f, shadowTaupe);
            FillEllipse(p, w, h, cx + spread * 0.9f, cy - 0.6f + t * 1.4f, lobeR * 0.90f, lobeR * 0.82f, shadowTaupe);
            FillEllipse(p, w, h, cx, cy + spread * 0.55f, lobeR * 1.05f, lobeR * 0.92f, shadowTaupe);

            FillEllipse(p, w, h, cx - spread * 0.85f, cy - 0.2f + t * 1.2f, lobeR * 0.78f, lobeR * 0.70f, midSand);
            FillEllipse(p, w, h, cx + spread * 0.85f, cy + t * 1.4f, lobeR * 0.74f, lobeR * 0.68f, midSand);
            FillEllipse(p, w, h, cx, cy + spread * 0.65f + 0.5f, lobeR * 0.88f, lobeR * 0.78f, midSand);

            // Upper-left cream highlights
            FillEllipse(p, w, h, cx - spread * 0.9f - 0.5f, cy + 0.6f + t * 1.2f, lobeR * 0.45f, lobeR * 0.38f, creamHi);
            FillEllipse(p, w, h, cx - 0.6f, cy + spread * 0.7f + 1.1f, lobeR * 0.52f, lobeR * 0.42f, creamHi);

            // Dispersing dust motes
            SetPx(p, w, h, Mathf.RoundToInt(cx - spread * 1.7f), Mathf.RoundToInt(cy + 2f + frameIndex), creamHi);
            SetPx(p, w, h, Mathf.RoundToInt(cx + spread * 1.6f), Mathf.RoundToInt(cy + 3f + frameIndex), midSand);
        }

        private static void BuildDeathSoulWispFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 spectralBlue = new Color32(0x45, 0x8F, 0xE6, 0xEB);
            Color32 paleIce = new Color32(0x9E, 0xE4, 0xFF, 0xFA);
            Color32 whiteSoul = new Color32(0xF2, 0xFD, 0xFF, 0xFF);
            Color32 emberCyan = new Color32(0x78, 0xF7, 0xFF, 0xFF);
            Color32 emberGold = new Color32(0xFF, 0xE8, 0x9E, 0xFF);

            float liftY = cy + 1.5f + t * 3.0f;
            float swayX = Mathf.Sin(t * Mathf.PI * 2f) * 1.6f;

            // S-curve curling ethereal wisp tail below the spirit orb
            for (int step = 0; step < 12; step++)
            {
                float frac = step / 11f;
                float tx = cx + swayX + Mathf.Sin(frac * Mathf.PI * 1.6f + frameIndex * 1.1f) * (2.6f * frac);
                float ty = liftY - 2f - step * 1.05f;
                float tr = Mathf.Lerp(3.8f, 0.9f, frac);
                FillEllipse(p, w, h, tx, ty, tr, tr, frac < 0.5f ? paleIce : spectralBlue);
            }

            // Teardrop spirit body & glowing white-hot core
            FillEllipse(p, w, h, cx + swayX, liftY, 5.4f, 6.4f, spectralBlue);
            FillEllipse(p, w, h, cx + swayX, liftY + 0.6f, 3.8f, 4.8f, paleIce);
            FillEllipse(p, w, h, cx + swayX, liftY + 1.2f, 2.0f, 2.8f, whiteSoul);

            // Subtle upper flame crest
            FillDiamond(p, w, h, Mathf.RoundToInt(cx + swayX), Mathf.RoundToInt(liftY + 6.2f), 2, paleIce);
            SetPx(p, w, h, Mathf.RoundToInt(cx + swayX), Mathf.RoundToInt(liftY + 8f), whiteSoul);

            // Twin orbiting ember motes
            float ang1 = (frameIndex * 45f + 20f) * Mathf.Deg2Rad;
            float ang2 = (frameIndex * 45f + 200f) * Mathf.Deg2Rad;
            int m1x = Mathf.RoundToInt(cx + Mathf.Cos(ang1) * 9.5f);
            int m1y = Mathf.RoundToInt(liftY + Mathf.Sin(ang1) * 5.0f - 1f);
            int m2x = Mathf.RoundToInt(cx + Mathf.Cos(ang2) * 9.5f);
            int m2y = Mathf.RoundToInt(liftY + Mathf.Sin(ang2) * 5.0f + 1f);

            FillDiamond(p, w, h, m1x, m1y, 1, emberCyan);
            SetPx(p, w, h, m1x, m1y, whiteSoul);
            FillDiamond(p, w, h, m2x, m2y, 1, emberGold);
            SetPx(p, w, h, m2x, m2y, whiteSoul);
        }

        private static void BuildReviveRuneRingFrame(Color32[] p, int w, int h, float cx, float cy, int frameIndex, float t)
        {
            Color32 deepGold = new Color32(0xD9, 0x99, 0x2B, 0xF5);
            Color32 brightGold = new Color32(0xFF, 0xDF, 0x6B, 0xFF);
            Color32 cyanRune = new Color32(0x52, 0xEB, 0xFF, 0xFF);
            Color32 paleCyan = new Color32(0xC2, 0xFD, 0xFF, 0xFF);
            Color32 whiteHot = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            float outerR = 19.0f + t * 2.5f;
            float innerR = 11.5f + t * 1.5f;
            float rotDeg = frameIndex * 11.25f;

            // Ornate golden outer sacred ring & cyan inner sacred ring
            DrawRing(p, w, h, cx, cy, outerR - 2.3f, outerR, deepGold, brightGold);
            DrawRing(p, w, h, cx, cy, innerR - 1.8f, innerR, cyanRune, paleCyan);

            // Inner sacred 8-pointed star
            float starR = innerR - 0.5f;
            for (int sq = 0; sq < 2; sq++)
            {
                float off = rotDeg + sq * 45f;
                for (int i = 0; i < 4; i++)
                {
                    float a0 = (off + i * 90f) * Mathf.Deg2Rad;
                    float a1 = (off + (i + 1) * 90f) * Mathf.Deg2Rad;
                    DrawLine(p, w, h,
                        Mathf.RoundToInt(cx + Mathf.Cos(a0) * starR),
                        Mathf.RoundToInt(cy + Mathf.Sin(a0) * starR),
                        Mathf.RoundToInt(cx + Mathf.Cos(a1) * starR),
                        Mathf.RoundToInt(cy + Mathf.Sin(a1) * starR),
                        sq == 0 ? brightGold : cyanRune, 1);
                }
            }

            // 8 radial sacred rune glyphs between inner and outer rings
            float glyphR = (outerR + innerR) * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                float rad = (rotDeg + i * 45f) * Mathf.Deg2Rad;
                int gx = Mathf.RoundToInt(cx + Mathf.Cos(rad) * glyphR);
                int gy = Mathf.RoundToInt(cy + Mathf.Sin(rad) * glyphR);
                if (i % 2 == 0)
                {
                    // Sacred diamond sigil
                    FillDiamond(p, w, h, gx, gy, 2, cyanRune);
                    SetPx(p, w, h, gx, gy, whiteHot);
                }
                else
                {
                    // Sacred golden cross glyph
                    SetPx(p, w, h, gx, gy, whiteHot);
                    SetPx(p, w, h, gx - 1, gy, brightGold);
                    SetPx(p, w, h, gx + 1, gy, brightGold);
                    SetPx(p, w, h, gx, gy - 1, brightGold);
                    SetPx(p, w, h, gx, gy + 1, brightGold);
                }

                // Bright node dot on outer golden rim
                int ox = Mathf.RoundToInt(cx + Mathf.Cos(rad) * (outerR - 1f));
                int oy = Mathf.RoundToInt(cy + Mathf.Sin(rad) * (outerR - 1f));
                SetPx(p, w, h, ox, oy, whiteHot);
            }
        }

        private static void DrawTaperedCrescentArc(
            Color32[] p, int w, int h, float cx, float cy,
            float outerRadius, float maxThickness, float minDeg, float maxDeg,
            Color32 wakeDeep, Color32 steelMid, Color32 brightCyan, Color32 leadGold, Color32 whiteHot)
        {
            float spanDeg = Mathf.Max(1f, maxDeg - minDeg);
            for (int y = 0; y < h; y++)
            {
                float dy = y - cy;
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > outerRadius || dist < outerRadius - maxThickness - 0.5f)
                    {
                        continue;
                    }

                    float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    // Normalize angle into [minDeg, minDeg + 360)
                    while (deg < minDeg)
                    {
                        deg += 360f;
                    }
                    while (deg >= minDeg + 360f)
                    {
                        deg -= 360f;
                    }

                    if (deg > maxDeg)
                    {
                        continue;
                    }

                    float u = (deg - minDeg) / spanDeg;
                    // Smooth crescent taper: thick in the middle, razor sharp at both tips
                    float taper = Mathf.Sin(u * Mathf.PI);
                    float localThickness = maxThickness * Mathf.Pow(taper, 0.72f);
                    if (localThickness < 0.75f)
                    {
                        continue;
                    }

                    float rIn = outerRadius - localThickness;
                    if (dist < rIn)
                    {
                        continue;
                    }

                    float radialFrac = (dist - rIn) / Mathf.Max(0.01f, localThickness);
                    if (radialFrac > 0.84f && taper > 0.35f)
                    {
                        p[y * w + x] = whiteHot;
                    }
                    else if (radialFrac > 0.64f)
                    {
                        p[y * w + x] = leadGold;
                    }
                    else if (radialFrac > 0.36f)
                    {
                        p[y * w + x] = brightCyan;
                    }
                    else if (radialFrac > 0.16f)
                    {
                        p[y * w + x] = steelMid;
                    }
                    else
                    {
                        p[y * w + x] = wakeDeep;
                    }
                }
            }
        }

        private static void DrawTaperedBladeLine(
            Color32[] p, int w, int h, float x0, float y0, float x1, float y1,
            float maxHalfWidth, Color32 outerCol, Color32 midCol, Color32 innerCol, Color32 coreCol)
        {
            float vx = x1 - x0;
            float vy = y1 - y0;
            float lenSq = vx * vx + vy * vy;
            if (lenSq < 0.001f)
            {
                return;
            }

            int pad = Mathf.CeilToInt(maxHalfWidth) + 1;
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1)) - pad);
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(x0, x1)) + pad);
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1)) - pad);
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(y0, y1)) + pad);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float t = ((x - x0) * vx + (y - y0) * vy) / lenSq;
                    if (t < 0f || t > 1f)
                    {
                        continue;
                    }

                    float px = x0 + vx * t;
                    float py = y0 + vy * t;
                    float dist = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));

                    // Taper to razor points at ends (0 and 1), widest in center
                    float taper = Mathf.Sin(t * Mathf.PI);
                    float localHalfW = Mathf.Max(0.55f, maxHalfWidth * (0.2f + 0.8f * taper));
                    if (dist > localHalfW)
                    {
                        continue;
                    }

                    float u = dist / localHalfW;
                    Color32 col = u < 0.28f ? coreCol : (u < 0.56f ? innerCol : (u < 0.82f ? midCol : outerCol));
                    // Preserve brighter pixels at intersections
                    Color32 existing = p[y * w + x];
                    if (existing.a == 0 || (col.r + col.g + col.b) >= (existing.r + existing.g + existing.b))
                    {
                        p[y * w + x] = col;
                    }
                }
            }
        }

        private static void DrawShadedPlus(Color32[] p, int w, int h, int cx, int cy, int arm, Color32 border, Color32 fill, Color32 core)
        {
            FillRect(p, w, h, cx - arm, cy - 1, arm * 2 + 1, 3, border);
            FillRect(p, w, h, cx - 1, cy - arm, 3, arm * 2 + 1, border);
            FillRect(p, w, h, cx - arm + 1, cy, Math.Max(1, arm * 2 - 1), 1, fill);
            FillRect(p, w, h, cx, cy - arm + 1, 1, Math.Max(1, arm * 2 - 1), fill);
            SetPx(p, w, h, cx, cy, core);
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
