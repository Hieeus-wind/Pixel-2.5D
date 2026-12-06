using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Vitals;
using UnityEngine;

namespace Aetherlands.Combat
{
    /// <summary>
    /// Authoritative combat enemy and Co-op Boss controller with full 8-state AI machine
    /// (Idle, Patrol, Chase, Telegraph, Attack, Recovery, Stagger, Dead), procedural sprite,
    /// overhead HP bar, hit-flash, knockback, telegraph ring, Boss 2-phase support, and XP/Gold rewards.
    /// </summary>
    public sealed class CombatEnemyController : MonoBehaviour
    {
        public static readonly List<CombatEnemyController> ActiveEnemies = new List<CombatEnemyController>(16);

        /// <summary>(visible, bossName, hp, maxHp, phase)</summary>
        public static event Action<bool, string, int, int, int> OnBossStatusChanged;

        /// <summary>Fired when an enemy transitions into the Dead state.</summary>
        public static event Action<CombatEnemyController> OnEnemyDefeated;

        /// <summary>Fired when an enemy drops loot on death: (enemy, itemId, quantity).</summary>
        public static event Action<CombatEnemyController, string, int> OnLootDropped;

        /// <summary>Fired globally when a Boss enemy is defeated.</summary>
        public static event Action<CombatEnemyController> OnBossDefeatedGlobal;

        /// <summary>
        /// Optional gate bound by CoastalCombatNetworkBridge in Shared Mode to enforce idempotent
        /// Boss encounter loot grants via CoastalWorldRecord.TryRecordEncounterGrant / HasEncounterGrant.
        /// Returns true if the local player is allowed to claim Boss loot for this encounter.
        /// </summary>
        public static Func<CombatEnemyController, bool> BossLootGrantGate;

        /// <summary>
        /// Optional resolver bound by CoastalCombatNetworkBridge on Master Client to return
        /// the nearest alive player Transform across Master and all connected remote peers.
        /// Falls back to PlayerCombatController.LocalInstance when unset.
        /// </summary>
        public static Func<Vector3, Transform> NearestPlayerResolver;

        /// <summary>
        /// Optional external predicate returning true during night hours.
        /// When null, falls back to DayNightCycleController.Instance.NightFactor >= 0.55f
        /// or global shader uniform _AetherNightFactor >= 0.55f.
        /// </summary>
        public static Func<bool> IsNightProvider;

        private const float HitFlashDuration = 0.10f;
        private const float PhaseShiftInvulnDuration = 1.50f;
        private const float DeathCollapseDuration = 0.72f;
        private const float DeathHideDelay = 1.15f;
        private const float NightAggressionThreshold = 0.55f;
        private const float NocturnalSpeedMultiplier = 1.15f;
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int NightFactorShaderId = Shader.PropertyToID("_AetherNightFactor");
        private static readonly Color HitFlashColor = new Color(3.5f, 3.5f, 3.5f, 1f);
        private static readonly Color EnragedCrimsonTint = new Color(1.26f, 0.72f, 0.84f, 1f);
        private static readonly Color EnragedCyanTint = new Color(0.84f, 1.18f, 1.30f, 1f);
        private static readonly Color NocturnalVioletCrimsonTint = new Color(1.06f, 0.86f, 1.14f, 1f);
        private static readonly Color HpBarBgColor = new Color(0.10f, 0.11f, 0.17f, 0.92f);
        private static readonly Color HpBarFillColor = new Color(0.86f, 0.28f, 0.28f, 1f);

        private static Material s_sharedEnemyMaterial;
        private static int s_sharedMaterialRefCount;
        private static EnemySpriteArt s_sharedEnemySpriteArt;
        private static int s_sharedSpriteArtRefCount;

        [SerializeField] private EnemyArchetype archetype = EnemyArchetype.ShoreCrab;
        [SerializeField] private CombatCatalog catalog;

        private readonly RecentHitLedger _hitLedger = new RecentHitLedger();
        private readonly System.Random _rng = new System.Random();

        private CombatCatalog _runtimeFallbackCatalog;
        private CombatVfxPixelArt _ownedPixelArt;
        private EnemySpriteArt _enemySpriteArt;
        private EnemyStats _stats;
        private bool _initialized;
        private bool _hasSharedMaterialRef;
        private bool _hasSharedSpriteArtRef;

        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _telegraphRenderer;
        private Transform _hpBarRoot;
        private SpriteRenderer _hpBarBg;
        private SpriteRenderer _hpBarFill;
        private MaterialPropertyBlock _mpb;

        private Vector3 _homePosition;
        private Vector3 _patrolTarget;
        private Vector3 _knockbackVelocity;
        private Vector3 _attackAimDir = Vector3.back;
        private Vector3 _lastFramePosition;

        private float _stateTimer;
        private float _hitFlashTimer;
        private float _phaseInvulnTimer;
        private float _patrolWaitTimer;
        private int _staggerAccumulated;
        private bool _attackHitDelivered;
        private bool _bossBarVisible;
        private bool _hasGrantedCurrentDeathReward;
        private bool _proxyAttackDeliveredForCycle;

        private EnemyAnimState _currentAnimState = EnemyAnimState.Idle;
        private EnemyAiState _lastVisualAiState = EnemyAiState.Idle;
        private float _animTimer;
        private int _lastAppliedFrame = -1;
        private float _deathAnimTimer;
        private bool _deathCollapseFinished;
        private bool _facingLeft;
        private float _squashX = 1f;
        private float _squashY = 1f;
        private float _footstepTimer;
        private bool _movedThisFrame;
        private bool _wasNocturnalVisual;

        private PlayerCombatController _cachedPlayer;
        private PlayerVitals _cachedVitals;
        private PlayerInventory _cachedInventory;

