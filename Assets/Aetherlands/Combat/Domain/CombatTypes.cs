using System;
using UnityEngine;

namespace Aetherlands.Combat
{
    public enum WeaponClass : byte
    {
        Sword = 0,
        Dagger = 1,
        Bow = 2,
        MagicStaff = 3
    }

    public enum WeaponSpecialId : byte
    {
        None = 0,
        WhirlwindCleave = 1,
        ShadowDashStrike = 2,
        PiercingVolley = 3,
        TidalNova = 4
    }

    public enum EnemyArchetype : byte
    {
        ShoreCrab = 0,
        SporeCreature = 1,
        ArmoredGuardian = 2,
        ReefWardenBoss = 3
    }

    public enum EnemyAiState : byte
    {
        Idle = 0,
        Patrol = 1,
        Chase = 2,
        Telegraph = 3,
        Attack = 4,
        Recovery = 5,
        Stagger = 6,
        Dead = 7
    }

    public enum CombatVfxKind : byte
    {
        SlashArc = 0,
        WhirlwindRing = 1,
        CrossSlash = 2,
        ArrowProjectile = 3,
        ArcaneOrb = 4,
        TidalNova = 5,
        HitSparks = 6,
        CritStarburst = 7,
        HealCrosses = 8,
        ManaDiamonds = 9,
        DodgeAfterimage = 10,
        RevivePillar = 11,
        TelegraphRing = 12,
        BossShockwave = 13,
        DustPuff = 14,
        DeathSoulWisp = 15,
        ReviveRuneRing = 16
    }

    public static class CombatItemIds
    {
        public const string IronShortsword = "iron_shortsword";
        public const string FlintShiv = "flint_shiv";
        public const string OakShortbow = "oak_shortbow";
        public const string ApprenticeStaff = "apprentice_staff";
        public const string ManaElixir = "mana_elixir";
    }

    public readonly struct WeaponStats
    {
        public readonly string ItemId;
        public readonly string DisplayName;
        public readonly WeaponClass WeaponClass;
        public readonly int BaseDamage;
        public readonly float AttacksPerSecond;
        public readonly float RangeMeters;
        public readonly float ArcDegrees;
        public readonly float ProjectileSpeed;
        public readonly float CritChance;
        public readonly float CritMultiplier;
        public readonly int PrimaryManaCost;
        public readonly int FallbackMeleeDamage;
        public readonly float FallbackMeleeRange;
        public readonly float KnockbackForce;
        public readonly WeaponSpecialId SpecialId;
        public readonly string SpecialDisplayName;
        public readonly int SpecialManaCost;
        public readonly float SpecialCooldownSeconds;
        public readonly float SpecialDamageMultiplier;
        public readonly float SpecialRadiusOrRange;
        public readonly float SpecialCritBonus;

        public WeaponStats(
            string itemId,
            string displayName,
            WeaponClass weaponClass,
            int baseDamage,
            float attacksPerSecond,
            float rangeMeters,
            float arcDegrees,
            float projectileSpeed,
            float critChance,
            float critMultiplier,
            int primaryManaCost,
            int fallbackMeleeDamage,
            float fallbackMeleeRange,
            float knockbackForce,
            WeaponSpecialId specialId,
            string specialDisplayName,
            int specialManaCost,
            float specialCooldownSeconds,
            float specialDamageMultiplier,
            float specialRadiusOrRange,
            float specialCritBonus)
        {
            ItemId = itemId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            WeaponClass = weaponClass;
            BaseDamage = Math.Max(1, baseDamage);
            AttacksPerSecond = attacksPerSecond > 0.05f ? attacksPerSecond : 1f;
            RangeMeters = rangeMeters > 0.25f ? rangeMeters : 1.5f;
            ArcDegrees = arcDegrees > 0f ? arcDegrees : 90f;
            ProjectileSpeed = Math.Max(0f, projectileSpeed);
            CritChance = Mathf.Clamp01(critChance);
            CritMultiplier = critMultiplier >= 1f ? critMultiplier : 1.5f;
            PrimaryManaCost = Math.Max(0, primaryManaCost);
            FallbackMeleeDamage = Math.Max(1, fallbackMeleeDamage);
            FallbackMeleeRange = fallbackMeleeRange > 0.25f ? fallbackMeleeRange : 1.6f;
            KnockbackForce = Math.Max(0f, knockbackForce);
            SpecialId = specialId;
            SpecialDisplayName = specialDisplayName ?? string.Empty;
            SpecialManaCost = Math.Max(0, specialManaCost);
            SpecialCooldownSeconds = Math.Max(0.5f, specialCooldownSeconds);
            SpecialDamageMultiplier = specialDamageMultiplier > 0.1f ? specialDamageMultiplier : 1.5f;
            SpecialRadiusOrRange = specialRadiusOrRange > 0.5f ? specialRadiusOrRange : RangeMeters;
            SpecialCritBonus = Mathf.Clamp01(specialCritBonus);
        }

        public float AttackIntervalSeconds => 1f / AttacksPerSecond;
        public bool IsRanged => ProjectileSpeed > 0.01f;
    }

