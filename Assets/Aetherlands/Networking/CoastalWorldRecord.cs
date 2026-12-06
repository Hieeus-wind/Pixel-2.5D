using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Fusion;
using UnityEngine;

namespace Aetherlands.Networking
{
    public struct EnemyNetRecord : INetworkStruct
    {
        public byte Active;
        public short Hp;
        public short MaxHp;
        public byte Phase;
        public byte AiState;
        public float PosX;
        public float PosZ;
        public ushort LastAttackSeq;
    }

    public struct EncounterGrantRecord : INetworkStruct
    {
        public int EncounterId;
        public int PlayerId;
        public byte Claimed;
    }

    /// <summary>
    /// Authoritative room-level world record owned by the Shared Mode Master Client
    /// and retained across Master Client departures.
    /// </summary>
    public sealed partial class CoastalWorldRecord : NetworkBehaviour, IStateAuthorityChanged
    {
        public static CoastalWorldRecord Active { get; private set; }

        [SerializeField] private CoastalSessionConfig sessionConfig;

        public const int ForestNodeSlotCapacity = 24;
        public const int EnemySlotCapacity = 8;
        public const int EncounterGrantCapacity = 16;

        [Networked] public int Seed { get; set; }
        [Networked] public NetworkString<_32> GeneratorVersion { get; set; }
        [Networked] public NetworkString<_32> ContentVersion { get; set; }
        [Networked] public int ActiveSessionRevision { get; set; }
        [Networked] public NetworkBool IsInitialized { get; set; }

        /// <summary>
        /// Authoritative room-wide time of day in hours (0..24), owned by State Authority
        /// (Master Client) and synced to all Shared Mode peers.
        /// </summary>
        [Networked] public float NetworkTimeOfDay { get; set; }

        /// <summary>
        /// Authoritative room-wide weather kind (0=Clear, 1=Rain, 2=CoastalFog, 3=AetherStorm),
        /// owned by State Authority (Master Client) and synced to all Shared Mode peers.
        /// </summary>
        [Networked] public byte NetworkWeatherKind { get; set; }

        /// <summary>
        /// Authoritative per-slot forest resource node charges (0 = untouched/default,
        /// 1 = depleted / 0 charges, N + 1 = N charges remaining). Owned by State Authority
        /// (Master Client) and automatically retained across late joins and Master Client handovers.
        /// </summary>
        [Networked, Capacity(ForestNodeSlotCapacity)] public NetworkArray<byte> ForestNodeCharges => default;

        /// <summary>
        /// Authoritative enemy &amp; co-op boss state snapshots pushed by Master Client.
        /// </summary>
        [Networked, Capacity(EnemySlotCapacity)] public NetworkArray<EnemyNetRecord> EnemyStates => default;

        /// <summary>
        /// Idempotent per-(EncounterId, PlayerId) reward grant ledger owned by Master Client
        /// and preserved across late joins and Master Client handovers.
        /// </summary>
        [Networked, Capacity(EncounterGrantCapacity)] public NetworkArray<EncounterGrantRecord> EncounterGrants => default;
        [Networked] private int NextEncounterGrantCursor { get; set; }

        /// <summary>
        /// Authoritative ally-revive notification broadcast by Master Client.
        /// </summary>
        [Networked] public int LastRevivedPlayerId { get; private set; }
        [Networked] public int LastReviveEventSeq { get; private set; }

        /// <summary>
        /// Authoritative admin moderation and world-control state owned by Master Client.
        /// </summary>
        [Networked] public int KickedPlayerId { get; set; }
        [Networked] public int KickedSeq { get; set; }
        [Networked] public uint MutedPlayerMask { get; set; }
        [Networked] public int AdminActionSeq { get; set; }
        [Networked] public byte LastAdminActionKind { get; set; }
        [Networked] public int LastAdminTargetPlayerId { get; set; }
        [Networked] public NetworkString<_64> LastAdminArgText { get; set; }

        private readonly MasterClientReconciliationState _reconciliation = new MasterClientReconciliationState();
        private readonly List<string> _reusableWorldKeys = new List<string>(16);
        private readonly Dictionary<int, int> _processedHarvestSeqByPlayer = new Dictionary<int, int>(8);
        private readonly Dictionary<int, int> _processedCombatSeqByPlayer = new Dictionary<int, int>(8);
        private readonly Dictionary<int, int> _processedReviveSeqByPlayer = new Dictionary<int, int>(8);
        private readonly Dictionary<int, int> _processedAdminCmdSeqByPlayer = new Dictionary<int, int>(8);
        private readonly HashSet<long> _recentCombatAttackKeys = new HashSet<long>();
        private readonly Queue<long> _recentCombatAttackOrder = new Queue<long>(64);

