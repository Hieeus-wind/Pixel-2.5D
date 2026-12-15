using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Aetherlands.AppFlow;
using Aetherlands.Character;
using Aetherlands.Coast;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Integration;
using Aetherlands.Networking;
using Aetherlands.Persistence;
using Aetherlands.UI;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Aetherlands.Coast.PlayTests
{
    /// <summary>
    /// Live 2-Machine Cross-Scene PlayMode Test Suite for Aetherlands (Photon Fusion 2.1.3 Shared Mode).
    /// Verifies that 2 completely separate real machines (isolated profile directories, accounts,
    /// custom characters, and independent NetworkRunners) can:
    /// 1) Register separate accounts, create distinct characters, join the same zone room over live
    ///    Photon Cloud Shared Mode, replicate movement/appearance/held-item/chat/bilateral-trade,
    ///    handle staggered zone transitions without ghost players or Master Client crashes, and
    ///    reunite cleanly in the exact same destination zone room across all 4 zones + backtrack.
    /// 2) Drive the real production AppSessionRoot + SceneTransitionManager + CoastalSessionRunner +
    ///    CoastalGameHudController across 03_ServerLobby -> 10_CoastalCrossing -> 11_CoastalVillage ->
    ///    12_WhisperingForest -> 13_SunkenReefArena, ensuring every portal transition shuts down the
    ///    previous NetworkRunner and auto-joins the exact CoastalZoneRoomPolicy destination room.
    /// </summary>
    public sealed class TwoMachineCrossScenePlayTests
    {
        private const string TravelerPrefabPath = "Assets/Aetherlands/Generated/Networking/NetworkedTraveler.prefab";
        private const string WorldRecordPrefabPath = "Assets/Aetherlands/Generated/Networking/CoastalWorldRecord.prefab";
        private const string SessionConfigAssetPath = "Assets/Aetherlands/Generated/Networking/CoastalSessionConfig.asset";
        private const string AppVersion = CoastalZoneRoomPolicy.PhotonAppVersion;

        private static int s_cleanupSceneCounter;

        private readonly List<string> _tempDirectories = new List<string>();
        private readonly List<string> _createdDefaultProfileAccountIds = new List<string>();
        private readonly List<TwoMachineClient> _activeMachines = new List<TwoMachineClient>();
        private readonly List<string> _capturedRuntimeErrors = new List<string>();

        private string _defaultSaveRootDirectory;
        private string _sessionPrefBackupPath;
        private string _sessionPrefBackupContent;
        private bool _hadSessionPrefBeforeTest;
        private bool _captureErrorsActive;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tempDirectories.Clear();
            _createdDefaultProfileAccountIds.Clear();
            _activeMachines.Clear();
            _capturedRuntimeErrors.Clear();

            _defaultSaveRootDirectory = AtomicJsonFileStore.ResolveDefaultProfileDirectory();
            BackupSessionPreference();

            if (AppSessionRoot.Instance != null)
            {
                UnityEngine.Object.Destroy(AppSessionRoot.Instance.gameObject);
                yield return null;
            }

            PlayerCombatController.ExternalUiBlocking = false;
            TravelerKeyboard.EditingChat = false;
            CoastalUiState.Reset();
            CoastalSessionRunner.CustomSpawnOriginResolver = null;
            NetworkedTraveler.LocalPreferredAppearance = CharacterAppearanceData.CreateDefaultTraveler();
            CharacterSpriteCache.Clear();
            WorldNodeStateRegistry.ResetAll();

            Application.logMessageReceived += HandleLogMessage;
            _captureErrorsActive = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_captureErrorsActive)
            {
                Application.logMessageReceived -= HandleLogMessage;
                _captureErrorsActive = false;
            }

            yield return ShutdownAllMachines();

            // 1. Wait for any in-flight CoastalLobbyBrowser JoinSessionLobby to settle before shutting down
            CoastalLobbyBrowser[] lobbyBrowsers = UnityEngine.Object.FindObjectsByType<CoastalLobbyBrowser>(FindObjectsSortMode.None);
            for (int i = 0; i < lobbyBrowsers.Length; i++)
            {
                CoastalLobbyBrowser browser = lobbyBrowsers[i];
                if (browser == null) continue;

                float lobbyWait = 0f;
                while (browser != null && browser.IsConnecting && lobbyWait < 5f)
                {
                    lobbyWait += Time.unscaledDeltaTime;
                    yield return null;
                }

                if (browser != null)
                {
                    Task shutTask = browser.ShutdownAsync();
                    yield return WaitForTask(shutTask, 5f);
                }
            }

            // 2. Cleanly leave any active or connecting CoastalSessionRunner
            CoastalSessionRunner[] sceneRunners = UnityEngine.Object.FindObjectsByType<CoastalSessionRunner>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneRunners.Length; i++)
            {
                CoastalSessionRunner sr = sceneRunners[i];
                if (sr != null && (sr.Runner != null || sr.State == CoastalSessionState.Connecting || sr.State == CoastalSessionState.Connected))
                {
                    Task leaveTask = sr.LeaveSessionAndReturnToLocalAsync();
                    yield return WaitForTask(leaveTask, 6f);
                }
            }

            // 3. Shut down any stray NetworkRunners with destroyGameObject: false, wait until fully stopped, then destroy
            NetworkRunner[] strayRunners = UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
            for (int i = 0; i < strayRunners.Length; i++)
            {
                NetworkRunner stray = strayRunners[i];
                if (stray != null && !stray.IsShutdown)
                {
                    Task shutTask = stray.Shutdown(destroyGameObject: false);
                    yield return WaitForTask(shutTask, 5f);
                }
            }

            float settleElapsed = 0f;
            while (settleElapsed < 1.5f)
            {
                NetworkRunner[] remaining = UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
                bool allStopped = true;
                for (int i = 0; i < remaining.Length; i++)
                {
                    if (remaining[i] != null && (remaining[i].IsRunning || !remaining[i].IsShutdown))
                    {
                        allStopped = false;
                        break;
                    }
                }
                if (allStopped) break;
                settleElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            // Yield 2 extra frames so any pending Fusion async callbacks finish before destroying runner GameObjects
            yield return null;
            yield return null;

            NetworkRunner[] runnersToDestroy = UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
            for (int i = 0; i < runnersToDestroy.Length; i++)
            {
                if (runnersToDestroy[i] != null)
                {
                    UnityEngine.Object.Destroy(runnersToDestroy[i].gameObject);
                }
            }
            yield return null;

            if (AppSessionRoot.Instance != null)
            {
                UnityEngine.Object.Destroy(AppSessionRoot.Instance.gameObject);
                yield return null;
            }

            PlayerCombatController.ExternalUiBlocking = false;
            TravelerKeyboard.EditingChat = false;
            CoastalUiState.Reset();
            CoastalSessionRunner.CustomSpawnOriginResolver = null;
            NetworkedTraveler.LocalPreferredAppearance = CharacterAppearanceData.CreateDefaultTraveler();
            CharacterSpriteCache.Clear();
            WorldNodeStateRegistry.ResetAll();

            CleanupDefaultProfileGuestSaves();
            RestoreSessionPreference();
            CleanupTempDirectories();

            Scene emptyScene = SceneManager.CreateScene("TwoMachine_Empty_" + (++s_cleanupSceneCounter));
            SceneManager.SetActiveScene(emptyScene);

            int loadedCount = SceneManager.sceneCount;
            Scene[] scenesToUnload = new Scene[loadedCount];
            for (int i = 0; i < loadedCount; i++)
            {
                scenesToUnload[i] = SceneManager.GetSceneAt(i);
            }

            for (int i = 0; i < scenesToUnload.Length; i++)
            {
                Scene candidate = scenesToUnload[i];
                if (candidate.IsValid() && candidate.isLoaded && candidate != emptyScene)
                {
                    yield return SceneManager.UnloadSceneAsync(candidate);
                }
            }

            yield return null;
        }

        // =====================================================================
        // TEST 1: 2 INDEPENDENT MACHINES ACROSS ALL 4 ZONES + BACKTRACK
        // =====================================================================
        [UnityTest]
        public IEnumerator TwoMachines_CreateAccountsCharactersAndReuniteAcrossAllFourZones()
        {
            Assert.IsTrue(
                PhotonAppSettings.TryGetGlobal(out PhotonAppSettings globalSettings)
                && globalSettings != null
                && globalSettings.AppSettings != null
                && !string.IsNullOrWhiteSpace(globalSettings.AppSettings.AppIdFusion),
                "Photon AppIdFusion must be configured in Assets/Photon/Fusion/Resources/PhotonAppSettings.asset.");

            NetworkObject travelerPrefab = LoadNetworkPrefab(TravelerPrefabPath);
            NetworkObject worldRecordPrefab = LoadNetworkPrefab(WorldRecordPrefabPath);
            CoastalSessionConfig sessionConfig = LoadSessionConfigAsset(SessionConfigAssetPath);
            Assert.IsNotNull(travelerPrefab, $"Missing NetworkedTraveler prefab at '{TravelerPrefabPath}'.");
            Assert.IsNotNull(worldRecordPrefab, $"Missing CoastalWorldRecord prefab at '{WorldRecordPrefabPath}'.");

            // 1. Provision 2 completely separate machine profile directories, accounts, and custom characters.
            string runTag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string machineADir = CreateTempDirectory("Aetherlands_MachineA_" + runTag);
            string machineBDir = CreateTempDirectory("Aetherlands_MachineB_" + runTag);

            TwoMachineClient machineA = CreateProvisionedMachine(
                machineLabel: "machine_A",
                saveDirectory: machineADir,
                username: "PlayerA_" + runTag,
                password: "StrongPassA!91",
                characterName: "AriaMachineA",
                appearanceSeed: 3107,
                level: 3,
                heldItemId: ItemIds.IronShortsword,
                slotIndex: 0,
                travelerPrefab: travelerPrefab,
                worldRecordPrefab: worldRecordPrefab,
                sessionConfig: sessionConfig);

            TwoMachineClient machineB = CreateProvisionedMachine(
                machineLabel: "machine_B",
                saveDirectory: machineBDir,
                username: "PlayerB_" + runTag,
                password: "StrongPassB!92",
                characterName: "KaelMachineB",
                appearanceSeed: 8821,
                level: 4,
                heldItemId: ItemIds.OakShortbow,
                slotIndex: 1,
                travelerPrefab: travelerPrefab,
                worldRecordPrefab: worldRecordPrefab,
                sessionConfig: sessionConfig);

            _activeMachines.Add(machineA);
            _activeMachines.Add(machineB);

            Assert.AreNotEqual(machineA.ProfileDirectory, machineB.ProfileDirectory, "Machine A and B must have isolated storage directories.");
            Assert.AreNotEqual(machineA.AccountId, machineB.AccountId, "Machine A and B must register distinct AccountIds.");
            Assert.AreNotEqual(
                machineA.Appearance.ComputeStableHash(),
                machineB.Appearance.ComputeStableHash(),
                "Machine A and B must have distinct custom CharacterAppearanceData.");

            // Load a real gameplay scene for activeSceneRef context
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalCrossing);

            // Runtime-only cloned NetworkProjectConfig with PeerModes.Multiple (NEVER modifies NetworkProjectConfig.fusion on disk).
            NetworkProjectConfig multiPeerConfig = CreateRuntimeMultiPeerConfig();
            Application.runInBackground = true;

            string channel = "TwoMach_" + runTag;
            string crossingRoom = CoastalZoneRoomPolicy.BuildRoomName(channel, AppSceneNames.CoastalCrossingId);
            string villageRoom = CoastalZoneRoomPolicy.BuildRoomName(channel, AppSceneNames.CoastalVillageId);
            string forestRoom = CoastalZoneRoomPolicy.BuildRoomName(channel, AppSceneNames.WhisperingForestId);
            string arenaRoom = CoastalZoneRoomPolicy.BuildRoomName(channel, AppSceneNames.SunkenReefArenaId);

            Assert.AreEqual($"{CoastalZoneRoomPolicy.SanitizeChannelName(channel)}__coastal_crossing", crossingRoom);
            Assert.AreEqual($"{CoastalZoneRoomPolicy.SanitizeChannelName(channel)}__coastal_village", villageRoom);
            Assert.AreEqual($"{CoastalZoneRoomPolicy.SanitizeChannelName(channel)}__whispering_forest", forestRoom);
            Assert.AreEqual($"{CoastalZoneRoomPolicy.SanitizeChannelName(channel)}__sunken_reef_arena", arenaRoom);

            // -----------------------------------------------------------------
            // STAGE 1: 10_CoastalCrossing — Both machines join, move, chat, trade
            // -----------------------------------------------------------------
            yield return JoinMachineToZone(machineA, crossingRoom, globalSettings, multiPeerConfig);
            yield return JoinMachineToZone(machineB, crossingRoom, globalSettings, multiPeerConfig);
            yield return WaitForTwoMachinesReunited(machineA, machineB, crossingRoom, "10_CoastalCrossing");

            // Verify names, appearances, levels, and held items replicated to both machines
            yield return WaitUntil(() =>
                HasReplicatedPeerMetadata(machineA.Runner, machineB.CharacterName, machineB.HeldItemId, machineB.Level, machineB.Appearance)
                && HasReplicatedPeerMetadata(machineB.Runner, machineA.CharacterName, machineA.HeldItemId, machineA.Level, machineA.Appearance),
                10f,
                "Machine A and Machine B must observe each other's DisplayName, HeldItemId, Level, and Appearance in 10_CoastalCrossing.");

            // Verify live movement replication from Machine A -> Machine B
            NetworkedTraveler localA = FindLocalTravelerForRunner(machineA.Runner);
            Assert.IsNotNull(localA, "Machine A must have a local NetworkedTraveler in Crossing.");
            Vector3 movedTargetPos = localA.transform.position + new Vector3(1.4f, 0f, 0.8f);
            CharacterController ccA = localA.GetComponent<CharacterController>();
            if (ccA != null) ccA.enabled = false;
            localA.transform.position = movedTargetPos;
            if (ccA != null) ccA.enabled = true;

            yield return WaitUntil(() =>
            {
                NetworkedTraveler proxyAOnB = FindTravelerByNameForRunner(machineB.Runner, machineA.CharacterName);
                if (proxyAOnB == null) return false;
                Vector2 planarDelta = new Vector2(
                    proxyAOnB.NetworkPosition.x - movedTargetPos.x,
                    proxyAOnB.NetworkPosition.z - movedTargetPos.z);
                return planarDelta.magnitude < 0.2f;
            }, 8f, "Machine B should observe Machine A's updated NetworkPosition in 10_CoastalCrossing.");

            // Verify live chat Machine A -> Machine B
            CoastalWorldRecord crossingRecA = FindWorldRecordForRunner(machineA.Runner);
            CoastalWorldRecord crossingRecB = FindWorldRecordForRunner(machineB.Runner);
            Assert.IsNotNull(crossingRecA);
            Assert.IsNotNull(crossingRecB);

            yield return VerifyChatDelivery(crossingRecA, crossingRecB, "CrossingHello_" + runTag, "10_CoastalCrossing");

            // Verify live bilateral trade Machine A <-> Machine B
            yield return VerifyBilateralTrade(machineA, crossingRecA, machineB, crossingRecB);

            // -----------------------------------------------------------------
            // STAGE 2: Staggered Transition 10_CoastalCrossing -> 11_CoastalVillage
            // Machine A crosses FIRST; Machine B stays behind, becomes Master of Crossing,
            // sees no ghost of A; then Machine B crosses SECOND and reunites with A in Village!
            // -----------------------------------------------------------------
            yield return WaitForTask(machineA.LeaveZoneAsync(), 8f);
            yield return JoinMachineToZone(machineA, villageRoom, globalSettings, multiPeerConfig);

            // Verify Machine A is live in Village alone (1 player, 1 traveler, room == villageRoom)
            yield return WaitUntil(() =>
                machineA.Runner != null
                && machineA.Runner.IsRunning
                && machineA.Runner.SessionInfo != null
                && string.Equals(machineA.Runner.SessionInfo.Name, villageRoom, StringComparison.Ordinal)
                && machineA.CountActivePlayers() == 1
                && CountTravelersForRunner(machineA.Runner) == 1
                && IsWorldRecordReady(machineA.Runner),
                12f,
                "Machine A should be cleanly alone in 11_CoastalVillage after leaving Crossing.");

            // Verify Machine B stayed healthy in Crossing, sees 0 ghosts of A (only 1 player & 1 traveler),
            // and took over as Master Client with StateAuthority on Crossing's CoastalWorldRecord!
            yield return WaitUntil(() =>
            {
                if (machineB.Runner == null || !machineB.Runner.IsRunning) return false;
                if (!machineB.Runner.IsSharedModeMasterClient) return false;
                if (machineB.CountActivePlayers() != 1) return false;
                if (CountTravelersForRunner(machineB.Runner) != 1) return false;
                CoastalWorldRecord rec = FindWorldRecordForRunner(machineB.Runner);
                return rec != null && rec.Object != null && rec.Object.IsValid && rec.Object.HasStateAuthority;
            }, 12f, "Machine B must remain healthy in Crossing with 0 ghosts of Machine A and become Master Client.");

            // Now Machine B transitions to 11_CoastalVillage SECOND
            yield return WaitForTask(machineB.LeaveZoneAsync(), 8f);
            yield return JoinMachineToZone(machineB, villageRoom, globalSettings, multiPeerConfig);
            yield return WaitForTwoMachinesReunited(machineA, machineB, villageRoom, "11_CoastalVillage");

            // Verify live chat works after reunion in 11_CoastalVillage
            CoastalWorldRecord villageRecA = FindWorldRecordForRunner(machineA.Runner);
            CoastalWorldRecord villageRecB = FindWorldRecordForRunner(machineB.Runner);
            yield return VerifyChatDelivery(villageRecB, villageRecA, "VillageReunited_" + runTag, "11_CoastalVillage");

            // -----------------------------------------------------------------
            // STAGE 3: Both transition to 12_WhisperingForest
            // Verify reunion, non-Master harvest sync, and co-op combat hit request + dedupe
            // -----------------------------------------------------------------
            yield return WaitForTask(machineA.LeaveZoneAsync(), 8f);
            yield return WaitForTask(machineB.LeaveZoneAsync(), 8f);

            yield return JoinMachineToZone(machineA, forestRoom, globalSettings, multiPeerConfig);
            yield return JoinMachineToZone(machineB, forestRoom, globalSettings, multiPeerConfig);
            yield return WaitForTwoMachinesReunited(machineA, machineB, forestRoom, "12_WhisperingForest");

            CoastalWorldRecord forestRecA = FindWorldRecordForRunner(machineA.Runner);
            CoastalWorldRecord forestRecB = FindWorldRecordForRunner(machineB.Runner);
            Assert.IsTrue(machineA.Runner.IsSharedModeMasterClient, "Machine A joined Forest first and should be Master Client.");
            Assert.IsTrue(forestRecA.Object.HasStateAuthority, "Master Machine A must hold StateAuthority on Forest CoastalWorldRecord.");
            Assert.IsFalse(forestRecB.Object.HasStateAuthority, "Non-Master Machine B must not hold StateAuthority on Forest CoastalWorldRecord.");

            // Machine B harvests forest node slot 2 (maxCharges 3 -> remaining 2) and Machine A observes it
            Assert.IsTrue(
                forestRecB.TryHarvestForestNode(slotIndex: 2, maxCharges: 3, out int predictedRemaining),
                "Non-Master Machine B should submit sequenced ForestNode harvest request cleanly.");
            Assert.AreEqual(2, predictedRemaining);

            yield return WaitUntil(() =>
                forestRecA.TryGetForestNodeCharges(2, out int remA) && remA == 2
                && forestRecB.TryGetForestNodeCharges(2, out int remB) && remB == 2,
                10f,
                "ForestNodeCharges[2] == 2 must sync authoritatively from Master Machine A to both machines.");

            // Machine B submits a co-op combat hit -> Master Machine A receives OnPeerCombatHitRequested (with attackId dedupe)
            int hitEventsReceived = 0;
            PlayerRef lastAttacker = PlayerRef.None;
            byte lastEnemySlot = byte.MaxValue;
            short lastDamage = 0;
            int lastAttackId = 0;

            Action<PlayerRef, byte, short, int> onCombatHit = (attacker, enemySlot, damage, attackId) =>
            {
                hitEventsReceived++;
                lastAttacker = attacker;
                lastEnemySlot = enemySlot;
                lastDamage = damage;
                lastAttackId = attackId;
            };
            forestRecA.OnPeerCombatHitRequested += onCombatHit;
            try
            {
                NetworkedTraveler localB = FindLocalTravelerForRunner(machineB.Runner);
                Assert.IsNotNull(localB, "Machine B must have a local NetworkedTraveler in Forest.");

                Assert.IsTrue(localB.SubmitCombatHit(enemySlot: 1, damage: 28, attackId: 5001),
                    "Machine B should submit co-op combat hit.");

                yield return WaitUntil(() => hitEventsReceived == 1, 8f,
                    "Master Machine A must receive OnPeerCombatHitRequested from Machine B.");
                Assert.AreEqual(machineB.Runner.LocalPlayer, lastAttacker);
                Assert.AreEqual((byte)1, lastEnemySlot);
                Assert.AreEqual((short)28, lastDamage);
                Assert.AreEqual(5001, lastAttackId);

                // Duplicate attackId 5001 must be deduplicated; new attackId 5002 must fire
                Assert.IsTrue(localB.SubmitCombatHit(enemySlot: 1, damage: 28, attackId: 5001));
                Assert.IsTrue(localB.SubmitCombatHit(enemySlot: 1, damage: 30, attackId: 5002));

                yield return WaitUntil(() => hitEventsReceived == 2 && lastAttackId == 5002, 8f,
                    "Master Machine A must deduplicate attackId 5001 and process attackId 5002.");
                Assert.AreEqual(2, hitEventsReceived, "Duplicate attackId 5001 must not fire a second hit event.");
            }
            finally
            {
                forestRecA.OnPeerCombatHitRequested -= onCombatHit;
            }

            // -----------------------------------------------------------------
            // STAGE 4: Both transition to 13_SunkenReefArena
            // Verify reunion & idempotent Boss EncounterGrant ledger
            // -----------------------------------------------------------------
            yield return WaitForTask(machineA.LeaveZoneAsync(), 8f);
            yield return WaitForTask(machineB.LeaveZoneAsync(), 8f);

            yield return JoinMachineToZone(machineA, arenaRoom, globalSettings, multiPeerConfig);
            yield return JoinMachineToZone(machineB, arenaRoom, globalSettings, multiPeerConfig);
            yield return WaitForTwoMachinesReunited(machineA, machineB, arenaRoom, "13_SunkenReefArena");

            CoastalWorldRecord arenaRecA = FindWorldRecordForRunner(machineA.Runner);
            CoastalWorldRecord arenaRecB = FindWorldRecordForRunner(machineB.Runner);
            int bossEncounterId = 6100;
            int playerAId = machineA.Runner.LocalPlayer.PlayerId;
            int playerBId = machineB.Runner.LocalPlayer.PlayerId;

            Assert.IsTrue(arenaRecA.TryRecordEncounterGrant(bossEncounterId, playerAId),
                "Master Machine A should record first Boss EncounterGrant for Machine A.");
            Assert.IsTrue(arenaRecA.TryRecordEncounterGrant(bossEncounterId, playerBId),
                "Master Machine A should record first Boss EncounterGrant for Machine B.");
            Assert.IsFalse(arenaRecA.TryRecordEncounterGrant(bossEncounterId, playerAId),
                "Duplicate Boss EncounterGrant for Machine A must be rejected.");
            Assert.IsFalse(arenaRecA.TryRecordEncounterGrant(bossEncounterId, playerBId),
                "Duplicate Boss EncounterGrant for Machine B must be rejected.");
            Assert.IsFalse(arenaRecB.TryRecordEncounterGrant(bossEncounterId, playerBId),
                "Non-Master Machine B must not be allowed to write EncounterGrants.");

            yield return WaitUntil(() =>
                arenaRecB.HasEncounterGrant(bossEncounterId, playerAId)
                && arenaRecB.HasEncounterGrant(bossEncounterId, playerBId),
                8f,
                "Boss EncounterGrants for both Machine A and Machine B must replicate to Machine B.");

            // -----------------------------------------------------------------
            // STAGE 5: Both backtrack to 11_CoastalVillage
            // Verify clean reunion with 0 leaked runners and 0 runtime errors
            // -----------------------------------------------------------------
            yield return WaitForTask(machineA.LeaveZoneAsync(), 8f);
            yield return WaitForTask(machineB.LeaveZoneAsync(), 8f);

            yield return JoinMachineToZone(machineA, villageRoom, globalSettings, multiPeerConfig);
            yield return JoinMachineToZone(machineB, villageRoom, globalSettings, multiPeerConfig);
            yield return WaitForTwoMachinesReunited(machineA, machineB, villageRoom, "11_CoastalVillage (backtrack)");

            // Verify exactly 2 live NetworkRunners exist (Machine A & Machine B) — zero leaked runners from prior zones
            NetworkRunner[] liveRunners = UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
            Assert.AreEqual(2, liveRunners.Length, "Exactly 2 NetworkRunners should exist (0 leaked runners from prior zones).");

            // Cleanly shut down both machines and assert 0 runners remain
            yield return ShutdownAllMachines();
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None).Length,
                "0 NetworkRunners should remain after both machines disconnect.");

            AssertNoRuntimeErrors("TwoMachines_CreateAccountsCharactersAndReuniteAcrossAllFourZones");
        }

        // =====================================================================
        // TEST 2: REAL PRODUCTION SCENE TRANSITIONS AUTO-JOIN EXACT ZONE ROOMS
        // =====================================================================
        [UnityTest]
        public IEnumerator RealSceneTransition_AutoJoinsDestinationZoneRoomWithoutSplittingSession()
        {
            Assert.IsTrue(
                PhotonAppSettings.TryGetGlobal(out PhotonAppSettings globalSettings)
                && globalSettings != null
                && globalSettings.AppSettings != null
                && !string.IsNullOrWhiteSpace(globalSettings.AppSettings.AppIdFusion),
                "Photon AppIdFusion must be configured in Assets/Photon/Fusion/Resources/PhotonAppSettings.asset.");

            // 1. Load 03_ServerLobby and initialize AppSessionRoot with an isolated guest account + custom character
            yield return LoadSceneSingleAndSettle(AppSceneNames.ServerLobby);

            AppSessionRoot session = AppSessionRoot.EnsureInitialized();
            Assert.IsNotNull(session, "AppSessionRoot must be initialized in 03_ServerLobby.");
            Assert.IsNotNull(session.Transitions, "AppSessionRoot.Transitions must be initialized.");

            string runTag = Guid.NewGuid().ToString("N").Substring(0, 6);
            AuthResult guestAuth = session.AuthService.LoginAsGuest("two_mach_real_" + runTag);
            Assert.IsTrue(guestAuth.Success, "Isolated guest login should succeed.");
            _createdDefaultProfileAccountIds.Add(guestAuth.Account.AccountId);

            CharacterAppearanceData customAppearance = CharacterAppearanceData.CreateRandom(5432).Sanitized();
            CharacterSlotData character = CharacterSlotData.CreateNew(0, "PortalTester", customAppearance);
            Assert.IsTrue(session.SaveService.SaveCharacter(guestAuth.Account.AccountId, character));
            session.SetActiveCharacter(character);

            // Wait for ServerLobby's CoastalLobbyBrowser JoinSessionLobby to settle, then shut it down cleanly
            CoastalLobbyBrowser lobbyBrowser = UnityEngine.Object.FindFirstObjectByType<CoastalLobbyBrowser>();
            if (lobbyBrowser != null)
            {
                float lobbyWait = 0f;
                while (lobbyBrowser != null && lobbyBrowser.IsConnecting && lobbyWait < 6f)
                {
                    lobbyWait += Time.unscaledDeltaTime;
                    yield return null;
                }

                if (lobbyBrowser != null)
                {
                    yield return WaitForTask(lobbyBrowser.ShutdownAsync(), 5f);
                    yield return null;
                }
            }

            string testChannel = "RealCh_" + runTag;
            session.IsMultiplayerMode = true;
            session.PersistChannelPreference(testChannel, "asia", AppSceneNames.CoastalCrossingId);

            // 2. 03_ServerLobby -> 10_CoastalCrossing
            session.Transitions.TravelToZone(AppSceneNames.CoastalCrossingId, "default");
            yield return WaitForTransitionComplete(session.Transitions, 15f);
            yield return null;

            string expectedCrossingRoom = CoastalZoneRoomPolicy.BuildRoomName(testChannel, AppSceneNames.CoastalCrossingId);
            NetworkRunner crossingRunner = null;
            yield return VerifyActiveSceneConnectedToExactZoneRoom(
                AppSceneNames.CoastalCrossing,
                expectedCrossingRoom,
                previousRunner: null,
                onResolved: r => crossingRunner = r);

            // 3. 10_CoastalCrossing -> 11_CoastalVillage via the real scene portal
            ZonePortalTrigger toVillagePortal = FindPortalTargetingZone(AppSceneNames.CoastalVillageId);
            Assert.IsNotNull(toVillagePortal, "10_CoastalCrossing must have an unlocked ZonePortalTrigger to coastal_village.");
            Assert.IsFalse(toVillagePortal.isLocked, "Portal to coastal_village must be unlocked.");

            session.Transitions.TravelToZone(toVillagePortal.targetZoneId, toVillagePortal.targetPortalId);
            yield return WaitForTransitionComplete(session.Transitions, 15f);
            yield return null;

            string expectedVillageRoom = CoastalZoneRoomPolicy.BuildRoomName(testChannel, AppSceneNames.CoastalVillageId);
            NetworkRunner villageRunner = null;
            yield return VerifyActiveSceneConnectedToExactZoneRoom(
                AppSceneNames.CoastalVillage,
                expectedVillageRoom,
                previousRunner: crossingRunner,
                onResolved: r => villageRunner = r);

            // 4. 11_CoastalVillage -> 12_WhisperingForest via the real scene portal
            ZonePortalTrigger toForestPortal = FindPortalTargetingZone(AppSceneNames.WhisperingForestId);
            Assert.IsNotNull(toForestPortal, "11_CoastalVillage must have an unlocked ZonePortalTrigger to whispering_forest.");
            Assert.IsFalse(toForestPortal.isLocked, "Portal to whispering_forest must be unlocked.");

            session.Transitions.TravelToZone(toForestPortal.targetZoneId, toForestPortal.targetPortalId);
            yield return WaitForTransitionComplete(session.Transitions, 15f);
            yield return null;

            string expectedForestRoom = CoastalZoneRoomPolicy.BuildRoomName(testChannel, AppSceneNames.WhisperingForestId);
            NetworkRunner forestRunner = null;
            yield return VerifyActiveSceneConnectedToExactZoneRoom(
                AppSceneNames.WhisperingForest,
                expectedForestRoom,
                previousRunner: villageRunner,
                onResolved: r => forestRunner = r);

            // 5. 12_WhisperingForest -> 13_SunkenReefArena via the real M6 Boss Gate portal
            ZonePortalTrigger toArenaPortal = FindPortalTargetingZone(AppSceneNames.SunkenReefArenaId);
            Assert.IsNotNull(toArenaPortal, "12_WhisperingForest must have an unlocked ZonePortalTrigger to sunken_reef_arena.");
            Assert.IsFalse(toArenaPortal.isLocked, "Portal_BossGateM6 to sunken_reef_arena must be unlocked.");

            session.Transitions.TravelToZone(toArenaPortal.targetZoneId, toArenaPortal.targetPortalId);
            yield return WaitForTransitionComplete(session.Transitions, 15f);
            yield return null;

            string expectedArenaRoom = CoastalZoneRoomPolicy.BuildRoomName(testChannel, AppSceneNames.SunkenReefArenaId);
            NetworkRunner arenaRunner = null;
            yield return VerifyActiveSceneConnectedToExactZoneRoom(
                AppSceneNames.SunkenReefArena,
                expectedArenaRoom,
                previousRunner: forestRunner,
                onResolved: r => arenaRunner = r);

            Assert.IsNotNull(arenaRunner, "13_SunkenReefArena must have an active NetworkRunner.");

            // Cleanly leave the final shared room and verify 0 leaked runners
            CoastalSessionRunner finalSessionRunner = UnityEngine.Object.FindFirstObjectByType<CoastalSessionRunner>();
            Assert.IsNotNull(finalSessionRunner);
            yield return WaitForTask(finalSessionRunner.LeaveSessionAndReturnToLocalAsync(), 8f);
            yield return null;

            Assert.AreEqual(CoastalSessionState.LocalSolo, finalSessionRunner.State,
                "Leaving shared room should return cleanly to LocalSolo.");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None).Length,
                "0 NetworkRunners should remain after leaving the final zone.");

            AssertNoRuntimeErrors("RealSceneTransition_AutoJoinsDestinationZoneRoomWithoutSplittingSession");
        }

        // =====================================================================
        // VERIFICATION HELPERS
        // =====================================================================
        private IEnumerator VerifyActiveSceneConnectedToExactZoneRoom(
            string expectedSceneName,
            string expectedRoomName,
            NetworkRunner previousRunner,
            Action<NetworkRunner> onResolved)
        {
            Assert.AreEqual(expectedSceneName, SceneManager.GetActiveScene().name,
                $"Active scene must be '{expectedSceneName}'.");

            CoastalSessionRunner sceneSessionRunner = UnityEngine.Object.FindFirstObjectByType<CoastalSessionRunner>();
            Assert.IsNotNull(sceneSessionRunner, $"Scene '{expectedSceneName}' must contain a CoastalSessionRunner.");

            CoastalGameHudController hud = UnityEngine.Object.FindFirstObjectByType<CoastalGameHudController>();
            Assert.IsNotNull(hud, $"Scene '{expectedSceneName}' must contain a CoastalGameHudController.");

            // Wait in case Photon Cloud join finished slightly after SceneTransitionManager's 8s overlay timeout
            yield return WaitUntil(() =>
                sceneSessionRunner.State == CoastalSessionState.Connected
                || sceneSessionRunner.State == CoastalSessionState.Error,
                15f,
                $"CoastalSessionRunner in '{expectedSceneName}' did not finish connecting (state={sceneSessionRunner.State}, msg='{sceneSessionRunner.LastStatusMessage}').");

            Assert.AreEqual(CoastalSessionState.Connected, sceneSessionRunner.State,
                $"Scene '{expectedSceneName}' must auto-connect to Shared Mode instead of dropping offline/error: '{sceneSessionRunner.LastStatusMessage}'.");
            Assert.IsTrue(sceneSessionRunner.IsInSharedRoom,
                $"Scene '{expectedSceneName}' must be in an active Shared Mode room.");
            Assert.AreEqual(expectedRoomName, sceneSessionRunner.ActiveRoomName,
                $"Scene '{expectedSceneName}' ActiveRoomName must match CoastalZoneRoomPolicy exactly (no random/stale room name).");
            Assert.IsNotNull(sceneSessionRunner.Runner, $"Scene '{expectedSceneName}' must have a live NetworkRunner.");
            Assert.IsTrue(sceneSessionRunner.Runner.IsRunning, $"Scene '{expectedSceneName}' NetworkRunner must be running.");
            Assert.AreEqual(expectedRoomName, sceneSessionRunner.Runner.SessionInfo.Name,
                $"Photon SessionInfo.Name in '{expectedSceneName}' must equal '{expectedRoomName}'.");

            if (previousRunner != null)
            {
                Assert.AreNotSame(previousRunner, sceneSessionRunner.Runner,
                    $"Scene '{expectedSceneName}' must NOT reuse the old zone's NetworkRunner.");
                Assert.IsTrue(previousRunner == null || !previousRunner.IsRunning,
                    $"Old zone's NetworkRunner must be shut down after entering '{expectedSceneName}'.");
            }

            // Ensure no duplicate/leaked NetworkRunners exist across zones
            NetworkRunner[] allRunners = UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
            Assert.AreEqual(1, allRunners.Length,
                $"Expected exactly 1 NetworkRunner in '{expectedSceneName}', but found {allRunners.Length} (leaked runner from previous scene!).");

            // Wait for local networked traveler & world record to be spawned and ready
            yield return WaitUntil(() =>
                sceneSessionRunner.LocalTraveler != null
                && IsWorldRecordReady(sceneSessionRunner.Runner),
                10f,
                $"Scene '{expectedSceneName}' must spawn LocalTraveler and ready CoastalWorldRecord.");

            // Login modal must NOT block gameplay after auto-joining from AppFlow
            Assert.AreNotEqual(CoastalUiModal.Login, hud.ActiveModal,
                $"Login modal must stay closed in '{expectedSceneName}' after auto-joining Shared Mode.");

            onResolved?.Invoke(sceneSessionRunner.Runner);
        }

        private IEnumerator JoinMachineToZone(
            TwoMachineClient machine,
            string roomName,
            PhotonAppSettings globalSettings,
            NetworkProjectConfig multiPeerConfig)
        {
            CoastalZoneRoomPolicy.TryParseRoomName(roomName, out string parsedCh, out string parsedZn);
            Dictionary<string, SessionProperty> sessionProps = CoastalZoneRoomPolicy.BuildSessionProperties(
                parsedCh,
                parsedZn,
                AppVersion);

            FusionAppSettings cloud = new FusionAppSettings();
            globalSettings.AppSettings.CopyTo(cloud);
            cloud.FixedRegion = "asia";
            cloud.AppVersion = AppVersion;

            Vector3 spawnPos = new Vector3(0f, 0.015f, 0.9f) + CoastalZoneRoomPolicy.GetPortalSpawnOffset(machine.SlotIndex);
            Task<StartGameResult> startTask = machine.JoinZoneAsync(
                roomName,
                maxPlayers: 8,
                spawnPos: spawnPos,
                sessionProperties: sessionProps,
                cloudSettings: cloud,
                multiPeerConfig: multiPeerConfig);

            yield return WaitForTask(startTask, 20f);
            Assert.IsTrue(startTask.IsCompleted, $"{machine.MachineLabel} StartGame timed out for '{roomName}'.");
            Assert.IsTrue(startTask.Result.Ok,
                $"{machine.MachineLabel} failed to join '{roomName}': {startTask.Result.ShutdownReason} / {startTask.Result.ErrorMessage}");
        }

        private IEnumerator WaitForTwoMachinesReunited(
            TwoMachineClient machineA,
            TwoMachineClient machineB,
            string expectedRoomName,
            string stageLabel)
        {
            yield return WaitUntil(() =>
            {
                if (machineA.Runner == null || !machineA.Runner.IsRunning) return false;
                if (machineB.Runner == null || !machineB.Runner.IsRunning) return false;
                if (machineA.Runner.SessionInfo == null || machineB.Runner.SessionInfo == null) return false;
                if (!string.Equals(machineA.Runner.SessionInfo.Name, expectedRoomName, StringComparison.Ordinal)) return false;
                if (!string.Equals(machineB.Runner.SessionInfo.Name, expectedRoomName, StringComparison.Ordinal)) return false;
                if (machineA.CountActivePlayers() != 2 || machineB.CountActivePlayers() != 2) return false;
                if (CountTravelersForRunner(machineA.Runner) != 2 || CountTravelersForRunner(machineB.Runner) != 2) return false;
                if (!IsWorldRecordReady(machineA.Runner) || !IsWorldRecordReady(machineB.Runner)) return false;
                return true;
            }, 20f, $"Machine A & Machine B must reunite in exact room '{expectedRoomName}' at {stageLabel} with 2 active players, 2 travelers, and ready CoastalWorldRecord.");

            Assert.AreEqual(expectedRoomName, machineA.Runner.SessionInfo.Name, $"Machine A room mismatch at {stageLabel}.");
            Assert.AreEqual(expectedRoomName, machineB.Runner.SessionInfo.Name, $"Machine B room mismatch at {stageLabel}.");
            Assert.AreEqual(machineA.Runner.SessionInfo.Name, machineB.Runner.SessionInfo.Name,
                $"Machine A and Machine B must be in the EXACT same room at {stageLabel}.");
        }

        private IEnumerator VerifyChatDelivery(
            CoastalWorldRecord senderRecord,
            CoastalWorldRecord receiverRecord,
            string chatBody,
            string stageLabel)
        {
            yield return WaitUntil(() => senderRecord.Ready && receiverRecord.Ready, 8f,
                $"WorldRecords must be Ready before chat at {stageLabel}.");

            senderRecord.Chat(chatBody);

            yield return WaitUntil(() =>
            {
                foreach (string msg in receiverRecord.Messages)
                {
                    if (msg.IndexOf(chatBody, StringComparison.Ordinal) >= 0)
                    {
                        return true;
                    }
                }
                return false;
            }, 8f, $"Receiver machine must observe live chat '{chatBody}' at {stageLabel}.");
        }

        private IEnumerator VerifyBilateralTrade(
            TwoMachineClient machineA,
            CoastalWorldRecord recordA,
            TwoMachineClient machineB,
            CoastalWorldRecord recordB)
        {
            bool tradeCommittedObserved = false;
            Action<PlayerRef, PlayerRef, string, int, string, int> onTrade = (seller, buyer, sItem, sQty, bItem, bQty) =>
            {
                if (seller == machineA.Runner.LocalPlayer && buyer == machineB.Runner.LocalPlayer)
                {
                    tradeCommittedObserved = true;
                }
            };
            recordA.OnTradeCommitted += onTrade;

            try
            {
                yield return WaitUntil(() => recordA.Ready && recordB.Ready, 8f,
                    "Machine A and B WorldRecords must be Ready before bilateral trade.");

                recordA.OfferItem(machineB.Runner.LocalPlayer, ItemIds.SeaShell, 1, ItemIds.TidalPearl, 1);

                List<TradeOfferSnapshot> incomingOnB = new List<TradeOfferSnapshot>();
                yield return WaitUntil(() =>
                {
                    recordB.CopyIncomingOffers(machineB.Runner.LocalPlayer, incomingOnB);
                    return incomingOnB.Count > 0 && recordB.Ready;
                }, 8f, "Machine B should observe incoming trade offer from Machine A.");

                TradeOfferSnapshot offer = incomingOnB[0];
                Assert.AreEqual(machineA.Runner.LocalPlayer, offer.Seller);
                Assert.AreEqual(ItemIds.SeaShell, offer.OfferedItemId);
                Assert.AreEqual(ItemIds.TidalPearl, offer.RequestedItemId);

                recordB.AcceptOffer(offer.Seller, offer.OfferId);

                yield return WaitUntil(() => tradeCommittedObserved, 8f,
                    "Bilateral trade commit event must fire on Machine A.");

                int slotA = recordA.BagIndex(machineA.Runner.LocalPlayer);
                int slotB = recordA.BagIndex(machineB.Runner.LocalPlayer);
                Assert.GreaterOrEqual(slotA, 0);
                Assert.GreaterOrEqual(slotB, 0);
                Assert.AreEqual(2, recordA.Bags[slotA].Shells, "Machine A shells should decrement from 3 to 2.");
                Assert.AreEqual(3, recordA.Bags[slotA].Pearls, "Machine A pearls should increment from 2 to 3.");
                Assert.AreEqual(4, recordA.Bags[slotB].Shells, "Machine B shells should increment from 3 to 4.");
                Assert.AreEqual(1, recordA.Bags[slotB].Pearls, "Machine B pearls should decrement from 2 to 1.");
            }
            finally
            {
                recordA.OnTradeCommitted -= onTrade;
            }
        }

        private TwoMachineClient CreateProvisionedMachine(
            string machineLabel,
            string saveDirectory,
            string username,
            string password,
            string characterName,
            int appearanceSeed,
            int level,
            string heldItemId,
            int slotIndex,
            NetworkObject travelerPrefab,
            NetworkObject worldRecordPrefab,
            CoastalSessionConfig sessionConfig)
        {
            AtomicJsonFileStore store = new AtomicJsonFileStore(saveDirectory);
            LocalJsonSaveService saveService = new LocalJsonSaveService(store);
            LocalJsonAuthService authService = new LocalJsonAuthService(store, saveService);

            AuthResult reg = authService.Register(username, password);
            Assert.IsTrue(reg.Success, $"{machineLabel} account registration failed: {reg.Message}");
            Assert.IsNotNull(reg.Account);

            AuthResult login = authService.Login(username, password, rememberMe: false);
            Assert.IsTrue(login.Success, $"{machineLabel} account login failed: {login.Message}");

            CharacterAppearanceData appearance = CharacterAppearanceData.CreateRandom(appearanceSeed).Sanitized();
            CharacterSlotData slot = CharacterSlotData.CreateNew(0, characterName, appearance);
            Assert.IsTrue(saveService.SaveCharacter(login.Account.AccountId, slot),
                $"{machineLabel} saving custom character '{characterName}' failed.");

            IReadOnlyList<CharacterSlotData> reloaded = saveService.LoadCharacters(login.Account.AccountId);
            Assert.AreEqual(1, reloaded.Count, $"{machineLabel} should reload exactly 1 saved character.");
            Assert.AreEqual(characterName, reloaded[0].DisplayName);
            Assert.AreEqual(appearance, reloaded[0].Appearance);

            return new TwoMachineClient(
                machineLabel: machineLabel,
                profileDirectory: saveDirectory,
                accountId: login.Account.AccountId,
                slotIndex: slotIndex,
                characterName: characterName,
                appearance: appearance,
                level: level,
                heldItemId: heldItemId,
                travelerPrefab: travelerPrefab,
                worldRecordPrefab: worldRecordPrefab,
                sessionConfig: sessionConfig);
        }

        // =====================================================================
        // UTILITY HELPERS
        // =====================================================================
        private static NetworkProjectConfig CreateRuntimeMultiPeerConfig()
        {
            NetworkProjectConfig config = NetworkProjectConfig.Deserialize(
                NetworkProjectConfig.Serialize(NetworkProjectConfig.Global));
            config.PrefabTable = NetworkProjectConfig.Global.PrefabTable;
            config.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            return config;
        }

        private static ZonePortalTrigger FindPortalTargetingZone(string targetZoneId)
        {
            ZonePortalTrigger[] portals = UnityEngine.Object.FindObjectsByType<ZonePortalTrigger>(FindObjectsSortMode.None);
            for (int i = 0; i < portals.Length; i++)
            {
                if (portals[i] != null
                    && string.Equals(portals[i].targetZoneId, targetZoneId, StringComparison.OrdinalIgnoreCase))
                {
                    return portals[i];
                }
            }
            return null;
        }

        private static bool IsWorldRecordReady(NetworkRunner runner)
        {
            CoastalWorldRecord rec = FindWorldRecordForRunner(runner);
            return rec != null && rec.IsInitialized && rec.IsInteractionAllowed && rec.Ready;
        }

        private static CoastalWorldRecord FindWorldRecordForRunner(NetworkRunner runner)
        {
            if (runner == null) return null;
            CoastalWorldRecord[] records = UnityEngine.Object.FindObjectsByType<CoastalWorldRecord>(FindObjectsSortMode.None);
            for (int i = 0; i < records.Length; i++)
            {
                if (records[i] != null && records[i].Runner == runner)
                {
                    return records[i];
                }
            }
            return null;
        }

        private static int CountTravelersForRunner(NetworkRunner runner)
        {
            if (runner == null) return 0;
            NetworkedTraveler[] all = UnityEngine.Object.FindObjectsByType<NetworkedTraveler>(FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].Runner == runner) count++;
            }
            return count;
        }

        private static NetworkedTraveler FindLocalTravelerForRunner(NetworkRunner runner)
        {
            if (runner == null) return null;
            NetworkedTraveler[] all = UnityEngine.Object.FindObjectsByType<NetworkedTraveler>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].Runner == runner && all[i].Object != null && all[i].Object.HasStateAuthority)
                {
                    return all[i];
                }
            }
            return null;
        }

        private static NetworkedTraveler FindTravelerByNameForRunner(NetworkRunner runner, string displayName)
        {
            if (runner == null) return null;
            NetworkedTraveler[] all = UnityEngine.Object.FindObjectsByType<NetworkedTraveler>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null
                    && all[i].Runner == runner
                    && string.Equals(all[i].DisplayName.ToString(), displayName, StringComparison.Ordinal))
                {
                    return all[i];
                }
            }
            return null;
        }

        private static bool HasReplicatedPeerMetadata(
            NetworkRunner observerRunner,
            string expectedName,
            string expectedHeldItem,
            int expectedLevel,
            CharacterAppearanceData expectedAppearance)
        {
            NetworkedTraveler peer = FindTravelerByNameForRunner(observerRunner, expectedName);
            if (peer == null) return false;
            if (peer.NetworkAppearance.IsInitialized == 0) return false;
            if (!string.Equals(peer.NetworkHeldItemId.ToString(), expectedHeldItem, StringComparison.Ordinal)) return false;
            if (peer.NetworkLevel != expectedLevel) return false;

            ulong expectedHash = CharacterAppearanceNet.FromData(expectedAppearance.Sanitized()).ComputeStableHash();
            return peer.NetworkAppearance.ComputeStableHash() == expectedHash;
        }

        private static NetworkObject LoadNetworkPrefab(string assetPath)
        {
#if UNITY_EDITOR
            GameObject prefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            return prefabGo != null ? prefabGo.GetComponent<NetworkObject>() : null;
#else
            return null;
#endif
        }

        private static CoastalSessionConfig LoadSessionConfigAsset(string assetPath)
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(assetPath);
#else
            return null;
