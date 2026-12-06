using System;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Vitals;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Combat.Tests
{
    public sealed class CombatDomainAndVfxTests
    {
        [Test]
        public void CombatDamageRules_NormalCritDefenseFloorAndKnockback()
        {
            var rng = new System.Random(12345);

            // Normal hit: weaponBase 16 + level 3 bonus (+4) + gear 2 - def 4 = 18
            DamageResult normal = CombatDamageRules.ComputeDamage(
                weaponBase: 16,
                attackerLevel: 3,
                gearAtk: 2,
                targetDef: 4,
                critChance: 0f,
                critMult: 1.5f,
                skillMult: 1f,
                knockbackForce: 3f,
                dir: new Vector3(3f, 5f, 4f),
                rng: rng);

            Assert.IsFalse(normal.IsCrit);
            Assert.AreEqual(18, normal.FinalDamage);
            Assert.AreEqual(0f, normal.KnockbackVector.y, 0.0001f);
            Assert.AreEqual(1.8f, normal.KnockbackVector.x, 0.001f);
            Assert.AreEqual(2.4f, normal.KnockbackVector.z, 0.001f);

            // Guaranteed crit + 1.5x skill multiplier: (20 + 0 + 0 - 0) * 1.5 * 1.5 = 45
            DamageResult critSkill = CombatDamageRules.ComputeDamage(
                weaponBase: 20,
                attackerLevel: 1,
                gearAtk: 0,
                targetDef: 0,
                critChance: 1f,
                critMult: 1.5f,
                skillMult: 1.5f,
                knockbackForce: 0f,
                dir: Vector3.forward,
                rng: rng);

            Assert.IsTrue(critSkill.IsCrit);
            Assert.AreEqual(45, critSkill.FinalDamage);
            Assert.AreEqual(Vector3.zero, critSkill.KnockbackVector);

            // Defense mitigation cannot reduce damage below 1
            DamageResult floorHit = CombatDamageRules.ComputeDamage(
                weaponBase: 5,
                attackerLevel: 1,
                gearAtk: 0,
                targetDef: 999,
                critChance: 0f,
                critMult: 1.5f,
                skillMult: 1f,
                knockbackForce: 1f,
                dir: Vector3.right,
                rng: rng);

            Assert.IsFalse(floorHit.IsCrit);
            Assert.AreEqual(1, floorHit.FinalDamage);
            Assert.AreEqual(1f, floorHit.KnockbackVector.x, 0.001f);
        }

        [Test]
        public void CombatCatalog_CreateRuntimeDefault_ContainsAllStarterWeaponsAndEnemies()
        {
            CombatCatalog catalog = CombatCatalog.CreateRuntimeDefault();
            try
            {
                Assert.IsNotNull(catalog);

                string[] expectedWeapons =
                {
                    ItemIds.IronShortsword,
                    ItemIds.FlintShiv,
                    ItemIds.OakShortbow,
                    ItemIds.ApprenticeStaff
                };

                for (int i = 0; i < expectedWeapons.Length; i++)
                {
                    Assert.IsTrue(catalog.TryGetWeaponStats(expectedWeapons[i], out WeaponStats ws),
                        "Missing starter weapon: " + expectedWeapons[i]);
                    Assert.Greater(ws.BaseDamage, 0, expectedWeapons[i]);
                    Assert.Greater(ws.AttacksPerSecond, 0f, expectedWeapons[i]);
                    Assert.Greater(ws.RangeMeters, 0f, expectedWeapons[i]);
                }

                EnemyArchetype[] expectedArchetypes =
                {
                    EnemyArchetype.ShoreCrab,
                    EnemyArchetype.SporeCreature,
                    EnemyArchetype.ArmoredGuardian,
                    EnemyArchetype.ReefWardenBoss
                };

                for (int i = 0; i < expectedArchetypes.Length; i++)
                {
                    Assert.IsTrue(catalog.TryGetEnemyStats(expectedArchetypes[i], out EnemyStats es),
                        "Missing enemy archetype: " + expectedArchetypes[i]);
                    Assert.Greater(es.MaxHp, 0, expectedArchetypes[i].ToString());
                    Assert.Greater(es.AttackDamage, 0, expectedArchetypes[i].ToString());
                }

                Assert.IsTrue(catalog.TryGetEnemyById("reef_warden", out EnemyDefinition bossDef),
                    "Missing reef_warden boss definition.");
                Assert.IsNotNull(bossDef);
                Assert.IsTrue(bossDef.ToStats().IsBoss);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void CombatVfxPixelArt_GeneratesNonEmptySpritesForAllEnemiesAndVfxAndDisposesCleanly()
        {
            var pixelArt = new CombatVfxPixelArt();
            try
            {
                foreach (EnemyArchetype archetype in Enum.GetValues(typeof(EnemyArchetype)))
                {
                    Sprite enemySprite = pixelArt.GetEnemySprite(archetype);
                    Assert.IsNotNull(enemySprite, "Null enemy sprite for " + archetype);
                    Assert.IsNotNull(enemySprite.texture, "Null enemy texture for " + archetype);
                    Assert.AreEqual(FilterMode.Point, enemySprite.texture.filterMode, archetype.ToString());
                    Assert.Greater(CountOpaquePixels(enemySprite.texture), 20, "Too few opaque pixels for " + archetype);
                }

                foreach (CombatVfxKind kind in Enum.GetValues(typeof(CombatVfxKind)))
                {
                    Sprite[] frames = pixelArt.GetVfxFrames(kind);
                    Assert.IsNotNull(frames, "Null VFX frames for " + kind);
                    Assert.Greater(frames.Length, 0, "Empty VFX frames for " + kind);

                    Sprite primary = pixelArt.GetVfxSprite(kind);
                    Assert.IsNotNull(primary, "Null primary VFX sprite for " + kind);
                    Assert.IsNotNull(primary.texture, "Null primary VFX texture for " + kind);
                    Assert.AreEqual(FilterMode.Point, primary.texture.filterMode, kind.ToString());
                    Assert.Greater(CountOpaquePixels(primary.texture), 5, "Too few opaque pixels for " + kind);
                }

                Assert.IsNotNull(pixelArt.GetWhitePixelSprite());
                Assert.Greater(pixelArt.OwnedResourceCount, 0);
                Assert.IsFalse(pixelArt.IsDisposed);
            }
            finally
            {
                pixelArt.Dispose();
            }

            Assert.IsTrue(pixelArt.IsDisposed);
            Assert.IsNull(pixelArt.GetEnemySprite(EnemyArchetype.ShoreCrab));
            Assert.IsNull(pixelArt.GetVfxSprite(CombatVfxKind.SlashArc));
        }

        [Test]
        public void EnemySpriteArt_GeneratesNonEmptyPointFilteredFramesForAllArchetypesAndStatesAndDisposesCleanly()
        {
            var spriteArt = new EnemySpriteArt();
            try
            {
                Assert.AreEqual(2, spriteArt.GetFrameCount(EnemyAnimState.Idle));
                Assert.AreEqual(3, spriteArt.GetFrameCount(EnemyAnimState.Run));
                Assert.AreEqual(2, spriteArt.GetFrameCount(EnemyAnimState.Windup));
                Assert.AreEqual(2, spriteArt.GetFrameCount(EnemyAnimState.Attack));
                Assert.AreEqual(1, spriteArt.GetFrameCount(EnemyAnimState.Hurt));
                Assert.AreEqual(3, spriteArt.GetFrameCount(EnemyAnimState.Death));

                foreach (EnemyArchetype archetype in Enum.GetValues(typeof(EnemyArchetype)))
                {
                    int expectedSize = archetype switch
                    {
                        EnemyArchetype.ShoreCrab => 32,
                        EnemyArchetype.SporeCreature => 32,
                        EnemyArchetype.ArmoredGuardian => 40,
                        EnemyArchetype.ReefWardenBoss => 56,
                        _ => 32
                    };

                    foreach (EnemyAnimState state in Enum.GetValues(typeof(EnemyAnimState)))
                    {
                        int frameCount = spriteArt.GetFrameCount(state);
                        Assert.Greater(frameCount, 0, $"{archetype}/{state} frame count");

                        Sprite firstFrame = spriteArt.GetFrame(archetype, state, 0);
                        for (int f = 0; f < frameCount; f++)
                        {
                            Sprite frame = spriteArt.GetFrame(archetype, state, f);
                            Assert.IsNotNull(frame, $"Null sprite for {archetype}/{state}[{f}]");
                            Assert.IsNotNull(frame.texture, $"Null texture for {archetype}/{state}[{f}]");
                            Assert.AreEqual(FilterMode.Point, frame.texture.filterMode, $"{archetype}/{state}[{f}] filterMode");
                            Assert.AreEqual(expectedSize, frame.texture.width, $"{archetype}/{state}[{f}] width");
                            Assert.AreEqual(expectedSize, frame.texture.height, $"{archetype}/{state}[{f}] height");
                            Assert.Greater(CountOpaquePixels(frame.texture), 20, $"Too few opaque pixels for {archetype}/{state}[{f}]");
                        }

                        // Index wrapping stays safe and deterministic
                        Assert.AreSame(firstFrame, spriteArt.GetFrame(archetype, state, frameCount));
                    }
                }

                // 4 archetypes * 13 frames * 2 objects (Texture2D + Sprite) = 104 owned resources
                Assert.AreEqual(4 * 13 * 2, spriteArt.OwnedResourceCount);
                Assert.IsFalse(spriteArt.IsDisposed);
            }
            finally
            {
                spriteArt.Dispose();
            }

            Assert.IsTrue(spriteArt.IsDisposed);
            Assert.AreEqual(0, spriteArt.OwnedResourceCount);
            Assert.IsNull(spriteArt.GetFrame(EnemyArchetype.ShoreCrab, EnemyAnimState.Idle, 0));
            Assert.IsNull(spriteArt.GetFrame(EnemyArchetype.ReefWardenBoss, EnemyAnimState.Death, 2));
        }

        [Test]
        public void PlayerVitalsModel_TakeDamage_DownedAndRevive()
        {
            var model = new PlayerVitalsModel();
            int lastDamageEvent = 0;
            model.OnDamageTaken += dmg => lastDamageEvent = dmg;

            Assert.IsFalse(model.IsDowned);
            Assert.AreEqual(model.MaxHp, model.CurrentHp);

            int dealt = model.TakeDamage(model.MaxHp + 50);
            Assert.AreEqual(model.MaxHp, dealt);
            Assert.AreEqual(dealt, lastDamageEvent);
            Assert.AreEqual(0, model.CurrentHp);
            Assert.IsTrue(model.IsDowned);

            // Passive HP regen must not revive a downed player.
            model.TickRegen(10f);
            Assert.AreEqual(0, model.CurrentHp);
            Assert.IsTrue(model.IsDowned);

            // Reviving at 40% HP restores player cleanly.
            model.Revive(0.4f);
            int expectedHp = Mathf.Max(1, Mathf.RoundToInt(model.MaxHp * 0.4f));
            Assert.IsFalse(model.IsDowned);
            Assert.AreEqual(expectedHp, model.CurrentHp);
        }

        static int CountOpaquePixels(Texture2D texture)
        {
            Color32[] pixels = texture.GetPixels32();
            int opaque = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > 0)
                {
                    opaque++;
                }
            }
            return opaque;
        }
    }
}
