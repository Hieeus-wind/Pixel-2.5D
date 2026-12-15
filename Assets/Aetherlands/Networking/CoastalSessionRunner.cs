using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Aetherlands.Coast;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherlands.Networking
{
    public enum CoastalSessionState
    {
        LocalSolo = 0,
        Connecting = 1,
        Connected = 2,
        Disconnecting = 3,
        Error = 4
    }

    /// <summary>
    /// Manages Photon Fusion 2 Shared Mode lifecycle (capacity 8, playable with 2+ peers)
    /// and clean toggling between Local Solo Play and Shared Mode Multiplayer.
    /// </summary>
    public sealed class CoastalSessionRunner : MonoBehaviour, INetworkRunnerCallbacks
    {
        [Header("Configuration")]
        [SerializeField] private CoastalSessionConfig sessionConfig;
        [SerializeField] private NetworkObject travelerPrefab;
        [SerializeField] private NetworkObject worldRecordPrefab;

        [Header("Scene Integration (Optional)")]
        [SerializeField] private GameObject localSoloTraveler;
        [SerializeField] private CoastalCamera sceneCamera;

        private NetworkRunner _runner;
        private NetworkedTraveler _localTraveler;
        private CoastalWorldRecord _boundWorldRecord;
        private PlayerRef _lastMasterClient;
        private Transform _savedSoloCameraTarget;
        private bool _isShuttingDown;
        private int _connectAttemptId;
        private bool _localTravelerSpawnFailed;
        private bool _localPlayerJoined;

        /// <summary>
        /// Optional spawn origin resolver (e.g., bound by a gameplay scene HUD to resolve a ZoneSpawnPoint)
        /// keeping Aetherlands.Networking acyclic from Aetherlands.AppFlow.
        /// When returning a position, local NetworkedTraveler spawns at origin + CoastalZoneRoomPolicy.GetPortalSpawnOffset(peerSlot).
        /// </summary>
        public static Func<Vector3?> CustomSpawnOriginResolver;

        /// <summary>
        /// Explicit per-runner arrival spawn position set by SceneTransitionManager before joining a zone room.
        /// Takes precedence over CustomSpawnOriginResolver and sessionConfig defaults so the first player into
        /// a new zone always spawns at the arrival portal.
        /// </summary>
        public Vector3? PendingArrivalSpawnPosition { get; set; }

        public CoastalSessionConfig SessionConfig => sessionConfig;
        public CoastalSessionState State { get; private set; } = CoastalSessionState.LocalSolo;
        public string ActiveRoomName { get; private set; } = CoastalSessionConfig.DefaultRoom;
        public string PreferredRegion { get; set; } = "asia";
        public string LastStatusMessage { get; private set; } = "Local solo play active.";
        public NetworkRunner Runner => _runner;
        public NetworkedTraveler LocalTraveler => _localTraveler;

        public bool IsPhotonAppIdConfigured
        {
            get
            {
                if (!PhotonAppSettings.TryGetGlobal(out PhotonAppSettings settings) || settings == null || settings.AppSettings == null)
                {
                    return false;
                }

                return !string.IsNullOrWhiteSpace(settings.AppSettings.AppIdFusion);
            }
        }

        public int MaxPlayers => sessionConfig != null
            ? sessionConfig.EffectiveMaxPlayers
            : CoastalSessionConfig.DefaultMaxPlayers;

        public int PeerCount
        {
            get
            {
                if (_runner == null || !_runner.IsRunning)
                {
                    return 1;
                }

                int count = 0;
                foreach (PlayerRef _ in _runner.ActivePlayers)
                {
                    count++;
                }

                return count;
            }
        }

        public PlayerRef LocalPlayer => _runner != null && _runner.IsRunning ? _runner.LocalPlayer : PlayerRef.None;
        public PlayerRef MasterClient => _runner != null && _runner.IsRunning ? _runner.GetMasterClient() : PlayerRef.None;
        public bool IsMasterClient => _runner != null && _runner.IsRunning && _runner.IsSharedModeMasterClient;
        public bool IsInSharedRoom => State == CoastalSessionState.Connected && _runner != null && _runner.IsRunning;
        public string LocalDisplayName => CoastalPlayerProfile.LocalDisplayName;

        public CoastalVersionValidationResult VersionGateStatus
        {
            get
            {
                if (State != CoastalSessionState.Connected)
                {
                    return new CoastalVersionValidationResult(true, true, true, "Local solo (n/a)");
                }

                CoastalWorldRecord record = CoastalWorldRecord.Active;
                if (record == null)
                {
                    return new CoastalVersionValidationResult(false, false, false, "Waiting for world record...");
                }

                return record.LastValidationResult;
            }
        }

        public event Action<CoastalSessionState> OnStateChanged;
        public event Action<PlayerRef> OnMasterClientChanged;
        public event Action<NetworkedTraveler> OnLocalTravelerSpawned;
        public event Action<PlayerRef> OnPlayerJoinedRoom;
        public event Action<PlayerRef> OnPlayerLeftRoom;

        /// <summary>
        /// Immediately replays the current session state to a newly subscribed listener
        /// (for example when UI initializes after CoastalEditorRoom has already started joining).
        /// </summary>
        public void SyncStateToListener(Action<CoastalSessionState> listener)
        {
            listener?.Invoke(State);
        }

        public string SetLocalDisplayName(string rawName)
        {
            string sanitized = CoastalPlayerProfile.SetLocalDisplayName(rawName);
            if (_localTraveler != null && _localTraveler.IsLocalTraveler)
            {
                _localTraveler.SetDisplayName(sanitized);
            }

            return sanitized;
        }

        public string GetPeerDisplayName(PlayerRef player)
        {
            if (player.IsNone)
            {
                return CoastalPlayerProfile.DefaultNamePrefix;
            }

            if (_runner != null && _runner.IsRunning && _runner.TryGetPlayerObject(player, out NetworkObject obj) && obj != null)
            {
                NetworkedTraveler traveler = obj.GetComponent<NetworkedTraveler>();
                if (traveler != null)
                {
                    string replicated = traveler.DisplayName.ToString();
                    if (!string.IsNullOrWhiteSpace(replicated))
                    {
                        return replicated;
                    }
                }
            }

            if (player == LocalPlayer)
            {
                return CoastalPlayerProfile.LocalDisplayName;
            }

            return $"P{player.PlayerId}";
        }

        public void ConfigureSceneReferences(
            CoastalSessionConfig config,
            NetworkObject travelerNetPrefab,
            NetworkObject worldRecordNetPrefab,
            GameObject soloTraveler,
            CoastalCamera camera)
        {
            if (config != null) sessionConfig = config;
            if (travelerNetPrefab != null) travelerPrefab = travelerNetPrefab;
            if (worldRecordNetPrefab != null) worldRecordPrefab = worldRecordNetPrefab;
            if (soloTraveler != null) localSoloTraveler = soloTraveler;
            if (camera != null) sceneCamera = camera;
        }

        private void Awake()
        {
            ActiveRoomName = sessionConfig != null
                ? sessionConfig.EffectiveRoomName
                : CoastalSessionConfig.DefaultRoom;

            CacheSceneReferences();
        }

        private void Update()
        {
            if (_runner == null || !_runner.IsRunning)
            {
                return;
            }

            if (State == CoastalSessionState.Connected
                && _runner.IsSharedModeMasterClient
                && CoastalWorldRecord.Active == null
                && CanSpawnOnRunner(_runner))
            {
                EnsureWorldRecordSpawned(_runner);
            }

            BindActiveWorldRecordIfNeeded();
            CheckMasterClientChanged(_runner);
        }

        private void OnDestroy()
        {
            _connectAttemptId++;
            UnbindWorldRecord();

            if (_runner != null)
            {
                NetworkRunner runnerToCleanup = _runner;
                GameObject runnerGo = runnerToCleanup.gameObject;
                _runner = null;

                runnerToCleanup.RemoveCallbacks(this);
                if (runnerToCleanup.IsRunning)
                {
                    runnerToCleanup.Shutdown(destroyGameObject: true);
                }
                else if (runnerGo != null)
                {
                    Destroy(runnerGo);
                }
            }
        }

        public async void JoinSharedRoom(string roomName = null)
        {
            await StartSharedSessionAsync(roomName);
        }

        public async void LeaveSharedRoom()
        {
            await LeaveSessionAndReturnToLocalAsync();
        }

        public async Task<bool> StartSharedSessionAsync(string roomName = null, string region = null)
        {
            if (!CoastalSessionTransitionPolicy.CanStartJoin(State))
            {
                return State == CoastalSessionState.Connected;
            }

            if (!PhotonAppSettings.TryGetGlobal(out PhotonAppSettings globalSettings)
                || globalSettings == null
                || globalSettings.AppSettings == null
                || string.IsNullOrWhiteSpace(globalSettings.AppSettings.AppIdFusion))
            {
                SetState(
                    CoastalSessionState.Error,
                    "Photon AppIdFusion is not configured in Assets/Photon/Fusion/Resources/PhotonAppSettings.asset.");
                return false;
            }

            if (travelerPrefab == null)
            {
                SetState(
                    CoastalSessionState.Error,
                    "NetworkedTraveler prefab is not assigned. Run Tools > Aetherlands > Bake Network Prefabs.");
                return false;
            }

            if (_runner != null)
            {
                CleanupRunnerObject();
            }

            CacheSceneReferences();
            string defaultRoom = sessionConfig != null ? sessionConfig.EffectiveRoomName : CoastalSessionConfig.DefaultRoom;
            ActiveRoomName = CoastalRoomNamePolicy.NormalizeRoomName(roomName, defaultRoom);

            // Keep Unity Multiplayer Play Mode background windows ticking so Fusion does not time out.
            Application.runInBackground = true;

            int attemptId = ++_connectAttemptId;
            _localTravelerSpawnFailed = false;
            _localPlayerJoined = false;
            SetState(CoastalSessionState.Connecting, $"Joining shared room '{ActiveRoomName}'...");

            // Create NetworkRunner on a root GameObject so Fusion's internal DontDestroyOnLoad succeeds without warnings.
            GameObject runnerGo = new GameObject($"FusionRunner_{ActiveRoomName}");

            NetworkRunner runner = runnerGo.AddComponent<NetworkRunner>();
            _runner = runner;
            runner.ProvideInput = true;
            runner.AddCallbacks(this);

            NetworkSceneManagerDefault sceneManager = runnerGo.AddComponent<NetworkSceneManagerDefault>();
            var cloud = new FusionAppSettings();
            globalSettings.AppSettings.CopyTo(cloud);
            string resolvedRegion = !string.IsNullOrWhiteSpace(region)
                ? region.Trim().ToLowerInvariant()
                : (!string.IsNullOrWhiteSpace(PreferredRegion)
                    ? PreferredRegion.Trim().ToLowerInvariant()
                    : "asia");
            cloud.FixedRegion = string.Equals(resolvedRegion, "auto", StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : resolvedRegion;
            cloud.AppVersion = CoastalZoneRoomPolicy.PhotonAppVersion;

            CoastalZoneRoomPolicy.TryParseRoomName(ActiveRoomName, out string parsedChannel, out string parsedZoneId);
            Dictionary<string, SessionProperty> sessionProperties = CoastalZoneRoomPolicy.BuildSessionProperties(
                parsedChannel,
                parsedZoneId,
                cloud.AppVersion);

            StartGameArgs startArgs = new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = ActiveRoomName,
                PlayerCount = MaxPlayers,
                IsOpen = true,
                IsVisible = true,
                SessionProperties = sessionProperties,
                CustomPhotonAppSettings = cloud,
                SceneManager = sceneManager
            };

            StartGameResult result;
            try
            {
                result = await runner.StartGame(startArgs);
            }
            catch (Exception ex)
            {
                if (this == null || !CoastalSessionTransitionPolicy.ShouldReportConnectFailure(attemptId == _connectAttemptId, _isShuttingDown))
                {
                    if (runnerGo != null)
                    {
                        Destroy(runnerGo);
                    }
                    return false;
                }

                CleanupRunnerObject();
                RestoreLocalSoloPlay();
                SetState(CoastalSessionState.Error, $"Failed to join '{ActiveRoomName}': {ex.Message}");
                return false;
            }

            if (this == null || attemptId != _connectAttemptId || _runner != runner)
            {
                if (runnerGo != null && _runner != runner)
                {
                    Destroy(runnerGo);
                }
                return false;
            }

            if (!result.Ok)
            {
                if (!CoastalSessionTransitionPolicy.ShouldReportConnectFailure(attemptId == _connectAttemptId, _isShuttingDown))
                {
                    return false;
                }

                string detail = string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? result.ShutdownReason.ToString()
                    : $"{result.ShutdownReason}: {result.ErrorMessage.Trim()}";
                string message = $"Failed to join '{ActiveRoomName}' ({detail}).";
                CleanupRunnerObject();
                RestoreLocalSoloPlay();
                SetState(CoastalSessionState.Error, message);
                return false;
            }

            if (CanSpawnOnRunner(runner))
            {
                if (runner.IsSharedModeMasterClient)
                {
                    EnsureWorldRecordSpawned(runner);
                }

                BindActiveWorldRecordIfNeeded();

                if (!_localTravelerSpawnFailed && _localTraveler == null)
                {
                    TrySpawnLocalTraveler(runner, runner.LocalPlayer);
                }
            }
            else
            {
                BindActiveWorldRecordIfNeeded();
            }

            if (_localTravelerSpawnFailed)
            {
                string errorMsg = string.IsNullOrWhiteSpace(LastStatusMessage)
                    ? "Runner.Spawn returned null for NetworkedTraveler."
                    : LastStatusMessage;
                _isShuttingDown = true;
                try
                {
                    await runner.Shutdown(destroyGameObject: false);
                }
                finally
                {
                    _isShuttingDown = false;
                    CleanupRunnerObject();
                    RestoreLocalSoloPlay();
                    SetState(CoastalSessionState.Error, errorMsg);
                }

                return false;
            }

            _lastMasterClient = runner.GetMasterClient();
            SetState(CoastalSessionState.Connected, $"Connected to '{ActiveRoomName}' (Shared Mode).");
            return true;
        }

        public async Task LeaveSessionAndReturnToLocalAsync()
        {
            _connectAttemptId++;

            if (_runner == null)
            {
                RestoreLocalSoloPlay();
                SetState(CoastalSessionState.LocalSolo, "Local solo play active.");
                return;
            }

            if (_isShuttingDown)
            {
                return;
            }

            _isShuttingDown = true;
            SetState(CoastalSessionState.Disconnecting, "Leaving shared room...");

            NetworkRunner runnerToStop = _runner;
            try
            {
                await runnerToStop.Shutdown(destroyGameObject: false);
            }
            finally
            {
                _isShuttingDown = false;
                CleanupRunnerObject();
                if (this != null)
                {
                    RestoreLocalSoloPlay();
                    SetState(CoastalSessionState.LocalSolo, "Returned to local solo play.");
                }
            }
        }

        #region INetworkRunnerCallbacks

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _runner)
            {
                return;
            }

            if (!player.IsNone && player == runner.LocalPlayer)
            {
                _localPlayerJoined = true;
            }

            CheckMasterClientChanged(runner);

            if (runner.IsSharedModeMasterClient && CanSpawnOnRunner(runner))
            {
                EnsureWorldRecordSpawned(runner);
            }

            BindActiveWorldRecordIfNeeded();

            if (!TrySpawnLocalTraveler(runner, player))
            {
                return;
            }

            OnPlayerJoinedRoom?.Invoke(player);
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _runner)
            {
                return;
            }

            CheckMasterClientChanged(runner);
            OnPlayerLeftRoom?.Invoke(player);
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            if (runner != _runner)
            {
                return;
            }

            // While Connecting, StartSharedSessionAsync handles !result.Ok with the full error detail.
            if (State == CoastalSessionState.Connecting && !_isShuttingDown)
            {
                LastStatusMessage = $"Session ended while connecting: {shutdownReason}";
                return;
            }

            bool wasExpected = _isShuttingDown || shutdownReason == ShutdownReason.Ok;
            CleanupRunnerObject();
            RestoreLocalSoloPlay();

            if (wasExpected)
            {
                SetState(CoastalSessionState.LocalSolo, "Local solo play active.");
            }
            else
            {
                SetState(CoastalSessionState.Error, $"Session ended: {shutdownReason}");
            }
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
            if (runner != _runner)
            {
                return;
            }

            if (State == CoastalSessionState.Connecting)
            {
                LastStatusMessage = $"Connect failed ({reason}).";
                return;
            }

            CleanupRunnerObject();
            RestoreLocalSoloPlay();
            SetState(CoastalSessionState.Error, $"Connect failed ({reason}).");
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            if (runner != _runner)
            {
                return;
            }

            LastStatusMessage = $"Disconnected from server: {reason}";
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            if (runner != _runner)
            {
                return;
            }

            LastStatusMessage = $"Connected to '{ActiveRoomName}'.";
        }

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
#pragma warning disable CS0618
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }

        #endregion

        private bool CanSpawnOnRunner(NetworkRunner runner)
        {
            return _localPlayerJoined
                && runner != null
                && runner.IsRunning
                && runner.CanSpawn
                && !runner.LocalPlayer.IsNone;
        }

        private bool TrySpawnLocalTraveler(NetworkRunner runner, PlayerRef player)
        {
            if (!CanSpawnOnRunner(runner))
            {
                return true;
            }

            bool hasExisting = runner.TryGetPlayerObject(player, out NetworkObject existingObj) && existingObj != null;
            if (!CoastalSpawnPolicy.ShouldSpawnForJoinedPlayer(
                player.RawEncoded,
                runner.LocalPlayer.RawEncoded,
                hasExisting))
            {
                return true;
            }

            int peerSlot = Mathf.Max(0, PeerCount - 1);
            Vector3? resolvedOrigin = PendingArrivalSpawnPosition;
            if (!resolvedOrigin.HasValue)
            {
                resolvedOrigin = CustomSpawnOriginResolver?.Invoke();
            }
            if (!resolvedOrigin.HasValue && localSoloTraveler != null)
            {
                resolvedOrigin = localSoloTraveler.transform.position;
            }

            Vector3 spawnPos;
            if (resolvedOrigin.HasValue)
            {
                spawnPos = resolvedOrigin.Value + CoastalZoneRoomPolicy.GetPortalSpawnOffset(peerSlot);
            }
            else
            {
                spawnPos = sessionConfig != null
                    ? sessionConfig.ComputeSpawnPosition(peerSlot)
                    : CoastalSpawnPolicy.ComputeSpawnPosition(new Vector3(0f, 0.015f, 0.9f), peerSlot, 0.85f);
            }

            NetworkObject spawned = runner.Spawn(travelerPrefab, spawnPos, Quaternion.identity, player);
            if (spawned == null)
            {
                _localTravelerSpawnFailed = true;
                LastStatusMessage = "Runner.Spawn returned null for NetworkedTraveler.";
                if (State != CoastalSessionState.Connecting)
                {
                    SetState(CoastalSessionState.Error, LastStatusMessage);
                }
                return false;
            }

            runner.SetPlayerObject(player, spawned);

            _localTraveler = spawned.GetComponent<NetworkedTraveler>();
            if (_localTraveler != null)
            {
                _localTraveler.ForceSnapLocalPosition(spawnPos);
                _localTraveler.SetDisplayName(CoastalPlayerProfile.LocalDisplayName);
                DisableLocalSoloAvatar();
                if (sceneCamera != null)
                {
                    _localTraveler.BindCamera(sceneCamera);
                }

                ApplyVersionGateToLocalTraveler();
                OnLocalTravelerSpawned?.Invoke(_localTraveler);
            }

            return true;
        }

        private void EnsureWorldRecordSpawned(NetworkRunner runner)
        {
            if (CoastalWorldRecord.Active != null || worldRecordPrefab == null || !CanSpawnOnRunner(runner))
            {
                return;
            }

            NetworkObject recordObj = runner.Spawn(worldRecordPrefab, Vector3.zero, Quaternion.identity);
            if (recordObj != null)
            {
                CoastalWorldRecord record = recordObj.GetComponent<CoastalWorldRecord>();
                if (record != null && sessionConfig != null)
                {
                    record.Configure(sessionConfig);
                }

                BindActiveWorldRecordIfNeeded();
            }
        }

        private void BindActiveWorldRecordIfNeeded()
        {
            CoastalWorldRecord active = CoastalWorldRecord.Active;
            if (active == _boundWorldRecord)
            {
                return;
            }

            UnbindWorldRecord();

            _boundWorldRecord = active;
            if (_boundWorldRecord != null)
            {
                if (sessionConfig != null)
                {
                    _boundWorldRecord.Configure(sessionConfig);
                }

                _boundWorldRecord.OnVersionValidated += HandleVersionValidated;
                ApplyVersionGateToLocalTraveler();
            }
        }

        private void UnbindWorldRecord()
        {
            if (_boundWorldRecord != null)
            {
                _boundWorldRecord.OnVersionValidated -= HandleVersionValidated;
                _boundWorldRecord = null;
            }
        }

        private void HandleVersionValidated(CoastalVersionValidationResult result)
        {
            ApplyVersionGateToLocalTraveler();
        }

        private void ApplyVersionGateToLocalTraveler()
        {
            if (_localTraveler == null)
            {
                return;
            }

            CoastalWorldRecord record = CoastalWorldRecord.Active;
            bool allowInteraction = worldRecordPrefab == null
                || (record != null && record.IsInteractionAllowed);
            _localTraveler.SetInteractionEnabled(allowInteraction);
        }

        private void CheckMasterClientChanged(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning)
            {
                return;
            }

            PlayerRef currentMaster = runner.GetMasterClient();
            if (currentMaster == _lastMasterClient)
            {
                return;
            }

            _lastMasterClient = currentMaster;
            if (CoastalWorldRecord.Active != null)
            {
                CoastalWorldRecord.Active.NotifyMasterClientChanged();
            }

            OnMasterClientChanged?.Invoke(currentMaster);
        }

        private void CacheSceneReferences()
        {
            if (sceneCamera == null)
            {
                sceneCamera = FindFirstObjectByType<CoastalCamera>();
            }

            if (localSoloTraveler == null)
            {
                TravelerMotor existingMotor = FindFirstObjectByType<TravelerMotor>();
                if (existingMotor != null && existingMotor.GetComponent<NetworkObject>() == null)
                {
                    localSoloTraveler = existingMotor.gameObject;
                }
            }

            if (_savedSoloCameraTarget == null && sceneCamera != null && sceneCamera.target != null)
            {
                _savedSoloCameraTarget = sceneCamera.target;
            }
        }

        private void DisableLocalSoloAvatar()
        {
            if (localSoloTraveler != null && localSoloTraveler.activeSelf)
            {
                localSoloTraveler.SetActive(false);
            }
        }

        private void RestoreLocalSoloPlay()
        {
            _localTraveler = null;

            if (localSoloTraveler != null && !localSoloTraveler.activeSelf)
            {
                localSoloTraveler.SetActive(true);
            }

            if (sceneCamera != null)
            {
                if (localSoloTraveler != null)
                {
                    sceneCamera.target = localSoloTraveler.transform;
                }
                else if (_savedSoloCameraTarget != null)
                {
                    sceneCamera.target = _savedSoloCameraTarget;
                }
            }
        }

        private void CleanupRunnerObject()
        {
            UnbindWorldRecord();
            _lastMasterClient = PlayerRef.None;
            _localPlayerJoined = false;

            if (_runner != null)
            {
                _runner.RemoveCallbacks(this);
                GameObject runnerGo = _runner.gameObject;
                _runner = null;
                if (runnerGo != null)
                {
                    Destroy(runnerGo);
                }
            }
        }

        private void SetState(CoastalSessionState state, string statusMessage)
        {
            State = state;
            LastStatusMessage = statusMessage;
            OnStateChanged?.Invoke(state);
        }
    }
}