        public EnemyArchetype Archetype => archetype;
        public EnemyStats Stats { get { EnsureInitialized(); return _stats; } }
        public EnemyAiState AiState { get; private set; } = EnemyAiState.Idle;
        public int CurrentHp { get; private set; }
        public int MaxHp { get; private set; }
        public int BossPhase { get; private set; } = 1;
        public bool IsDead => AiState == EnemyAiState.Dead;
        public bool IsBoss { get { EnsureInitialized(); return _stats.IsBoss; } }

        /// <summary>Network slot index (0..7) assigned by CoastalCombatNetworkBridge in Shared Mode.</summary>
        public int NetworkSlotIndex { get; set; } = -1;

        /// <summary>True on non-Master Shared Mode peers where snapshots drive enemy state instead of local AI.</summary>
        public bool IsNetworkProxy { get; set; }

        /// <summary>Monotonic counter incremented on authoritative hits for network snapshot change detection.</summary>
        public ushort LastAttackSeq { get; private set; }

        /// <summary>True once XP/Gold death rewards have been granted for the current death cycle (reset on respawn).</summary>
        public bool HasGrantedCurrentDeathReward => _hasGrantedCurrentDeathReward;

        public void Configure(EnemyArchetype newArchetype, CombatCatalog newCatalog = null)
        {
            archetype = newArchetype;
            if (newCatalog != null)
            {
                catalog = newCatalog;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            if (!ActiveEnemies.Contains(this))
            {
                ActiveEnemies.Add(this);
            }
            EnsureInitialized();
        }

        private void OnDisable()
        {
            ActiveEnemies.Remove(this);
            if (_bossBarVisible)
            {
                _bossBarVisible = false;
                OnBossStatusChanged?.Invoke(false, _stats.DisplayName, 0, MaxHp, BossPhase);
            }
        }

        private void OnDestroy()
        {
            ActiveEnemies.Remove(this);
            if (_bossBarVisible)
            {
                _bossBarVisible = false;
                OnBossStatusChanged?.Invoke(false, _stats.DisplayName, 0, MaxHp, BossPhase);
            }

            ReleaseSharedEnemyMaterial();
            ReleaseSharedEnemySpriteArt();

            if (_ownedPixelArt != null)
            {
                _ownedPixelArt.Dispose();
                _ownedPixelArt = null;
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
            _homePosition = transform.position;
            _patrolTarget = _homePosition;
            _lastFramePosition = _homePosition;
            _mpb = new MaterialPropertyBlock();

            if (catalog == null)
            {
                _runtimeFallbackCatalog = CombatCatalog.CreateRuntimeDefault();
            }

            CombatCatalog activeCatalog = catalog != null ? catalog : _runtimeFallbackCatalog;
            if (!activeCatalog.TryGetEnemyStats(archetype, out _stats))
            {
                _stats = CombatCatalog.GetDefaultEnemyStats()[0];
            }

            MaxHp = _stats.MaxHp;
            CurrentHp = MaxHp;
            BossPhase = 1;
            AiState = EnemyAiState.Idle;
            _patrolWaitTimer = 1.5f;

            BuildVisuals();
            RefreshHpBarVisual();
        }

        /// <summary>
        /// Applies authoritative damage to this enemy. Deduplicates by attackSeqId so a single swing
        /// or piercing projectile hits each enemy at most once.
        /// </summary>
        public bool ApplyAuthoritativeDamage(int damage, bool isCrit, Vector3 knockback, int attackSeqId)
        {
            EnsureInitialized();

            if (AiState == EnemyAiState.Dead || damage <= 0)
            {
                return false;
            }

            if (!_hitLedger.TryRecord(attackSeqId))
            {
                return false;
            }

            if (_phaseInvulnTimer > 0f)
            {
                return false;
            }

            int appliedDamage = damage;
            if (_stats.IsBoss && AiState == EnemyAiState.Recovery)
            {
                appliedDamage = Mathf.Max(1, Mathf.RoundToInt(damage * 1.25f));
            }

            CurrentHp = Mathf.Max(0, CurrentHp - appliedDamage);
            LastAttackSeq++;
            _hitFlashTimer = HitFlashDuration;
            TriggerHurtRecoil();
            ApplySpriteTint(HitFlashColor);

            bool knockbackImmune = _stats.IsBoss && (AiState == EnemyAiState.Telegraph || AiState == EnemyAiState.Attack);
            if (!knockbackImmune)
            {
                float resist = 1f - _stats.KnockbackResistance;
                if (resist > 0.01f)
                {
                    _knockbackVelocity = new Vector3(knockback.x, 0f, knockback.z) * resist;
                }
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                Vector3 hitPos = transform.position + new Vector3(0f, _stats.IsBoss ? 1.1f : 0.7f, 0f);
                vfx.PlayVfx(isCrit ? CombatVfxKind.CritStarburst : CombatVfxKind.HitSparks, hitPos, 0f, isCrit ? 0.28f : 0.20f);
            }

            FloatingTextPool textPool = FloatingTextPool.Active;
            if (textPool != null)
            {
                textPool.SpawnDamage(transform.position, appliedDamage, isCrit);
            }

            if (CurrentHp <= 0)
            {
                EnterDeadState();
                return true;
            }

            // Boss Phase 2 transition at < 50% HP
            if (_stats.IsBoss && BossPhase == 1 && CurrentHp <= MaxHp / 2)
            {
                BossPhase = 2;
                _phaseInvulnTimer = PhaseShiftInvulnDuration;
                AiState = EnemyAiState.Recovery;
                _stateTimer = 0.8f;
                TriggerAttackSquash();
                if (vfx != null)
                {
                    vfx.PlayVfx(CombatVfxKind.BossShockwave, transform.position, 0f, 0.60f);
                    vfx.PlayVfx(CombatVfxKind.TidalNova, transform.position, 0f, 0.55f);
                }
            }
            else if (AiState == EnemyAiState.Idle || AiState == EnemyAiState.Patrol)
            {
                AiState = EnemyAiState.Chase;
                _stateTimer = 0f;
            }

            // Stagger check (allowed from Chase or Recovery)
            if (AiState == EnemyAiState.Chase || AiState == EnemyAiState.Recovery)
            {
                _staggerAccumulated += appliedDamage;
                if (_staggerAccumulated >= _stats.StaggerThreshold)
                {
                    _staggerAccumulated = 0;
                    AiState = EnemyAiState.Stagger;
                    _stateTimer = _stats.StaggerDuration;
                    SetTelegraphVisible(false);
                }
            }

            RefreshHpBarVisual();
            NotifyBossBar(true);
            return true;
        }

        /// <summary>
        /// Applies an authoritative network state snapshot from the Master Client on non-Master peers.
        /// </summary>
        public void ApplyNetworkSnapshot(int hp, int maxHp, byte phase, byte aiState, Vector3 pos, bool isDead)
        {
            EnsureInitialized();

            bool wasDead = IsDead;
            int previousHp = CurrentHp;
            int previousPhase = BossPhase;

            if (maxHp > 0)
            {
                MaxHp = maxHp;
            }

            CurrentHp = Mathf.Clamp(hp, 0, MaxHp);
            BossPhase = Mathf.Max(1, (int)phase);
            AiState = isDead ? EnemyAiState.Dead : (EnemyAiState)aiState;

            if (_stats.IsBoss && previousPhase < 2 && BossPhase >= 2 && !isDead)
            {
                TriggerAttackSquash();
                CombatVfxPool phaseVfx = CombatVfxPool.Active;
                if (phaseVfx != null)
                {
                    phaseVfx.PlayVfx(CombatVfxKind.BossShockwave, transform.position, 0f, 0.60f);
                    phaseVfx.PlayVfx(CombatVfxKind.TidalNova, transform.position, 0f, 0.55f);
                }
            }

            Vector3 currentPos = transform.position;
            Vector3 targetPos = new Vector3(pos.x, currentPos.y, pos.z);
            Vector3 delta = targetPos - currentPos;
            if (delta.sqrMagnitude > 16f)
            {
                transform.position = targetPos;
            }
            else if (delta.sqrMagnitude > 0.0001f)
            {
                float t = 1f - Mathf.Exp(-14f * Mathf.Max(Time.deltaTime, 0.016f));
                transform.position = Vector3.Lerp(currentPos, targetPos, t);
            }

            if (_bodyRenderer != null && Mathf.Abs(delta.x) > 0.02f)
            {
                FlipBodyRenderer(delta.x < 0f);
            }

            if (CurrentHp < previousHp)
            {
                _hitFlashTimer = HitFlashDuration;
                TriggerHurtRecoil();
                ApplySpriteTint(HitFlashColor);
                int deltaDmg = previousHp - CurrentHp;
                FloatingTextPool textPool = FloatingTextPool.Active;
                if (textPool != null)
                {
                    textPool.SpawnDamage(transform.position, deltaDmg, false);
                }
            }

            if (_bodyRenderer != null)
            {
                if (!isDead)
                {
                    _bodyRenderer.enabled = true;
                }
                else if (wasDead && _deathCollapseFinished)
                {
                    _bodyRenderer.enabled = false;
                }

                if (_hitFlashTimer <= 0f)
                {
                    ApplySpriteTint(GetBaseTintColor());
                }
            }

            SetTelegraphVisible(!isDead && AiState == EnemyAiState.Telegraph);
            RefreshHpBarVisual();

            bool showBossBar = !isDead && (CurrentHp < MaxHp
                || AiState == EnemyAiState.Chase
                || AiState == EnemyAiState.Telegraph
                || AiState == EnemyAiState.Attack);
            NotifyBossBar(showBossBar);

            if (wasDead && !isDead)
            {
                _hasGrantedCurrentDeathReward = false;
                _proxyAttackDeliveredForCycle = false;
                _deathAnimTimer = 0f;
                _deathCollapseFinished = false;
                _lastAppliedFrame = -1;
                if (_bodyRenderer != null)
                {
                    _bodyRenderer.enabled = true;
                }
            }

            if (!isDead && AiState == EnemyAiState.Attack)
            {
                if (!_proxyAttackDeliveredForCycle)
                {
                    _proxyAttackDeliveredForCycle = true;
                    TriggerAttackSquash();
                    DeliverProxyAttackToLocalPlayer();
                }
            }
            else
            {
                _proxyAttackDeliveredForCycle = false;
            }

            if (!wasDead && isDead)
            {
                BeginDeathCollapseAnimation();

                CombatVfxPool vfx = CombatVfxPool.Active;
                if (vfx != null)
                {
                    vfx.PlayVfx(CombatVfxKind.CritStarburst, transform.position + Vector3.up * 0.6f, 0f, 0.45f);
                    vfx.PlayVfx(CombatVfxKind.DeathSoulWisp, transform.position + Vector3.up * 0.55f, 0f, 0.75f);
                    vfx.PlayVfx(CombatVfxKind.DustPuff, transform.position + Vector3.up * 0.1f, 0f, 0.35f);
                }

                if (!_hasGrantedCurrentDeathReward)
                {
                    _hasGrantedCurrentDeathReward = true;
                    GrantDeathRewards();
                }

                OnEnemyDefeated?.Invoke(this);
            }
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

            UpdateHitFlashAndInvuln(dt);

            if (!IsNetworkProxy)
            {
                UpdateKnockback(dt);

                if (AiState == EnemyAiState.Dead)
                {
                    UpdateDeadState(dt);
                }
                else
                {
                    CachePlayerReferences();
                    UpdateAiStateMachine(dt);
                }
            }

            Vector3 movedDelta = transform.position - _lastFramePosition;
            movedDelta.y = 0f;
            _movedThisFrame = movedDelta.sqrMagnitude > 0.000025f;
            _lastFramePosition = transform.position;

            UpdateEnemyAnimation(dt);
            UpdateSecondaryMotion(dt);
        }

        /// <summary>
        /// Returns true when nocturnal enemy aggression &amp; moonshard loot are active.
        /// Uses IsNightProvider if bound, else DayNightCycleController.Instance.NightFactor >= 0.55f,
        /// else global shader float _AetherNightFactor >= 0.55f.
        /// </summary>
        public static bool IsNocturnalActive()
        {
            if (IsNightProvider != null)
            {
                return IsNightProvider();
            }

            if (DayNightCycleController.Instance != null)
            {
                return DayNightCycleController.Instance.NightFactor >= NightAggressionThreshold;
            }

            return Shader.GetGlobalFloat(NightFactorShaderId) >= NightAggressionThreshold;
        }

        private void UpdateHitFlashAndInvuln(float dt)
        {
            if (_phaseInvulnTimer > 0f)
            {
                _phaseInvulnTimer = Mathf.Max(0f, _phaseInvulnTimer - dt);
            }

            bool isNocturnal = !IsDead && IsNocturnalActive();

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= dt;
                if (_hitFlashTimer <= 0f)
                {
                    _wasNocturnalVisual = isNocturnal;
                    ApplySpriteTint(GetBaseTintColor());
                }
            }
            else if (_stats.IsBoss && BossPhase >= 2 && !IsDead)
            {
                _wasNocturnalVisual = isNocturnal;
                ApplySpriteTint(GetBaseTintColor());
            }
            else if (isNocturnal != _wasNocturnalVisual)
            {
                _wasNocturnalVisual = isNocturnal;
                ApplySpriteTint(GetBaseTintColor());
            }
        }

        private Color GetBaseTintColor()
        {
            if (_stats.IsBoss && BossPhase >= 2 && !IsDead)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6.5f);
                return Color.Lerp(EnragedCrimsonTint, EnragedCyanTint, pulse);
            }

