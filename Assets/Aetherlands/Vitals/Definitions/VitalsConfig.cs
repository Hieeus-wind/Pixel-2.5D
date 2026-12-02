using UnityEngine;

namespace Aetherlands.Vitals
{
    /// <summary>
    /// Reusable ScriptableObject configuration for player vitals balancing.
    /// </summary>
    [CreateAssetMenu(menuName = "Aetherlands/Vitals/Vitals Config", fileName = "VitalsConfig")]
    public sealed class VitalsConfig : ScriptableObject
    {
        [Header("Health & Mana")]
        [Min(1)] public int baseMaxHp = 100;
        [Min(0)] public int hpPerLevel = 15;
        [Min(0)] public int baseMaxMana = 60;
        [Min(0)] public int manaPerLevel = 10;

        [Header("Experience & Leveling")]
        [Min(1)] public int baseXpToLevel = 100;
        [Min(0)] public int xpGrowthPerLevel = 45;
        [Min(1)] public int maxLevel = 50;

        [Header("Regeneration")]
        [Min(0f)] public float hpRegenPerSecond = 1f;
        [Min(0f)] public float manaRegenPerSecond = 4f;

        [Header("Actions & Consumables")]
        [Min(0)] public int fishingCastManaCost = 5;
        [Min(0)] public int potionHealHp = 35;
        [Min(0)] public int potionRestoreMana = 25;

        public VitalsSettings ToSettings()
        {
            return new VitalsSettings(
                baseMaxHp,
                hpPerLevel,
                baseMaxMana,
                manaPerLevel,
                baseXpToLevel,
                xpGrowthPerLevel,
                manaRegenPerSecond,
                hpRegenPerSecond,
                fishingCastManaCost,
                potionHealHp,
                potionRestoreMana,
                maxLevel);
        }

        public void ApplyDefaults()
        {
            VitalsSettings defaults = VitalsSettings.Default;
            baseMaxHp = defaults.BaseMaxHp;
            hpPerLevel = defaults.HpPerLevel;
            baseMaxMana = defaults.BaseMaxMana;
            manaPerLevel = defaults.ManaPerLevel;
            baseXpToLevel = defaults.BaseXpToLevel;
            xpGrowthPerLevel = defaults.XpGrowthPerLevel;
            manaRegenPerSecond = defaults.ManaRegenPerSecond;
            hpRegenPerSecond = defaults.HpRegenPerSecond;
            fishingCastManaCost = defaults.FishingCastManaCost;
            potionHealHp = defaults.PotionHealHp;
            potionRestoreMana = defaults.PotionRestoreMana;
            maxLevel = defaults.MaxLevel;
        }

        public static VitalsConfig CreateRuntimeDefault()
        {
            VitalsConfig instance = CreateInstance<VitalsConfig>();
            instance.name = "RuntimeVitalsConfig";
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.ApplyDefaults();
            return instance;
        }
    }
}
