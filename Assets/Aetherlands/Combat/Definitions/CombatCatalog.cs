using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherlands.Combat
{
    [CreateAssetMenu(menuName = "Aetherlands/Combat/Combat Catalog", fileName = "CombatCatalog")]
    public sealed class CombatCatalog : ScriptableObject
    {
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();

        private bool _ownsRuntimeDefinitions;

        public bool TryGetWeapon(string itemId, out WeaponDefinition definition)
        {
            definition = null;
            if (string.IsNullOrEmpty(itemId) || weapons == null)
            {
                return false;
            }

            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponDefinition candidate = weapons[i];
                if (candidate != null && string.Equals(candidate.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    definition = candidate;
                    return true;
                }
            }

            return false;
        }

        public bool TryGetWeaponStats(string itemId, out WeaponStats stats)
        {
            if (TryGetWeapon(itemId, out WeaponDefinition def))
            {
                stats = def.ToStats();
                return true;
            }

            stats = default;
            return false;
        }

        public bool TryGetEnemy(EnemyArchetype archetype, out EnemyDefinition definition)
        {
            definition = null;
            if (enemies == null)
            {
                return false;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyDefinition candidate = enemies[i];
                if (candidate != null && candidate.archetype == archetype)
                {
                    definition = candidate;
                    return true;
                }
            }

            return false;
        }

        public bool TryGetEnemyById(string enemyId, out EnemyDefinition definition)
        {
            definition = null;
            if (string.IsNullOrEmpty(enemyId) || enemies == null)
            {
                return false;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyDefinition candidate = enemies[i];
                if (candidate != null && string.Equals(candidate.enemyId, enemyId, StringComparison.OrdinalIgnoreCase))
                {
                    definition = candidate;
                    return true;
                }
            }

            return false;
        }

        public bool TryGetEnemyStats(EnemyArchetype archetype, out EnemyStats stats)
        {
            if (TryGetEnemy(archetype, out EnemyDefinition def))
            {
                stats = def.ToStats();
                return true;
            }

            stats = default;
            return false;
        }

        public static WeaponStats[] GetDefaultWeaponStats()
        {
            return new[]
            {
                new WeaponStats(
                    itemId: CombatItemIds.IronShortsword,
                    displayName: "Iron Shortsword",
                    weaponClass: WeaponClass.Sword,
                    baseDamage: 18,
                    attacksPerSecond: 1.5f,
                    rangeMeters: 2.1f,
                    arcDegrees: 110f,
                    projectileSpeed: 0f,
                    critChance: 0.12f,
                    critMultiplier: 1.75f,
                    primaryManaCost: 0,
                    fallbackMeleeDamage: 18,
                    fallbackMeleeRange: 2.1f,
                    knockbackForce: 3.2f,
                    specialId: WeaponSpecialId.WhirlwindCleave,
                    specialDisplayName: "Whirlwind Cleave",
                    specialManaCost: 18,
                    specialCooldownSeconds: 6.0f,
                    specialDamageMultiplier: 1.65f,
                    specialRadiusOrRange: 2.4f,
                    specialCritBonus: 0f),

                new WeaponStats(
                    itemId: CombatItemIds.FlintShiv,
                    displayName: "Flint Shiv",
                    weaponClass: WeaponClass.Dagger,
                    baseDamage: 12,
                    attacksPerSecond: 2.4f,
                    rangeMeters: 1.5f,
                    arcDegrees: 75f,
                    projectileSpeed: 0f,
                    critChance: 0.25f,
                    critMultiplier: 2.00f,
                    primaryManaCost: 0,
                    fallbackMeleeDamage: 12,
                    fallbackMeleeRange: 1.5f,
                    knockbackForce: 1.4f,
                    specialId: WeaponSpecialId.ShadowDashStrike,
                    specialDisplayName: "Shadow Dash Strike",
                    specialManaCost: 15,
                    specialCooldownSeconds: 5.0f,
                    specialDamageMultiplier: 1.80f,
                    specialRadiusOrRange: 3.8f,
                    specialCritBonus: 0.20f),

                new WeaponStats(
                    itemId: CombatItemIds.OakShortbow,
                    displayName: "Oak Shortbow",
                    weaponClass: WeaponClass.Bow,
                    baseDamage: 15,
                    attacksPerSecond: 1.35f,
                    rangeMeters: 9.0f,
                    arcDegrees: 30f,
                    projectileSpeed: 16.0f,
                    critChance: 0.18f,
                    critMultiplier: 1.85f,
                    primaryManaCost: 0,
                    fallbackMeleeDamage: 15,
                    fallbackMeleeRange: 1.6f,
                    knockbackForce: 2.4f,
                    specialId: WeaponSpecialId.PiercingVolley,
                    specialDisplayName: "Piercing Volley",
                    specialManaCost: 20,
                    specialCooldownSeconds: 6.5f,
                    specialDamageMultiplier: 1.35f,
                    specialRadiusOrRange: 9.5f,
                    specialCritBonus: 0.05f),

                new WeaponStats(
                    itemId: CombatItemIds.ApprenticeStaff,
                    displayName: "Apprentice Staff",
                    weaponClass: WeaponClass.MagicStaff,
                    baseDamage: 16,
                    attacksPerSecond: 1.25f,
                    rangeMeters: 7.5f,
                    arcDegrees: 45f,
                    projectileSpeed: 13.0f,
                    critChance: 0.15f,
                    critMultiplier: 1.75f,
                    primaryManaCost: 3,
                    fallbackMeleeDamage: 8,
                    fallbackMeleeRange: 1.6f,
                    knockbackForce: 3.5f,
                    specialId: WeaponSpecialId.TidalNova,
                    specialDisplayName: "Tidal Nova",
                    specialManaCost: 28,
                    specialCooldownSeconds: 8.0f,
                    specialDamageMultiplier: 2.10f,
                    specialRadiusOrRange: 3.2f,
                    specialCritBonus: 0.05f)
            };
        }

        public static EnemyStats[] GetDefaultEnemyStats()
        {
            return new[]
            {
                new EnemyStats(
                    enemyId: "enemy_shore_crab",
                    displayName: "Shore Crab",
                    archetype: EnemyArchetype.ShoreCrab,
                    isBoss: false,
                    maxHp: 65,
                    attackDamage: 12,
                    defense: 3,
                    moveSpeed: 3.2f,
                    knockbackResistance: 0.20f,
                    aggroRange: 6.0f,
                    leashRange: 11.0f,
                    attackRange: 2.2f,
                    telegraphDuration: 0.45f,
                    attackDuration: 0.35f,
                    recoveryDuration: 0.90f,
                    staggerThreshold: 30,
                    staggerDuration: 0.60f,
                    respawnSeconds: 20.0f,
                    xpReward: 25,
                    goldRewardMin: 8,
                    goldRewardMax: 14,
                    projectileSpeed: 0f),

                new EnemyStats(
                    enemyId: "enemy_spore_creature",
                    displayName: "Spore Creature",
                    archetype: EnemyArchetype.SporeCreature,
                    isBoss: false,
                    maxHp: 55,
                    attackDamage: 14,
                    defense: 2,
                    moveSpeed: 2.4f,
                    knockbackResistance: 0.10f,
                    aggroRange: 7.5f,
                    leashRange: 12.5f,
                    attackRange: 5.5f,
                    telegraphDuration: 0.60f,
                    attackDuration: 0.25f,
                    recoveryDuration: 1.00f,
                    staggerThreshold: 25,
                    staggerDuration: 0.60f,
                    respawnSeconds: 22.0f,
                    xpReward: 30,
                    goldRewardMin: 10,
                    goldRewardMax: 16,
                    projectileSpeed: 7.5f),

                new EnemyStats(
                    enemyId: "enemy_armored_guardian",
                    displayName: "Armored Guardian",
                    archetype: EnemyArchetype.ArmoredGuardian,
                    isBoss: false,
                    maxHp: 140,
                    attackDamage: 24,
                    defense: 8,
                    moveSpeed: 1.9f,
                    knockbackResistance: 0.75f,
                    aggroRange: 6.5f,
                    leashRange: 12.0f,
                    attackRange: 2.4f,
                    telegraphDuration: 0.85f,
                    attackDuration: 0.35f,
                    recoveryDuration: 1.40f,
                    staggerThreshold: 60,
                    staggerDuration: 0.60f,
                    respawnSeconds: 30.0f,
                    xpReward: 65,
                    goldRewardMin: 25,
                    goldRewardMax: 35,
                    projectileSpeed: 0f),

                new EnemyStats(
                    enemyId: "reef_warden",
                    displayName: "Ancient Reef Warden",
                    archetype: EnemyArchetype.ReefWardenBoss,
                    isBoss: true,
                    maxHp: 900,
                    attackDamage: 30,
                    defense: 10,
                    moveSpeed: 2.1f,
                    knockbackResistance: 1.00f,
                    aggroRange: 8.5f,
                    leashRange: 16.0f,
                    attackRange: 3.6f,
                    telegraphDuration: 0.95f,
                    attackDuration: 0.45f,
                    recoveryDuration: 2.20f,
                    staggerThreshold: 180,
                    staggerDuration: 0.60f,
                    respawnSeconds: 0f,
                    xpReward: 250,
                    goldRewardMin: 150,
                    goldRewardMax: 150,
                    projectileSpeed: 9.0f)
            };
        }

        public static CombatCatalog CreateRuntimeDefault()
        {
            CombatCatalog catalog = CreateInstance<CombatCatalog>();
            catalog.name = "CombatCatalog_RuntimeDefault";
            catalog.hideFlags = HideFlags.DontSave;
            catalog._ownsRuntimeDefinitions = true;

            WeaponStats[] defaultWeapons = GetDefaultWeaponStats();
            for (int i = 0; i < defaultWeapons.Length; i++)
            {
                WeaponDefinition def = CreateInstance<WeaponDefinition>();
                def.name = "Weapon_" + defaultWeapons[i].ItemId;
                def.hideFlags = HideFlags.DontSave;
                def.ApplyStats(defaultWeapons[i]);
                catalog.weapons.Add(def);
            }

            EnemyStats[] defaultEnemies = GetDefaultEnemyStats();
            for (int i = 0; i < defaultEnemies.Length; i++)
            {
                EnemyDefinition def = CreateInstance<EnemyDefinition>();
                def.name = "Enemy_" + defaultEnemies[i].EnemyId;
                def.hideFlags = HideFlags.DontSave;
                def.ApplyStats(defaultEnemies[i]);
                catalog.enemies.Add(def);
            }

            return catalog;
        }

        private void OnDestroy()
        {
            if (!_ownsRuntimeDefinitions)
            {
                return;
            }

            _ownsRuntimeDefinitions = false;

            if (weapons != null)
            {
                for (int i = 0; i < weapons.Count; i++)
                {
                    DestroySafe(weapons[i]);
                }
                weapons.Clear();
            }

            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    DestroySafe(enemies[i]);
                }
                enemies.Clear();
            }
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