            if (!IsDead && IsNocturnalActive())
            {
                return NocturnalVioletCrimsonTint;
            }

            return Color.white;
        }

        private void UpdateKnockback(float dt)
        {
            if (_knockbackVelocity.sqrMagnitude <= 0.001f)
            {
                _knockbackVelocity = Vector3.zero;
                return;
            }

            transform.position += _knockbackVelocity * dt;
            _knockbackVelocity = Vector3.MoveTowards(_knockbackVelocity, Vector3.zero, 14f * dt);
        }

        private void UpdateDeadState(float dt)
        {
            if (_stats.RespawnSeconds <= 0f)
            {
                return;
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                RespawnEnemy();
            }
        }

        /// <summary>
        /// Immediately revives this enemy (whether dead or alive) to full HP at its spawn position.
        /// Used by Admin /respawnboss and RespawnEnemies world commands.
        /// </summary>
        public void ForceRespawnNow()
        {
            EnsureInitialized();
            RespawnEnemy();
            NotifyBossBar(false);
        }

        private void RespawnEnemy()
        {
            transform.position = _homePosition;
            _lastFramePosition = _homePosition;
            CurrentHp = MaxHp;
            BossPhase = 1;
            _staggerAccumulated = 0;
            _hasGrantedCurrentDeathReward = false;
            _proxyAttackDeliveredForCycle = false;
            _hitLedger.Clear();
            AiState = EnemyAiState.Idle;
            _patrolWaitTimer = 1.5f;
            _deathAnimTimer = 0f;
            _deathCollapseFinished = false;
            _currentAnimState = EnemyAnimState.Idle;
            _animTimer = 0f;
            _lastAppliedFrame = -1;
            _squashX = 1f;
            _squashY = 1f;

            if (_bodyRenderer != null)
            {
                _bodyRenderer.enabled = true;
                _wasNocturnalVisual = IsNocturnalActive();
                ApplySpriteTint(GetBaseTintColor());
                ApplyBodyTransformScale();
                if (_enemySpriteArt != null)
                {
                    _bodyRenderer.sprite = _enemySpriteArt.GetFrame(archetype, EnemyAnimState.Idle, 0);
                }
            }

            SetTelegraphVisible(false);
            RefreshHpBarVisual();
        }

