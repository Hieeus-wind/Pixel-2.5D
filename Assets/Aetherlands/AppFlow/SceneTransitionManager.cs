using System;
using System.Collections;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Vitals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherlands.AppFlow
{
    /// <summary>
    /// Coordinates scene transitions across 00_Bootstrap -> 01_Auth -> 02_Character -> 03_ServerLobby
    /// -> 10_CoastalCrossing <-> 11_CoastalVillage with auto-save, clean Fusion room switching,
    /// and loading status events for LoadingScreenOverlay.
    /// </summary>
    public sealed class SceneTransitionManager : MonoBehaviour
    {
        const float FadeInLeadSeconds = 0.24f;
        const float MinDisplaySeconds = 0.38f;

        public bool IsTransitioning { get; private set; }
        public string LoadingStatus { get; private set; } = string.Empty;
        public float LoadingProgress { get; private set; }

        public event Action<bool, string, float> OnLoadingStateChanged;

        public void LoadSceneSimple(string sceneName, string statusLabel = "Loading...")
        {
            if (IsTransitioning || string.IsNullOrWhiteSpace(sceneName)) return;
            StartCoroutine(LoadSceneSimpleRoutine(sceneName, statusLabel));
        }

        public void TravelToZone(string targetZoneId, string targetPortalId)
        {
            if (IsTransitioning) return;
            string cleanZone = CoastalZoneRoomPolicy.SanitizeZoneId(targetZoneId);
            string sceneName = ZoneRegistry.ResolveSceneName(cleanZone);
            StartCoroutine(TravelToZoneRoutine(cleanZone, targetPortalId, sceneName));
        }

        public void ReturnToLobbyFromGameplay()
        {
            if (IsTransitioning) return;
            StartCoroutine(LeaveGameplayToSceneRoutine(AppSceneNames.ServerLobby, "Saving character and returning to Server Lobby..."));
        }

        public void ReturnToCharacterSelectFromGameplay()
        {
            if (IsTransitioning) return;
            StartCoroutine(LeaveGameplayToSceneRoutine(AppSceneNames.Character, "Saving character..."));
        }

        IEnumerator LoadSceneSimpleRoutine(string sceneName, string statusLabel)
        {
            IsTransitioning = true;
            float startTime = Time.unscaledTime;
            Notify(true, statusLabel, 0.08f);
            yield return WaitFadeInLead();

            var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op != null)
            {
                while (!op.isDone)
                {
                    Notify(true, statusLabel, Mathf.Clamp01(0.15f + op.progress * 0.80f));
                    yield return null;
                }
            }

            Notify(true, statusLabel, 1f);
            yield return WaitMinDisplay(startTime);
            yield return null;
            IsTransitioning = false;
            Notify(false, string.Empty, 1f);
        }

        IEnumerator LeaveGameplayToSceneRoutine(string targetScene, string statusLabel)
        {
            IsTransitioning = true;
            float startTime = Time.unscaledTime;
            Notify(true, statusLabel, 0.10f);
            yield return WaitFadeInLead();

            SaveLiveGameplayState(null, null);

            var runner = FindFirstObjectByType<CoastalSessionRunner>();
            if (runner != null && (runner.IsInSharedRoom || runner.State == CoastalSessionState.Connecting))
            {
                Notify(true, "Disconnecting from shared room...", 0.35f);
                var task = runner.LeaveSessionAndReturnToLocalAsync();
                while (task != null && !task.IsCompleted)
                {
                    yield return null;
                }
            }

            var op = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Single);
            if (op != null)
            {
                while (!op.isDone)
                {
                    Notify(true, statusLabel, Mathf.Clamp01(0.45f + op.progress * 0.50f));
                    yield return null;
                }
            }

            Notify(true, statusLabel, 1f);
            yield return WaitMinDisplay(startTime);
            yield return null;
            IsTransitioning = false;
            Notify(false, string.Empty, 1f);
        }

        IEnumerator TravelToZoneRoutine(string targetZoneId, string targetPortalId, string sceneName)
        {
            IsTransitioning = true;
            float startTime = Time.unscaledTime;
            var session = AppSessionRoot.EnsureInitialized();
            string zoneTitle = ZoneRegistry.ResolveDisplayName(targetZoneId);

            Notify(true, $"Saving character before entering {zoneTitle}...", 0.10f);
            yield return WaitFadeInLead();

            SaveLiveGameplayState(targetZoneId, targetPortalId);

            session.ActiveZoneId = targetZoneId;
            session.PendingPortalId = string.IsNullOrWhiteSpace(targetPortalId) ? "default" : targetPortalId;

            var runner = FindFirstObjectByType<CoastalSessionRunner>();
            if (runner != null && (runner.IsInSharedRoom || runner.State == CoastalSessionState.Connecting))
            {
                Notify(true, "Switching shared zone room...", 0.35f);
                var leaveTask = runner.LeaveSessionAndReturnToLocalAsync();
                while (leaveTask != null && !leaveTask.IsCompleted)
                {
                    yield return null;
                }
            }

            Notify(true, $"Loading {zoneTitle}...", 0.55f);
            var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op != null)
            {
                while (!op.isDone)
                {
                    Notify(true, $"Loading {zoneTitle}...", Mathf.Clamp01(0.55f + op.progress * 0.35f));
                    yield return null;
                }
            }

            yield return null;
            ApplyArrivalSetup(session, targetZoneId, targetPortalId);

            if (session.IsMultiplayerMode)
            {
                var nextRunner = FindFirstObjectByType<CoastalSessionRunner>();
                if (nextRunner != null)
                {
                    var arrivalSpawn = ZoneSpawnPoint.FindBest(targetPortalId);
                    if (arrivalSpawn != null)
                    {
                        nextRunner.PendingArrivalSpawnPosition = arrivalSpawn.transform.position;
                    }

                    string roomName = CoastalZoneRoomPolicy.BuildRoomName(session.ActiveChannelName, targetZoneId);
                    if (!string.IsNullOrWhiteSpace(session.ActiveRegion))
                    {
                        nextRunner.PreferredRegion = session.ActiveRegion;
                    }
                    Notify(true, $"Joining {session.ActiveChannelName} ({zoneTitle})...", 0.92f);
                    var joinTask = nextRunner.StartSharedSessionAsync(roomName, session.ActiveRegion);
                    float waitTimeout = 8f;
                    while (joinTask != null && !joinTask.IsCompleted && waitTimeout > 0f)
                    {
                        waitTimeout -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }

            Notify(true, $"Entering {zoneTitle}...", 1f);
            yield return WaitMinDisplay(startTime);
            IsTransitioning = false;
            Notify(false, string.Empty, 1f);
        }

        static IEnumerator WaitFadeInLead()
        {
            if (IsAutomatedTestEnvironment()) yield break;
            float elapsed = 0f;
            while (elapsed < FadeInLeadSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        static IEnumerator WaitMinDisplay(float startTime)
        {
            if (IsAutomatedTestEnvironment()) yield break;
            while (Time.unscaledTime - startTime < MinDisplaySeconds)
            {
                yield return null;
            }
        }

        static bool IsAutomatedTestEnvironment()
        {
            return GameObject.Find("Code-based tests runner") != null;
        }

        public static void SaveLiveGameplayState(string overrideZoneId, string overridePortalId)
        {
            var session = AppSessionRoot.Instance;
            if (session == null) return;

            var inventory = FindFirstObjectByType<PlayerInventory>();
            var vitals = FindFirstObjectByType<PlayerVitals>();
            string zoneId = string.IsNullOrWhiteSpace(overrideZoneId) ? session.ActiveZoneId : overrideZoneId;
            session.SaveActiveCharacterFromLive(inventory, vitals, zoneId, overridePortalId);
        }

        public static void ApplyArrivalSetup(AppSessionRoot session, string zoneId, string portalId)
        {
            if (session == null) return;
            var inventory = FindFirstObjectByType<PlayerInventory>();
            var vitals = FindFirstObjectByType<PlayerVitals>();
            var soloView = FindFirstObjectByType<TravelerView>();

            session.ApplyActiveCharacterToLive(inventory, vitals, soloView);

            var spawn = ZoneSpawnPoint.FindBest(portalId);
            if (spawn != null && soloView != null)
            {
                var cc = soloView.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                soloView.transform.position = spawn.transform.position;
                if (cc != null) cc.enabled = true;
                soloView.SetFacing(spawn.facingDirection);
            }
        }

        void Notify(bool visible, string status, float progress)
        {
            LoadingStatus = status;
            LoadingProgress = progress;
            OnLoadingStateChanged?.Invoke(visible, status, progress);
        }
    }
}
