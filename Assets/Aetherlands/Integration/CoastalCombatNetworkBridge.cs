using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Aetherlands.Combat;
using Aetherlands.Networking;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherlands.Integration
{
    /// <summary>
    /// Shared Mode multiplayer combat bridge attached to NetworkedTraveler.
    /// Runs ONLY on the local player's NetworkedTraveler (Object.HasStateAuthority):
    /// - Keeps PlayerCombatController active and bound to the local NetworkedTraveler so joining
    ///   a Shared Mode room never disables attacks, specials, dodge roll, or enemy targeting.
    /// - Master Client pushes live CombatEnemyController states into CoastalWorldRecord.EnemyStates
    ///   and processes deduplicated peer combat hits from CoastalWorldRecord.OnPeerCombatHitRequested.
    /// - Non-Master peers apply CoastalWorldRecord.EnemyStates snapshots cleanly and route hits via
    ///   NetworkedTraveler.SubmitCombatHit(...).
    /// - Syncs local IsDowned state, allows pressing [E] within 2.5m of a downed ally to submit
    ///   NetworkedTraveler.SubmitAllyRevive(...), and revives the local peer via CompleteCoopRevive().
    /// - Records idempotent Boss encounter grants in CoastalWorldRecord.EncounterGrants on Master.
    /// </summary>
    public sealed class CoastalCombatNetworkBridge : MonoBehaviour
    {
        public const float AllyReviveRadiusMeters = 2.5f;

        public static string ActiveRevivePrompt { get; private set; } = string.Empty;
        public static event Action<string> OnRevivePromptChanged;

        [SerializeField] private NetworkedTraveler networkedTraveler;

        private readonly List<CombatEnemyController> _sortedEnemies = new List<CombatEnemyController>(16);
        private readonly List<NetworkedTraveler> _peerTravelers = new List<NetworkedTraveler>(8);

        private PlayerCombatController _localCombat;
        private PlayerCombatController _soloCombat;
        private CoastalWorldRecord _boundWorldRecord;
        private Func<CombatEnemyController, int, bool, Vector3, int, bool> _cachedHitRouter;
        private Func<Vector3, Transform> _cachedNearestPlayerResolver;
        private Func<CombatEnemyController, bool> _cachedBossLootGrantGate;

        private bool _authorityResolved;
        private bool _isLocalAuthority;
        private bool _downedEventSubscribed;
        private bool _peerDownedEventSubscribed;
        private bool _enemyDefeatedSubscribed;
        private bool _adminActionSubscribed;
        private float _enemySyncTimer;
        private float _peerScanTimer;
        private int _lastEnemyCount = -1;

        private void Awake()
        {
            if (networkedTraveler == null)
            {
                networkedTraveler = GetComponent<NetworkedTraveler>();
            }

            _cachedHitRouter = HandleLocalCombatHit;
            _cachedNearestPlayerResolver = ResolveNearestAlivePlayerTransform;
            _cachedBossLootGrantGate = CanGrantBossLoot;
        }

        private void OnDisable()
        {
            TeardownLocalAuthorityBridge();
        }

        private void OnDestroy()
        {
            TeardownLocalAuthorityBridge();
        }

        private void Update()
        {
            if (networkedTraveler == null || networkedTraveler.Object == null || !networkedTraveler.Object.IsValid)
            {
                return;
            }

            bool hasAuthority = networkedTraveler.Object.HasStateAuthority;
            if (!_authorityResolved || _isLocalAuthority != hasAuthority)
            {
                _authorityResolved = true;
                _isLocalAuthority = hasAuthority;
                if (hasAuthority)
                {
                    SetupLocalAuthorityBridge();
                }
                else
                {
                    TeardownLocalAuthorityBridge();
                }
            }

            if (!_isLocalAuthority)
            {
                return;
            }

            BindWorldRecordIfNeeded();
            EnsureEnemySlotsAssigned();

            _peerScanTimer += Time.deltaTime;
            if (_peerScanTimer >= 0.25f || _peerTravelers.Count == 0)
            {
                _peerScanTimer = 0f;
                RefreshPeerTravelerCache();
            }

            SyncEnemiesWithWorldRecord(Time.deltaTime);
            UpdateAllyReviveInteraction(Time.deltaTime);
        }

        private void SetupLocalAuthorityBridge()
        {
            FindSoloCombatController();

            _localCombat = GetComponent<PlayerCombatController>();
            if (_localCombat == null)
            {
                _localCombat = gameObject.AddComponent<PlayerCombatController>();
            }

            if (_soloCombat != null)
            {
                if (_soloCombat.Catalog != null)
                {
                    _localCombat.SetCatalog(_soloCombat.Catalog);
                }

                _localCombat.GearAtkBonus = _soloCombat.GearAtkBonus;
                _localCombat.GearDefBonus = _soloCombat.GearDefBonus;
            }

            _localCombat.enabled = true;
            _localCombat.EnsureInitialized();

            if (_cachedHitRouter == null)
            {
                _cachedHitRouter = HandleLocalCombatHit;
            _cachedNearestPlayerResolver = ResolveNearestAlivePlayerTransform;
            }

            PlayerCombatController.NetworkHitRouter = _cachedHitRouter;

            if (_cachedNearestPlayerResolver == null)
            {
                _cachedNearestPlayerResolver = ResolveNearestAlivePlayerTransform;
            }

            CombatEnemyController.NearestPlayerResolver = _cachedNearestPlayerResolver;

            if (_cachedBossLootGrantGate == null)
            {
                _cachedBossLootGrantGate = CanGrantBossLoot;
            }

            CombatEnemyController.BossLootGrantGate = _cachedBossLootGrantGate;

            if (!_downedEventSubscribed)
            {
                PlayerCombatController.OnLocalDownedChanged += HandleLocalDownedChanged;
                _downedEventSubscribed = true;
            }

            if (!_peerDownedEventSubscribed)
            {
                NetworkedTraveler.OnPeerDownedChanged += HandlePeerDownedChanged;
                _peerDownedEventSubscribed = true;
            }

            if (!_enemyDefeatedSubscribed)
            {
                CombatEnemyController.OnEnemyDefeated += HandleEnemyDefeated;
                _enemyDefeatedSubscribed = true;
            }

            if (!_adminActionSubscribed)
            {
                CoastalWorldRecord.OnAdminWorldAction += HandleAdminWorldAction;
                _adminActionSubscribed = true;
            }

            networkedTraveler.SetDowned(_localCombat.IsDowned);
            BindWorldRecordIfNeeded();
            EnsureEnemySlotsAssigned();
        }

        private void TeardownLocalAuthorityBridge()
        {
            if (_soloCombat != null && _localCombat != null)
            {
                _soloCombat.GearAtkBonus = _localCombat.GearAtkBonus;
                _soloCombat.GearDefBonus = _localCombat.GearDefBonus;
            }

            if (PlayerCombatController.NetworkHitRouter == _cachedHitRouter)
            {
                PlayerCombatController.NetworkHitRouter = null;
            }

            if (CombatEnemyController.NearestPlayerResolver == _cachedNearestPlayerResolver)
            {
                CombatEnemyController.NearestPlayerResolver = null;
            }

            if (CombatEnemyController.BossLootGrantGate == _cachedBossLootGrantGate)
            {
                CombatEnemyController.BossLootGrantGate = null;
            }

            if (_downedEventSubscribed)
            {
                PlayerCombatController.OnLocalDownedChanged -= HandleLocalDownedChanged;
                _downedEventSubscribed = false;
            }

            if (_peerDownedEventSubscribed)
            {
                NetworkedTraveler.OnPeerDownedChanged -= HandlePeerDownedChanged;
                _peerDownedEventSubscribed = false;
            }

            if (_enemyDefeatedSubscribed)
            {
                CombatEnemyController.OnEnemyDefeated -= HandleEnemyDefeated;
                _enemyDefeatedSubscribed = false;
            }

            if (_adminActionSubscribed)
            {
                CoastalWorldRecord.OnAdminWorldAction -= HandleAdminWorldAction;
                _adminActionSubscribed = false;
            }

            UnbindWorldRecord();

            for (int i = 0; i < CombatEnemyController.ActiveEnemies.Count; i++)
            {
                CombatEnemyController enemy = CombatEnemyController.ActiveEnemies[i];
                if (enemy != null)
                {
                    enemy.IsNetworkProxy = false;
                }
            }

            SetRevivePrompt(string.Empty);
        }

        private void FindSoloCombatController()
        {
            if (_soloCombat != null)
            {
                return;
            }

            PlayerCombatController[] all = FindObjectsByType<PlayerCombatController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                PlayerCombatController candidate = all[i];
                if (candidate != null && candidate.GetComponent<NetworkObject>() == null)
                {
                    _soloCombat = candidate;
                    break;
                }
            }
        }

        private void BindWorldRecordIfNeeded()
        {
            CoastalWorldRecord active = FindWorldRecordForLocalRunner();
            if (active == _boundWorldRecord)
            {
                return;
            }

            UnbindWorldRecord();
            _boundWorldRecord = active;
            if (_boundWorldRecord != null)
            {
                _boundWorldRecord.OnPeerCombatHitRequested += HandlePeerCombatHitRequested;
                _boundWorldRecord.OnPlayerRevived += HandlePlayerRevived;
            }
        }

        private void UnbindWorldRecord()
        {
            if (_boundWorldRecord != null)
            {
                _boundWorldRecord.OnPeerCombatHitRequested -= HandlePeerCombatHitRequested;
                _boundWorldRecord.OnPlayerRevived -= HandlePlayerRevived;
                _boundWorldRecord = null;
            }
        }

        private CoastalWorldRecord FindWorldRecordForLocalRunner()
        {
            CoastalWorldRecord active = CoastalWorldRecord.Active;
            if (active != null
                && active.Object != null
                && active.Object.IsValid
                && (networkedTraveler == null || active.Runner == networkedTraveler.Runner))
            {
                return active;
            }

            return null;
        }

        private void EnsureEnemySlotsAssigned()
        {
            int count = CombatEnemyController.ActiveEnemies.Count;
            if (count == _lastEnemyCount && count == _sortedEnemies.Count)
            {
                return;
            }

            _lastEnemyCount = count;
            _sortedEnemies.Clear();
            for (int i = 0; i < count; i++)
            {
                CombatEnemyController enemy = CombatEnemyController.ActiveEnemies[i];
                if (enemy != null)
                {
                    _sortedEnemies.Add(enemy);
                }
            }

            // Deterministic ordering so Master and all peers agree on NetworkSlotIndex (0..7)
            _sortedEnemies.Sort((a, b) =>
            {
                int cmp = ((int)a.Archetype).CompareTo((int)b.Archetype);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.gameObject.name, b.gameObject.name);
            });

            for (int i = 0; i < _sortedEnemies.Count; i++)
            {
                _sortedEnemies[i].NetworkSlotIndex = i < CoastalWorldRecord.EnemySlotCapacity ? i : -1;
            }
        }

        private void SyncEnemiesWithWorldRecord(float dt)
        {
            if (_boundWorldRecord == null || _boundWorldRecord.Object == null || !_boundWorldRecord.Object.IsValid)
            {
                for (int i = 0; i < _sortedEnemies.Count; i++)
                {
                    if (_sortedEnemies[i] != null)
                    {
                        _sortedEnemies[i].IsNetworkProxy = false;
                    }
                }
                return;
            }

            bool isMaster = _boundWorldRecord.Object.HasStateAuthority;
            if (isMaster)
            {
                _enemySyncTimer += dt;
                bool shouldPush = _enemySyncTimer >= 0.05f;
                if (shouldPush)
                {
                    _enemySyncTimer = 0f;
                }

                for (int i = 0; i < _sortedEnemies.Count; i++)
                {
                    CombatEnemyController enemy = _sortedEnemies[i];
                    if (enemy == null)
                    {
                        continue;
                    }

                    enemy.IsNetworkProxy = false;

                    if (shouldPush && enemy.NetworkSlotIndex >= 0 && enemy.NetworkSlotIndex < CoastalWorldRecord.EnemySlotCapacity)
                    {
                        Vector3 pos = enemy.transform.position;
                        _boundWorldRecord.SetEnemyState(enemy.NetworkSlotIndex, new EnemyNetRecord
                        {
                            Active = 1,
                            Hp = (short)Mathf.Clamp(enemy.CurrentHp, 0, short.MaxValue),
                            MaxHp = (short)Mathf.Clamp(enemy.MaxHp, 1, short.MaxValue),
                            Phase = (byte)Mathf.Clamp(enemy.BossPhase, 1, 255),
                            AiState = (byte)enemy.AiState,
                            PosX = pos.x,
                            PosZ = pos.z,
                            LastAttackSeq = enemy.LastAttackSeq
                        });
                    }
                }
            }
            else
            {
                for (int i = 0; i < _sortedEnemies.Count; i++)
                {
                    CombatEnemyController enemy = _sortedEnemies[i];
                    if (enemy == null)
                    {
                        continue;
                    }

                    enemy.IsNetworkProxy = true;

                    if (enemy.NetworkSlotIndex >= 0
                        && _boundWorldRecord.TryGetEnemyState(enemy.NetworkSlotIndex, out EnemyNetRecord rec))
                    {
                        bool isDead = rec.Hp <= 0 || rec.AiState == (byte)EnemyAiState.Dead;
                        enemy.ApplyNetworkSnapshot(
                            rec.Hp,
                            rec.MaxHp,
                            rec.Phase,
                            rec.AiState,
                            new Vector3(rec.PosX, enemy.transform.position.y, rec.PosZ),
                            isDead);
                    }
                }
            }
        }

        private bool HandleLocalCombatHit(
            CombatEnemyController enemy,
            int damage,
            bool isCrit,
            Vector3 knockback,
            int attackSeqId)
        {
            if (enemy == null || enemy.IsDead || damage <= 0)
            {
                return false;
            }

            if (_boundWorldRecord == null
                || _boundWorldRecord.Object == null
                || !_boundWorldRecord.Object.IsValid
                || _boundWorldRecord.Object.HasStateAuthority)
            {
                return enemy.ApplyAuthoritativeDamage(damage, isCrit, knockback, attackSeqId);
            }

            if (enemy.NetworkSlotIndex < 0 || enemy.NetworkSlotIndex >= CoastalWorldRecord.EnemySlotCapacity)
            {
                return false;
            }

            short clampedDamage = (short)Mathf.Clamp(damage, 1, short.MaxValue);
            bool submitted = networkedTraveler.SubmitCombatHit((byte)enemy.NetworkSlotIndex, clampedDamage, attackSeqId);
            if (submitted)
            {
                CombatVfxPool vfx = CombatVfxPool.Active;
                if (vfx != null)
                {
                    Vector3 hitPos = enemy.transform.position + new Vector3(0f, enemy.IsBoss ? 1.1f : 0.7f, 0f);
                    vfx.PlayVfx(isCrit ? CombatVfxKind.CritStarburst : CombatVfxKind.HitSparks, hitPos, 0f, isCrit ? 0.28f : 0.20f);
                }
            }

            return submitted;
        }

        private void HandlePeerCombatHitRequested(PlayerRef attacker, byte enemySlot, short damage, int attackId)
        {
            if (_boundWorldRecord == null || !_boundWorldRecord.Object.HasStateAuthority)
            {
                return;
            }

            EnsureEnemySlotsAssigned();
            if (enemySlot >= _sortedEnemies.Count)
            {
                return;
            }

            CombatEnemyController enemy = _sortedEnemies[enemySlot];
            if (enemy == null || enemy.IsDead)
            {
                return;
            }

            Vector3 knockbackDir = Vector3.zero;
            if (networkedTraveler.Runner != null
                && networkedTraveler.Runner.TryGetPlayerObject(attacker, out NetworkObject attackerObj)
                && attackerObj != null)
            {
                Vector3 delta = enemy.transform.position - attackerObj.transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.001f)
                {
                    knockbackDir = delta.normalized * 2.5f;
                }
            }

            // Combine attacker + attackId so distinct peers' attackSeqIds never collide in RecentHitLedger
            int scopedAttackId = unchecked((attacker.RawEncoded * 397) ^ attackId);
            enemy.ApplyAuthoritativeDamage(damage, isCrit: false, knockbackDir, scopedAttackId);
        }

        private void HandleLocalDownedChanged(bool isDowned, float _)
        {
            if (networkedTraveler != null && networkedTraveler.IsLocalTraveler)
            {
                networkedTraveler.SetDowned(isDowned);
            }
        }

        private void HandlePeerDownedChanged(NetworkedTraveler peer, bool isDowned)
        {
            if (peer == null)
            {
                return;
            }

            // Local player's PlayerCombatController already spawns local Downed/Revive VFX immediately.
            if (peer == networkedTraveler && _localCombat != null)
            {
                return;
            }

            // Ignore peers belonging to a different runner (e.g., multi-peer Editor playtest).
            if (networkedTraveler != null && networkedTraveler.Runner != null && peer.Runner != networkedTraveler.Runner)
            {
                return;
            }

            CombatVfxPool vfx = CombatVfxPool.Active;
            if (vfx == null)
            {
                return;
            }

            Vector3 pos = peer.transform.position;
            if (isDowned)
            {
                vfx.PlayVfx(CombatVfxKind.DustPuff, pos + Vector3.up * 0.15f, 0f, 0.42f);
                vfx.PlayVfx(CombatVfxKind.DeathSoulWisp, pos + Vector3.up * 0.55f, 0f, 0.95f);
            }
            else
            {
                vfx.PlayVfx(CombatVfxKind.ReviveRuneRing, pos, 0f, 0.70f);
                vfx.PlayVfx(CombatVfxKind.RevivePillar, pos + Vector3.up * 0.9f, 0f, 0.65f);
            }
        }

        private void HandlePlayerRevived(int revivedPlayerId)
        {
            if (networkedTraveler == null
                || networkedTraveler.Runner == null
                || !networkedTraveler.Runner.IsRunning)
            {
                return;
            }

            if (networkedTraveler.Runner.LocalPlayer.PlayerId != revivedPlayerId)
            {
                return;
            }

            if (_localCombat != null && _localCombat.IsDowned)
            {
                _localCombat.CompleteCoopRevive();
                networkedTraveler.SetDowned(false);
            }
        }

        private static int ComputeBossEncounterId(CombatEnemyController enemy)
        {
            return 1000 + Mathf.Max(0, enemy.NetworkSlotIndex) * 100 + (int)enemy.Archetype;
        }

        private bool CanGrantBossLoot(CombatEnemyController enemy)
        {
            if (enemy == null || !enemy.IsBoss)
            {
                return true;
            }

            if (_boundWorldRecord == null || _boundWorldRecord.Object == null || !_boundWorldRecord.Object.IsValid)
            {
                return true;
            }

            NetworkRunner runner = networkedTraveler != null ? networkedTraveler.Runner : null;
            if (runner == null || !runner.IsRunning || runner.LocalPlayer.IsNone)
            {
                return true;
            }

            int localPlayerId = runner.LocalPlayer.PlayerId;
            if (localPlayerId <= 0)
            {
                return true;
            }

            int encounterId = ComputeBossEncounterId(enemy);
            if (_boundWorldRecord.Object.HasStateAuthority)
            {
                return _boundWorldRecord.TryRecordEncounterGrant(encounterId, localPlayerId);
            }

            return !_boundWorldRecord.HasEncounterGrant(encounterId, localPlayerId);
        }

        private void HandleAdminWorldAction(AdminWorldCommandKind kind, int targetPlayerId, string argText)
        {
            switch (kind)
            {
                case AdminWorldCommandKind.RespawnEnemies:
                    for (int i = 0; i < CombatEnemyController.ActiveEnemies.Count; i++)
                    {
                        CombatEnemyController enemy = CombatEnemyController.ActiveEnemies[i];
                        if (enemy != null)
                        {
                            enemy.ForceRespawnNow();
                        }
                    }

                    if (_boundWorldRecord != null
                        && _boundWorldRecord.Object != null
                        && _boundWorldRecord.Object.IsValid
                        && _boundWorldRecord.Object.HasStateAuthority)
                    {
                        _enemySyncTimer = 1f;
                    }
                    break;

                case AdminWorldCommandKind.KickPlayer:
                    if (targetPlayerId > 0
                        && networkedTraveler != null
                        && networkedTraveler.Runner != null
                        && networkedTraveler.Runner.IsRunning
                        && !networkedTraveler.Runner.LocalPlayer.IsNone
                        && networkedTraveler.Runner.LocalPlayer.PlayerId == targetPlayerId)
                    {
                        CoastalSessionRunner sessionRunner = FindFirstObjectByType<CoastalSessionRunner>();
                        if (sessionRunner != null)
                        {
                            sessionRunner.LeaveSharedRoom();
                        }
                    }
                    break;
            }
        }

        private void HandleEnemyDefeated(CombatEnemyController enemy)
        {
            if (enemy == null || !enemy.IsBoss)
            {
                return;
            }

            if (_boundWorldRecord == null
                || _boundWorldRecord.Object == null
                || !_boundWorldRecord.Object.IsValid
                || !_boundWorldRecord.Object.HasStateAuthority)
            {
                return;
            }

            NetworkRunner runner = networkedTraveler != null ? networkedTraveler.Runner : null;
            if (runner == null || !runner.IsRunning)
            {
                return;
            }

            int encounterId = ComputeBossEncounterId(enemy);
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (!player.IsNone && player.PlayerId > 0)
                {
                    _boundWorldRecord.TryRecordEncounterGrant(encounterId, player.PlayerId);
                }
            }
        }

        private Transform ResolveNearestAlivePlayerTransform(Vector3 fromPosition)
        {
            Transform best = null;
            float bestDistSq = float.MaxValue;

            if (_localCombat != null && !_localCombat.IsDowned)
            {
                Vector3 delta = transform.position - fromPosition;
                delta.y = 0f;
                bestDistSq = delta.sqrMagnitude;
                best = transform;
            }

            NetworkRunner runner = networkedTraveler != null ? networkedTraveler.Runner : null;
            if (runner != null && runner.IsRunning)
            {
                for (int i = 0; i < _peerTravelers.Count; i++)
                {
                    NetworkedTraveler peer = _peerTravelers[i];
                    if (peer == null || peer == networkedTraveler || peer.Object == null || !peer.Object.IsValid)
                    {
                        continue;
                    }

                    if (peer.IsDowned)
                    {
                        continue;
                    }

                    Vector3 delta = peer.transform.position - fromPosition;
                    delta.y = 0f;
                    float distSq = delta.sqrMagnitude;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        best = peer.transform;
                    }
                }
            }

            if (best == null && PlayerCombatController.LocalInstance != null && !PlayerCombatController.LocalInstance.IsDowned)
            {
                best = PlayerCombatController.LocalInstance.transform;
            }

            return best;
        }

        private void UpdateAllyReviveInteraction(float dt)
        {
            if (_localCombat == null || _localCombat.IsDowned || networkedTraveler.Runner == null || !networkedTraveler.Runner.IsRunning)
            {
                SetRevivePrompt(string.Empty);
                return;
            }

            float radiusSq = AllyReviveRadiusMeters * AllyReviveRadiusMeters;
            NetworkedTraveler closestDowned = null;
            float bestDistSq = radiusSq;
            Vector3 myPos = transform.position;

            for (int i = 0; i < _peerTravelers.Count; i++)
            {
                NetworkedTraveler peer = _peerTravelers[i];
                if (peer == null || peer == networkedTraveler || peer.Object == null || !peer.Object.IsValid)
                {
                    continue;
                }

                if (!peer.IsDowned)
                {
                    continue;
                }

                Vector3 delta = peer.transform.position - myPos;
                delta.y = 0f;
                float distSq = delta.sqrMagnitude;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    closestDowned = peer;
                }
            }

            if (closestDowned == null)
            {
                SetRevivePrompt(string.Empty);
                return;
            }

            string allyName = closestDowned.DisplayName.ToString();
            if (string.IsNullOrWhiteSpace(allyName))
            {
                allyName = $"P{closestDowned.Object.StateAuthority.PlayerId}";
            }

            SetRevivePrompt($"[E] Revive {allyName}");

            Keyboard kb = Keyboard.current;
            if (kb != null && !TravelerKeyboard.EditingChat && kb.eKey.wasPressedThisFrame)
            {
                int targetPlayerId = closestDowned.Object.StateAuthority.PlayerId;
                if (targetPlayerId > 0)
                {
                    networkedTraveler.SubmitAllyRevive(targetPlayerId);
                }
            }
        }

        private void RefreshPeerTravelerCache()
        {
            _peerTravelers.Clear();
            NetworkRunner runner = networkedTraveler != null ? networkedTraveler.Runner : null;
            if (runner == null || !runner.IsRunning)
            {
                return;
            }

            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (player == runner.LocalPlayer)
                {
                    continue;
                }

                if (runner.TryGetPlayerObject(player, out NetworkObject obj) && obj != null)
                {
                    NetworkedTraveler peer = obj.GetComponent<NetworkedTraveler>();
                    if (peer != null)
                    {
                        _peerTravelers.Add(peer);
                    }
                }
            }
        }

        private static void SetRevivePrompt(string prompt)
        {
            string normalized = prompt ?? string.Empty;
            if (string.Equals(ActiveRevivePrompt, normalized, StringComparison.Ordinal))
            {
                return;
            }

            ActiveRevivePrompt = normalized;
            OnRevivePromptChanged?.Invoke(ActiveRevivePrompt);
        }
    }
}