        private void UpdateAiStateMachine(float dt)
        {
            Transform targetTransform = null;
            if (NearestPlayerResolver != null)
            {
                targetTransform = NearestPlayerResolver(transform.position);
            }

            if (targetTransform == null && _cachedPlayer != null && !_cachedPlayer.IsDowned)
            {
                targetTransform = _cachedPlayer.transform;
            }

            bool hasLivingPlayer = targetTransform != null;
            Vector3 toPlayer = hasLivingPlayer ? (targetTransform.position - transform.position) : Vector3.zero;
            toPlayer.y = 0f;
            float distToPlayer = hasLivingPlayer ? toPlayer.magnitude : float.MaxValue;

            Vector3 toHome = _homePosition - transform.position;
            toHome.y = 0f;
            float distFromHome = toHome.magnitude;

            bool isNight = IsNocturnalActive();
            float nightSpeedMult = isNight ? NocturnalSpeedMultiplier : 1.0f;
            float speedScale = ((_stats.IsBoss && BossPhase >= 2) ? 1.20f : 1.0f) * nightSpeedMult;

            switch (AiState)
            {
                case EnemyAiState.Idle:
                    if (hasLivingPlayer && distToPlayer <= _stats.AggroRange)
                    {
                        AiState = EnemyAiState.Chase;
                        NotifyBossBar(true);
                        RefreshHpBarVisual();
                        break;
                    }

                    _patrolWaitTimer -= dt;
                    if (_patrolWaitTimer <= 0f)
                    {
                        float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                        float radius = 1.2f + (float)_rng.NextDouble() * 1.8f;
                        _patrolTarget = _homePosition + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                        AiState = EnemyAiState.Patrol;
                    }
                    break;

                case EnemyAiState.Patrol:
                    if (hasLivingPlayer && distToPlayer <= _stats.AggroRange)
                    {
                        AiState = EnemyAiState.Chase;
                        NotifyBossBar(true);
                        RefreshHpBarVisual();
                        break;
                    }

                    MoveToward(_patrolTarget, _stats.MoveSpeed * 0.55f * nightSpeedMult, dt);
                    Vector3 toPatrol = _patrolTarget - transform.position;
                    toPatrol.y = 0f;
                    if (toPatrol.sqrMagnitude < 0.09f)
                    {
                        AiState = EnemyAiState.Idle;
                        _patrolWaitTimer = 1.8f + (float)_rng.NextDouble() * 1.4f;
                    }
                    break;

                case EnemyAiState.Chase:
                    if (!hasLivingPlayer || distFromHome > _stats.LeashRange)
                    {
                        _patrolTarget = _homePosition;
                        AiState = EnemyAiState.Patrol;
                        NotifyBossBar(false);
                        RefreshHpBarVisual();
                        break;
                    }

                    if (distToPlayer <= _stats.AttackRange)
                    {
                        _attackAimDir = distToPlayer > 0.01f ? toPlayer / distToPlayer : Vector3.back;
                        AiState = EnemyAiState.Telegraph;
                        _stateTimer = _stats.TelegraphDuration / speedScale;
                        _attackHitDelivered = false;
                        SetTelegraphVisible(true);
                        break;
                    }

                    MoveToward(targetTransform.position, _stats.MoveSpeed * speedScale, dt);
                    break;

                case EnemyAiState.Telegraph:
                    _stateTimer -= dt;
                    if (_telegraphRenderer != null)
                    {
                        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 18f);
                        _telegraphRenderer.color = new Color(1f, 0.35f, 0.25f, pulse);
                    }

                    if (_stateTimer <= 0f)
                    {
                        SetTelegraphVisible(false);
                        AiState = EnemyAiState.Attack;
                        _stateTimer = _stats.AttackDuration;
                        _attackHitDelivered = false;
                    }
                    break;

                case EnemyAiState.Attack:
                    if (!_attackHitDelivered)
                    {
                        _attackHitDelivered = true;
                        DeliverEnemyAttack(hasLivingPlayer, distToPlayer);
                    }

                    if (archetype == EnemyArchetype.ShoreCrab)
                    {
                        transform.position += _attackAimDir * (_stats.MoveSpeed * 2.0f * dt);
                    }

                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        AiState = EnemyAiState.Recovery;
                        _stateTimer = _stats.RecoveryDuration / speedScale;
                    }
                    break;