        private int _observedRevision = -1;
        private NetworkString<_32> _observedGeneratorVersion;
        private NetworkString<_32> _observedContentVersion;
        private bool _observedInitialized;
        private int _observedForestNodesFingerprint;
        private bool _forestNodesObservationInitialized;
        private int _observedEnemyStatesFingerprint;
        private bool _enemyStatesObservationInitialized;
        private int _observedReviveEventSeq;
        private int _observedAdminActionSeq;

        public CoastalVersionValidationResult LastValidationResult { get; private set; }
        public bool IsInteractionAllowed => LastValidationResult.IsCompatible;
        public IReadOnlyCollection<string> IndexedWorldKeys => _reconciliation.ActiveWorldKeys;

        public event Action<CoastalWorldRecord> OnRecordChanged;
        public event Action<CoastalVersionValidationResult> OnVersionValidated;
        public event Action<CoastalWorldRecord> OnForestNodesChanged;
        public event Action<CoastalWorldRecord> OnEnemyStatesChanged;

        /// <summary>
        /// Fired on Master Client when a peer submits a deduplicated combat hit request:
        /// (attackerPlayer, enemySlot, damage, attackId).
        /// </summary>
        public event Action<PlayerRef, byte, short, int> OnPeerCombatHitRequested;

        /// <summary>
        /// Fired on all peers when Master Client commits an ally revive for targetPlayerId (PlayerRef.PlayerId).
        /// </summary>
        public event Action<int> OnPlayerRevived;

        /// <summary>
        /// Fired on all peers when an authoritative admin world command executes (via AdminActionSeq
        /// replication or direct Master ExecuteAdminCommand).
        /// </summary>
        public static event Action<AdminWorldCommandKind, int, string> OnAdminWorldAction;

        public void Configure(CoastalSessionConfig config)
        {
            sessionConfig = config;
            if (Object != null && Object.IsValid)
            {
                if (Object.HasStateAuthority && !IsInitialized)
                {
                    InitializeIfNeeded();
                }

                ValidateLocalVersions();
            }
        }

        public override void Spawned()
        {
            Active = this;

            if (Object.HasStateAuthority)
            {
                InitializeIfNeeded();
                ReconcileAsMasterClient();
                if (IsInitialized)
                {
                    DayNightCycleController cycle = DayNightCycleController.Instance;
                    if (cycle != null)
                    {
                        cycle.externalTimeDriven = false;
                        cycle.SetTimeOfDay(NetworkTimeOfDay);
                    }

                    WeatherController weather = WeatherController.Instance;
                    if (weather != null)
                    {
                        weather.externalWeatherDriven = false;
                        weather.SetWeather(SanitizeWeatherByte(NetworkWeatherKind));
                    }
                }
            }
            else
            {
                _reconciliation.SyncFromAuthoritativeRevision(ActiveSessionRevision);
                SyncWeatherFromNetwork();
            }

            RefreshObservedState(forceNotify: true);
            InitializeExchangeObservation();
            RefreshExchangeState(forceNotify: true);
            _forestNodesObservationInitialized = false;
            RefreshForestNodesState(forceNotify: true);
            _enemyStatesObservationInitialized = false;
            RefreshEnemyStatesState(forceNotify: true);
            _observedReviveEventSeq = LastReviveEventSeq;
            _observedAdminActionSeq = AdminActionSeq;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (Active == this)
            {
                Active = null;
            }

            WeatherController weather = WeatherController.Instance;
            if (weather != null)
            {
                weather.externalWeatherDriven = false;
            }
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        public void StateAuthorityChanged()
        {
            if (Object == null || !Object.IsValid)
            {
                return;
            }

            if (Object.HasStateAuthority)
            {
                InitializeIfNeeded();
                ReconcileAsMasterClient();
                if (IsInitialized)
                {
                    DayNightCycleController cycle = DayNightCycleController.Instance;
                    if (cycle != null)
                    {
                        cycle.externalTimeDriven = false;
                        cycle.SetTimeOfDay(NetworkTimeOfDay);
                    }

                    WeatherController weather = WeatherController.Instance;
                    if (weather != null)
                    {
                        weather.externalWeatherDriven = false;
                        weather.SetWeather(SanitizeWeatherByte(NetworkWeatherKind));
                    }
                }
            }
            else
            {
                _reconciliation.MarkAuthorityLost();
                SyncWeatherFromNetwork();
            }

            RefreshObservedState(forceNotify: true);
            RefreshExchangeState(forceNotify: true);
            RefreshForestNodesState(forceNotify: true);
        }

        /// <summary>
        /// Called by CoastalSessionRunner when a Master Client transition is observed.
        /// Safely waits for actual HasStateAuthority before mutating any Networked state.
        /// </summary>
        public void NotifyMasterClientChanged()
        {
            if (Object == null || !Object.IsValid)
            {
                return;
            }

            if (!Object.HasStateAuthority)
            {
                _reconciliation.MarkAuthorityLost();
                return;
            }

            InitializeIfNeeded();
            ReconcileAsMasterClient();
            RefreshObservedState(forceNotify: true);
            RefreshExchangeState(forceNotify: true);
            RefreshForestNodesState(forceNotify: true);
        }

        public override void Render()
        {
            if (Object == null || !Object.IsValid)
            {
                return;
            }

            RefreshObservedState(forceNotify: false);
            RefreshExchangeState(forceNotify: false);
            RefreshForestNodesState(forceNotify: false);
            RefreshEnemyStatesState(forceNotify: false);
            RefreshReviveEventState();
            RefreshAdminActionState();
            SyncWeatherFromNetwork();
        }

        public bool TryRegisterMasterAction(string actionKey)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return false;
            }