    public readonly struct EnemyStats
    {
        public readonly string EnemyId;
        public readonly string DisplayName;
        public readonly EnemyArchetype Archetype;
        public readonly bool IsBoss;
        public readonly int MaxHp;
        public readonly int AttackDamage;
        public readonly int Defense;
        public readonly float MoveSpeed;
        public readonly float KnockbackResistance;
        public readonly float AggroRange;
        public readonly float LeashRange;
        public readonly float AttackRange;
        public readonly float TelegraphDuration;
        public readonly float AttackDuration;
        public readonly float RecoveryDuration;
        public readonly int StaggerThreshold;
        public readonly float StaggerDuration;
        public readonly float RespawnSeconds;
        public readonly int XpReward;
        public readonly int GoldRewardMin;
        public readonly int GoldRewardMax;
        public readonly float ProjectileSpeed;

        public EnemyStats(
            string enemyId,
            string displayName,
            EnemyArchetype archetype,
            bool isBoss,
            int maxHp,
            int attackDamage,
            int defense,
            float moveSpeed,
            float knockbackResistance,
            float aggroRange,
            float leashRange,
            float attackRange,
            float telegraphDuration,
            float attackDuration,
            float recoveryDuration,
            int staggerThreshold,
            float staggerDuration,
            float respawnSeconds,
            int xpReward,
            int goldRewardMin,
            int goldRewardMax,
            float projectileSpeed)
        {
            EnemyId = enemyId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Archetype = archetype;
            IsBoss = isBoss;
            MaxHp = Math.Max(1, maxHp);
            AttackDamage = Math.Max(1, attackDamage);
            Defense = Math.Max(0, defense);
            MoveSpeed = Math.Max(0.1f, moveSpeed);
            KnockbackResistance = Mathf.Clamp01(knockbackResistance);
            AggroRange = Math.Max(1f, aggroRange);
            LeashRange = Math.Max(AggroRange + 1f, leashRange);
            AttackRange = Math.Max(0.8f, attackRange);
            TelegraphDuration = Math.Max(0.1f, telegraphDuration);
            AttackDuration = Math.Max(0.1f, attackDuration);
            RecoveryDuration = Math.Max(0.1f, recoveryDuration);
            StaggerThreshold = Math.Max(1, staggerThreshold);
            StaggerDuration = Math.Max(0.1f, staggerDuration);
            RespawnSeconds = Math.Max(0f, respawnSeconds);
            XpReward = Math.Max(0, xpReward);
            GoldRewardMin = Math.Max(0, goldRewardMin);
            GoldRewardMax = Math.Max(GoldRewardMin, goldRewardMax);
            ProjectileSpeed = Math.Max(0f, projectileSpeed);
        }
    }

    public readonly struct DamageResult
    {
        public readonly int FinalDamage;
        public readonly bool IsCrit;
        public readonly Vector3 KnockbackVector;

        public DamageResult(int finalDamage, bool isCrit, Vector3 knockbackVector)
        {
            FinalDamage = finalDamage;
            IsCrit = isCrit;
            KnockbackVector = knockbackVector;
        }
    }

    /// <summary>
    /// Authoritative, deterministic pure-C# combat damage calculation.
    /// Guarantees at least 1 damage on any valid hit and never trusts client-supplied damage values.
    /// </summary>
    public static class CombatDamageRules
    {
        public static int GetLevelAttackBonus(int attackerLevel)
        {
            int clampedLevel = attackerLevel < 1 ? 1 : attackerLevel;
            return (clampedLevel - 1) * 2;
        }

        public static DamageResult ComputeDamage(
            int weaponBase,
            int attackerLevel,
            int gearAtk,
            int targetDef,
            float critChance,
            float critMult,
            float skillMult,
            float knockbackForce,
            Vector3 dir,
            System.Random rng)
        {
            int levelAtk = GetLevelAttackBonus(attackerLevel);
            int baseTerm = weaponBase + levelAtk + gearAtk - Math.Max(0, targetDef);

            float clampedCritChance = critChance <= 0f ? 0f : (critChance >= 1f ? 1f : critChance);
            bool isCrit = clampedCritChance >= 1f || (clampedCritChance > 0f && rng != null && rng.NextDouble() < clampedCritChance);

            float effectiveCrit = isCrit ? (critMult >= 1f ? critMult : 1f) : 1f;
            float effectiveSkill = skillMult > 0f ? skillMult : 1f;

            double scaled = baseTerm * (double)effectiveCrit * (double)effectiveSkill;
            int rounded = (int)Math.Round(scaled, MidpointRounding.AwayFromZero);
            int finalDamage = rounded < 1 ? 1 : rounded;

            Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
            float sqrMag = flatDir.sqrMagnitude;
            Vector3 knockback = sqrMag > 0.0001f && knockbackForce > 0f
                ? (flatDir / Mathf.Sqrt(sqrMag)) * knockbackForce
                : Vector3.zero;

            return new DamageResult(finalDamage, isCrit, knockback);
        }
    }

    /// <summary>
    /// Zero-allocation 16-slot ring buffer deduplicating attack sequence IDs per target
    /// so a single swing or piercing projectile hits each enemy at most once.
    /// </summary>
    public sealed class RecentHitLedger
    {
        public const int Capacity = 16;

        private readonly int[] _seqIds = new int[Capacity];
        private int _count;
        private int _writeIndex;

        public void Clear()
        {
            _count = 0;
            _writeIndex = 0;
        }

        public bool TryRecord(int attackSeqId)
        {
            if (attackSeqId <= 0)
            {
                return true;
            }

            int checkCount = _count < Capacity ? _count : Capacity;
            for (int i = 0; i < checkCount; i++)
            {
                if (_seqIds[i] == attackSeqId)
                {
                    return false;
                }
            }

            _seqIds[_writeIndex] = attackSeqId;
            _writeIndex = (_writeIndex + 1) % Capacity;
            if (_count < Capacity)
            {
                _count++;
            }

            return true;
        }
    }
}
