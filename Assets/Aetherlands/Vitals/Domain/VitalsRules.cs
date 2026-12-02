using System;

namespace Aetherlands.Vitals
{
    /// <summary>
    /// Immutable balancing parameters for player health, mana, regeneration,
    /// experience progression, fishing cast cost, and potion restoration.
    /// </summary>
    public readonly struct VitalsSettings
    {
        public readonly int BaseMaxHp;
        public readonly int HpPerLevel;
        public readonly int BaseMaxMana;
        public readonly int ManaPerLevel;
        public readonly int BaseXpToLevel;
        public readonly int XpGrowthPerLevel;
        public readonly float ManaRegenPerSecond;
        public readonly float HpRegenPerSecond;
        public readonly int FishingCastManaCost;
        public readonly int PotionHealHp;
        public readonly int PotionRestoreMana;
        public readonly int MaxLevel;

        public VitalsSettings(
            int baseMaxHp,
            int hpPerLevel,
            int baseMaxMana,
            int manaPerLevel,
            int baseXpToLevel,
            int xpGrowthPerLevel,
            float manaRegenPerSecond,
            float hpRegenPerSecond,
            int fishingCastManaCost,
            int potionHealHp,
            int potionRestoreMana,
            int maxLevel)
        {
            BaseMaxHp = Math.Max(1, baseMaxHp);
            HpPerLevel = Math.Max(0, hpPerLevel);
            BaseMaxMana = Math.Max(0, baseMaxMana);
            ManaPerLevel = Math.Max(0, manaPerLevel);
            BaseXpToLevel = Math.Max(1, baseXpToLevel);
            XpGrowthPerLevel = Math.Max(0, xpGrowthPerLevel);
            ManaRegenPerSecond = Math.Max(0f, manaRegenPerSecond);
            HpRegenPerSecond = Math.Max(0f, hpRegenPerSecond);
            FishingCastManaCost = Math.Max(0, fishingCastManaCost);
            PotionHealHp = Math.Max(0, potionHealHp);
            PotionRestoreMana = Math.Max(0, potionRestoreMana);
            MaxLevel = Math.Max(1, maxLevel);
        }

        public static VitalsSettings Default => new VitalsSettings(
            baseMaxHp: 100,
            hpPerLevel: 15,
            baseMaxMana: 60,
            manaPerLevel: 10,
            baseXpToLevel: 100,
            xpGrowthPerLevel: 45,
            manaRegenPerSecond: 4f,
            hpRegenPerSecond: 1f,
            fishingCastManaCost: 5,
            potionHealHp: 35,
            potionRestoreMana: 25,
            maxLevel: 50);

        public bool IsUninitialized => BaseMaxHp <= 0 && MaxLevel <= 0;

        public VitalsSettings Sanitized()
        {
            if (IsUninitialized)
            {
                return Default;
            }

            return new VitalsSettings(
                BaseMaxHp,
                HpPerLevel,
                BaseMaxMana,
                ManaPerLevel,
                BaseXpToLevel,
                XpGrowthPerLevel,
                ManaRegenPerSecond,
                HpRegenPerSecond,
                FishingCastManaCost,
                PotionHealHp,
                PotionRestoreMana,
                MaxLevel);
        }
    }

    /// <summary>
    /// Pure C# stat scaling and experience calculation rules for player vitals.
    /// </summary>
    public static class VitalsRules
    {
        public const int FishingXpCommon = 20;
        public const int FishingXpUncommon = 30;
        public const int FishingXpRare = 45;
        public const int FishingXpEpic = 65;
        public const double PerfectCatchXpMultiplier = 1.5;

        public static int ClampLevel(VitalsSettings settings, int level)
        {
            int maxLevel = Math.Max(1, settings.MaxLevel);
            if (level < 1)
            {
                return 1;
            }

            return level > maxLevel ? maxLevel : level;
        }

        public static int GetMaxHp(VitalsSettings settings, int level)
        {
            int clampedLevel = ClampLevel(settings, level);
            return Math.Max(1, settings.BaseMaxHp + (clampedLevel - 1) * settings.HpPerLevel);
        }

        public static int GetMaxMana(VitalsSettings settings, int level)
        {
            int clampedLevel = ClampLevel(settings, level);
            return Math.Max(0, settings.BaseMaxMana + (clampedLevel - 1) * settings.ManaPerLevel);
        }

        public static int GetXpToNextLevel(VitalsSettings settings, int level)
        {
            int clampedLevel = ClampLevel(settings, level);
            return Math.Max(1, settings.BaseXpToLevel + (clampedLevel - 1) * settings.XpGrowthPerLevel);
        }

        public static int CalculateFishingXp(int rarityTier, bool isPerfect)
        {
            int baseXp;
            if (rarityTier <= 0)
            {
                baseXp = FishingXpCommon;
            }
            else if (rarityTier == 1)
            {
                baseXp = FishingXpUncommon;
            }
            else if (rarityTier == 2)
            {
                baseXp = FishingXpRare;
            }
            else
            {
                baseXp = FishingXpEpic;
            }

            if (!isPerfect)
            {
                return baseXp;
            }

            return (int)Math.Round(baseXp * PerfectCatchXpMultiplier, MidpointRounding.AwayFromZero);
        }
    }
}