            return _reconciliation.TryRegisterAction(actionKey);
        }

        /// <summary>
        /// Authoritatively sets the room time of day in hours (0..24).
        /// Only State Authority (Master Client) may write NetworkTimeOfDay.
        /// </summary>
        public void SetAuthoritativeTimeOfDay(float hours)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return;
            }

            float wrapped = hours % 24f;
            if (wrapped < 0f)
            {
                wrapped += 24f;
            }

            NetworkTimeOfDay = wrapped;
        }

        /// <summary>
        /// Authoritatively sets the room weather kind (0=Clear, 1=Rain, 2=CoastalFog, 3=AetherStorm).
        /// Only State Authority (Master Client) may write NetworkWeatherKind.
        /// </summary>
        public void SetAuthoritativeWeather(byte weatherKind)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return;
            }

            WeatherKind sanitized = SanitizeWeatherByte(weatherKind);
            NetworkWeatherKind = (byte)sanitized;

            WeatherController weather = WeatherController.Instance;
            if (weather != null && weather.CurrentWeather != sanitized)
            {
                weather.SetWeather(sanitized);
            }
        }

        public bool TryGetForestNodeCharges(int slotIndex, out int remainingCharges)
        {
            remainingCharges = 0;
            if (Object == null || !Object.IsValid || slotIndex < 0 || slotIndex >= ForestNodeSlotCapacity)
            {
                return false;
            }

            byte encoded = ForestNodeCharges[slotIndex];
            if (encoded == 0)
            {
                return false;
            }

            remainingCharges = encoded - 1;
            return true;
        }

        public void CopyForestNodeSnapshot(byte[] destination)
        {
            if (destination == null || Object == null || !Object.IsValid)
            {
                return;
            }

            int count = Mathf.Min(destination.Length, ForestNodeSlotCapacity);
            for (int i = 0; i < count; i++)
            {
                destination[i] = ForestNodeCharges[i];
            }
        }

        /// <summary>
        /// Requests a harvest on the given forest node slot. State Authority mutates ForestNodeCharges
        /// directly; non-authority peers submit a sequenced request via their local NetworkedTraveler.
        /// </summary>
        public bool TryHarvestForestNode(int slotIndex, int maxCharges, out int remainingCharges)
        {
            remainingCharges = 0;
            if (Object == null || !Object.IsValid || slotIndex < 0 || slotIndex >= ForestNodeSlotCapacity)
            {
                return false;
            }

            int safeMax = Mathf.Clamp(maxCharges, 1, 250);
            if (Object.HasStateAuthority)
            {
                return ApplyAuthoritativeForestNodeHarvest(slotIndex, safeMax, out remainingCharges);
            }

            byte encoded = ForestNodeCharges[slotIndex];
            int observedCurrent = encoded == 0 ? safeMax : encoded - 1;
            if (observedCurrent <= 0)
            {
                return false;
            }

            if (Runner != null
                && Runner.IsRunning
                && !Runner.LocalPlayer.IsNone
                && Runner.TryGetPlayerObject(Runner.LocalPlayer, out NetworkObject avatar)
                && avatar != null)
            {
                NetworkedTraveler localTraveler = avatar.GetComponent<NetworkedTraveler>();
                if (localTraveler != null && localTraveler.RequestForestNodeHarvest(slotIndex, safeMax))
                {
                    remainingCharges = observedCurrent - 1;
                    return true;
                }
            }

            return false;
        }

        public bool SetEnemyState(int slotIndex, EnemyNetRecord record)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return false;
            }

            if (slotIndex < 0 || slotIndex >= EnemySlotCapacity)
            {
                return false;
            }

            EnemyStates.Set(slotIndex, record);
            return true;
        }

        public bool TryGetEnemyState(int slotIndex, out EnemyNetRecord record)
        {
            record = default;
            if (Object == null || !Object.IsValid || slotIndex < 0 || slotIndex >= EnemySlotCapacity)
            {
                return false;
            }

            record = EnemyStates[slotIndex];
            return record.Active != 0;
        }

        /// <summary>
        /// Authoritatively records an encounter reward grant for (encounterId, playerId).
        /// Returns false if already claimed or if called by a non-Master peer.
        /// </summary>
        public bool TryRecordEncounterGrant(int encounterId, int playerId)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return false;
            }

            if (encounterId <= 0 || playerId <= 0)
            {
                return false;
            }

            if (HasEncounterGrant(encounterId, playerId))
            {
                return false;
            }

            int targetSlot = -1;
            for (int i = 0; i < EncounterGrantCapacity; i++)
            {
                if (EncounterGrants[i].Claimed == 0)
                {
                    targetSlot = i;
                    break;
                }
            }

            if (targetSlot < 0)
            {
                targetSlot = NextEncounterGrantCursor % EncounterGrantCapacity;
                NextEncounterGrantCursor = targetSlot + 1;
            }

            EncounterGrants.Set(targetSlot, new EncounterGrantRecord
            {
                EncounterId = encounterId,
                PlayerId = playerId,
                Claimed = 1
            });
            return true;
        }

        public bool HasEncounterGrant(int encounterId, int playerId)
        {
            if (Object == null || !Object.IsValid || encounterId <= 0 || playerId <= 0)
            {
                return false;
            }

            for (int i = 0; i < EncounterGrantCapacity; i++)
            {
                EncounterGrantRecord entry = EncounterGrants[i];
                if (entry.Claimed != 0 && entry.EncounterId == encounterId && entry.PlayerId == playerId)
                {
                    return true;
                }
            }

            return false;
        }

        public bool IsPlayerMuted(int playerId)
        {
            if (Object == null || !Object.IsValid || playerId <= 0)
            {
                return false;
            }

            return (MutedPlayerMask & (1u << PlayerIdToMuteBit(playerId))) != 0u;
        }

        /// <summary>
        /// Executes an admin world command. Master Client executes authoritatively and broadcasts
        /// via AdminActionSeq; non-Master peers submit a sequenced command via their local NetworkedTraveler.
        /// </summary>
        public void ExecuteAdminCommand(AdminWorldCommandKind kind, int targetPlayerId = 0, string argText = null)
        {
            if (Object == null || !Object.IsValid || kind == AdminWorldCommandKind.None)
            {
                return;
            }

            if (Object.HasStateAuthority)
            {
                ApplyAuthoritativeAdminCommand(kind, targetPlayerId, argText);
                return;
            }

            if (Runner != null
                && Runner.IsRunning
                && !Runner.LocalPlayer.IsNone
                && Runner.TryGetPlayerObject(Runner.LocalPlayer, out NetworkObject avatar)
                && avatar != null)
            {
                NetworkedTraveler localTraveler = avatar.GetComponent<NetworkedTraveler>();
                if (localTraveler != null)
                {
                    localTraveler.SubmitAdminCommand(kind, targetPlayerId, argText);
                }
            }
        }

        private static int PlayerIdToMuteBit(int playerId)
        {
            return (playerId - 1) & 31;
        }

        private void ApplyAuthoritativeAdminCommand(AdminWorldCommandKind kind, int targetPlayerId, string argText)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority || kind == AdminWorldCommandKind.None)
            {
                return;
            }

            string cleanArg = string.IsNullOrEmpty(argText)
                ? string.Empty
                : argText.Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (cleanArg.Length > 60)
            {
                cleanArg = cleanArg.Substring(0, 60);
            }

            switch (kind)
            {
                case AdminWorldCommandKind.BroadcastSystem:
                    AppendSystemChat(cleanArg);
                    break;

                case AdminWorldCommandKind.KickPlayer:
                    if (targetPlayerId > 0)
                    {
                        KickedPlayerId = targetPlayerId;
                        KickedSeq++;
                    }
                    break;

                case AdminWorldCommandKind.MutePlayer:
                    if (targetPlayerId > 0)
                    {
                        MutedPlayerMask |= (1u << PlayerIdToMuteBit(targetPlayerId));
                    }
                    break;

                case AdminWorldCommandKind.UnmutePlayer:
                    if (targetPlayerId > 0)
                    {
                        MutedPlayerMask &= ~(1u << PlayerIdToMuteBit(targetPlayerId));
                    }
                    break;

                case AdminWorldCommandKind.ResetForestNodes:
                    for (int i = 0; i < ForestNodeSlotCapacity; i++)
                    {
                        ForestNodeCharges.Set(i, 0);
                    }
                    RefreshForestNodesState(forceNotify: true);
                    break;

                case AdminWorldCommandKind.RespawnEnemies:
                    break;

                case AdminWorldCommandKind.ClearEncounterGrants:
                    for (int i = 0; i < EncounterGrantCapacity; i++)
                    {
                        EncounterGrants.Set(i, default);
                    }
                    NextEncounterGrantCursor = 0;
                    break;

                case AdminWorldCommandKind.SetWeather:
                {
                    WeatherKind parsed = ParseWeatherCommandArg(cleanArg, targetPlayerId);
                    SetAuthoritativeWeather((byte)parsed);
                    break;
                }
            }

            LastAdminActionKind = (byte)kind;
            LastAdminTargetPlayerId = targetPlayerId;
            LastAdminArgText = cleanArg;
            AdminActionSeq++;
            _observedAdminActionSeq = AdminActionSeq;
            OnAdminWorldAction?.Invoke(kind, targetPlayerId, cleanArg);
        }

        private void RefreshAdminActionState()
        {
            int seq = AdminActionSeq;
            if (seq == _observedAdminActionSeq)
            {
                return;
            }

            _observedAdminActionSeq = seq;
            AdminWorldCommandKind kind = (AdminWorldCommandKind)LastAdminActionKind;
            if (kind != AdminWorldCommandKind.None)
            {
                OnAdminWorldAction?.Invoke(kind, LastAdminTargetPlayerId, LastAdminArgText.ToString());
            }
        }

        /// <summary>
        /// Polled in FixedUpdateNetwork() by State Authority (Master Client) to process
        /// sequenced forest node harvests, combat damage requests, and ally revive requests
        /// submitted by all active NetworkedTraveler instances.
        /// </summary>
        private void ProcessPeerWorldRequests()
        {
            if (!HasStateAuthority || !IsInitialized || Runner == null)
            {
                return;
            }

            SyncAuthoritativeTimeOfDayTick();
            SyncAuthoritativeWeatherTick();

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out NetworkObject avatar)
                    || avatar == null
                    || avatar.StateAuthority != player)
                {
                    continue;
                }

                NetworkedTraveler traveler = avatar.GetComponent<NetworkedTraveler>();
                if (traveler == null)
                {
                    continue;
                }

                int playerKey = player.RawEncoded;

                // 1. Forest node harvest requests
                int harvestSeq = traveler.ForestHarvestSeq;
                _processedHarvestSeqByPlayer.TryGetValue(playerKey, out int lastHarvestSeq);
                if (harvestSeq > lastHarvestSeq)
                {
                    _processedHarvestSeqByPlayer[playerKey] = harvestSeq;
                    ApplyAuthoritativeForestNodeHarvest(traveler.ForestHarvestSlot, traveler.ForestHarvestMaxCharges, out _);
                }

                // 2. Combat hit requests (with attackSeqId dedupe)
                int combatSeq = traveler.CombatRequestSeq;
                _processedCombatSeqByPlayer.TryGetValue(playerKey, out int lastCombatSeq);
                if (combatSeq > lastCombatSeq)
                {
                    _processedCombatSeqByPlayer[playerKey] = combatSeq;
                    byte enemySlot = traveler.CombatEnemySlot;
                    short damage = traveler.CombatDamage;
                    int attackId = traveler.CombatAttackId;

                    if (damage > 0 && enemySlot < EnemySlotCapacity && TryRecordCombatAttackKey(playerKey, enemySlot, attackId))
                    {
                        OnPeerCombatHitRequested?.Invoke(player, enemySlot, damage, attackId);
                    }
                }

                // 3. Ally revive requests
                int reviveSeq = traveler.ReviveRequestSeq;
                _processedReviveSeqByPlayer.TryGetValue(playerKey, out int lastReviveSeq);
                if (reviveSeq > lastReviveSeq)
                {
                    _processedReviveSeqByPlayer[playerKey] = reviveSeq;
                    int targetPlayerId = traveler.ReviveTargetPlayerId;
                    if (targetPlayerId > 0 && targetPlayerId != player.PlayerId)
                    {
                        LastRevivedPlayerId = targetPlayerId;
                        LastReviveEventSeq++;
                    }
                }

                // 4. Sequenced Admin world commands
                int adminSeq = traveler.AdminCmdSeq;
                _processedAdminCmdSeqByPlayer.TryGetValue(playerKey, out int lastAdminSeq);
                if (adminSeq > lastAdminSeq)
                {
                    _processedAdminCmdSeqByPlayer[playerKey] = adminSeq;
                    AdminWorldCommandKind cmdKind = (AdminWorldCommandKind)traveler.AdminCmdKind;
                    if (cmdKind != AdminWorldCommandKind.None)
                    {
                        ApplyAuthoritativeAdminCommand(
                            cmdKind,
                            traveler.AdminTargetPlayerId,
                            traveler.AdminArgText.ToString());
                    }
                }
            }
        }

        private bool TryRecordCombatAttackKey(int playerKey, byte enemySlot, int attackId)
        {
            long combined = ((long)playerKey << 32) ^ ((long)enemySlot << 24) ^ (uint)attackId;
            if (_recentCombatAttackKeys.Contains(combined))
            {
                return false;
            }

            _recentCombatAttackKeys.Add(combined);
            _recentCombatAttackOrder.Enqueue(combined);
            while (_recentCombatAttackOrder.Count > 64)
            {
                long oldest = _recentCombatAttackOrder.Dequeue();
                _recentCombatAttackKeys.Remove(oldest);
            }

            return true;
        }

        private void SeedProcessedPeerSequences()
        {
            if (Runner == null || !Runner.IsRunning)
            {
                return;
            }

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out NetworkObject avatar) || avatar == null)
                {
                    continue;
                }

                NetworkedTraveler traveler = avatar.GetComponent<NetworkedTraveler>();
                if (traveler == null)
                {
                    continue;
                }

                int playerKey = player.RawEncoded;
                if (!_processedHarvestSeqByPlayer.ContainsKey(playerKey))
                {
                    _processedHarvestSeqByPlayer[playerKey] = traveler.ForestHarvestSeq;
                }
                if (!_processedCombatSeqByPlayer.ContainsKey(playerKey))
                {
                    _processedCombatSeqByPlayer[playerKey] = traveler.CombatRequestSeq;
                }
                if (!_processedReviveSeqByPlayer.ContainsKey(playerKey))
                {
                    _processedReviveSeqByPlayer[playerKey] = traveler.ReviveRequestSeq;
                }
                if (!_processedAdminCmdSeqByPlayer.ContainsKey(playerKey))
                {
                    _processedAdminCmdSeqByPlayer[playerKey] = traveler.AdminCmdSeq;
                }
            }
        }

        private void RefreshEnemyStatesState(bool forceNotify)
        {
            int fingerprint = ComputeEnemyStatesFingerprint();
            if (!forceNotify && _enemyStatesObservationInitialized && fingerprint == _observedEnemyStatesFingerprint)
            {
                return;
            }

            _enemyStatesObservationInitialized = true;
            _observedEnemyStatesFingerprint = fingerprint;
            OnEnemyStatesChanged?.Invoke(this);
        }

        private int ComputeEnemyStatesFingerprint()
        {
            unchecked
            {
                int hash = 23;
                for (int i = 0; i < EnemySlotCapacity; i++)
                {
                    EnemyNetRecord rec = EnemyStates[i];
                    hash = (hash * 31) + rec.Active;
                    hash = (hash * 31) + rec.Hp;
                    hash = (hash * 31) + rec.MaxHp;
                    hash = (hash * 31) + rec.Phase;
                    hash = (hash * 31) + rec.AiState;
                    hash = (hash * 31) + Mathf.RoundToInt(rec.PosX * 20f);
                    hash = (hash * 31) + Mathf.RoundToInt(rec.PosZ * 20f);
                    hash = (hash * 31) + rec.LastAttackSeq;
                }
                return hash;
            }
        }

        private void RefreshReviveEventState()
        {
            int seq = LastReviveEventSeq;
            if (seq == _observedReviveEventSeq)
            {
                return;
            }

            _observedReviveEventSeq = seq;
            int revivedPlayerId = LastRevivedPlayerId;
            if (revivedPlayerId > 0)
            {
                OnPlayerRevived?.Invoke(revivedPlayerId);
            }
        }

        private bool ApplyAuthoritativeForestNodeHarvest(int slotIndex, int maxCharges, out int remainingCharges)
        {
            remainingCharges = 0;
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            {
                return false;
            }

            if (slotIndex < 0 || slotIndex >= ForestNodeSlotCapacity)
            {
                return false;
            }

            int safeMax = Mathf.Clamp(maxCharges, 1, 250);
            byte encoded = ForestNodeCharges[slotIndex];
            int current = encoded == 0 ? safeMax : encoded - 1;
            if (current <= 0)
            {
                return false;
            }

            remainingCharges = current - 1;
            ForestNodeCharges.Set(slotIndex, (byte)(remainingCharges + 1));
            RefreshForestNodesState(forceNotify: true);
            return true;
        }

        private void RefreshForestNodesState(bool forceNotify)
        {
            int fingerprint = ComputeForestNodesFingerprint();
            if (!forceNotify && _forestNodesObservationInitialized && fingerprint == _observedForestNodesFingerprint)
            {
                return;
            }

            _forestNodesObservationInitialized = true;
            _observedForestNodesFingerprint = fingerprint;
            OnForestNodesChanged?.Invoke(this);
        }

        private int ComputeForestNodesFingerprint()
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < ForestNodeSlotCapacity; i++)
                {
                    hash = (hash * 31) + ForestNodeCharges[i];
                }
                return hash;
            }
        }

        private void InitializeIfNeeded()
        {
            if (!Object.HasStateAuthority || IsInitialized)
            {
                return;
            }

            int seed = sessionConfig != null ? sessionConfig.worldSeed : 7319;
            string genVer = sessionConfig != null ? sessionConfig.EffectiveGeneratorVersion : "1";
            string contentVer = sessionConfig != null
                ? sessionConfig.EffectiveContentVersion
                : CoastalSessionConfig.DefaultContentVersion;

            Seed = seed;
            GeneratorVersion = genVer;
            ContentVersion = contentVer;
            NetworkTimeOfDay = 10.5f;
            NetworkWeatherKind = (byte)WeatherKind.Clear;
            IsInitialized = true;
        }

        private void SyncAuthoritativeWeatherTick()
        {
            WeatherController weather = WeatherController.Instance;
            if (weather != null)
            {
                weather.externalWeatherDriven = false;
                byte current = (byte)weather.CurrentWeather;
                if (NetworkWeatherKind != current)
                {
                    NetworkWeatherKind = current;
                }
            }
        }

        private void SyncWeatherFromNetwork()
        {
            if (Object == null || !Object.IsValid || Object.HasStateAuthority || !IsInitialized)
            {
                return;
            }

            WeatherController weather = WeatherController.Instance;
            if (weather == null)
            {
                return;
            }

            weather.externalWeatherDriven = true;
            WeatherKind netKind = SanitizeWeatherByte(NetworkWeatherKind);
            if (weather.CurrentWeather != netKind)
            {
                weather.SetWeather(netKind);
            }
        }

        private static WeatherKind SanitizeWeatherByte(byte raw)
        {
            return raw <= (byte)WeatherKind.AetherStorm ? (WeatherKind)raw : WeatherKind.Clear;
        }

        private static WeatherKind ParseWeatherCommandArg(string arg, int fallbackId)
        {
            if (!string.IsNullOrWhiteSpace(arg))
            {
                string clean = arg.Trim().ToLowerInvariant();
                switch (clean)
                {
                    case "0":
                    case "clear":
                    case "quang":
                        return WeatherKind.Clear;
                    case "1":
                    case "rain":
                    case "mua":
                        return WeatherKind.Rain;
                    case "2":
                    case "fog":
                    case "coastalfog":
                    case "suong":
                        return WeatherKind.CoastalFog;
                    case "3":
                    case "storm":
                    case "aetherstorm":
                    case "bao":
                        return WeatherKind.AetherStorm;
                }
            }

            if (fallbackId >= 0 && fallbackId <= (int)WeatherKind.AetherStorm)
            {
                return (WeatherKind)fallbackId;
            }

            return WeatherKind.Clear;
        }

        private void SyncAuthoritativeTimeOfDayTick()
        {
            DayNightCycleController cycle = DayNightCycleController.Instance;
            if (cycle != null)
            {
                float wrapped = cycle.TimeOfDayHours % 24f;
                if (wrapped < 0f)
                {
                    wrapped += 24f;
                }

                NetworkTimeOfDay = wrapped;
            }
            else if (Runner != null)
            {
                float next = (NetworkTimeOfDay + (Runner.DeltaTime * (24f / 240f))) % 24f;
                if (next < 0f)
                {
                    next += 24f;
                }

                NetworkTimeOfDay = next;
            }
        }

        private void ReconcileAsMasterClient()
        {
            if (!Object.HasStateAuthority || Runner == null)
            {
                return;
            }

            _reconciliation.SyncFromAuthoritativeRevision(ActiveSessionRevision);
            CollectLiveWorldKeys(_reusableWorldKeys);

            PlayerRef master = Runner.GetMasterClient();
            int masterId = master.RawEncoded;

            if (_reconciliation.TryReconcile(true, masterId, _reusableWorldKeys))
            {
                ActiveSessionRevision = _reconciliation.ActiveSessionRevision;
            }

            ReconcileExchangeAfterMasterHandover();
            SeedProcessedPeerSequences();
        }

        private void CollectLiveWorldKeys(List<string> target)
        {
            target.Clear();
            target.Add("coastal-world-record");

            if (Runner == null)
            {
                return;
            }

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                if (Runner.TryGetPlayerObject(player, out NetworkObject playerObj) && playerObj != null)
                {
                    target.Add($"player:{player.RawEncoded}");
                }
            }
        }

        private void RefreshObservedState(bool forceNotify)
        {
            NetworkString<_32> currentGen = GeneratorVersion;
            NetworkString<_32> currentContent = ContentVersion;
            int currentRevision = ActiveSessionRevision;
            bool currentInit = IsInitialized;

            bool changed = forceNotify
                || currentRevision != _observedRevision
                || currentInit != _observedInitialized
                || !currentGen.Equals(_observedGeneratorVersion)
                || !currentContent.Equals(_observedContentVersion);

            if (!changed)
            {
                return;
            }

            _observedRevision = currentRevision;
            _observedInitialized = currentInit;
            _observedGeneratorVersion = currentGen;
            _observedContentVersion = currentContent;

            _reconciliation.SyncFromAuthoritativeRevision(currentRevision);
            ValidateLocalVersions();
            OnRecordChanged?.Invoke(this);
        }

        private void ValidateLocalVersions()
        {
            if (!IsInitialized)
            {
                LastValidationResult = new CoastalVersionValidationResult(
                    false,
                    false,
                    false,
                    "Awaiting world record initialization...");
                OnVersionValidated?.Invoke(LastValidationResult);
                return;
            }

            string localGen = sessionConfig != null ? sessionConfig.EffectiveGeneratorVersion : "1";
            string localContent = sessionConfig != null
                ? sessionConfig.EffectiveContentVersion
                : CoastalSessionConfig.DefaultContentVersion;

            LastValidationResult = CoastalVersionGate.Validate(
                localGen,
                localContent,
                GeneratorVersion.ToString(),
                ContentVersion.ToString());

            OnVersionValidated?.Invoke(LastValidationResult);
        }
    }
}
