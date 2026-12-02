using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Vitals.Tests
{
    public sealed class VitalsTests
    {
        [Test]
        public void DefaultSettings_InitializesExpectedLevelOneStats()
        {
            VitalsSettings defaults = VitalsSettings.Default;
            Assert.AreEqual(100, defaults.BaseMaxHp);
            Assert.AreEqual(15, defaults.HpPerLevel);
            Assert.AreEqual(60, defaults.BaseMaxMana);
            Assert.AreEqual(10, defaults.ManaPerLevel);
            Assert.AreEqual(100, defaults.BaseXpToLevel);
            Assert.AreEqual(45, defaults.XpGrowthPerLevel);
            Assert.AreEqual(4f, defaults.ManaRegenPerSecond, 0.0001f);
            Assert.AreEqual(1f, defaults.HpRegenPerSecond, 0.0001f);
            Assert.AreEqual(5, defaults.FishingCastManaCost);
            Assert.AreEqual(35, defaults.PotionHealHp);
            Assert.AreEqual(25, defaults.PotionRestoreMana);
            Assert.AreEqual(50, defaults.MaxLevel);

            var model = new PlayerVitalsModel();
            Assert.AreEqual(1, model.Level);
            Assert.AreEqual(0, model.CurrentXp);
            Assert.AreEqual(100, model.XpToNextLevel);
            Assert.AreEqual(100, model.CurrentHp);
            Assert.AreEqual(100, model.MaxHp);
            Assert.AreEqual(60, model.CurrentMana);
            Assert.AreEqual(60, model.MaxMana);
            Assert.AreEqual(1f, model.HpRatio, 0.0001f);
            Assert.AreEqual(1f, model.ManaRatio, 0.0001f);
            Assert.AreEqual(0f, model.XpRatio, 0.0001f);
        }

        [Test]
        public void UninitializedStruct_FallsBackToDefaults()
        {
            VitalsSettings zeroed = default;
            var model = new PlayerVitalsModel(zeroed);

            Assert.AreEqual(100, model.MaxHp);
            Assert.AreEqual(60, model.MaxMana);
            Assert.AreEqual(100, model.XpToNextLevel);
            Assert.AreEqual(50, model.Settings.MaxLevel);
        }

        [Test]
        public void DamageAndHeal_ClampWithinBoundsAndReturnActualDelta()
        {
            var model = new PlayerVitalsModel();
            int changedEvents = 0;
            model.OnVitalsChanged += () => changedEvents++;

            Assert.AreEqual(0, model.TakeDamage(0));
            Assert.AreEqual(0, model.TakeDamage(-10));
            Assert.AreEqual(0, changedEvents);

            Assert.AreEqual(40, model.TakeDamage(40));
            Assert.AreEqual(60, model.CurrentHp);
            Assert.AreEqual(0.6f, model.HpRatio, 0.0001f);
            Assert.AreEqual(1, changedEvents);

            Assert.AreEqual(60, model.TakeDamage(999));
            Assert.AreEqual(0, model.CurrentHp);
            Assert.AreEqual(2, changedEvents);

            Assert.AreEqual(0, model.TakeDamage(10));
            Assert.AreEqual(2, changedEvents);

            Assert.AreEqual(0, model.Heal(0));
            Assert.AreEqual(0, model.Heal(-5));
            Assert.AreEqual(2, changedEvents);

            Assert.AreEqual(35, model.Heal(35));
            Assert.AreEqual(35, model.CurrentHp);
            Assert.AreEqual(3, changedEvents);

            Assert.AreEqual(65, model.Heal(500));
            Assert.AreEqual(100, model.CurrentHp);
            Assert.AreEqual(4, changedEvents);

            Assert.AreEqual(0, model.Heal(10));
            Assert.AreEqual(4, changedEvents);
        }

        [Test]
        public void ManaSpendAndRegenTick_AccumulateFractionallyWithoutSpuriousEvents()
        {
            var model = new PlayerVitalsModel();
            int changedEvents = 0;
            model.OnVitalsChanged += () => changedEvents++;

            Assert.IsFalse(model.TrySpendMana(-1));
            Assert.IsTrue(model.TrySpendMana(0));
            Assert.AreEqual(0, changedEvents);

            Assert.IsFalse(model.TrySpendMana(61));
            Assert.AreEqual(60, model.CurrentMana);
            Assert.AreEqual(0, changedEvents);

            Assert.IsTrue(model.TrySpendMana(20));
            Assert.AreEqual(40, model.CurrentMana);
            Assert.AreEqual(1, changedEvents);

            model.TakeDamage(10);
            Assert.AreEqual(90, model.CurrentHp);
            Assert.AreEqual(2, changedEvents);

            // Default regen: HP 1/s, Mana 4/s.
            // 0.1s -> +0.1 HP, +0.4 Mana (no integer step yet => no event).
            model.TickRegen(0.1f);
            Assert.AreEqual(90, model.CurrentHp);
            Assert.AreEqual(40, model.CurrentMana);
            Assert.AreEqual(2, changedEvents);

            // Another 0.15s (total 0.25s) -> +0.25 HP, +1.0 Mana => +1 Mana, 1 event.
            model.TickRegen(0.15f);
            Assert.AreEqual(90, model.CurrentHp);
            Assert.AreEqual(41, model.CurrentMana);
            Assert.AreEqual(3, changedEvents);

            // Another 0.75s (total 1.0s) -> +1 HP, +3 Mana => HP 91, Mana 44.
            model.TickRegen(0.75f);
            Assert.AreEqual(91, model.CurrentHp);
            Assert.AreEqual(44, model.CurrentMana);
            Assert.AreEqual(4, changedEvents);

            // Large tick clamps cleanly to max without overshooting.
            model.TickRegen(100f);
            Assert.AreEqual(100, model.CurrentHp);
            Assert.AreEqual(60, model.CurrentMana);
            Assert.AreEqual(5, changedEvents);

            // Further ticks at full vitals do not fire events.
            model.TickRegen(5f);
            Assert.AreEqual(5, changedEvents);

            // RestoreMana clamping check.
            Assert.IsTrue(model.TrySpendMana(15));
            Assert.AreEqual(15, model.RestoreMana(50));
            Assert.AreEqual(60, model.CurrentMana);
            Assert.AreEqual(0, model.RestoreMana(10));
        }

        [Test]
        public void AddExperience_SupportsMultiLevelUpStatGrowthAndFullRefill()
        {
            var model = new PlayerVitalsModel();
            var leveledTo = new List<int>();
            model.OnLevelUp += lvl => leveledTo.Add(lvl);

            model.TakeDamage(70);
            Assert.IsTrue(model.TrySpendMana(50));
            Assert.AreEqual(30, model.CurrentHp);
            Assert.AreEqual(10, model.CurrentMana);

            // Level 1->2 needs 100 XP; Level 2->3 needs 145 XP (total 245).
            // Granting 260 XP should reach Level 3 with 15 leftover XP.
            int levelsGained = model.AddExperience(260);
            Assert.AreEqual(2, levelsGained);
            Assert.AreEqual(3, model.Level);
            Assert.AreEqual(15, model.CurrentXp);
            Assert.AreEqual(190, model.XpToNextLevel);

            // Stat growth: MaxHp = 100 + 2*15 = 130, MaxMana = 60 + 2*10 = 80.
            Assert.AreEqual(130, model.MaxHp);
            Assert.AreEqual(80, model.MaxMana);
            // Full refill on level up.
            Assert.AreEqual(130, model.CurrentHp);
            Assert.AreEqual(80, model.CurrentMana);

            CollectionAssert.AreEqual(new[] { 2, 3 }, leveledTo);
        }

        [Test]
        public void AddExperience_RespectsMaxLevelCap()
        {
            var custom = new VitalsSettings(
                baseMaxHp: 100,
                hpPerLevel: 10,
                baseMaxMana: 50,
                manaPerLevel: 5,
                baseXpToLevel: 50,
                xpGrowthPerLevel: 25,
                manaRegenPerSecond: 2f,
                hpRegenPerSecond: 1f,
                fishingCastManaCost: 5,
                potionHealHp: 30,
                potionRestoreMana: 20,
                maxLevel: 3);

            var model = new PlayerVitalsModel(custom);
            int gained = model.AddExperience(10000);

            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, model.Level);
            Assert.IsTrue(model.IsMaxLevel);
            Assert.AreEqual(0, model.CurrentXp);
            Assert.AreEqual(1f, model.XpRatio, 0.0001f);
            Assert.AreEqual(0, model.AddExperience(500));
        }

        [Test]
        public void CalculateFishingXp_ScalesByRarityAndPerfectBonus()
        {
            var model = new PlayerVitalsModel();

            Assert.AreEqual(20, model.CalculateFishingXp(-1, false));
            Assert.AreEqual(20, model.CalculateFishingXp(0, false));
            Assert.AreEqual(30, model.CalculateFishingXp(1, false));
            Assert.AreEqual(45, model.CalculateFishingXp(2, false));
            Assert.AreEqual(65, model.CalculateFishingXp(3, false));
            Assert.AreEqual(65, model.CalculateFishingXp(99, false));

            // +50% perfect bonus (rounded away from zero).
            Assert.AreEqual(30, model.CalculateFishingXp(0, true));
            Assert.AreEqual(45, model.CalculateFishingXp(1, true));
            Assert.AreEqual(68, model.CalculateFishingXp(2, true));
            Assert.AreEqual(98, model.CalculateFishingXp(3, true));
        }

        [Test]
        public void PlayerVitalsComponent_FishingManaXpAndPotionEffectWorkEndToEnd()
        {
            var host = new GameObject("PlayerVitalsTestHost");
            try
            {
                PlayerVitals vitals = host.AddComponent<PlayerVitals>();
                vitals.EnsureInitialized();

                Assert.IsNotNull(vitals.Config);
                Assert.IsNotNull(vitals.Model);

                // Fishing cast spends default 5 mana.
                Assert.IsTrue(vitals.TrySpendFishingCastMana());
                Assert.AreEqual(55, vitals.Model.CurrentMana);

                // Damage HP and spend more mana, then consume potion (+35 HP, +25 Mana).
                vitals.Model.TakeDamage(50);
                Assert.IsTrue(vitals.Model.TrySpendMana(30));
                Assert.AreEqual(50, vitals.Model.CurrentHp);
                Assert.AreEqual(25, vitals.Model.CurrentMana);

                bool used = vitals.ConsumePotionEffect(out int healedHp, out int restoredMana);
                Assert.IsTrue(used);
                Assert.AreEqual(35, healedHp);
                Assert.AreEqual(25, restoredMana);
                Assert.AreEqual(85, vitals.Model.CurrentHp);
                Assert.AreEqual(50, vitals.Model.CurrentMana);

                // Refill completely, then verify potion returns false when nothing can be restored.
                vitals.Model.Heal(100);
                vitals.Model.RestoreMana(100);
                Assert.IsFalse(vitals.ConsumePotionEffect(out int zeroHp, out int zeroMana));
                Assert.AreEqual(0, zeroHp);
                Assert.AreEqual(0, zeroMana);

                // Grant fishing XP until level-up (Epic perfect = 98 XP, Common normal = 20 XP -> 118 XP => Level 2, 18 XP).
                vitals.GrantFishingXp(3, isPerfect: true, out int firstXp, out bool firstLevelUp);
                Assert.AreEqual(98, firstXp);
                Assert.IsFalse(firstLevelUp);
                Assert.AreEqual(1, vitals.Model.Level);

                vitals.GrantFishingXp(0, isPerfect: false, out int secondXp, out bool secondLevelUp);
                Assert.AreEqual(20, secondXp);
                Assert.IsTrue(secondLevelUp);
                Assert.AreEqual(2, vitals.Model.Level);
                Assert.AreEqual(18, vitals.Model.CurrentXp);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void VitalsConfig_CreateRuntimeDefaultRoundTripsSettings()
        {
            VitalsConfig config = VitalsConfig.CreateRuntimeDefault();
            try
            {
                VitalsSettings settings = config.ToSettings();
                VitalsSettings defaults = VitalsSettings.Default;

                Assert.AreEqual(defaults.BaseMaxHp, settings.BaseMaxHp);
                Assert.AreEqual(defaults.HpPerLevel, settings.HpPerLevel);
                Assert.AreEqual(defaults.BaseMaxMana, settings.BaseMaxMana);
                Assert.AreEqual(defaults.ManaPerLevel, settings.ManaPerLevel);
                Assert.AreEqual(defaults.BaseXpToLevel, settings.BaseXpToLevel);
                Assert.AreEqual(defaults.XpGrowthPerLevel, settings.XpGrowthPerLevel);
                Assert.AreEqual(defaults.ManaRegenPerSecond, settings.ManaRegenPerSecond, 0.0001f);
                Assert.AreEqual(defaults.HpRegenPerSecond, settings.HpRegenPerSecond, 0.0001f);
                Assert.AreEqual(defaults.FishingCastManaCost, settings.FishingCastManaCost);
                Assert.AreEqual(defaults.PotionHealHp, settings.PotionHealHp);
                Assert.AreEqual(defaults.PotionRestoreMana, settings.PotionRestoreMana);
                Assert.AreEqual(defaults.MaxLevel, settings.MaxLevel);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