                case EnemyAiState.Recovery:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        AiState = hasLivingPlayer && distFromHome <= _stats.LeashRange
                            ? EnemyAiState.Chase
                            : EnemyAiState.Patrol;
                    }
                    break;

                case EnemyAiState.Stagger:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        AiState = hasLivingPlayer ? EnemyAiState.Chase : EnemyAiState.Idle;
                    }
                    break;
            }
        }

        private void DeliverEnemyAttack(bool hasLivingPlayer, float distToPlayer)
        {
            TriggerAttackSquash();

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                if (_stats.IsBoss)
                {
                    vfx.PlayVfx(CombatVfxKind.BossShockwave, transform.position, 0f, 0.48f);
                    vfx.PlayVfx(CombatVfxKind.TidalNova, transform.position, 0f, 0.42f);
                }
                else if (_stats.ProjectileSpeed > 0.1f)
                {
                    float angle = Mathf.Atan2(_attackAimDir.z, _attackAimDir.x) * Mathf.Rad2Deg;
                    vfx.PlayVfx(CombatVfxKind.ArcaneOrb, transform.position + Vector3.up * 0.7f, angle, 0.45f, 1.0f,
                        new Color(0.75f, 0.45f, 1f, 1f), false, _attackAimDir * _stats.ProjectileSpeed);
                }
                else
                {
                    vfx.PlayVfx(CombatVfxKind.SlashArc, transform.position + _attackAimDir * 0.9f + Vector3.up * 0.5f, 0f, 0.22f);
                }
            }

            if (_cachedPlayer == null || _cachedPlayer.IsDowned)
            {
                return;
            }

            Vector3 toLocal = _cachedPlayer.transform.position - transform.position;
            toLocal.y = 0f;
            float hitRadius = _stats.IsBoss && BossPhase >= 2 ? _stats.AttackRange + 0.9f : _stats.AttackRange + 0.55f;
            if (toLocal.magnitude <= hitRadius)
            {
                Vector3 kbDir = toLocal.sqrMagnitude > 0.001f ? toLocal.normalized : _attackAimDir;
                Vector3 kb = kbDir * (_stats.IsBoss ? 4.5f : 2.5f);
                _cachedPlayer.ReceiveEnemyDamage(_stats.AttackDamage, kb);
            }
        }

        private void DeliverProxyAttackToLocalPlayer()
        {
            CachePlayerReferences();

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                if (_stats.IsBoss)
                {
                    vfx.PlayVfx(CombatVfxKind.BossShockwave, transform.position, 0f, 0.48f);
                    vfx.PlayVfx(CombatVfxKind.TidalNova, transform.position, 0f, 0.42f);
                }
                else
                {
                    vfx.PlayVfx(CombatVfxKind.SlashArc, transform.position + Vector3.up * 0.5f, 0f, 0.22f);
                }
            }

            if (_cachedPlayer == null || _cachedPlayer.IsDowned)
            {
                return;
            }

            Vector3 toLocal = _cachedPlayer.transform.position - transform.position;
            toLocal.y = 0f;
            float hitRadius = _stats.IsBoss && BossPhase >= 2 ? _stats.AttackRange + 0.9f : _stats.AttackRange + 0.55f;
            if (toLocal.magnitude <= hitRadius)
            {
                Vector3 kbDir = toLocal.sqrMagnitude > 0.001f ? toLocal.normalized : Vector3.back;
                Vector3 kb = kbDir * (_stats.IsBoss ? 4.5f : 2.5f);
                _cachedPlayer.ReceiveEnemyDamage(_stats.AttackDamage, kb);
            }
        }

        private void EnterDeadState()
        {
            AiState = EnemyAiState.Dead;
            _stateTimer = _stats.RespawnSeconds;
            SetTelegraphVisible(false);
            BeginDeathCollapseAnimation();

            RefreshHpBarVisual();
            NotifyBossBar(false);

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                vfx.PlayVfx(CombatVfxKind.CritStarburst, transform.position + Vector3.up * 0.6f, 0f, 0.45f);
                vfx.PlayVfx(CombatVfxKind.DeathSoulWisp, transform.position + Vector3.up * 0.55f, 0f, 0.75f);
                vfx.PlayVfx(CombatVfxKind.DustPuff, transform.position + Vector3.up * 0.1f, 0f, 0.35f);
            }

            if (!_hasGrantedCurrentDeathReward)
            {
                _hasGrantedCurrentDeathReward = true;
                GrantDeathRewards();
            }
            OnEnemyDefeated?.Invoke(this);
        }

        private void GrantDeathRewards()
        {
            CachePlayerReferences();

            if (_stats.IsBoss && BossLootGrantGate != null && !BossLootGrantGate(this))
            {
                return;
            }

            if (_cachedVitals != null && _stats.XpReward > 0)
            {
                _cachedVitals.Model.AddExperience(_stats.XpReward);
            }

            if (_cachedInventory != null && _stats.GoldRewardMax > 0)
            {
                int gold = _stats.GoldRewardMin == _stats.GoldRewardMax
                    ? _stats.GoldRewardMin
                    : _rng.Next(_stats.GoldRewardMin, _stats.GoldRewardMax + 1);
                if (gold > 0)
                {
                    _cachedInventory.Model.AddGold(gold);
                }
            }

            switch (archetype)
            {
                case EnemyArchetype.ShoreCrab:
                    GrantLootItem("sea_shell", 1);
                    break;
                case EnemyArchetype.SporeCreature:
                    GrantLootItem("forest_herb", 1);
                    break;
                case EnemyArchetype.ArmoredGuardian:
                    GrantLootItem("blue_crystal", 1);
                    break;
                case EnemyArchetype.ReefWardenBoss:
                    GrantLootItem("tidal_pearl", 2);
                    GrantLootItem("blue_crystal", 3);
                    OnBossDefeatedGlobal?.Invoke(this);
                    break;
            }

            if (!_stats.IsBoss && IsNocturnalActive() &&
                (archetype == EnemyArchetype.SporeCreature || archetype == EnemyArchetype.ArmoredGuardian))
            {
                GrantLootItem(ItemIds.Moonshard, 1);
            }
        }

        private void GrantLootItem(string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return;
            }

            if (_cachedInventory != null)
            {
                int maxStack = 99;
                if (_cachedInventory.Catalog != null && _cachedInventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
                {
                    maxStack = spec.MaxStack;
                }

                _cachedInventory.Model.TryAddItem(itemId, quantity, maxStack);
            }

            OnLootDropped?.Invoke(this, itemId, quantity);
        }

        private void MoveToward(Vector3 target, float speed, float dt)
        {
            Vector3 delta = target - transform.position;
            delta.y = 0f;
            float mag = delta.magnitude;
            if (mag < 0.01f)
            {
                return;
            }

            Vector3 step = (delta / mag) * Mathf.Min(mag, speed * dt);
            transform.position += step;

            if (_bodyRenderer != null && Mathf.Abs(delta.x) > 0.05f)
            {
                FlipBodyRenderer(delta.x < 0f);
            }
        }

        private void FlipBodyRenderer(bool faceLeft)
        {
            _facingLeft = faceLeft;
            ApplyBodyTransformScale();
        }

        private void ApplyBodyTransformScale()
        {
            if (_bodyRenderer == null)
            {
                return;
            }

            // Aetherlands/TravelerSprite ignores SpriteRenderer.flipX; mirror via localScale.x instead.
            _bodyRenderer.flipX = false;
            float signX = _facingLeft ? -1f : 1f;
            _bodyRenderer.transform.localScale = new Vector3(
                signX * _squashX,
                TravelerView.UprightPitchScaleCompensation * _squashY,
                1f);
        }

        private void TriggerAttackSquash()
        {
            _squashX = 1.24f;
            _squashY = 0.82f;
            ApplyBodyTransformScale();
        }

        private void TriggerHurtRecoil()
        {
            _squashX = 0.82f;
            _squashY = 1.22f;
            ApplyBodyTransformScale();
        }

        private void BeginDeathCollapseAnimation()
        {
            _deathAnimTimer = 0f;
            _deathCollapseFinished = false;
            _currentAnimState = EnemyAnimState.Death;
            _lastAppliedFrame = -1;
            _squashX = 1.12f;
            _squashY = 0.88f;

            if (_bodyRenderer != null)
            {
                _bodyRenderer.enabled = true;
                ApplyBodyTransformScale();
                if (_enemySpriteArt != null)
                {
                    _bodyRenderer.sprite = _enemySpriteArt.GetFrame(archetype, EnemyAnimState.Death, 0);
                    _lastAppliedFrame = 0;
                }
            }
        }

        private EnemyAnimState ResolveTargetAnimState()
        {
            if (AiState == EnemyAiState.Dead)
            {
                return EnemyAnimState.Death;
            }

            if (AiState == EnemyAiState.Stagger)
            {
                return EnemyAnimState.Hurt;
            }

            if (AiState == EnemyAiState.Attack)
            {
                return EnemyAnimState.Attack;
            }

            if (AiState == EnemyAiState.Telegraph)
            {
                return EnemyAnimState.Windup;
            }

            if (_hitFlashTimer > 0f)
            {
                return EnemyAnimState.Hurt;
            }

            if (AiState == EnemyAiState.Chase)
            {
                return EnemyAnimState.Run;
            }

            if (AiState == EnemyAiState.Patrol)
            {
                return _movedThisFrame ? EnemyAnimState.Run : EnemyAnimState.Idle;
            }

            return EnemyAnimState.Idle;
        }

        private void UpdateEnemyAnimation(float dt)
        {
            if (_bodyRenderer == null || _enemySpriteArt == null)
            {
                return;
            }

            if (AiState != _lastVisualAiState)
            {
                if (AiState == EnemyAiState.Stagger)
                {
                    TriggerHurtRecoil();
                }

                _lastVisualAiState = AiState;
            }

            EnemyAnimState targetState = ResolveTargetAnimState();
            if (targetState != _currentAnimState)
            {
                _currentAnimState = targetState;
                _animTimer = 0f;
                _lastAppliedFrame = -1;
            }

            if (_currentAnimState == EnemyAnimState.Death)
            {
                _deathAnimTimer += dt;
                int deathCount = _enemySpriteArt.GetFrameCount(EnemyAnimState.Death);
                float t = Mathf.Clamp01(_deathAnimTimer / DeathCollapseDuration);
                int deathFrame = Mathf.Min(deathCount - 1, Mathf.FloorToInt(t * deathCount));

                if (deathFrame != _lastAppliedFrame)
                {
                    _lastAppliedFrame = deathFrame;
                    _bodyRenderer.sprite = _enemySpriteArt.GetFrame(archetype, EnemyAnimState.Death, deathFrame);
                }

                if (!_deathCollapseFinished && _deathAnimTimer >= DeathHideDelay)
                {
                    _deathCollapseFinished = true;
                    _bodyRenderer.enabled = false;
                }

                return;
            }

            if (!_bodyRenderer.enabled)
            {
                _bodyRenderer.enabled = true;
            }

            float fps = _currentAnimState switch
            {
                EnemyAnimState.Idle => 2.4f,
                EnemyAnimState.Run => (_stats.IsBoss && BossPhase >= 2) ? 9.0f : 7.5f,
                EnemyAnimState.Windup => 8.0f,
                EnemyAnimState.Attack => 9.0f,
                _ => 6.0f
            };

            _animTimer += dt * fps;
            int count = _enemySpriteArt.GetFrameCount(_currentAnimState);
            int frameIdx = count > 1 ? (Mathf.FloorToInt(_animTimer) % count) : 0;

            if (frameIdx != _lastAppliedFrame)
            {
                _lastAppliedFrame = frameIdx;
                _bodyRenderer.sprite = _enemySpriteArt.GetFrame(archetype, _currentAnimState, frameIdx);
            }

            // Footstep DustPuff VFX while running
            if (_currentAnimState == EnemyAnimState.Run)
            {
                _footstepTimer -= dt;
                if (_footstepTimer <= 0f)
                {
                    _footstepTimer = _stats.IsBoss ? 0.28f : 0.36f;
                    CombatVfxPool vfx = CombatVfxPool.Active;
                    if (vfx != null)
                    {
                        float dustScale = _stats.IsBoss ? 1.15f : 0.72f;
                        vfx.PlayVfx(
                            CombatVfxKind.DustPuff,
                            transform.position + new Vector3(0f, 0.08f, 0f),
                            0f,
                            0.28f,
                            dustScale,
                            Color.white,
                            false);
                    }
                }
            }
            else
            {
                _footstepTimer = Mathf.Min(_footstepTimer, 0.08f);
            }
        }

        private void UpdateSecondaryMotion(float dt)
        {
            if (_bodyRenderer == null)
            {
                return;
            }

            float targetX = 1f;
            float targetY = 1f;
            if (!IsDead && AiState == EnemyAiState.Telegraph)
            {
                targetX = 1.08f;
                targetY = 0.91f;
            }

            float blend = 1f - Mathf.Exp(-14f * dt);
            _squashX = Mathf.Lerp(_squashX, targetX, blend);
            _squashY = Mathf.Lerp(_squashY, targetY, blend);

            if (Mathf.Abs(_squashX - targetX) < 0.002f)
            {
                _squashX = targetX;
            }

            if (Mathf.Abs(_squashY - targetY) < 0.002f)
            {
                _squashY = targetY;
            }

            ApplyBodyTransformScale();
        }

        private void BuildVisuals()
        {
            CombatVfxPixelArt art = ResolvePixelArt();
            _enemySpriteArt = AcquireSharedEnemySpriteArt();

            GameObject bodyGo = new GameObject("BodySprite");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = Vector3.zero;
            bodyGo.transform.localRotation = Quaternion.Euler(0f, TravelerView.CameraYawDegrees, 0f);
            bodyGo.transform.localScale = new Vector3(1f, TravelerView.UprightPitchScaleCompensation, 1f);

            _bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = _enemySpriteArt.GetFrame(archetype, EnemyAnimState.Idle, 0);
            _lastAppliedFrame = 0;
            Material mat = AcquireSharedEnemyMaterial();
            if (mat != null)
            {
                _bodyRenderer.sharedMaterial = mat;
            }

            _wasNocturnalVisual = IsNocturnalActive();
            if (_wasNocturnalVisual)
            {
                ApplySpriteTint(GetBaseTintColor());
            }

            // Ground telegraph ring
            GameObject teleGo = new GameObject("TelegraphRing");
            teleGo.transform.SetParent(transform, false);
            teleGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            teleGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float teleScale = Mathf.Max(1.4f, _stats.AttackRange * 0.9f);
            teleGo.transform.localScale = new Vector3(teleScale, teleScale, 1f);

            _telegraphRenderer = teleGo.AddComponent<SpriteRenderer>();
            _telegraphRenderer.sprite = art.GetVfxSprite(CombatVfxKind.TelegraphRing);
            _telegraphRenderer.sortingOrder = 8;
            _telegraphRenderer.enabled = false;

            // Overhead HP bar (non-boss or always useful above enemy)
            GameObject barRoot = new GameObject("HpBar");
            barRoot.transform.SetParent(transform, false);
            float barY = archetype switch
            {
                EnemyArchetype.ReefWardenBoss => 2.55f,
                EnemyArchetype.ArmoredGuardian => 1.95f,
                EnemyArchetype.SporeCreature => 1.65f,
                _ => 1.35f
            };
            barRoot.transform.localPosition = new Vector3(0f, barY, 0f);
            barRoot.transform.localRotation = Quaternion.Euler(TravelerView.CameraPitchDegrees, TravelerView.CameraYawDegrees, 0f);
            _hpBarRoot = barRoot.transform;

            Sprite whitePx = art.GetWhitePixelSprite();
            float barWidth = _stats.IsBoss ? 1.8f : 1.0f;

            GameObject bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(_hpBarRoot, false);
            bgGo.transform.localScale = new Vector3(barWidth + 0.08f, 0.16f, 1f);
            _hpBarBg = bgGo.AddComponent<SpriteRenderer>();
            _hpBarBg.sprite = whitePx;
            _hpBarBg.color = HpBarBgColor;
            _hpBarBg.sortingOrder = 30;

            GameObject fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_hpBarRoot, false);
            fillGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fillGo.transform.localScale = new Vector3(barWidth, 0.10f, 1f);
            _hpBarFill = fillGo.AddComponent<SpriteRenderer>();
            _hpBarFill.sprite = whitePx;
            _hpBarFill.color = HpBarFillColor;
            _hpBarFill.sortingOrder = 31;
        }

        private void RefreshHpBarVisual()
        {
            if (_hpBarRoot == null || _hpBarFill == null)
            {
                return;
            }

            bool show = !IsDead && (CurrentHp < MaxHp || AiState == EnemyAiState.Chase || AiState == EnemyAiState.Telegraph || AiState == EnemyAiState.Attack);
            _hpBarRoot.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            float ratio = MaxHp > 0 ? Mathf.Clamp01((float)CurrentHp / MaxHp) : 0f;
            float fullWidth = _stats.IsBoss ? 1.8f : 1.0f;
            float currentWidth = fullWidth * ratio;
            _hpBarFill.transform.localScale = new Vector3(currentWidth, 0.10f, 1f);
            _hpBarFill.transform.localPosition = new Vector3((currentWidth - fullWidth) * 0.5f, 0f, -0.01f);
        }

        private void NotifyBossBar(bool visible)
        {
            if (!_stats.IsBoss)
            {
                return;
            }

            _bossBarVisible = visible && !IsDead;
            OnBossStatusChanged?.Invoke(_bossBarVisible, _stats.DisplayName, CurrentHp, MaxHp, BossPhase);
        }

        private void SetTelegraphVisible(bool visible)
        {
            if (_telegraphRenderer != null)
            {
                _telegraphRenderer.enabled = visible;
            }
        }

        private void ApplySpriteTint(Color color)
        {
            if (_bodyRenderer == null || _mpb == null)
            {
                return;
            }

            _bodyRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorPropId, color);
            _bodyRenderer.SetPropertyBlock(_mpb);
        }

        private CombatVfxPixelArt ResolvePixelArt()
        {
            if (CombatVfxPool.Active != null)
            {
                return CombatVfxPool.Active.PixelArt;
            }

            if (_ownedPixelArt == null)
            {
                _ownedPixelArt = new CombatVfxPixelArt();
            }

            return _ownedPixelArt;
        }

        private void CachePlayerReferences()
        {
            if (_cachedPlayer == null || !_cachedPlayer.isActiveAndEnabled)
            {
                _cachedPlayer = PlayerCombatController.LocalInstance;
                if (_cachedPlayer == null || !_cachedPlayer.isActiveAndEnabled)
                {
                    _cachedPlayer = FindFirstObjectByType<PlayerCombatController>();
                }
            }

            if (_cachedVitals == null)
            {
                _cachedVitals = FindFirstObjectByType<PlayerVitals>();
            }

            if (_cachedInventory == null)
            {
                _cachedInventory = FindFirstObjectByType<PlayerInventory>();
            }
        }

        private Material AcquireSharedEnemyMaterial()
        {
            if (s_sharedEnemyMaterial == null)
            {
                Shader shader = Shader.Find(TravelerView.TravelerShaderName);
                if (shader == null)
                {
                    return null;
                }

                s_sharedEnemyMaterial = new Material(shader)
                {
                    name = "Aetherlands_EnemySprite_Shared",
                    hideFlags = HideFlags.DontSave
                };
                s_sharedMaterialRefCount = 0;
            }

            if (!_hasSharedMaterialRef)
            {
                s_sharedMaterialRefCount++;
                _hasSharedMaterialRef = true;
            }

            return s_sharedEnemyMaterial;
        }

        private void ReleaseSharedEnemyMaterial()
        {
            if (!_hasSharedMaterialRef)
            {
                return;
            }

            _hasSharedMaterialRef = false;
            s_sharedMaterialRefCount = Mathf.Max(0, s_sharedMaterialRefCount - 1);

            if (s_sharedMaterialRefCount == 0 && s_sharedEnemyMaterial != null)
            {
                if (Application.isPlaying) Destroy(s_sharedEnemyMaterial);
                else DestroyImmediate(s_sharedEnemyMaterial);
                s_sharedEnemyMaterial = null;
            }
        }

        private EnemySpriteArt AcquireSharedEnemySpriteArt()
        {
            if (s_sharedEnemySpriteArt == null || s_sharedEnemySpriteArt.IsDisposed)
            {
                s_sharedEnemySpriteArt = new EnemySpriteArt();
                s_sharedSpriteArtRefCount = 0;
            }

            if (!_hasSharedSpriteArtRef)
            {
                s_sharedSpriteArtRefCount++;
                _hasSharedSpriteArtRef = true;
            }

            return s_sharedEnemySpriteArt;
        }

        private void ReleaseSharedEnemySpriteArt()
        {
            if (!_hasSharedSpriteArtRef)
            {
                return;
            }

            _hasSharedSpriteArtRef = false;
            _enemySpriteArt = null;
            s_sharedSpriteArtRefCount = Mathf.Max(0, s_sharedSpriteArtRefCount - 1);

            if (s_sharedSpriteArtRefCount == 0 && s_sharedEnemySpriteArt != null)
            {
                s_sharedEnemySpriteArt.Dispose();
                s_sharedEnemySpriteArt = null;
            }
        }
    }
}
