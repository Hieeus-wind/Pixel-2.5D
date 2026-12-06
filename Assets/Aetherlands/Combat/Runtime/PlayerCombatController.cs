using System;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Vitals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Aetherlands.Combat
{
    /// <summary>
    /// Local player 2.5D Action RPG combat controller: mouse-aimed LMB Primary Attack,
    /// RMB/Q Weapon Special Skill, Shift Dodge Roll (0.30s i-frame + cyan afterimage VFX),
    /// Heal/Mana VFX triggers, and 15s Downed -> Coastal Village auto-respawn with zero item loss.
    /// </summary>
    public sealed class PlayerCombatController : MonoBehaviour
    {
        public static PlayerCombatController LocalInstance { get; private set; }

        /// <summary>Optional external UI gate (set by HUD if desired; also checks TravelerKeyboard.EditingChat & EventSystem).</summary>
        public static bool ExternalUiBlocking { get; set; }

        /// <summary>(isDowned, remainingSeconds)</summary>
        public static event Action<bool, float> OnLocalDownedChanged;

        /// <summary>
        /// Optional multiplayer hit router bound by CoastalCombatNetworkBridge:
        /// (enemy, finalDamage, isCrit, knockback, attackSeqId) -> true if hit registered.
        /// Keeps Aetherlands.Combat strictly acyclic from Aetherlands.Networking.
        /// </summary>
        public static Func<CombatEnemyController, int, bool, Vector3, int, bool> NetworkHitRouter;

        public const float DodgeIFrameSeconds = 0.30f;
        public const float DodgeCooldownSeconds = 1.20f;
        public const float DodgeDistanceMeters = 2.60f;
        public const float DownedDurationSeconds = 15.0f;
        public const float PostReviveIFrameSeconds = 2.0f;
        public const float PotionCooldownSeconds = 2.0f;

        [SerializeField] private CombatCatalog catalog;
        [SerializeField] private TravelerView travelerView;
        [SerializeField] private TravelerMotor travelerMotor;
        [SerializeField] private CharacterController characterController;

        private readonly System.Random _rng = new System.Random();
        private CombatCatalog _runtimeFallbackCatalog;
        private PlayerInventory _inventory;
        private PlayerVitals _vitals;
        private Camera _mainCamera;

        private float _attackCooldownTimer;
        private float _specialCooldownTimer;
        private float _dodgeCooldownTimer;
        private float _dodgeIFrameTimer;
        private float _postReviveIFrameTimer;
        private float _afterimageSpawnTimer;
        private float _downedTimer;

        private Vector3 _dodgeDirection;
        private int _nextAttackSeqId = 1;
        private int _lastObservedHp = -1;
        private int _lastObservedMana = -1;
        private bool _vitalsSubscribed;
        private bool _initialized;

        public bool IsDowned { get; private set; }
        public float DownedRemainingSeconds => IsDowned ? _downedTimer : 0f;
        public bool IsDodgeRolling => _dodgeIFrameTimer > 0f;
        public bool IsInvulnerable => _dodgeIFrameTimer > 0f || _postReviveIFrameTimer > 0f;
        public float SpecialCooldownRemaining => _specialCooldownTimer;
        public float DodgeCooldownRemaining => _dodgeCooldownTimer;

        /// <summary>Bonus ATK from equipped gear (fed into CombatDamageRules.ComputeDamage).</summary>
        public int GearAtkBonus { get; set; }

        /// <summary>Bonus DEF from equipped gear (reduces incoming enemy damage, minimum 1).</summary>
        public int GearDefBonus { get; set; }

        public CombatCatalog Catalog => catalog;

        public void SetCatalog(CombatCatalog newCatalog)
        {
            if (newCatalog != null)
            {
                catalog = newCatalog;
            }
        }

        private void Awake()
        {
            LocalInstance = this;
            EnsureInitialized();
        }

        private void OnEnable()
        {
            LocalInstance = this;
            EnsureInitialized();
            SubscribeVitals();
        }

        private void OnDisable()
        {
            UnsubscribeVitals();
            if (LocalInstance == this)
            {
                LocalInstance = null;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeVitals();

            if (LocalInstance == this)
            {
                LocalInstance = null;
            }

            if (IsDowned)
            {
                IsDowned = false;
                if (travelerView != null)
                {
                    travelerView.SetDownedState(false);
                }
                OnLocalDownedChanged?.Invoke(false, 0f);
            }

            if (_runtimeFallbackCatalog != null)
            {
                if (Application.isPlaying) Destroy(_runtimeFallbackCatalog);
                else DestroyImmediate(_runtimeFallbackCatalog);
                _runtimeFallbackCatalog = null;
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            if (travelerView == null) travelerView = GetComponent<TravelerView>();
            if (travelerMotor == null) travelerMotor = GetComponent<TravelerMotor>();
            if (characterController == null) characterController = GetComponent<CharacterController>();

            if (catalog == null)
            {
                _runtimeFallbackCatalog = CombatCatalog.CreateRuntimeDefault();
            }

            CacheSceneReferences();
            SubscribeVitals();
        }

        /// <summary>
        /// Applies damage from an enemy attack to the local player (respects dodge/revive i-frames).
        /// </summary>
        public void ReceiveEnemyDamage(int rawDamage, Vector3 knockback)
        {
            EnsureInitialized();
            if (IsDowned || IsInvulnerable || rawDamage <= 0)
            {
                return;
            }

            CacheSceneReferences();
            if (_vitals == null)
            {
                return;
            }

            int mitigatedDamage = Mathf.Max(1, rawDamage - Mathf.Max(0, GearDefBonus));
            int taken = _vitals.Model.TakeDamage(mitigatedDamage);
            if (taken <= 0)
            {
                return;
            }

            FloatingTextPool textPool = FloatingTextPool.Active;
            if (textPool != null)
            {
                textPool.SpawnDamage(transform.position, taken, false);
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                vfx.PlayVfx(CombatVfxKind.HitSparks, transform.position + Vector3.up * 0.75f, 0f, 0.20f);
            }

            if (characterController != null && knockback.sqrMagnitude > 0.01f)
            {
                characterController.Move(new Vector3(knockback.x, 0f, knockback.z) * 0.12f);
            }

            if (_vitals.Model.CurrentHp <= 0)
            {
                EnterDownedState();
            }
        }

        /// <summary>
        /// Completes a Co-op Revive on the local player (restores hpFraction of MaxHp + 2.0s i-frame).
        /// </summary>
        public void CompleteCoopRevive(float hpFraction = 0.4f)
        {
            if (!IsDowned)
            {
                return;
            }

            IsDowned = false;
            _downedTimer = 0f;
            _postReviveIFrameTimer = PostReviveIFrameSeconds;

            if (travelerMotor != null)
            {
                travelerMotor.enabled = true;
            }

            CacheSceneReferences();
            if (_vitals != null)
            {
                int targetHp = Mathf.Max(1, Mathf.RoundToInt(_vitals.Model.MaxHp * Mathf.Clamp01(hpFraction)));
                _vitals.Model.Heal(targetHp);
                _lastObservedHp = _vitals.Model.CurrentHp;
            }

            if (travelerView != null)
            {
                travelerView.SetDownedState(false);
                travelerView.PlayReviveAnimation();
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                Vector3 pos = transform.position;
                vfx.PlayVfx(CombatVfxKind.ReviveRuneRing, pos, 0f, 0.70f);
                vfx.PlayVfx(CombatVfxKind.RevivePillar, pos + Vector3.up * 0.9f, 0f, 0.65f);
            }

            OnLocalDownedChanged?.Invoke(false, 0f);
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            CacheSceneReferences();
            SubscribeVitals();
            TickTimers(dt);

            if (IsDowned)
            {
                UpdateDownedState(dt);
                return;
            }

            if (_dodgeIFrameTimer > 0f)
            {
                UpdateDodgeRollMotion(dt);
            }

            if (IsCombatInputBlocked())
            {
                return;
            }

            HandleDodgeInput();
            HandleAttackAndSpecialInput();
        }

        private void TickTimers(float dt)
        {
            if (_attackCooldownTimer > 0f) _attackCooldownTimer = Mathf.Max(0f, _attackCooldownTimer - dt);
            if (_specialCooldownTimer > 0f) _specialCooldownTimer = Mathf.Max(0f, _specialCooldownTimer - dt);
            if (_dodgeCooldownTimer > 0f) _dodgeCooldownTimer = Mathf.Max(0f, _dodgeCooldownTimer - dt);
            if (_postReviveIFrameTimer > 0f) _postReviveIFrameTimer = Mathf.Max(0f, _postReviveIFrameTimer - dt);
        }

        private void UpdateDodgeRollMotion(float dt)
        {
            _dodgeIFrameTimer = Mathf.Max(0f, _dodgeIFrameTimer - dt);
            float dashSpeed = DodgeDistanceMeters / DodgeIFrameSeconds;
            if (characterController != null && characterController.enabled)
            {
                characterController.Move(new Vector3(_dodgeDirection.x * dashSpeed, -3f, _dodgeDirection.z * dashSpeed) * dt);
            }
            else
            {
                transform.position += _dodgeDirection * (dashSpeed * dt);
            }

            _afterimageSpawnTimer -= dt;
            if (_afterimageSpawnTimer <= 0f)
            {
                _afterimageSpawnTimer = 0.085f;
                CombatVfxPool vfx = CombatVfxPool.Active;
                if (vfx != null)
                {
                    vfx.PlayVfx(CombatVfxKind.DodgeAfterimage, transform.position + Vector3.up * 0.6f, 0f, 0.24f);
                }
            }
        }

        private void HandleDodgeInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || _dodgeCooldownTimer > 0f || _dodgeIFrameTimer > 0f)
            {
                return;
            }

            if (!kb.leftShiftKey.wasPressedThisFrame && !kb.rightShiftKey.wasPressedThisFrame)
            {
                return;
            }

            Vector2 move = TravelerKeyboard.Read();
            if (move.sqrMagnitude > 0.01f)
            {
                _dodgeDirection = new Vector3(move.x, 0f, move.y).normalized;
            }
            else
            {
                _dodgeDirection = ResolveAimDirection();
            }

            if (travelerView != null)
            {
                travelerView.SetFacing(TravelerView.FacingFromWorldDirection(_dodgeDirection));
            }

            _dodgeIFrameTimer = DodgeIFrameSeconds;
            _dodgeCooldownTimer = DodgeCooldownSeconds;
            _afterimageSpawnTimer = 0f;
        }

        private void HandleAttackAndSpecialInput()
        {
            if (!TryGetEquippedWeapon(out WeaponStats weapon))
            {
                return;
            }

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            bool primaryPressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool specialPressed = (mouse != null && mouse.rightButton.wasPressedThisFrame)
                                  || (kb != null && kb.qKey.wasPressedThisFrame);

            if (specialPressed && _specialCooldownTimer <= 0f)
            {
                ExecuteSpecialSkill(weapon);
            }
            else if (primaryPressed && _attackCooldownTimer <= 0f)
            {
                ExecutePrimaryAttack(weapon);
            }
        }

        private void ExecutePrimaryAttack(WeaponStats weapon)
        {
            Vector3 aimDir = ResolveAimDirection();
            if (travelerView != null)
            {
                travelerView.SetFacing(TravelerView.FacingFromWorldDirection(aimDir));
            }

            _attackCooldownTimer = weapon.AttackIntervalSeconds;
            int seqId = _nextAttackSeqId++;
            int attackerLevel = _vitals != null ? _vitals.Model.Level : 1;

            int baseDamage = weapon.BaseDamage;
            float range = weapon.RangeMeters;
            bool usedStaffFallback = false;

            if (weapon.PrimaryManaCost > 0)
            {
                if (_vitals != null && _vitals.Model.TrySpendMana(weapon.PrimaryManaCost))
                {
                    _lastObservedMana = _vitals.Model.CurrentMana;
                }
                else
                {
                    baseDamage = weapon.FallbackMeleeDamage;
                    range = weapon.FallbackMeleeRange;
                    usedStaffFallback = true;
                }
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            float angleDeg = Mathf.Atan2(aimDir.z, aimDir.x) * Mathf.Rad2Deg;
            if (vfx != null)
            {
                if (weapon.WeaponClass == WeaponClass.Sword || usedStaffFallback)
                {
                    vfx.PlayVfx(CombatVfxKind.SlashArc, transform.position + aimDir * 1.1f + Vector3.up * 0.65f, angleDeg, 0.20f);
                }
                else if (weapon.WeaponClass == WeaponClass.Dagger)
                {
                    vfx.PlayVfx(CombatVfxKind.CrossSlash, transform.position + aimDir * 0.95f + Vector3.up * 0.65f, angleDeg, 0.18f);
                }
                else if (weapon.WeaponClass == WeaponClass.Bow)
                {
                    vfx.PlayVfx(CombatVfxKind.ArrowProjectile, transform.position + aimDir * 0.8f + Vector3.up * 0.7f, angleDeg, 0.45f,
                        1.0f, Color.white, false, aimDir * weapon.ProjectileSpeed);
                }
                else if (weapon.WeaponClass == WeaponClass.MagicStaff)
                {
                    vfx.PlayVfx(CombatVfxKind.ArcaneOrb, transform.position + aimDir * 0.8f + Vector3.up * 0.75f, angleDeg, 0.48f,
                        1.05f, Color.white, false, aimDir * weapon.ProjectileSpeed);
                }
            }

            float halfArcCos = Mathf.Cos(weapon.ArcDegrees * 0.5f * Mathf.Deg2Rad);
            bool isRangedShot = weapon.IsRanged && !usedStaffFallback;

            ApplyHitQuery(
                origin: transform.position,
                aimDir: aimDir,
                range: range,
                halfArcCos: isRangedShot ? 0.85f : halfArcCos,
                fullCircle: false,
                maxTargets: isRangedShot ? 1 : 8,
                weaponBase: baseDamage,
                attackerLevel: attackerLevel,
                critChance: weapon.CritChance,
                critMult: weapon.CritMultiplier,
                skillMult: 1.0f,
                knockbackForce: weapon.KnockbackForce,
                seqId: seqId);
        }

        private void ExecuteSpecialSkill(WeaponStats weapon)
        {
            if (_vitals == null || !_vitals.Model.TrySpendMana(weapon.SpecialManaCost))
            {
                return;
            }

            _lastObservedMana = _vitals.Model.CurrentMana;
            _specialCooldownTimer = weapon.SpecialCooldownSeconds;
            _attackCooldownTimer = Mathf.Max(_attackCooldownTimer, 0.25f);

            Vector3 aimDir = ResolveAimDirection();
            if (travelerView != null)
            {
                travelerView.SetFacing(TravelerView.FacingFromWorldDirection(aimDir));
            }

            int seqId = _nextAttackSeqId++;
            int attackerLevel = _vitals.Model.Level;
            float critChance = Mathf.Clamp01(weapon.CritChance + weapon.SpecialCritBonus);
            CombatVfxPool vfx = CombatVfxPool.Active;
            float angleDeg = Mathf.Atan2(aimDir.z, aimDir.x) * Mathf.Rad2Deg;

            switch (weapon.SpecialId)
            {
                case WeaponSpecialId.WhirlwindCleave:
                    if (vfx != null) vfx.PlayVfx(CombatVfxKind.WhirlwindRing, transform.position, 0f, 0.42f);
                    ApplyHitQuery(transform.position, aimDir, weapon.SpecialRadiusOrRange, -1f, true, 12,
                        weapon.BaseDamage, attackerLevel, critChance, weapon.CritMultiplier,
                        weapon.SpecialDamageMultiplier, weapon.KnockbackForce * 1.4f, seqId);
                    break;

                case WeaponSpecialId.ShadowDashStrike:
                    _dodgeDirection = aimDir;
                    _dodgeIFrameTimer = 0.15f;
                    if (characterController != null && characterController.enabled)
                    {
                        characterController.Move(aimDir * Mathf.Min(2.4f, weapon.SpecialRadiusOrRange));
                    }
                    if (vfx != null)
                    {
                        vfx.PlayVfx(CombatVfxKind.DodgeAfterimage, transform.position + Vector3.up * 0.6f, 0f, 0.28f);
                        vfx.PlayVfx(CombatVfxKind.CrossSlash, transform.position + aimDir * 1.0f + Vector3.up * 0.65f, angleDeg, 0.30f);
                    }
                    ApplyHitQuery(transform.position, aimDir, weapon.SpecialRadiusOrRange, 0.45f, false, 6,
                        weapon.BaseDamage, attackerLevel, critChance, weapon.CritMultiplier,
                        weapon.SpecialDamageMultiplier, weapon.KnockbackForce, seqId);
                    break;

                case WeaponSpecialId.PiercingVolley:
                    if (vfx != null)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 fanDir = Quaternion.Euler(0f, i * 12f, 0f) * aimDir;
                            float fanAngle = Mathf.Atan2(fanDir.z, fanDir.x) * Mathf.Rad2Deg;
                            vfx.PlayVfx(CombatVfxKind.ArrowProjectile, transform.position + fanDir * 0.8f + Vector3.up * 0.7f,
                                fanAngle, 0.50f, 1.15f, Color.white, false, fanDir * weapon.ProjectileSpeed);
                        }
                    }
                    ApplyHitQuery(transform.position, aimDir, weapon.SpecialRadiusOrRange, 0.82f, false, 3,
                        weapon.BaseDamage, attackerLevel, critChance, weapon.CritMultiplier,
                        weapon.SpecialDamageMultiplier, weapon.KnockbackForce * 1.1f, seqId);
                    break;

                case WeaponSpecialId.TidalNova:
                    if (vfx != null) vfx.PlayVfx(CombatVfxKind.TidalNova, transform.position, 0f, 0.52f);
                    ApplyHitQuery(transform.position, aimDir, weapon.SpecialRadiusOrRange, -1f, true, 12,
                        weapon.BaseDamage, attackerLevel, critChance, weapon.CritMultiplier,
                        weapon.SpecialDamageMultiplier, weapon.KnockbackForce * 1.5f, seqId);
                    break;
            }
        }

        private void ApplyHitQuery(
            Vector3 origin,
            Vector3 aimDir,
            float range,
            float halfArcCos,
            bool fullCircle,
            int maxTargets,
            int weaponBase,
            int attackerLevel,
            float critChance,
            float critMult,
            float skillMult,
            float knockbackForce,
            int seqId)
        {
            float maxDistSq = range * range;
            int hits = 0;

            for (int i = 0; i < CombatEnemyController.ActiveEnemies.Count; i++)
            {
                if (hits >= maxTargets)
                {
                    break;
                }

                CombatEnemyController enemy = CombatEnemyController.ActiveEnemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                Vector3 delta = enemy.transform.position - origin;
                delta.y = 0f;
                float distSq = delta.sqrMagnitude;
                if (distSq > maxDistSq)
                {
                    continue;
                }

                Vector3 dirToEnemy = distSq > 0.0001f ? delta / Mathf.Sqrt(distSq) : aimDir;
                if (!fullCircle && Vector3.Dot(aimDir, dirToEnemy) < halfArcCos)
                {
                    continue;
                }

                DamageResult result = CombatDamageRules.ComputeDamage(
                    weaponBase,
                    attackerLevel,
                    gearAtk: Mathf.Max(0, GearAtkBonus),
                    targetDef: enemy.Stats.Defense,
                    critChance: critChance,
                    critMult: critMult,
                    skillMult: skillMult,
                    knockbackForce: knockbackForce,
                    dir: dirToEnemy,
                    rng: _rng);

                bool hitApplied = NetworkHitRouter != null
                    ? NetworkHitRouter.Invoke(enemy, result.FinalDamage, result.IsCrit, result.KnockbackVector, seqId)
                    : enemy.ApplyAuthoritativeDamage(result.FinalDamage, result.IsCrit, result.KnockbackVector, seqId);

                if (hitApplied)
                {
                    hits++;
                }
            }
        }

        private void EnterDownedState()
        {
            if (IsDowned)
            {
                return;
            }

            IsDowned = true;
            _downedTimer = DownedDurationSeconds;
            _dodgeIFrameTimer = 0f;

            if (travelerMotor != null)
            {
                travelerMotor.enabled = false;
            }

            if (travelerView != null)
            {
                travelerView.SetDownedState(true);
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                Vector3 pos = transform.position;
                vfx.PlayVfx(CombatVfxKind.DustPuff, pos + Vector3.up * 0.15f, 0f, 0.42f);
                vfx.PlayVfx(CombatVfxKind.DeathSoulWisp, pos + Vector3.up * 0.55f, 0f, 0.95f);
            }

            OnLocalDownedChanged?.Invoke(true, _downedTimer);
        }

        private void UpdateDownedState(float dt)
        {
            _downedTimer = Mathf.Max(0f, _downedTimer - dt);
            OnLocalDownedChanged?.Invoke(true, _downedTimer);

            if (_downedTimer <= 0f)
            {
                RespawnAtCoastalVillage();
            }
        }

        private void RespawnAtCoastalVillage()
        {
            IsDowned = false;
            _downedTimer = 0f;
            _postReviveIFrameTimer = PostReviveIFrameSeconds;

            if (travelerMotor != null)
            {
                travelerMotor.enabled = true;
            }

            // Full HP & MP restore with zero item/gold/XP loss.
            if (_vitals != null)
            {
                _vitals.Model.Heal(_vitals.Model.MaxHp);
                _vitals.Model.RestoreMana(_vitals.Model.MaxMana);
                _lastObservedHp = _vitals.Model.CurrentHp;
                _lastObservedMana = _vitals.Model.CurrentMana;
            }

            if (travelerView != null)
            {
                travelerView.SetDownedState(false);
                travelerView.PlayReviveAnimation();
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                Vector3 pos = transform.position;
                vfx.PlayVfx(CombatVfxKind.ReviveRuneRing, pos, 0f, 0.70f);
                vfx.PlayVfx(CombatVfxKind.RevivePillar, pos + Vector3.up * 0.9f, 0f, 0.65f);
            }

            OnLocalDownedChanged?.Invoke(false, 0f);

            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.Equals(activeScene, AppSceneNames.CoastalVillage, StringComparison.OrdinalIgnoreCase)
                && AppSessionRoot.Instance != null
                && AppSessionRoot.Instance.Transitions != null)
            {
                AppSessionRoot.Instance.Transitions.TravelToZone("coastal_village", "from_crossing");
                return;
            }

            ZoneSpawnPoint sp = ZoneSpawnPoint.FindBest("default");
            if (sp != null)
            {
                if (characterController != null) characterController.enabled = false;
                transform.position = sp.transform.position;
                if (characterController != null) characterController.enabled = true;
            }
        }

        private bool TryGetEquippedWeapon(out WeaponStats stats)
        {
            stats = default;
            if (_inventory == null)
            {
                return false;
            }

            InventorySlot selected = _inventory.Model.SelectedHotbarSlot;
            if (selected.IsEmpty)
            {
                return false;
            }

            // Let FishingController own Left-Click when holding the fishing rod.
            if (string.Equals(selected.ItemId, ItemIds.FishingRod, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            CombatCatalog activeCatalog = catalog != null ? catalog : _runtimeFallbackCatalog;
            return activeCatalog != null && activeCatalog.TryGetWeaponStats(selected.ItemId, out stats);
        }

        private bool IsCombatInputBlocked()
        {
            if (TravelerKeyboard.EditingChat || ExternalUiBlocking)
            {
                return true;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return true;
            }

            return false;
        }

        private Vector3 ResolveAimDirection()
        {
            Mouse mouse = Mouse.current;
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            if (mouse != null && _mainCamera != null)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                Ray ray = _mainCamera.ScreenPointToRay(screenPos);
                Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
                if (groundPlane.Raycast(ray, out float enter))
                {
                    Vector3 hitPoint = ray.GetPoint(enter);
                    Vector3 delta = hitPoint - transform.position;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 0.01f)
                    {
                        return delta.normalized;
                    }
                }
            }

            return travelerView != null
                ? TravelerView.WorldDirectionFromFacing(travelerView.CurrentFacing)
                : Vector3.back;
        }

        private void HandleVitalsChanged()
        {
            if (_vitals == null)
            {
                return;
            }

            int hp = _vitals.Model.CurrentHp;
            int mana = _vitals.Model.CurrentMana;

            if (_lastObservedHp >= 0 && hp > _lastObservedHp + 2)
            {
                int gained = hp - _lastObservedHp;
                CombatVfxPool vfx = CombatVfxPool.Active;
                if (vfx != null) vfx.PlayVfx(CombatVfxKind.HealCrosses, transform.position + Vector3.up * 0.75f, 0f, 0.65f);
                FloatingTextPool textPool = FloatingTextPool.Active;
                if (textPool != null) textPool.SpawnHeal(transform.position, gained);
            }

            if (_lastObservedMana >= 0 && mana > _lastObservedMana + 4)
            {
                int gained = mana - _lastObservedMana;
                CombatVfxPool vfx = CombatVfxPool.Active;
                if (vfx != null) vfx.PlayVfx(CombatVfxKind.ManaDiamonds, transform.position + Vector3.up * 0.75f, 0f, 0.60f);
                FloatingTextPool textPool = FloatingTextPool.Active;
                if (textPool != null) textPool.SpawnMana(transform.position, gained);
            }

            _lastObservedHp = hp;
            _lastObservedMana = mana;

            if (hp <= 0 && !IsDowned)
            {
                EnterDownedState();
            }
        }

        private void SubscribeVitals()
        {
            if (_vitalsSubscribed || _vitals == null)
            {
                return;
            }

            _vitals.Model.OnVitalsChanged += HandleVitalsChanged;
            _lastObservedHp = _vitals.Model.CurrentHp;
            _lastObservedMana = _vitals.Model.CurrentMana;
            _vitalsSubscribed = true;
        }

        private void UnsubscribeVitals()
        {
            if (!_vitalsSubscribed)
            {
                return;
            }

            if (_vitals != null)
            {
                _vitals.Model.OnVitalsChanged -= HandleVitalsChanged;
            }

            _vitalsSubscribed = false;
        }

        private void CacheSceneReferences()
        {
            if (_inventory == null) _inventory = FindFirstObjectByType<PlayerInventory>();
            if (_vitals == null) _vitals = FindFirstObjectByType<PlayerVitals>();
            if (_mainCamera == null) _mainCamera = Camera.main;
        }
    }
}
