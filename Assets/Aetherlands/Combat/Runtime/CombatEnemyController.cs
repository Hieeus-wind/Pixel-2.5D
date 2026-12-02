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

        private const float HitFlashDuration = 0.10f;
        private const float PhaseShiftInvulnDuration = 1.50f;
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly Color HitFlashColor = new Color(3.5f, 3.5f, 3.5f, 1f);
        private static readonly Color EnragedTint = new Color(1.18f, 0.86f, 0.92f, 1f);
        private static readonly Color HpBarBgColor = new Color(0.10f, 0.11f, 0.17f, 0.92f);
        private static readonly Color HpBarFillColor = new Color(0.86f, 0.28f, 0.28f, 1f);

        private static Material s_sharedEnemyMaterial;
        private static int s_sharedMaterialRefCount;

        [SerializeField] private EnemyArchetype archetype = EnemyArchetype.ShoreCrab;
        [SerializeField] private CombatCatalog catalog;

        private readonly RecentHitLedger _hitLedger = new RecentHitLedger();
        private readonly System.Random _rng = new System.Random();

        private CombatCatalog _runtimeFallbackCatalog;
        private CombatVfxPixelArt _ownedPixelArt;
        private EnemyStats _stats;
        private bool _initialized;
        private bool _hasSharedMaterialRef;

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

        private float _stateTimer;
        private float _hitFlashTimer;
        private float _phaseInvulnTimer;
        private float _patrolWaitTimer;
        private int _staggerAccumulated;
        private bool _attackHitDelivered;
        private bool _bossBarVisible;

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
            _hitFlashTimer = HitFlashDuration;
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
                if (vfx != null)
                {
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
            UpdateKnockback(dt);

            if (AiState == EnemyAiState.Dead)
            {
                UpdateDeadState(dt);
                return;
            }

            CachePlayerReferences();
            UpdateAiStateMachine(dt);
        }

        private void UpdateHitFlashAndInvuln(float dt)
        {
            if (_phaseInvulnTimer > 0f)
            {
                _phaseInvulnTimer = Mathf.Max(0f, _phaseInvulnTimer - dt);
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= dt;
                if (_hitFlashTimer <= 0f)
                {
                    ApplySpriteTint(_stats.IsBoss && BossPhase >= 2 ? EnragedTint : Color.white);
                }
            }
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

        private void RespawnEnemy()
        {
            transform.position = _homePosition;
            CurrentHp = MaxHp;
            BossPhase = 1;
            _staggerAccumulated = 0;
            _hitLedger.Clear();
            AiState = EnemyAiState.Idle;
            _patrolWaitTimer = 1.5f;

            if (_bodyRenderer != null)
            {
                _bodyRenderer.enabled = true;
                ApplySpriteTint(Color.white);
            }

            SetTelegraphVisible(false);
            RefreshHpBarVisual();
        }

        private void UpdateAiStateMachine(float dt)
        {
            bool hasLivingPlayer = _cachedPlayer != null && !_cachedPlayer.IsDowned;
            Vector3 toPlayer = hasLivingPlayer ? (_cachedPlayer.transform.position - transform.position) : Vector3.zero;
            toPlayer.y = 0f;
            float distToPlayer = hasLivingPlayer ? toPlayer.magnitude : float.MaxValue;

            Vector3 toHome = _homePosition - transform.position;
            toHome.y = 0f;
            float distFromHome = toHome.magnitude;

            float speedScale = (_stats.IsBoss && BossPhase >= 2) ? 1.20f : 1.0f;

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

                    MoveToward(_patrolTarget, _stats.MoveSpeed * 0.55f, dt);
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

                    MoveToward(_cachedPlayer.transform.position, _stats.MoveSpeed * speedScale, dt);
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
            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                if (_stats.IsBoss)
                {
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

            if (!hasLivingPlayer || _cachedPlayer == null)
            {
                return;
            }

            float hitRadius = _stats.IsBoss && BossPhase >= 2 ? _stats.AttackRange + 0.9f : _stats.AttackRange + 0.55f;
            if (distToPlayer <= hitRadius)
            {
                Vector3 kb = _attackAimDir * (_stats.IsBoss ? 4.5f : 2.5f);
                _cachedPlayer.ReceiveEnemyDamage(_stats.AttackDamage, kb);
            }
        }

        private void EnterDeadState()
        {
            AiState = EnemyAiState.Dead;
            _stateTimer = _stats.RespawnSeconds;
            SetTelegraphVisible(false);

            if (_bodyRenderer != null)
            {
                _bodyRenderer.enabled = false;
            }

            RefreshHpBarVisual();
            NotifyBossBar(false);

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx != null)
            {
                vfx.PlayVfx(CombatVfxKind.CritStarburst, transform.position + Vector3.up * 0.6f, 0f, 0.45f);
            }

            GrantDeathRewards();
        }

        private void GrantDeathRewards()
        {
            CachePlayerReferences();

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
                _bodyRenderer.flipX = delta.x < 0f;
            }
        }

        private void BuildVisuals()
        {
            CombatVfxPixelArt art = ResolvePixelArt();

            GameObject bodyGo = new GameObject("BodySprite");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = Vector3.zero;
            bodyGo.transform.localRotation = Quaternion.Euler(0f, TravelerView.CameraYawDegrees, 0f);
            bodyGo.transform.localScale = new Vector3(1f, TravelerView.UprightPitchScaleCompensation, 1f);

            _bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = art.GetEnemySprite(archetype);
            Material mat = AcquireSharedEnemyMaterial();
            if (mat != null)
            {
                _bodyRenderer.sharedMaterial = mat;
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
            if (_cachedPlayer == null)
            {
                _cachedPlayer = PlayerCombatController.LocalInstance;
                if (_cachedPlayer == null)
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
    }
}