#endif
        }

        private static IEnumerator LoadSceneSingleAndSettle(string sceneName)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(op, $"Failed to start async load for scene '{sceneName}'.");
            while (!op.isDone)
            {
                yield return null;
            }
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitForTransitionComplete(SceneTransitionManager transitions, float timeoutSeconds)
        {
            float elapsed = 0f;
            while (transitions != null && transitions.IsTransitioning && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(transitions == null || !transitions.IsTransitioning,
                $"SceneTransitionManager did not finish transitioning within {timeoutSeconds:0.0}s.");
        }

        private static IEnumerator WaitForTask(Task task, float timeoutSeconds)
        {
            if (task == null) yield break;
            float elapsed = 0f;
            while (!task.IsCompleted && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static IEnumerator WaitUntil(Func<bool> predicate, float timeoutSeconds, string failureMessage)
        {
            float elapsed = 0f;
            while (elapsed < timeoutSeconds)
            {
                if (predicate())
                {
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(predicate(), failureMessage);
        }

        private IEnumerator ShutdownAllMachines()
        {
            for (int i = 0; i < _activeMachines.Count; i++)
            {
                if (_activeMachines[i] != null)
                {
                    Task shutTask = _activeMachines[i].LeaveZoneAsync();
                    yield return WaitForTask(shutTask, 6f);
                }
            }
            _activeMachines.Clear();
        }

        private string CreateTempDirectory(string folderName)
        {
            string dir = Path.Combine(Path.GetTempPath(), folderName);
            Directory.CreateDirectory(dir);
            _tempDirectories.Add(dir);
            return dir;
        }

        private void HandleLogMessage(string condition, string stackTrace, UnityEngine.LogType type)
        {
            if (type == UnityEngine.LogType.Error || type == UnityEngine.LogType.Exception || type == UnityEngine.LogType.Assert)
            {
                _capturedRuntimeErrors.Add($"[{type}] {condition}");
            }
        }

        private void AssertNoRuntimeErrors(string context)
        {
            if (_capturedRuntimeErrors.Count > 0)
            {
                Assert.Fail($"{context} captured {_capturedRuntimeErrors.Count} runtime error(s):\n"
                    + string.Join("\n", _capturedRuntimeErrors));
            }
        }

        private void BackupSessionPreference()
        {
            _hadSessionPrefBeforeTest = false;
            _sessionPrefBackupContent = null;
            _sessionPrefBackupPath = string.IsNullOrWhiteSpace(_defaultSaveRootDirectory)
                ? null
                : Path.Combine(_defaultSaveRootDirectory, "session_pref.json");

            if (!string.IsNullOrEmpty(_sessionPrefBackupPath) && File.Exists(_sessionPrefBackupPath))
            {
                try
                {
                    _sessionPrefBackupContent = File.ReadAllText(_sessionPrefBackupPath);
                    _hadSessionPrefBeforeTest = true;
                }
                catch
                {
                    _hadSessionPrefBeforeTest = false;
                }
            }
        }

        private void RestoreSessionPreference()
        {
            if (string.IsNullOrEmpty(_sessionPrefBackupPath)) return;

            try
            {
                if (_hadSessionPrefBeforeTest && _sessionPrefBackupContent != null)
                {
                    File.WriteAllText(_sessionPrefBackupPath, _sessionPrefBackupContent);
                }
                else
                {
                    TryDeleteFile(_sessionPrefBackupPath);
                    TryDeleteFile(_sessionPrefBackupPath + ".bak");
                    TryDeleteFile(_sessionPrefBackupPath + ".tmp");
                }
            }
            catch
            {
                // Best-effort restore.
            }
        }

        private void CleanupDefaultProfileGuestSaves()
        {
            if (string.IsNullOrWhiteSpace(_defaultSaveRootDirectory)) return;

            for (int i = 0; i < _createdDefaultProfileAccountIds.Count; i++)
            {
                string accountId = _createdDefaultProfileAccountIds[i];
                if (string.IsNullOrWhiteSpace(accountId)) continue;
                string baseName = "chars_" + AtomicJsonFileStore.SanitizeFileSegment(accountId) + ".json";
                TryDeleteFile(Path.Combine(_defaultSaveRootDirectory, baseName));
                TryDeleteFile(Path.Combine(_defaultSaveRootDirectory, baseName + ".bak"));
                TryDeleteFile(Path.Combine(_defaultSaveRootDirectory, baseName + ".tmp"));
            }
            _createdDefaultProfileAccountIds.Clear();
        }

        private void CleanupTempDirectories()
        {
            for (int i = 0; i < _tempDirectories.Count; i++)
            {
                try
                {
                    if (Directory.Exists(_tempDirectories[i]))
                    {
                        Directory.Delete(_tempDirectories[i], recursive: true);
                    }
                }
                catch
                {
                    // Best-effort cleanup.
                }
            }
            _tempDirectories.Clear();
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Best-effort cleanup.
            }
        }

        // =====================================================================
        // INDEPENDENT MACHINE CLIENT (CAN LEAVE ONE ZONE & JOIN ANOTHER)
        // =====================================================================
        private sealed class TwoMachineClient : INetworkRunnerCallbacks
        {
            public readonly string MachineLabel;
            public readonly string ProfileDirectory;
            public readonly string AccountId;
            public readonly int SlotIndex;
            public readonly string CharacterName;
            public readonly CharacterAppearanceData Appearance;
            public readonly int Level;
            public readonly string HeldItemId;

            private readonly NetworkObject _travelerPrefab;
            private readonly NetworkObject _worldRecordPrefab;
            private readonly CoastalSessionConfig _sessionConfig;

            private GameObject _runnerGo;
            private Vector3 _spawnPos;
            private bool _localSpawned;
            private bool _worldRecordSpawned;

            public NetworkRunner Runner { get; private set; }
            public Task<StartGameResult> StartTask { get; private set; }

            public TwoMachineClient(
                string machineLabel,
                string profileDirectory,
                string accountId,
                int slotIndex,
                string characterName,
                CharacterAppearanceData appearance,
                int level,
                string heldItemId,
                NetworkObject travelerPrefab,
                NetworkObject worldRecordPrefab,
                CoastalSessionConfig sessionConfig)
            {
                MachineLabel = machineLabel;
                ProfileDirectory = profileDirectory;
                AccountId = accountId;
                SlotIndex = slotIndex;
                CharacterName = characterName;
                Appearance = appearance.Sanitized();
                Level = level;
                HeldItemId = heldItemId;
                _travelerPrefab = travelerPrefab;
                _worldRecordPrefab = worldRecordPrefab;
                _sessionConfig = sessionConfig;
            }

            public Task<StartGameResult> JoinZoneAsync(
                string roomName,
                int maxPlayers,
                Vector3 spawnPos,
                Dictionary<string, SessionProperty> sessionProperties,
                FusionAppSettings cloudSettings,
                NetworkProjectConfig multiPeerConfig)
            {
                _spawnPos = spawnPos;
                _localSpawned = false;
                _worldRecordSpawned = false;

                _runnerGo = new GameObject($"TwoMachineRunner_{MachineLabel}_{roomName}");
                Runner = _runnerGo.AddComponent<NetworkRunner>();
                Runner.ProvideInput = true;
                Runner.AddCallbacks(this);

                IsolatedPeerSceneManager sceneManager = _runnerGo.AddComponent<IsolatedPeerSceneManager>();
                SceneRef activeSceneRef = SceneRef.FromIndex(Mathf.Max(0, SceneManager.GetActiveScene().buildIndex));

                StartGameArgs args = new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = roomName,
                    PlayerCount = maxPlayers,
                    IsOpen = true,
                    IsVisible = true,
                    Scene = activeSceneRef,
                    SessionProperties = sessionProperties,
                    CustomPhotonAppSettings = cloudSettings,
                    SceneManager = sceneManager,
                    Config = multiPeerConfig
                };

                StartTask = Runner.StartGame(args);
                return StartTask;
            }

            public int CountActivePlayers()
            {
                if (Runner == null || !Runner.IsRunning) return 0;
                int count = 0;
                foreach (PlayerRef _ in Runner.ActivePlayers) count++;
                return count;
            }

            public async Task LeaveZoneAsync()
            {
                NetworkRunner r = Runner;
                Runner = null;

                if (r != null)
                {
                    r.RemoveCallbacks(this);
                    try
                    {
                        await r.Shutdown(destroyGameObject: false);
                    }
                    catch
                    {
                        // Ignore shutdown exceptions on already-stopped runners.
                    }
                }

                if (StartTask != null && !StartTask.IsCompleted)
                {
                    try
                    {
                        await Task.WhenAny(StartTask, Task.Delay(3000));
                    }
                    catch
                    {
                        // Ignore cancelled StartGame exceptions.
                    }
                }

                StartTask = null;
                _localSpawned = false;
                _worldRecordSpawned = false;

                if (_runnerGo != null)
                {
                    UnityEngine.Object.Destroy(_runnerGo);
                    _runnerGo = null;
                }
            }

            public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
            {
                if (runner != Runner || player.IsNone || player != runner.LocalPlayer) return;
                if (!runner.IsRunning || !runner.CanSpawn) return;

                if (runner.IsSharedModeMasterClient && !_worldRecordSpawned && _worldRecordPrefab != null)
                {
                    if (FindWorldRecordForRunner(runner) == null)
                    {
                        NetworkObject recordObj = runner.Spawn(_worldRecordPrefab, Vector3.zero, Quaternion.identity);
                        if (recordObj != null)
                        {
                            _worldRecordSpawned = true;
                            CoastalWorldRecord rec = recordObj.GetComponent<CoastalWorldRecord>();
                            if (rec != null && _sessionConfig != null)
                            {
                                rec.Configure(_sessionConfig);
                            }
                        }
                    }
                }

                if (!_localSpawned && _travelerPrefab != null)
                {
                    NetworkedTraveler.LocalPreferredAppearance = Appearance;

                    NetworkObject avatarObj = runner.Spawn(_travelerPrefab, _spawnPos, Quaternion.identity, player);
                    if (avatarObj != null)
                    {
                        _localSpawned = true;
                        runner.SetPlayerObject(player, avatarObj);

                        NetworkedTraveler traveler = avatarObj.GetComponent<NetworkedTraveler>();
                        if (traveler != null)
                        {
                            traveler.SetDisplayName(CharacterName);
                            traveler.SetAppearance(Appearance);
                            traveler.SetLocalLevel(Level);
                            traveler.SetLocalHeldItem(HeldItemId);
                        }
                    }
                }
            }

            public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
            public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
            public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
            public void OnInput(NetworkRunner runner, NetworkInput input) { }
            public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
            public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }
            public void OnConnectedToServer(NetworkRunner runner) { }
            public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
            public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
            public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
#pragma warning disable CS0618
            public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
            public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
            public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
            public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
            public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
            public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
            public void OnSceneLoadDone(NetworkRunner runner) { }
            public void OnSceneLoadStart(NetworkRunner runner) { }
        }

        // =====================================================================
        // ISOLATED MULTI-PEER SCENE MANAGER FOR 2-MACHINE RUNNERS
        // =====================================================================
        private sealed class IsolatedPeerSceneManager : MonoBehaviour, INetworkSceneManager
        {
            private static int s_peerSceneCounter;

            private Scene _peerScene;
            private SceneRef _loadedSceneRef;

            public bool IsBusy => false;
            public Scene MainRunnerScene => _peerScene;

            public void Initialize(NetworkRunner runner)
            {
                _peerScene = SceneManager.CreateScene(
                    $"TwoMachinePeerScene_{++s_peerSceneCounter}",
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            }

            public void Shutdown()
            {
                if (_peerScene.IsValid() && _peerScene.isLoaded)
                {
                    SceneManager.UnloadSceneAsync(_peerScene);
                }
                _peerScene = default;
            }

            public bool IsRunnerScene(Scene scene) => scene == _peerScene;

            public bool TryGetPhysicsScene2D(out PhysicsScene2D scene2D)
            {
                if (_peerScene.IsValid())
                {
                    scene2D = _peerScene.GetPhysicsScene2D();
                    return true;
                }
                scene2D = default;
                return false;
            }

            public bool TryGetPhysicsScene3D(out PhysicsScene scene3D)
            {
                if (_peerScene.IsValid())
                {
                    scene3D = _peerScene.GetPhysicsScene();
                    return true;
                }
                scene3D = default;
                return false;
            }

            public void MakeDontDestroyOnLoad(GameObject obj)
            {
                if (obj != null && _peerScene.IsValid())
                {
                    if (obj.transform.parent != null) obj.transform.SetParent(null);
                    SceneManager.MoveGameObjectToScene(obj, _peerScene);
                }
            }

            public bool MoveGameObjectToScene(GameObject gameObject, SceneRef sceneRef)
            {
                if (gameObject != null && _peerScene.IsValid())
                {
                    if (gameObject.transform.parent != null) gameObject.transform.SetParent(null);
                    SceneManager.MoveGameObjectToScene(gameObject, _peerScene);
                    return true;
                }
                return false;
            }

            public NetworkSceneAsyncOp LoadScene(SceneRef sceneRef, NetworkLoadSceneParameters parameters)
            {
                _loadedSceneRef = sceneRef;
                return NetworkSceneAsyncOp.FromCompleted(sceneRef);
            }

            public NetworkSceneAsyncOp UnloadScene(SceneRef sceneRef)
            {
                return NetworkSceneAsyncOp.FromCompleted(sceneRef);
            }

            public SceneRef GetSceneRef(GameObject gameObject) => _loadedSceneRef;
            public SceneRef GetSceneRef(string sceneNameOrPath) => _loadedSceneRef;
            public bool OnSceneInfoChanged(NetworkSceneInfo sceneInfo, NetworkSceneInfoChangeSource changeSource) => false;
        }
    }
}
