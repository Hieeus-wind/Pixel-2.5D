using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;

namespace Aetherlands.Networking
{
    public sealed class LobbyRoomEntry
    {
        public string RoomName;
        public string ChannelName;
        public string ZoneId;
        public int PlayerCount;
        public int MaxPlayers;
        public bool IsOpen;
    }

    /// <summary>
    /// Lightweight Photon Fusion 2 Shared Lobby browser used by 03_ServerLobby
    /// to list live Shared Mode rooms and allow region switching.
    /// </summary>
    public sealed class CoastalLobbyBrowser : MonoBehaviour, INetworkRunnerCallbacks
    {
        public const string SharedAppVersion = CoastalZoneRoomPolicy.PhotonAppVersion;

        NetworkRunner _runner;
        readonly List<LobbyRoomEntry> _rooms = new List<LobbyRoomEntry>();
        bool _isConnecting;
        string _activeRegion = "asia";

        public IReadOnlyList<LobbyRoomEntry> Rooms => _rooms;
        public bool IsConnectedToLobby => _runner != null && _runner.IsRunning;
        public bool IsConnecting => _isConnecting;
        public string ActiveRegion => _activeRegion;
        public string StatusMessage { get; private set; } = "Ready to browse rooms.";

        public event Action<IReadOnlyList<LobbyRoomEntry>> OnRoomsUpdated;
        public event Action<string> OnStatusChanged;

        public async Task ConnectToLobbyAsync(string region)
        {
            bool isAutoOrEmpty = string.IsNullOrWhiteSpace(region)
                || string.Equals(region.Trim(), "auto", StringComparison.OrdinalIgnoreCase);
            _activeRegion = isAutoOrEmpty ? "auto" : region.Trim().ToLowerInvariant();
            await ShutdownAsync();

            if (!PhotonAppSettings.TryGetGlobal(out PhotonAppSettings globalSettings) ||
                globalSettings == null ||
                globalSettings.AppSettings == null ||
                string.IsNullOrWhiteSpace(globalSettings.AppSettings.AppIdFusion))
            {
                SetStatus("Photon AppIdFusion is not configured. Solo Play is available.");
                return;
            }

            _isConnecting = true;
            SetStatus($"Connecting to lobby ({_activeRegion})...");

            var runnerObj = new GameObject("LobbyBrowserRunner");
            _runner = runnerObj.AddComponent<NetworkRunner>();
            _runner.AddCallbacks(this);

            var customSettings = globalSettings.AppSettings.GetCopy();
            customSettings.AppVersion = SharedAppVersion;
            customSettings.FixedRegion = isAutoOrEmpty ? string.Empty : _activeRegion;

            var result = await _runner.JoinSessionLobby(SessionLobby.Shared, customAppSettings: customSettings);
            _isConnecting = false;

            if (result.Ok)
            {
                SetStatus($"Connected to {_activeRegion.ToUpperInvariant()} lobby ({_rooms.Count} rooms).");
            }
            else
            {
                SetStatus($"Lobby unavailable: {result.ShutdownReason}. You can still join by channel name or play Solo.");
                await ShutdownAsync();
            }
        }

        public async Task ShutdownAsync()
        {
            if (_runner != null)
            {
                var r = _runner;
                _runner = null;
                try
                {
                    if (r.IsRunning)
                    {
                        await r.Shutdown();
                    }
                }
                catch
                {
                    // Ignore shutdown races during scene exit
                }

                if (r != null)
                {
                    Destroy(r.gameObject);
                }
            }
            _isConnecting = false;
        }

        void OnDestroy()
        {
            if (_runner != null)
            {
                var r = _runner;
                _runner = null;
                if (r.IsRunning) r.Shutdown();
                Destroy(r.gameObject);
            }
        }

        void SetStatus(string msg)
        {
            StatusMessage = msg;
            OnStatusChanged?.Invoke(msg);
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            _rooms.Clear();
            if (sessionList != null)
            {
                for (int i = 0; i < sessionList.Count; i++)
                {
                    var s = sessionList[i];
                    if (s == null || !s.IsValid || !s.IsVisible) continue;

                    CoastalZoneRoomPolicy.TryParseRoomName(s.Name, out string channel, out string zoneId);
                    if (s.Properties != null)
                    {
                        if (s.Properties.TryGetValue(CoastalZoneRoomPolicy.PropChannel, out var chProp) && chProp != null)
                        {
                            string chStr = (string)chProp;
                            if (!string.IsNullOrWhiteSpace(chStr)) channel = chStr;
                        }
                        if (s.Properties.TryGetValue(CoastalZoneRoomPolicy.PropZone, out var znProp) && znProp != null)
                        {
                            string znStr = (string)znProp;
                            if (!string.IsNullOrWhiteSpace(znStr)) zoneId = znStr;
                        }
                    }

                    _rooms.Add(new LobbyRoomEntry
                    {
                        RoomName = s.Name,
                        ChannelName = channel,
                        ZoneId = zoneId,
                        PlayerCount = s.PlayerCount,
                        MaxPlayers = s.MaxPlayers > 0 ? s.MaxPlayers : 8,
                        IsOpen = s.IsOpen
                    });
                }
            }

            SetStatus($"Connected to {_activeRegion.ToUpperInvariant()} lobby ({_rooms.Count} active rooms).");
            OnRoomsUpdated?.Invoke(_rooms);
        }

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            // ShutdownAsync() clears _runner before shutting down, so only unexpected drops get here.
            if (runner == null || runner != _runner)
            {
                return;
            }

            HandleUnexpectedLobbyLoss($"Lobby connection lost ({shutdownReason}).");
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            if (runner == null || runner != _runner)
            {
                return;
            }

            HandleUnexpectedLobbyLoss($"Disconnected from lobby ({reason}).");
        }

        void HandleUnexpectedLobbyLoss(string reasonText)
        {
            NetworkRunner lost = _runner;
            _runner = null;
            _isConnecting = false;

            // Destroy is deferred to end of frame, so it is safe inside Fusion's own callback.
            if (lost != null)
            {
                Destroy(lost.gameObject);
            }

            // Stale rooms would still look joinable, so clear them before telling the UI.
            _rooms.Clear();
            OnRoomsUpdated?.Invoke(_rooms);
            SetStatus($"{reasonText} Press Refresh to retry, or play Solo.");
        }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
#pragma warning disable CS0618
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }
}
