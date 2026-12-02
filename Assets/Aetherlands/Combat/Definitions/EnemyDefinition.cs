using UnityEngine;

namespace Aetherlands.Combat
{
    [CreateAssetMenu(menuName = "Aetherlands/Combat/Enemy Definition", fileName = "EnemyDefinition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string enemyId = "enemy_shore_crab";
        public string displayName = "Shore Crab";
        public EnemyArchetype archetype = EnemyArchetype.ShoreCrab;
        public bool isBoss = false;

        [Header("Core Stats")]
        [Min(1)] public int maxHp = 65;
        [Min(1)] public int attackDamage = 12;
        [Min(0)] public int defense = 3;
        [Min(0.1f)] public float moveSpeed = 3.2f;
        [Range(0f, 1f)] public float knockbackResistance = 0.2f;

        [Header("AI & Combat Timings")]
        [Min(1f)] public float aggroRange = 6.0f;
        [Min(2f)] public float leashRange = 11.0f;
        [Min(0.8f)] public float attackRange = 2.2f;
        [Min(0.1f)] public float telegraphDuration = 0.45f;
        [Min(0.1f)] public float attackDuration = 0.35f;
        [Min(0.1f)] public float recoveryDuration = 0.90f;
        [Min(1)] public int staggerThreshold = 30;
        [Min(0.1f)] public float staggerDuration = 0.60f;
        [Min(0f)] public float respawnSeconds = 20.0f;
        [Min(0f)] public float projectileSpeed = 0f;

        [Header("Rewards")]
        [Min(0)] public int xpReward = 25;
        [Min(0)] public int goldRewardMin = 8;
        [Min(0)] public int goldRewardMax = 14;

        public EnemyStats ToStats()
        {
            return new EnemyStats(
                enemyId,
                displayName,
                archetype,
                isBoss,
                maxHp,
                attackDamage,
                defense,
                moveSpeed,
                knockbackResistance,
                aggroRange,
                leashRange,
                attackRange,
                telegraphDuration,
                attackDuration,
                recoveryDuration,
                staggerThreshold,
                staggerDuration,
                respawnSeconds,
                xpReward,
                goldRewardMin,
                goldRewardMax,
                projectileSpeed);
        }

        public void ApplyStats(EnemyStats stats)
        {
            enemyId = stats.EnemyId;
            displayName = stats.DisplayName;
            archetype = stats.Archetype;
            isBoss = stats.IsBoss;
            maxHp = stats.MaxHp;
            attackDamage = stats.AttackDamage;
            defense = stats.Defense;
            moveSpeed = stats.MoveSpeed;
            knockbackResistance = stats.KnockbackResistance;
            aggroRange = stats.AggroRange;
            leashRange = stats.LeashRange;
            attackRange = stats.AttackRange;
            telegraphDuration = stats.TelegraphDuration;
            attackDuration = stats.AttackDuration;
            recoveryDuration = stats.RecoveryDuration;
            staggerThreshold = stats.StaggerThreshold;
            staggerDuration = stats.StaggerDuration;
            respawnSeconds = stats.RespawnSeconds;
            projectileSpeed = stats.ProjectileSpeed;
            xpReward = stats.XpReward;
            goldRewardMin = stats.GoldRewardMin;
            goldRewardMax = stats.GoldRewardMax;
        }
    }
}
