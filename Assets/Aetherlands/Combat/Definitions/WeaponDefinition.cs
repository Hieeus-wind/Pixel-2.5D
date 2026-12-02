using UnityEngine;

namespace Aetherlands.Combat
{
    [CreateAssetMenu(menuName = "Aetherlands/Combat/Weapon Definition", fileName = "WeaponDefinition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string itemId = CombatItemIds.IronShortsword;
        public string displayName = "Iron Shortsword";
        public WeaponClass weaponClass = WeaponClass.Sword;

        [Header("Primary Attack")]
        [Min(1)] public int baseDamage = 18;
        [Min(0.1f)] public float attacksPerSecond = 1.5f;
        [Min(0.5f)] public float rangeMeters = 2.1f;
        [Range(15f, 360f)] public float arcDegrees = 110f;
        [Min(0f)] public float projectileSpeed = 0f;
        [Range(0f, 1f)] public float critChance = 0.12f;
        [Min(1f)] public float critMultiplier = 1.75f;
        [Min(0)] public int primaryManaCost = 0;
        [Min(1)] public int fallbackMeleeDamage = 8;
        [Min(0.5f)] public float fallbackMeleeRange = 1.6f;
        [Min(0f)] public float knockbackForce = 3.2f;

        [Header("Special Skill (RMB / Q)")]
        public WeaponSpecialId specialId = WeaponSpecialId.WhirlwindCleave;
        public string specialDisplayName = "Whirlwind Cleave";
        [Min(0)] public int specialManaCost = 18;
        [Min(0.5f)] public float specialCooldownSeconds = 6.0f;
        [Min(0.5f)] public float specialDamageMultiplier = 1.65f;
        [Min(0.5f)] public float specialRadiusOrRange = 2.4f;
        [Range(0f, 1f)] public float specialCritBonus = 0f;

        public WeaponStats ToStats()
        {
            return new WeaponStats(
                itemId,
                displayName,
                weaponClass,
                baseDamage,
                attacksPerSecond,
                rangeMeters,
                arcDegrees,
                projectileSpeed,
                critChance,
                critMultiplier,
                primaryManaCost,
                fallbackMeleeDamage,
                fallbackMeleeRange,
                knockbackForce,
                specialId,
                specialDisplayName,
                specialManaCost,
                specialCooldownSeconds,
                specialDamageMultiplier,
                specialRadiusOrRange,
                specialCritBonus);
        }

        public void ApplyStats(WeaponStats stats)
        {
            itemId = stats.ItemId;
            displayName = stats.DisplayName;
            weaponClass = stats.WeaponClass;
            baseDamage = stats.BaseDamage;
            attacksPerSecond = stats.AttacksPerSecond;
            rangeMeters = stats.RangeMeters;
            arcDegrees = stats.ArcDegrees;
            projectileSpeed = stats.ProjectileSpeed;
            critChance = stats.CritChance;
            critMultiplier = stats.CritMultiplier;
            primaryManaCost = stats.PrimaryManaCost;
            fallbackMeleeDamage = stats.FallbackMeleeDamage;
            fallbackMeleeRange = stats.FallbackMeleeRange;
            knockbackForce = stats.KnockbackForce;
            specialId = stats.SpecialId;
            specialDisplayName = stats.SpecialDisplayName;
            specialManaCost = stats.SpecialManaCost;
            specialCooldownSeconds = stats.SpecialCooldownSeconds;
            specialDamageMultiplier = stats.SpecialDamageMultiplier;
            specialRadiusOrRange = stats.SpecialRadiusOrRange;
            specialCritBonus = stats.SpecialCritBonus;
        }
    }
}
