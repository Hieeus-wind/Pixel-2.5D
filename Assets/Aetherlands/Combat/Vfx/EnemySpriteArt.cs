using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Combat
{
    public enum EnemyAnimState : byte
    {
        Idle = 0,
        Run = 1,
        Windup = 2,
        Attack = 3,
        Hurt = 4,
        Death = 5
    }

    /// <summary>
    /// 100% procedural FilterMode.Point pixel-art animation sprite sheet generator for all
    /// Aetherlands enemy archetypes and the Reef Warden Co-op Boss.
    /// Uses #343448 dark ink outlines, 3-tone shading, and crisp rim highlights matching
    /// the Aetherlands HD-2D coastal fantasy Art Bible. Tracks all generated Texture2D and
    /// Sprite resources for leak-free cleanup in Dispose().
    /// </summary>
    public sealed class EnemySpriteArt : IDisposable
    {
        public const float PixelsPerUnit = 32f;

        private const int ArchetypeCount = 4;
        private const int AnimStateCount = 6;

        private static readonly Color32 Outline = new Color32(0x34, 0x34, 0x48, 0xFF);
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 HurtRim = new Color32(0xFF, 0xF5, 0xCC, 0xFF);
        private static readonly Color32 WarnFlare = new Color32(0xFF, 0xE6, 0x6D, 0xFF);
        private static readonly Color32 WarnHot = new Color32(0xFF, 0xFA, 0xE0, 0xFF);

        private readonly List<UnityEngine.Object> _ownedResources = new List<UnityEngine.Object>(128);
        private readonly Sprite[][][] _cache = new Sprite[ArchetypeCount][][];
        private bool _disposed;

        public int OwnedResourceCount => _ownedResources.Count;
        public bool IsDisposed => _disposed;

        public EnemySpriteArt()
        {
            for (int a = 0; a < ArchetypeCount; a++)
            {
                _cache[a] = new Sprite[AnimStateCount][];
            }
        }

        public int GetFrameCount(EnemyAnimState state)
        {
            return GetAnimFrameCount(state);
        }

        public static int GetAnimFrameCount(EnemyAnimState state)
        {
            return state switch
            {
                EnemyAnimState.Idle => 2,
                EnemyAnimState.Run => 3,
                EnemyAnimState.Windup => 2,
                EnemyAnimState.Attack => 2,
                EnemyAnimState.Hurt => 1,
                EnemyAnimState.Death => 3,
                _ => 1
            };
        }

        public Sprite[] GetFrames(EnemyArchetype archetype, EnemyAnimState state)
        {
            if (_disposed)
            {
                return null;
            }

            int aIdx = (int)archetype;
            int sIdx = (int)state;
            if (aIdx < 0 || aIdx >= ArchetypeCount || sIdx < 0 || sIdx >= AnimStateCount)
            {
                return null;
            }

            Sprite[] frames = _cache[aIdx][sIdx];
            if (frames == null)
            {
                frames = BuildStrip(archetype, state);
                _cache[aIdx][sIdx] = frames;
            }

            return frames;
        }

        public Sprite GetFrame(EnemyArchetype archetype, EnemyAnimState state, int frameIndex)
        {
            Sprite[] frames = GetFrames(archetype, state);
            if (frames == null || frames.Length == 0)
            {
                return null;
            }

            int idx = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
            return frames[idx];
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
            for (int a = 0; a < ArchetypeCount; a++)
            {
                Array.Clear(_cache[a], 0, AnimStateCount);
            }
        }

        private Sprite[] BuildStrip(EnemyArchetype archetype, EnemyAnimState state)
        {
            int count = GetAnimFrameCount(state);
            Sprite[] frames = new Sprite[count];
            for (int f = 0; f < count; f++)
            {
                frames[f] = archetype switch
                {
                    EnemyArchetype.ShoreCrab => BuildShoreCrabFrame(state, f),
                    EnemyArchetype.SporeCreature => BuildSporeCreatureFrame(state, f),
                    EnemyArchetype.ArmoredGuardian => BuildArmoredGuardianFrame(state, f),
                    EnemyArchetype.ReefWardenBoss => BuildReefWardenBossFrame(state, f),
                    _ => BuildShoreCrabFrame(state, f)
                };
            }

            return frames;
        }

        // =========================================================================
        // 1. SHORE CRAB (32x32)
        // =========================================================================
        private Sprite BuildShoreCrabFrame(EnemyAnimState state, int frame)
        {
            const int w = 32;
            const int h = 32;
            Color32[] p = new Color32[w * h];

            Color32 shellDark = new Color32(0x9E, 0x32, 0x2C, 0xFF);
            Color32 shellMid = new Color32(0xDE, 0x52, 0x42, 0xFF);
            Color32 shellHi = new Color32(0xFA, 0x8F, 0x6B, 0xFF);
            Color32 shellRim = new Color32(0xFF, 0xC8, 0xA6, 0xFF);
            Color32 belly = new Color32(0xF2, 0xD3, 0xA8, 0xFF);
            Color32 bellyShade = new Color32(0xD6, 0xAE, 0x80, 0xFF);
            Color32 eyeWhite = new Color32(0xF8, 0xFC, 0xFF, 0xFF);
            Color32 pupil = new Color32(0x1D, 0x1D, 0x2E, 0xFF);
            Color32 snapFlash = new Color32(0xFF, 0xEB, 0x99, 0xFF);

            if (state == EnemyAnimState.Death)
            {
                if (frame == 0)
                {
                    // Staggering sideways
                    DrawLine(p, w, h, 8, 9, 4, 4, shellDark, 1);
                    DrawLine(p, w, h, 10, 11, 5, 8, shellDark, 1);
                    DrawLine(p, w, h, 22, 10, 27, 6, shellDark, 1);
                    DrawLine(p, w, h, 23, 13, 28, 11, shellDark, 1);

                    FillEllipse(p, w, h, 15f, 12f, 9f, 6f, shellDark);
                    FillEllipse(p, w, h, 15f, 13f, 8f, 5f, shellMid);
                    FillEllipse(p, w, h, 14f, 15f, 5.5f, 2.5f, shellHi);
                    FillEllipse(p, w, h, 16f, 10f, 6.5f, 2.5f, belly);

                    // Drooping pincers
                    FillEllipse(p, w, h, 6f, 16f, 3f, 2.5f, shellMid);
                    FillEllipse(p, w, h, 26f, 18f, 3f, 2.5f, shellMid);

                    // X eyes
                    FillRect(p, w, h, 11, 17, 3, 3, eyeWhite);
                    FillRect(p, w, h, 17, 18, 3, 3, eyeWhite);
                    SetPx(p, w, h, 12, 18, pupil);
                    SetPx(p, w, h, 18, 19, pupil);
                }
                else if (frame == 1)
                {
                    // Collapsing / flipping over
                    DrawLine(p, w, h, 8, 11, 5, 16, shellDark, 1);
                    DrawLine(p, w, h, 11, 12, 9, 17, shellDark, 1);
                    DrawLine(p, w, h, 21, 12, 23, 17, shellDark, 1);
                    DrawLine(p, w, h, 24, 11, 27, 16, shellDark, 1);

                    FillEllipse(p, w, h, 16f, 8.5f, 9.5f, 5f, shellDark);
                    FillEllipse(p, w, h, 16f, 9.5f, 8.2f, 3.8f, belly);
                    FillEllipse(p, w, h, 16f, 7f, 7.5f, 2.2f, shellMid);
                    FillEllipse(p, w, h, 7f, 8f, 3f, 2.2f, shellMid);
                    FillEllipse(p, w, h, 25f, 8f, 3f, 2.2f, shellMid);
                }
                else
                {
                    // Defeated cracked shell & fallen claw on ground
                    FillEllipse(p, w, h, 15f, 5.5f, 9f, 3.5f, shellDark);
                    FillEllipse(p, w, h, 15f, 6.2f, 7.8f, 2.6f, shellMid);
                    FillEllipse(p, w, h, 14f, 7.2f, 4.5f, 1.4f, shellHi);
                    DrawLine(p, w, h, 13, 8, 16, 5, Outline, 1);
                    DrawLine(p, w, h, 16, 5, 18, 7, Outline, 1);
                    FillEllipse(p, w, h, 25f, 4.5f, 3f, 2f, shellMid);
                    SetPx(p, w, h, 26, 5, shellHi);
                    DrawLine(p, w, h, 5, 5, 8, 4, shellDark, 1);
                }

                return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, $"Enemy_ShoreCrab_{state}_{frame}", true);
            }

            int bodyY = 12;
            int bodyX = 16;
            int pincerLiftL = 0;
            int pincerLiftR = 0;
            int pincerOutX = 0;
            int legPhase = 0;
            bool warnGlow = false;
            bool attackSnap = false;
            bool hurtRim = false;

            switch (state)
            {
                case EnemyAnimState.Idle:
                    bodyY = frame == 0 ? 12 : 13;
                    pincerLiftL = frame == 0 ? 0 : 1;
                    pincerLiftR = frame == 0 ? 1 : 0;
                    break;
                case EnemyAnimState.Run:
                    legPhase = frame;
                    bodyY = frame == 1 ? 13 : 12;
                    bodyX = frame == 0 ? 15 : (frame == 2 ? 17 : 16);
                    pincerLiftL = frame == 0 ? 1 : -1;
                    pincerLiftR = frame == 2 ? 1 : -1;
                    break;
                case EnemyAnimState.Windup:
                    bodyY = 10;
                    bodyX = 15;
                    pincerLiftL = 3 + frame;
                    pincerLiftR = 3 + frame;
                    pincerOutX = 1;
                    warnGlow = true;
                    break;
                case EnemyAnimState.Attack:
                    bodyY = 12;
                    bodyX = 18;
                    pincerLiftL = frame == 0 ? -1 : -2;
                    pincerLiftR = frame == 0 ? -1 : -2;
                    pincerOutX = frame == 0 ? 3 : 4;
                    attackSnap = true;
                    break;
                case EnemyAnimState.Hurt:
                    bodyY = 13;
                    bodyX = 14;
                    pincerLiftL = 2;
                    pincerLiftR = -1;
                    hurtRim = true;
                    break;
            }

            // Jointed legs (3 pairs)
            for (int side = -1; side <= 1; side += 2)
            {
                int strideA = state == EnemyAnimState.Run ? ((legPhase == 0 ? 2 : (legPhase == 2 ? -2 : 0)) * side) : 0;
                int strideB = -strideA;
                int liftA = state == EnemyAnimState.Run && legPhase == 0 ? 2 : 0;
                int liftB = state == EnemyAnimState.Run && legPhase == 2 ? 2 : 0;

                DrawLine(p, w, h, bodyX + side * 6, bodyY - 4, bodyX + side * 11 + strideA, 3 + liftA, shellDark, 1);
                DrawLine(p, w, h, bodyX + side * 7, bodyY - 2, bodyX + side * 12 + strideB, 6 + liftB, shellMid, 1);
                DrawLine(p, w, h, bodyX + side * 7, bodyY, bodyX + side * 12 + strideA, 9 + liftA, shellDark, 1);
            }

            // Main armored carapace (3-tone + rim)
            FillEllipse(p, w, h, bodyX, bodyY, 9.5f, 6.2f, shellDark);
            FillEllipse(p, w, h, bodyX, bodyY + 0.8f, 8.6f, 5.2f, shellMid);
            FillEllipse(p, w, h, bodyX - 0.8f, bodyY + 2.8f, 6.2f, 2.8f, shellHi);
            FillEllipse(p, w, h, bodyX - 1.5f, bodyY + 4.2f, 3.6f, 1.1f, shellRim);
            FillEllipse(p, w, h, bodyX, bodyY - 2.2f, 6.8f, 2.6f, bellyShade);
            FillEllipse(p, w, h, bodyX, bodyY - 1.6f, 5.6f, 1.8f, belly);

            // Shell ridge accents
            SetPx(p, w, h, bodyX - 4, bodyY + 1, shellDark);
            SetPx(p, w, h, bodyX + 4, bodyY + 1, shellDark);

            // Arms & snapping pincers
            int lPincerX = Mathf.Clamp(bodyX - 9 - pincerOutX, 4, w - 5);
            int rPincerX = Mathf.Clamp(bodyX + 9 + pincerOutX, 4, w - 5);
            int lPincerY = Mathf.Clamp(bodyY + 8 + pincerLiftL, 7, h - 5);
            int rPincerY = Mathf.Clamp(bodyY + 8 + pincerLiftR, 7, h - 5);

            DrawLine(p, w, h, bodyX - 7, bodyY + 2, lPincerX + 1, lPincerY - 2, shellDark, 2);
            DrawLine(p, w, h, bodyX + 7, bodyY + 2, rPincerX - 1, rPincerY - 2, shellDark, 2);

            FillEllipse(p, w, h, lPincerX, lPincerY, 3.6f, 3.2f, shellDark);
            FillEllipse(p, w, h, lPincerX, lPincerY + 0.5f, 3.0f, 2.5f, shellMid);
            FillEllipse(p, w, h, lPincerX - 0.5f, lPincerY + 1.3f, 1.6f, 1.0f, shellHi);

            FillEllipse(p, w, h, rPincerX, rPincerY, 3.6f, 3.2f, shellDark);
            FillEllipse(p, w, h, rPincerX, rPincerY + 0.5f, 3.0f, 2.5f, shellMid);
            FillEllipse(p, w, h, rPincerX + 0.5f, rPincerY + 1.3f, 1.6f, 1.0f, shellHi);

            // Pincer V-notch (closed on Attack frame 1 for snap!)
            if (!(attackSnap && frame == 1))
            {
                FillRect(p, w, h, lPincerX - 1, lPincerY + 1, 2, 3, Clear);
                FillRect(p, w, h, rPincerX - 1, rPincerY + 1, 2, 3, Clear);
            }
            else
            {
                // Snap gleam!
                FillDiamond(p, w, h, rPincerX + 1, rPincerY + 1, 2, snapFlash);
                SetPx(p, w, h, lPincerX - 1, lPincerY + 1, snapFlash);
            }

            // Eye stalks & glossy eyes
            int eyeY = bodyY + 6;
            FillRect(p, w, h, bodyX - 4, eyeY - 1, 2, 4, shellDark);
            FillRect(p, w, h, bodyX + 2, eyeY - 1, 2, 4, shellDark);
            Color32 eyeCol = warnGlow ? (frame == 1 ? WarnHot : WarnFlare) : eyeWhite;
            FillRect(p, w, h, bodyX - 5, eyeY + 2, 3, 3, eyeCol);
            FillRect(p, w, h, bodyX + 2, eyeY + 2, 3, 3, eyeCol);

            if (!warnGlow)
            {
                SetPx(p, w, h, bodyX - 4, eyeY + 3, pupil);
                SetPx(p, w, h, bodyX + 3, eyeY + 3, pupil);
                // Glossy eye glint (shimmers on idle frame 1)
                SetPx(p, w, h, bodyX - 5, eyeY + 4, frame == 1 ? WarnHot : eyeWhite);
                SetPx(p, w, h, bodyX + 2, eyeY + 4, frame == 1 ? WarnHot : eyeWhite);
            }
            else if (frame == 1)
            {
                SetPx(p, w, h, bodyX - 4, eyeY + 5, WarnFlare);
                SetPx(p, w, h, bodyX + 3, eyeY + 5, WarnFlare);
            }

            if (hurtRim)
            {
                ApplyTopRimHighlight(p, w, h, HurtRim);
            }

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, $"Enemy_ShoreCrab_{state}_{frame}", true);
        }

        // =========================================================================
        // 2. SPORE CREATURE (32x32)
        // =========================================================================
        private Sprite BuildSporeCreatureFrame(EnemyAnimState state, int frame)
        {
            const int w = 32;
            const int h = 32;
            Color32[] p = new Color32[w * h];

            Color32 rootDark = new Color32(0x6E, 0x5B, 0x4B, 0xFF);
            Color32 stemDark = new Color32(0xBA, 0xAE, 0x93, 0xFF);
            Color32 stemLight = new Color32(0xEC, 0xE4, 0xCE, 0xFF);
            Color32 capDark = new Color32(0x3B, 0x26, 0x63, 0xFF);
            Color32 capMid = new Color32(0x6C, 0x3E, 0xA6, 0xFF);
            Color32 capEmerald = new Color32(0x2F, 0x8F, 0x7A, 0xFF);
            Color32 capHi = new Color32(0x9C, 0x69, 0xD9, 0xFF);
            Color32 glowSpot = new Color32(0x66, 0xF7, 0xE6, 0xFF);
            Color32 glowHot = new Color32(0xD4, 0xFF, 0xFA, 0xFF);
            Color32 eyeGlow = new Color32(0xFF, 0xE0, 0x66, 0xFF);

            if (state == EnemyAnimState.Death)
            {
                if (frame == 0)
                {
                    // Wobbling & leaning
                    DrawLine(p, w, h, 12, 6, 10, 3, rootDark, 2);
                    DrawLine(p, w, h, 19, 6, 22, 3, rootDark, 2);
                    FillEllipse(p, w, h, 15f, 11f, 4.5f, 5.5f, stemDark);
                    FillEllipse(p, w, h, 14.5f, 11.5f, 3.2f, 4.5f, stemLight);
                    FillEllipse(p, w, h, 13f, 19f, 10.5f, 6.2f, capDark);
                    FillEllipse(p, w, h, 13f, 20.5f, 9.2f, 5.0f, capMid);
                    FillEllipse(p, w, h, 9f, 20f, 1.8f, 1.5f, glowSpot);
                    FillEllipse(p, w, h, 16f, 22f, 1.8f, 1.5f, glowSpot);
                }
                else if (frame == 1)
                {
                    // Collapsing cap-first with puffing spores
                    FillEllipse(p, w, h, 12f, 7f, 4f, 3f, stemDark);
                    FillEllipse(p, w, h, 18f, 9f, 10f, 5.2f, capDark);
                    FillEllipse(p, w, h, 18f, 10f, 8.8f, 4f, capMid);
                    FillEllipse(p, w, h, 17f, 11f, 5f, 2f, capEmerald);
                    FillEllipse(p, w, h, 14f, 10f, 1.5f, 1.3f, glowSpot);
                    FillEllipse(p, w, h, 21f, 11f, 1.5f, 1.3f, glowSpot);
                    // Escaping spore motes
                    FillRect(p, w, h, 8, 17, 2, 2, glowSpot);
                    FillRect(p, w, h, 22, 18, 2, 2, glowHot);
                    SetPx(p, w, h, 15, 20, glowSpot);
                }
                else
                {
                    // Defeated wilted mushroom flat on ground
                    DrawLine(p, w, h, 6, 4, 11, 5, rootDark, 1);
                    DrawLine(p, w, h, 22, 4, 26, 4, rootDark, 1);
                    FillEllipse(p, w, h, 16f, 5.5f, 10f, 3.2f, capDark);
                    FillEllipse(p, w, h, 16f, 6.2f, 8.5f, 2.3f, capMid);
                    FillEllipse(p, w, h, 15f, 6.8f, 5f, 1.3f, capEmerald);
                    SetPx(p, w, h, 12, 6, glowSpot);
                    SetPx(p, w, h, 19, 7, glowSpot);
                }

                return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, $"Enemy_SporeCreature_{state}_{frame}", true);
            }

            int cx = 16;
            int stemY = 10;
            int capY = 20;
            float capRx = 11f;
            float capRy = 6.8f;
            int stride = 0;
            bool brightSpots = false;
            bool sporeBurst = false;
            bool hurtRim = false;

            switch (state)
            {
                case EnemyAnimState.Idle:
                    capY = frame == 0 ? 20 : 21;
                    brightSpots = frame == 1;
                    break;
                case EnemyAnimState.Run:
                    stride = frame == 0 ? -2 : (frame == 2 ? 2 : 0);
                    capY = frame == 1 ? 21 : 19;
                    cx = frame == 1 ? 17 : 16;
                    break;
                case EnemyAnimState.Windup:
                    stemY = 8;
                    capY = 17;
                    capRx = 12.2f;
                    capRy = 6.0f;
                    brightSpots = true;
                    break;
                case EnemyAnimState.Attack:
                    stemY = 12;
                    capY = 22;
                    capRx = frame == 0 ? 11.8f : 10.5f;
                    capRy = frame == 0 ? 7.4f : 6.6f;
                    brightSpots = true;
                    sporeBurst = true;
                    break;
                case EnemyAnimState.Hurt:
                    cx = 14;
                    capY = 21;
                    hurtRim = true;
                    break;
            }

            // Root-tentacle feet
            DrawLine(p, w, h, cx - 3, 6, cx - 6 + stride, 2, rootDark, 2);
            DrawLine(p, w, h, cx, 6, cx - stride / 2, 2, rootDark, 2);
            DrawLine(p, w, h, cx + 3, 6, cx + 6 - stride, 2, rootDark, 2);

            // Stem body
            FillEllipse(p, w, h, cx, stemY, 4.8f, 6.2f, stemDark);
            FillEllipse(p, w, h, cx - 0.5f, stemY + 0.5f, 3.6f, 5.2f, stemLight);

            // Glowing eyes on stem
            Color32 activeEye = state == EnemyAnimState.Windup ? (frame == 1 ? WarnHot : WarnFlare) : eyeGlow;
            FillRect(p, w, h, cx - 4, stemY, 3, 2, activeEye);
            FillRect(p, w, h, cx + 1, stemY, 3, 2, activeEye);

            // Bioluminescent emerald + violet mushroom cap
            FillEllipse(p, w, h, cx, capY - 0.8f, capRx, capRy, capDark);
            FillEllipse(p, w, h, cx, capY + 0.4f, capRx - 1f, capRy - 1f, capMid);
            FillEllipse(p, w, h, cx, capY - 2.2f, capRx - 2f, 2.2f, capEmerald);
            FillEllipse(p, w, h, cx - 1f, capY + 2.4f, capRx * 0.62f, capRy * 0.45f, capHi);

            // Glowing cyan bioluminescent spots
            Color32 spotMain = brightSpots ? glowHot : glowSpot;
            FillEllipse(p, w, h, cx - 6f, capY, 1.8f, 1.5f, spotMain);
            FillEllipse(p, w, h, cx + 1f, capY + 3.2f, 2.1f, 1.7f, spotMain);
            FillEllipse(p, w, h, cx + 6f, capY - 0.4f, 1.7f, 1.5f, glowSpot);
            FillEllipse(p, w, h, cx - 2f, capY - 1.2f, 1.3f, 1.2f, glowSpot);

            // Spore puffs during Attack / Windup / Run
            if (sporeBurst)
            {
                int spread = frame == 0 ? 2 : 4;
                FillRect(p, w, h, 3, capY + 2 + spread / 2, 2, 2, glowHot);
                FillRect(p, w, h, w - 5, capY + 1 + spread / 2, 2, 2, glowHot);
                FillRect(p, w, h, cx - 5, Math.Min(h - 3, capY + 6 + spread / 2), 2, 2, glowSpot);
                FillRect(p, w, h, cx + 4, Math.Min(h - 3, capY + 5 + spread / 2), 2, 2, glowSpot);
            }
            else if (state == EnemyAnimState.Run)
            {
                SetPx(p, w, h, 4 + frame * 2, 12 + frame, glowSpot);
                SetPx(p, w, h, w - 5 - frame, 15, glowSpot);
            }

            if (hurtRim)
            {
                ApplyTopRimHighlight(p, w, h, HurtRim);
            }

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, $"Enemy_SporeCreature_{state}_{frame}", true);
        }

        // =========================================================================
        // 3. ARMORED GUARDIAN (40x40)
        // =========================================================================
        private Sprite BuildArmoredGuardianFrame(EnemyAnimState state, int frame)
        {
            const int w = 40;
            const int h = 40;
            Color32[] p = new Color32[w * h];

            Color32 stoneDark = new Color32(0x3F, 0x4A, 0x59, 0xFF);
            Color32 stoneMid = new Color32(0x66, 0x75, 0x87, 0xFF);
            Color32 stoneHi = new Color32(0x98, 0xA8, 0xBA, 0xFF);
            Color32 mossDark = new Color32(0x37, 0x73, 0x46, 0xFF);
            Color32 mossHi = new Color32(0x5E, 0xB3, 0x62, 0xFF);
            Color32 bronzeDark = new Color32(0x8A, 0x5E, 0x2F, 0xFF);
            Color32 bronzeHi = new Color32(0xD9, 0xA4, 0x57, 0xFF);
            Color32 runeGlow = new Color32(0x57, 0xE8, 0xFF, 0xFF);
            Color32 runeHot = new Color32(0xD6, 0xFC, 0xFF, 0xFF);

            if (state == EnemyAnimState.Death)
            {
                if (frame == 0)
                {
                    // Staggering & cracking
                    FillRect(p, w, h, 11, 3, 6, 9, stoneDark);
                    FillRect(p, w, h, 23, 3, 6, 9, stoneDark);
                    FillEllipse(p, w, h, 19f, 18f, 11f, 9.5f, stoneDark);
                    FillEllipse(p, w, h, 19f, 19.5f, 9.5f, 8f, stoneMid);
                    FillEllipse(p, w, h, 9f, 22f, 4.5f, 4.5f, bronzeDark);
                    FillEllipse(p, w, h, 29f, 21f, 4.5f, 4.5f, bronzeDark);
                    FillRect(p, w, h, 15, 27, 8, 6, stoneMid);
                    FillRect(p, w, h, 17, 29, 4, 2, runeGlow);
                    DrawLine(p, w, h, 16, 22, 22, 15, Outline, 1);
                    FillDiamond(p, w, h, 19, 18, 3, runeGlow);
                }
                else if (frame == 1)
                {
                    // Crumbling knees & falling pieces
                    FillEllipse(p, w, h, 20f, 11f, 12f, 7f, stoneDark);
                    FillEllipse(p, w, h, 20f, 12.5f, 10f, 5.5f, stoneMid);
                    FillEllipse(p, w, h, 10f, 10f, 4.5f, 3.5f, bronzeDark);
                    FillEllipse(p, w, h, 30f, 9f, 4.5f, 3.5f, bronzeHi);
                    FillEllipse(p, w, h, 20f, 15f, 5f, 2.2f, mossHi);
                    FillDiamond(p, w, h, 20, 11, 2, runeGlow);
                    FillRect(p, w, h, 31, 4, 5, 8, stoneHi);
                }
                else
                {
                    // Pile of mossy sea-stone rubble & dimmed core on ground
                    FillEllipse(p, w, h, 19f, 6f, 13f, 4.5f, stoneDark);
                    FillEllipse(p, w, h, 18f, 7f, 10.5f, 3.2f, stoneMid);
                    FillEllipse(p, w, h, 13f, 8f, 4.5f, 2f, mossHi);
                    FillEllipse(p, w, h, 26f, 6.5f, 4f, 2.2f, bronzeDark);
                    FillEllipse(p, w, h, 26f, 7.2f, 2.5f, 1.2f, bronzeHi);
                    FillDiamond(p, w, h, 19, 6, 2, runeGlow);
                    FillRect(p, w, h, 6, 4, 5, 3, stoneHi);
                }

                return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, $"Enemy_ArmoredGuardian_{state}_{frame}", true);
            }

            int cx = 20;
            int torsoY = 19;
            int legOffsetL = 0;
            int legOffsetR = 0;
            int clubMode = 0; // 0=rest, 1=windup raised, 2=slam forward
            bool brightRune = false;
            bool hurtRim = false;

            switch (state)
            {
                case EnemyAnimState.Idle:
                    torsoY = frame == 0 ? 19 : 20;
                    brightRune = frame == 1;
                    break;
                case EnemyAnimState.Run:
                    legOffsetL = frame == 0 ? 2 : (frame == 2 ? -2 : 0);
                    legOffsetR = -legOffsetL;
                    torsoY = frame == 1 ? 20 : 19;
                    cx = frame == 1 ? 21 : 20;
                    break;
                case EnemyAnimState.Windup:
                    cx = 18;
                    torsoY = 18;
                    clubMode = 1;
                    brightRune = true;
                    break;
                case EnemyAnimState.Attack:
                    cx = 22;
                    torsoY = 19;
                    clubMode = 2;
                    brightRune = true;
                    break;
                case EnemyAnimState.Hurt:
                    cx = 18;
                    torsoY = 20;
                    hurtRim = true;
                    break;
            }

            // Heavy stone legs
            FillRect(p, w, h, cx - 9, 3 + Math.Max(0, legOffsetL), 6, 10, stoneDark);
            FillRect(p, w, h, cx - 8, 5 + Math.Max(0, legOffsetL), 4, 7, stoneMid);
            FillRect(p, w, h, cx + 3, 3 + Math.Max(0, legOffsetR), 6, 10, stoneDark);
            FillRect(p, w, h, cx + 4, 5 + Math.Max(0, legOffsetR), 4, 7, stoneMid);

            // Broad sea-stone torso
            FillEllipse(p, w, h, cx, torsoY, 11f, 9.8f, stoneDark);
            FillEllipse(p, w, h, cx, torsoY + 1.2f, 9.6f, 8.2f, stoneMid);
            FillEllipse(p, w, h, cx - 0.8f, torsoY + 4.2f, 6.8f, 3.8f, stoneHi);

            // Bronze pauldrons + sea moss
            FillEllipse(p, w, h, cx - 10.5f, torsoY + 4f, 4.6f, 4.6f, bronzeDark);
            FillEllipse(p, w, h, cx - 10.5f, torsoY + 5f, 3.3f, 3.0f, bronzeHi);
            FillEllipse(p, w, h, cx - 10f, torsoY + 6.8f, 3.2f, 1.6f, mossHi);

            FillEllipse(p, w, h, cx + 10.5f, torsoY + 4f, 4.6f, 4.6f, bronzeDark);
            FillEllipse(p, w, h, cx + 10.5f, torsoY + 5f, 3.3f, 3.0f, bronzeHi);
            FillEllipse(p, w, h, cx + 10f, torsoY + 6.8f, 3.2f, 1.6f, mossDark);

            // Head & glowing cyan rune visor
            int headY = torsoY + 9;
            FillRect(p, w, h, cx - 4, headY, 8, 7, stoneDark);
            FillRect(p, w, h, cx - 3, headY + 1, 6, 5, stoneMid);
            FillRect(p, w, h, cx - 3, headY + 5, 6, 1, stoneHi);
            Color32 visorCol = state == EnemyAnimState.Windup && frame == 1 ? WarnHot : (brightRune ? runeHot : runeGlow);
            FillRect(p, w, h, cx - 3, headY + 2, 6, 2, visorCol);

            // Chest rune core
            FillDiamond(p, w, h, cx, torsoY, 3, brightRune ? runeHot : runeGlow);

            // Left rune-etched stone shield
            int shieldX = Math.Max(2, cx - 15);
            int shieldY = torsoY - 5;
            FillRect(p, w, h, shieldX, shieldY, 5, 11, stoneDark);
            FillRect(p, w, h, shieldX + 1, shieldY + 1, 3, 9, stoneHi);
            FillRect(p, w, h, shieldX + 2, shieldY + 4, 1, 3, runeGlow);

            // Right heavy rune-etched stone club
            if (clubMode == 1)
            {
                // Raised high behind shoulder for Windup
                int lift = frame == 1 ? 2 : 0;
                FillRect(p, w, h, Math.Min(w - 6, cx + 10), Math.Min(h - 14, torsoY + 6 + lift), 5, 12, stoneDark);
                FillRect(p, w, h, Math.Min(w - 5, cx + 11), Math.Min(h - 12, torsoY + 7 + lift), 3, 10, stoneHi);
                FillRect(p, w, h, Math.Min(w - 4, cx + 12), Math.Min(h - 9, torsoY + 10 + lift), 1, 5, frame == 1 ? WarnHot : runeHot);
            }
            else if (clubMode == 2)
            {
                // Heavy forward slam!
                int slamY = frame == 0 ? torsoY - 4 : torsoY - 10;
                DrawLine(p, w, h, cx + 9, torsoY, Math.Min(w - 3, cx + 16), Math.Max(4, slamY), stoneDark, 4);
                DrawLine(p, w, h, cx + 10, torsoY, Math.Min(w - 3, cx + 15), Math.Max(4, slamY), stoneHi, 2);
                FillDiamond(p, w, h, Math.Min(w - 3, cx + 15), Math.Max(4, slamY), 2, runeHot);
            }
            else
            {
                // Resting club at right side
                int swing = state == EnemyAnimState.Run ? legOffsetL : 0;
                FillRect(p, w, h, Math.Min(w - 6, cx + 11), Math.Max(4, torsoY - 10 + swing), 5, 13, stoneDark);
                FillRect(p, w, h, Math.Min(w - 5, cx + 12), Math.Max(5, torsoY - 9 + swing), 3, 11, stoneHi);
                FillRect(p, w, h, Math.Min(w - 4, cx + 13), Math.Max(7, torsoY - 6 + swing), 1, 5, runeGlow);
            }

            if (hurtRim)
            {
                ApplyTopRimHighlight(p, w, h, HurtRim);
            }

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.08f), PixelsPerUnit, $"Enemy_ArmoredGuardian_{state}_{frame}", true);
        }

        // =========================================================================
        // 4. REEF WARDEN BOSS (56x56)
        // =========================================================================
        private Sprite BuildReefWardenBossFrame(EnemyAnimState state, int frame)
        {
            const int w = 56;
            const int h = 56;
            Color32[] p = new Color32[w * h];

            Color32 deepTeal = new Color32(0x18, 0x45, 0x59, 0xFF);
            Color32 reefMid = new Color32(0x2B, 0x74, 0x8A, 0xFF);
            Color32 reefHi = new Color32(0x5B, 0xB8, 0xC7, 0xFF);
            Color32 coralDark = new Color32(0xB8, 0x3D, 0x52, 0xFF);
            Color32 coralHi = new Color32(0xF5, 0x73, 0x85, 0xFF);
            Color32 crystal = new Color32(0x6E, 0xF7, 0xFF, 0xFF);
            Color32 crystalHot = new Color32(0xE0, 0xFF, 0xFF, 0xFF);
            Color32 goldTrim = new Color32(0xF5, 0xC8, 0x53, 0xFF);
            Color32 rageGlow = new Color32(0xFF, 0x59, 0x78, 0xFF);

            if (state == EnemyAnimState.Death)
            {
                if (frame == 0)
                {
                    // Staggering & cracked aether core
                    FillRect(p, w, h, 15, 3, 9, 12, deepTeal);
                    FillRect(p, w, h, 32, 3, 9, 12, deepTeal);
                    FillEllipse(p, w, h, 27f, 24f, 16f, 14f, deepTeal);
                    FillEllipse(p, w, h, 27f, 25.5f, 14f, 12f, reefMid);
                    FillEllipse(p, w, h, 9f, 20f, 6.5f, 7.5f, deepTeal);
                    FillEllipse(p, w, h, 46f, 19f, 6.5f, 7.5f, deepTeal);
                    FillEllipse(p, w, h, 27f, 38f, 8f, 6f, reefMid);
                    DrawLine(p, w, h, 21, 41, 17, 50, coralHi, 2);
                    DrawLine(p, w, h, 33, 41, 38, 49, coralHi, 2);
                    FillDiamond(p, w, h, 27, 24, 5, goldTrim);
                    FillDiamond(p, w, h, 27, 24, 3, rageGlow);
                    DrawLine(p, w, h, 22, 28, 32, 20, Outline, 1);
                }
                else if (frame == 1)
                {
                    // Collapsing onto knees, coral crown tipping
                    FillEllipse(p, w, h, 28f, 15f, 18f, 10f, deepTeal);
                    FillEllipse(p, w, h, 28f, 16.5f, 15.5f, 8.2f, reefMid);
                    FillEllipse(p, w, h, 11f, 13f, 6.5f, 5.5f, deepTeal);
                    FillEllipse(p, w, h, 45f, 13f, 6.5f, 5.5f, deepTeal);
                    FillEllipse(p, w, h, 28f, 24f, 7.5f, 4.8f, reefHi);
                    DrawLine(p, w, h, 22, 26, 15, 34, coralHi, 2);
                    DrawLine(p, w, h, 34, 26, 41, 33, coralHi, 2);
                    FillDiamond(p, w, h, 28, 16, 4, crystal);
                }
                else
                {
                    // Fallen sea-lord carapace, broken coral crown & dimmed aether shards
                    FillEllipse(p, w, h, 28f, 8f, 20f, 6f, deepTeal);
                    FillEllipse(p, w, h, 28f, 9.2f, 17f, 4.5f, reefMid);
                    FillEllipse(p, w, h, 26f, 10.8f, 11f, 2.4f, reefHi);
                    DrawLine(p, w, h, 15, 11, 10, 16, coralDark, 2);
                    DrawLine(p, w, h, 41, 11, 46, 15, coralHi, 2);
                    FillDiamond(p, w, h, 28, 9, 3, goldTrim);
                    FillDiamond(p, w, h, 28, 9, 2, crystal);
                    FillEllipse(p, w, h, 10f, 6f, 5f, 3f, deepTeal);
                    FillEllipse(p, w, h, 46f, 6f, 5f, 3f, deepTeal);
                }

                return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.06f), PixelsPerUnit, $"Enemy_ReefWardenBoss_{state}_{frame}", true);
            }

            int cx = 28;
            int torsoY = 25;
            int legL = 0;
            int legR = 0;
            int clawYOffsetL = 0;
            int clawYOffsetR = 0;
            int clawXSpread = 0;
            bool coreFlare = false;
            bool slamEnergy = false;
            bool hurtRim = false;

            switch (state)
            {
                case EnemyAnimState.Idle:
                    torsoY = frame == 0 ? 25 : 26;
                    clawYOffsetL = frame == 0 ? 0 : 1;
                    clawYOffsetR = frame == 0 ? 1 : 0;
                    coreFlare = frame == 1;
                    break;
                case EnemyAnimState.Run:
                    legL = frame == 0 ? 3 : (frame == 2 ? -2 : 0);
                    legR = -legL;
                    torsoY = frame == 1 ? 26 : 25;
                    clawYOffsetL = legL;
                    clawYOffsetR = legR;
                    break;
                case EnemyAnimState.Windup:
                    torsoY = 24;
                    clawYOffsetL = 10 + frame * 2;
                    clawYOffsetR = 10 + frame * 2;
                    clawXSpread = 1;
                    coreFlare = true;
                    break;
                case EnemyAnimState.Attack:
                    torsoY = 23;
                    clawYOffsetL = frame == 0 ? -4 : -8;
                    clawYOffsetR = frame == 0 ? -4 : -8;
                    clawXSpread = frame == 0 ? -2 : -4;
                    coreFlare = true;
                    slamEnergy = true;
                    break;
                case EnemyAnimState.Hurt:
                    cx = 26;
                    torsoY = 26;
                    clawYOffsetL = 5;
                    clawYOffsetR = 3;
                    clawXSpread = 2;
                    hurtRim = true;
                    break;
            }

            // Massive armored legs
            FillRect(p, w, h, cx - 12, 3 + Math.Max(0, legL), 8, 12, deepTeal);
            FillRect(p, w, h, cx - 10, 5 + Math.Max(0, legL), 5, 9, reefMid);
            FillRect(p, w, h, cx + 4, 3 + Math.Max(0, legR), 8, 12, deepTeal);
            FillRect(p, w, h, cx + 5, 5 + Math.Max(0, legR), 5, 9, reefMid);

            // Colossal reef-armored torso (3-tone)
            FillEllipse(p, w, h, cx, torsoY, 16.5f, 14f, deepTeal);
            FillEllipse(p, w, h, cx, torsoY + 1.5f, 14.8f, 12f, reefMid);
            FillEllipse(p, w, h, cx - 1f, torsoY + 5.5f, 10.5f, 5.8f, reefHi);

            // Coral crown & glowing crest horn
            int headY = torsoY + 14;
            DrawLine(p, w, h, cx - 7, headY + 1, cx - 12, Math.Min(h - 3, headY + 13), coralDark, 3);
            DrawLine(p, w, h, cx - 7, headY + 2, cx - 11, Math.Min(h - 3, headY + 12), coralHi, 1);
            DrawLine(p, w, h, cx + 7, headY + 1, cx + 12, Math.Min(h - 3, headY + 13), coralDark, 3);
            DrawLine(p, w, h, cx + 7, headY + 2, cx + 11, Math.Min(h - 3, headY + 12), coralHi, 1);
            DrawLine(p, w, h, cx, headY + 3, cx, Math.Min(h - 2, headY + 14), coreFlare ? crystalHot : crystal, 2);

            // Head & ancient golden sea-lord visor
            FillEllipse(p, w, h, cx, headY, 8f, 6.2f, deepTeal);
            FillEllipse(p, w, h, cx, headY + 0.8f, 6.8f, 5f, reefMid);
            FillRect(p, w, h, cx - 6, headY - 1, 12, 3, goldTrim);
            Color32 eyeCol = state == EnemyAnimState.Windup ? (frame == 1 ? rageGlow : WarnHot) : (coreFlare ? crystalHot : crystal);
            FillRect(p, w, h, cx - 4, headY, 3, 2, eyeCol);
            FillRect(p, w, h, cx + 1, headY, 3, 2, eyeCol);

            // Radiant glowing aether core on chest
            FillDiamond(p, w, h, cx, torsoY, 6, goldTrim);
            FillDiamond(p, w, h, cx, torsoY, 4, state == EnemyAnimState.Windup && frame == 1 ? rageGlow : (coreFlare ? crystalHot : crystal));
            if (coreFlare)
            {
                FillDiamond(p, w, h, cx, torsoY, 2, crystalHot);
            }

            // Twin colossal rune claws
            int lClawX = Mathf.Clamp(cx - 19 - clawXSpread, 7, w - 8);
            int rClawX = Mathf.Clamp(cx + 19 + clawXSpread, 7, w - 8);
            int lClawY = Mathf.Clamp(torsoY - 3 + clawYOffsetL, 8, h - 9);
            int rClawY = Mathf.Clamp(torsoY - 3 + clawYOffsetR, 8, h - 9);

            // Shoulders connecting to claws
            DrawLine(p, w, h, cx - 13, torsoY + 4, lClawX, lClawY, deepTeal, 4);
            DrawLine(p, w, h, cx + 13, torsoY + 4, rClawX, rClawY, deepTeal, 4);

            // Left colossal claw
            FillEllipse(p, w, h, lClawX, lClawY, 6.8f, 7.8f, deepTeal);
            FillEllipse(p, w, h, lClawX, lClawY + 0.8f, 5.2f, 6.0f, reefMid);
            FillEllipse(p, w, h, lClawX - 1f, lClawY + 2.5f, 3.0f, 2.5f, reefHi);
            FillDiamond(p, w, h, lClawX, lClawY, 3, slamEnergy ? WarnHot : (coreFlare ? crystalHot : crystal));

            // Right colossal claw
            FillEllipse(p, w, h, rClawX, rClawY, 6.8f, 7.8f, deepTeal);
            FillEllipse(p, w, h, rClawX, rClawY + 0.8f, 5.2f, 6.0f, reefMid);
            FillEllipse(p, w, h, rClawX + 1f, rClawY + 2.5f, 3.0f, 2.5f, reefHi);
            FillDiamond(p, w, h, rClawX, rClawY, 3, slamEnergy ? WarnHot : (coreFlare ? crystalHot : crystal));

            // Attack slam energy sparks under claws
            if (slamEnergy)
            {
                FillRect(p, w, h, lClawX - 4, Math.Max(2, lClawY - 7), 8, 2, crystalHot);
                FillRect(p, w, h, rClawX - 4, Math.Max(2, rClawY - 7), 8, 2, crystalHot);
                SetPx(p, w, h, lClawX - 5, Math.Max(3, lClawY - 5), rageGlow);
                SetPx(p, w, h, rClawX + 5, Math.Max(3, rClawY - 5), rageGlow);
            }

            if (hurtRim)
            {
                ApplyTopRimHighlight(p, w, h, HurtRim);
            }

            return FinalizeCanvas(p, w, h, new Vector2(0.5f, 0.06f), PixelsPerUnit, $"Enemy_ReefWardenBoss_{state}_{frame}", true);
        }

        // =========================================================================
        // PIXEL RASTERIZATION & RESOURCE HELPERS
        // =========================================================================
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

        private static void ApplyTopRimHighlight(Color32[] pixels, int w, int h, Color32 rimColor)
        {
            for (int y = h - 2; y >= 1; y--)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int idx = y * w + x;
                    if (pixels[idx].a > 128 && pixels[(y + 1) * w + x].a <= 16)
                    {
                        pixels[idx] = rimColor;
                    }
                }
            }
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
            if (rx <= 0.01f || ry <= 0.01f)
            {
                return;
            }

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

        private static void DrawLine(Color32[] p, int w, int h, int x0, int y0, int x1, int y1, Color32 c, int thickness)
        {
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                FillRect(p, w, h, x0 - thickness / 2, y0 - thickness / 2, Math.Max(1, thickness), Math.Max(1, thickness), c);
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
    }
}
