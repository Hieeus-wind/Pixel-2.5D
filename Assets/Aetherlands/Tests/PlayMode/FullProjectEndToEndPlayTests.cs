using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Aetherlands.AppFlow;
using Aetherlands.Audio;
using Aetherlands.Character;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Fishing;
using Aetherlands.Integration;
using Aetherlands.Networking;
using Aetherlands.Persistence;
using Aetherlands.UI;
using Aetherlands.Vitals;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Aetherlands.Coast.Tests
{
    /// <summary>
    /// Comprehensive End-to-End PlayMode test suite covering the full Aetherlands project:
    /// 1) Full scene flow from 00_Bootstrap -> 01_Auth -> 02_Character -> 03_ServerLobby
    ///    -> 10_CoastalCrossing -> 11_CoastalVillage -> 12_WhisperingForest -> backtrack to 11_CoastalVillage.
    /// 2) 8-player account/character creation + 8 live connected Photon Fusion 2 Shared Mode peers
    ///    in a single session (via runtime-cloned NetworkProjectConfig with PeerModes.Multiple,
    ///    never modifying NetworkProjectConfig.fusion on disk).
    /// 3) Movement, 2.5D upright depth sorting, TravelerHeldItemView East/West localScale.x flip,
    ///    and Stardew fishing (rod gate, water spot detection, mana cost, full catch -> inventory + XP).
    /// 4) Economy (36-slot inventory, 9-slot hotbar, shop buy/sell/sell-all-fish, bilateral trade),
    ///    Vitals (HP, passive mana regen, Level/XP, coastal_potion, mana_elixir, Downed/Revive),
    ///    and all UI panels with 0 runtime exceptions.
    /// 5) Whispering Forest resource nodes (depletion + backtrack persistence), Action RPG combat
    ///    (all 4 starter weapons, primary/special/dodge, all 4 enemy archetypes, attackSeqId dedupe,
    ///    BossHealthBarView, Boss Phase 2, Downed & Co-op Revive).
    /// </summary>
    public sealed class FullProjectEndToEndPlayTests
    {
        private const string TravelerPrefabPath = "Assets/Aetherlands/Generated/Networking/NetworkedTraveler.prefab";
        private const string WorldRecordPrefabPath = "Assets/Aetherlands/Generated/Networking/CoastalWorldRecord.prefab";
        private const string SessionConfigAssetPath = "Assets/Aetherlands/Generated/Networking/CoastalSessionConfig.asset";

        private static int s_cleanupSceneCounter;

        private readonly List<string> _createdDefaultProfileAccountIds = new List<string>();
        private readonly List<string> _tempDirectories = new List<string>();
        private readonly List<MultiPeerTestClient> _activePeerClients = new List<MultiPeerTestClient>();
        private readonly List<string> _capturedRuntimeErrors = new List<string>();

        private string _defaultSaveRootDirectory;
        private InputSettings _priorInputSettings;
        private InputSettings _testInputSettings;
        private Keyboard _virtualKeyboard;
        private Mouse _virtualMouse;
        private bool _captureErrorsActive;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _createdDefaultProfileAccountIds.Clear();
            _tempDirectories.Clear();
            _activePeerClients.Clear();
            _capturedRuntimeErrors.Clear();
            _defaultSaveRootDirectory = AtomicJsonFileStore.ResolveDefaultProfileDirectory();

            if (AppSessionRoot.Instance != null)
            {
                UnityEngine.Object.Destroy(AppSessionRoot.Instance.gameObject);
                yield return null;
            }

            PlayerCombatController.ExternalUiBlocking = false;
            TravelerKeyboard.EditingChat = false;
            CoastalUiState.Reset();
            NetworkedTraveler.LocalPreferredAppearance = CharacterAppearanceData.CreateDefaultTraveler();
            CharacterSpriteCache.Clear();
            WorldNodeStateRegistry.ResetAll();

            _priorInputSettings = InputSystem.settings;
            _testInputSettings = UnityEngine.Object.Instantiate(_priorInputSettings);
            _testInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _testInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = _testInputSettings;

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

            // Shutdown any multi-peer Fusion runners created during tests.
            yield return ShutdownAllPeerClients();

            // Shutdown any scene CoastalSessionRunner or CoastalLobbyBrowser still running.
            CoastalSessionRunner[] sceneRunners = UnityEngine.Object.FindObjectsByType<CoastalSessionRunner>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneRunners.Length; i++)
            {
                if (sceneRunners[i] != null && sceneRunners[i].Runner != null)
                {
                    Task leaveTask = sceneRunners[i].LeaveSessionAndReturnToLocalAsync();
                    yield return WaitForTask(leaveTask, 5f);
                }
            }

            CoastalLobbyBrowser[] lobbyBrowsers = UnityEngine.Object.FindObjectsByType<CoastalLobbyBrowser>(FindObjectsSortMode.None);
            for (int i = 0; i < lobbyBrowsers.Length; i++)
            {
                if (lobbyBrowsers[i] != null)
                {
                    Task shutTask = lobbyBrowsers[i].ShutdownAsync();
                    yield return WaitForTask(shutTask, 5f);
                }
            }

            // Catch any stray NetworkRunner GameObjects so nothing leaks across tests.
            NetworkRunner[] strayRunners = UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
            for (int i = 0; i < strayRunners.Length; i++)
            {
                if (strayRunners[i] != null)
                {
                    if (strayRunners[i].IsRunning)
                    {
                        Task shutTask = strayRunners[i].Shutdown(destroyGameObject: true);
                        yield return WaitForTask(shutTask, 5f);
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(strayRunners[i].gameObject);
                    }
                }
            }

            if (_virtualKeyboard != null)
            {
                InputSystem.RemoveDevice(_virtualKeyboard);
                _virtualKeyboard = null;
            }

            if (_virtualMouse != null)
            {
                InputSystem.RemoveDevice(_virtualMouse);
                _virtualMouse = null;
            }

            if (_priorInputSettings != null)
            {
                InputSystem.settings = _priorInputSettings;
            }

            if (_testInputSettings != null)
            {
                UnityEngine.Object.Destroy(_testInputSettings);
                _testInputSettings = null;
            }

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
            CleanupTempDirectories();

            // Leave a clean empty active scene so subsequent PlayMode tests (CrossingTests, AppFlowPlayTests)
            // never encounter leftover gameplay roots, cameras, or EventSystems.
            Scene emptyScene = SceneManager.CreateScene("FullE2E_Empty_" + (++s_cleanupSceneCounter));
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
        // TEST 1: FULL SCENE BOOT & ZONE TRAVERSAL FROM 00_Bootstrap
        // =====================================================================
        [UnityTest]
        public IEnumerator Test01_FullSceneFlowFromBootstrapThroughAllZonesAndBacktrack()
        {
            // 1. Start from 00_Bootstrap
            yield return LoadSceneSingleAndSettle(AppSceneNames.Bootstrap);

            Assert.IsNotNull(AppSessionRoot.Instance, "00_Bootstrap must initialize AppSessionRoot.");
            Assert.IsNotNull(AppSessionRoot.Instance.Transitions, "AppSessionRoot must have SceneTransitionManager.");

            // Wait for BootstrapSceneController's automatic transition to 01_Auth (or 02_Character if remembered)
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;
            yield return null;

            string postBootScene = SceneManager.GetActiveScene().name;
            Assert.IsTrue(
                postBootScene == AppSceneNames.Auth || postBootScene == AppSceneNames.Character,
                $"00_Bootstrap should route to 01_Auth or 02_Character, but active scene is '{postBootScene}'.");

            // Ensure we exercise 01_Auth UI explicitly even if the machine had a remembered account
            if (postBootScene != AppSceneNames.Auth)
            {
                AppSessionRoot.Instance.Transitions.LoadSceneSimple(AppSceneNames.Auth, "E2E Auth Check");
                yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
                yield return null;
                yield return null;
            }

            Assert.AreEqual(AppSceneNames.Auth, SceneManager.GetActiveScene().name, "Should be on 01_Auth.");
            AuthSceneController authCtrl = UnityEngine.Object.FindFirstObjectByType<AuthSceneController>();
            Assert.IsNotNull(authCtrl, "01_Auth should contain AuthSceneController.");
            Assert.IsNotNull(GameObject.Find("AuthWindow"), "01_Auth should build AuthWindow UI.");
            Assert.IsNotNull(GameObject.Find("PrimaryActionBtn"), "01_Auth should build PrimaryActionBtn.");
            Assert.IsNotNull(GameObject.Find("GuestBtn"), "01_Auth should build GuestBtn.");

            // Login as isolated test guest (does not modify user's accounts.json or remembered session_pref.json)
            string guestTag = "e2e_flow_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            AuthResult guestAuth = AppSessionRoot.Instance.AuthService.LoginAsGuest(guestTag);
            Assert.IsTrue(guestAuth.Success, "Isolated guest login should succeed.");
            _createdDefaultProfileAccountIds.Add(guestAuth.Account.AccountId);

            // 2. Transition to 02_Character and drive the Stardew Character Creator UI
            AppSessionRoot.Instance.Transitions.LoadSceneSimple(AppSceneNames.Character, "Opening Character Creator...");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;
            yield return null;

            Assert.AreEqual(AppSceneNames.Character, SceneManager.GetActiveScene().name, "Should be on 02_Character.");
            CharacterSceneController charCtrl = UnityEngine.Object.FindFirstObjectByType<CharacterSceneController>();
            Assert.IsNotNull(charCtrl, "02_Character should contain CharacterSceneController.");

            GameObject creatorWindow = GameObject.Find("CreatorWindow");
            Assert.IsNotNull(creatorWindow, "New account should open Stardew CreatorWindow.");
            Assert.IsTrue(creatorWindow.activeInHierarchy, "CreatorWindow should be active for a fresh account.");

            InputField creatorName = GameObject.Find("CreatorNameInput")?.GetComponent<InputField>();
            Assert.IsNotNull(creatorName, "CreatorNameInput should exist.");
            creatorName.text = "E2ETraveler";

            Button randomizeBtn = GameObject.Find("RandomizeBtn")?.GetComponent<Button>();
            Assert.IsNotNull(randomizeBtn, "RandomizeBtn should exist.");
            randomizeBtn.onClick.Invoke();
            yield return null;

            Button createSaveBtn = GameObject.Find("CreateSaveBtn")?.GetComponent<Button>();
            Assert.IsNotNull(createSaveBtn, "CreateSaveBtn should exist.");
            createSaveBtn.onClick.Invoke();

            // 3. CharacterSceneController.HandleSaveCreatedCharacter transitions directly to 03_ServerLobby
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;
            yield return null;

            Assert.AreEqual(AppSceneNames.ServerLobby, SceneManager.GetActiveScene().name, "Should be on 03_ServerLobby.");
            ServerLobbySceneController lobbyCtrl = UnityEngine.Object.FindFirstObjectByType<ServerLobbySceneController>();
            Assert.IsNotNull(lobbyCtrl, "03_ServerLobby should contain ServerLobbySceneController.");
            Assert.IsNotNull(GameObject.Find("LobbyWindow"), "03_ServerLobby should build LobbyWindow UI.");
            Assert.IsNotNull(GameObject.Find("JoinMpBtn"), "03_ServerLobby should build JoinMpBtn.");
            Assert.IsNotNull(GameObject.Find("PlaySoloBtn"), "03_ServerLobby should build PlaySoloBtn.");

            Assert.IsNotNull(AppSessionRoot.Instance.ActiveCharacter, "ActiveCharacter should be set when entering Server Lobby.");
            Assert.AreEqual("E2ETraveler", AppSessionRoot.Instance.ActiveCharacter.DisplayName);
            CharacterAppearanceData expectedAppearance = AppSessionRoot.Instance.ActiveCharacter.Appearance.Sanitized();

            // Shut down lobby browser cleanly before entering gameplay in solo mode
            CoastalLobbyBrowser browser = UnityEngine.Object.FindFirstObjectByType<CoastalLobbyBrowser>();
            if (browser != null)
            {
                yield return WaitForTask(browser.ShutdownAsync(), 5f);
            }

            // 4. Enter 10_CoastalCrossing
            AppSessionRoot.Instance.IsMultiplayerMode = false;
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_crossing", "default");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.CoastalCrossing, SceneManager.GetActiveScene().name, "Should arrive at 10_CoastalCrossing.");
            AssertSingleGameplayEntities("10_CoastalCrossing");
            AssertAppearanceApplied(expectedAppearance);

            // Mutate gold & inventory to verify persistence through all subsequent zone transitions
            PlayerInventory crossingInv = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(crossingInv);
            crossingInv.Model.AddGold(200);
            Assert.IsTrue(crossingInv.Model.TryAddItem(ItemIds.TidalPearl, 4, 99));
            int expectedGold = crossingInv.Model.Gold;

            // 5. Travel 10_CoastalCrossing -> 11_CoastalVillage
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_village", "from_crossing");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.CoastalVillage, SceneManager.GetActiveScene().name, "Should arrive at 11_CoastalVillage.");
            AssertSingleGameplayEntities("11_CoastalVillage");
            AssertNearSpawnPoint("from_crossing");
            AssertAppearanceApplied(expectedAppearance);

            PlayerInventory villageInv = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.AreEqual(expectedGold, villageInv.Model.Gold, "Gold should persist into Coastal Village.");
            Assert.AreEqual(4, villageInv.Model.GetCount(ItemIds.TidalPearl), "Items should persist into Coastal Village.");

            // 6. Travel 11_CoastalVillage -> 12_WhisperingForest
            AppSessionRoot.Instance.Transitions.TravelToZone("whispering_forest", "from_village");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.WhisperingForest, SceneManager.GetActiveScene().name, "Should arrive at 12_WhisperingForest.");
            AssertSingleGameplayEntities("12_WhisperingForest");
            AssertNearSpawnPoint("from_village");
            AssertAppearanceApplied(expectedAppearance);

            // 6b. Verify unlocked M6 Boss Gate and travel 12_WhisperingForest -> 13_SunkenReefArena -> back to 12_WhisperingForest
            GameObject bossGateGo = GameObject.Find("Portal_BossGateM6");
            Assert.IsNotNull(bossGateGo, "12_WhisperingForest should contain Portal_BossGateM6.");
            ZonePortalTrigger bossGateTrigger = bossGateGo.GetComponent<ZonePortalTrigger>();
            Assert.IsNotNull(bossGateTrigger, "Portal_BossGateM6 should have ZonePortalTrigger.");
            Assert.IsFalse(bossGateTrigger.isLocked, "Portal_BossGateM6 should be unlocked for M6.");
            Assert.AreEqual(AppSceneNames.SunkenReefArenaId, bossGateTrigger.targetZoneId, "Portal_BossGateM6 should target sunken_reef_arena.");

            AppSessionRoot.Instance.Transitions.TravelToZone(bossGateTrigger.targetZoneId, bossGateTrigger.targetPortalId);
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.SunkenReefArena, SceneManager.GetActiveScene().name, "Should arrive at 13_SunkenReefArena.");
            AssertSingleGameplayEntities("13_SunkenReefArena");
            AssertNearSpawnPoint(ZoneRegistry.SunkenReefArrivalPortalId);
            AssertAppearanceApplied(expectedAppearance);

            CombatEnemyController[] arenaEnemies = UnityEngine.Object.FindObjectsByType<CombatEnemyController>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(arenaEnemies.Length, 3, "13_SunkenReefArena should spawn ReefWardenBoss + 2 adds.");
            bool foundArenaBoss = false;
            for (int i = 0; i < arenaEnemies.Length; i++)
            {
                if (arenaEnemies[i].Archetype == EnemyArchetype.ReefWardenBoss)
                {
                    foundArenaBoss = true;
                    break;
                }
            }
            Assert.IsTrue(foundArenaBoss, "13_SunkenReefArena should contain ReefWardenBoss.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<PlayerCombatController>(), "13_SunkenReefArena should contain PlayerCombatController.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<CoastalAudioManager>(), "13_SunkenReefArena should contain CoastalAudioManager.");

            GameObject backToForestGo = GameObject.Find("Portal_BackToForest");
            Assert.IsNotNull(backToForestGo, "13_SunkenReefArena should contain Portal_BackToForest.");
            ZonePortalTrigger backTrigger = backToForestGo.GetComponent<ZonePortalTrigger>();
            Assert.IsNotNull(backTrigger);
            AppSessionRoot.Instance.Transitions.TravelToZone(backTrigger.targetZoneId, backTrigger.targetPortalId);
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.WhisperingForest, SceneManager.GetActiveScene().name, "Should return to 12_WhisperingForest from Sunken Reef Arena.");
            AssertSingleGameplayEntities("12_WhisperingForest (from boss arena)");
            AssertNearSpawnPoint(ZoneRegistry.SunkenReefReturnPortalId);

            // 7. Backtrack 12_WhisperingForest -> 11_CoastalVillage
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_village", "from_forest");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.CoastalVillage, SceneManager.GetActiveScene().name, "Should backtrack to 11_CoastalVillage.");
            AssertSingleGameplayEntities("11_CoastalVillage (backtrack)");
            AssertAppearanceApplied(expectedAppearance);

            PlayerInventory backtrackInv = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.AreEqual(expectedGold, backtrackInv.Model.Gold, "Gold should persist after forest backtrack.");
            Assert.AreEqual(4, backtrackInv.Model.GetCount(ItemIds.TidalPearl), "Items should persist after forest backtrack.");

            AssertNoRuntimeErrors("Test01_FullSceneFlowFromBootstrapThroughAllZonesAndBacktrack");
        }

        // =====================================================================
        // TEST 2: 8 ACCOUNTS + 8 CUSTOM CHARACTERS + 8 LIVE FUSION SHARED PEERS
        // =====================================================================
        [UnityTest]
        public IEnumerator Test02_EightPlayers_CreateAccountsAndJoinOneLiveSharedModeSession()
        {
            const int playerCount = 8;

            // --- Part A: Auto-create 8 distinct accounts & custom characters in isolated temp folder ---
            string tempSaveDir = Path.Combine(Path.GetTempPath(), "Aetherlands_E2E_8P_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            _tempDirectories.Add(tempSaveDir);

            AtomicJsonFileStore isolatedStore = new AtomicJsonFileStore(tempSaveDir);
            LocalJsonSaveService isolatedSave = new LocalJsonSaveService(isolatedStore);
            LocalJsonAuthService isolatedAuth = new LocalJsonAuthService(isolatedStore, isolatedSave);

            string[] playerNames = new string[playerCount];
            CharacterAppearanceData[] appearances = new CharacterAppearanceData[playerCount];
            ulong[] appearanceHashes = new ulong[playerCount];
            string[] heldItems =
            {
                ItemIds.FishingRod,
                ItemIds.IronShortsword,
                ItemIds.FlintShiv,
                ItemIds.OakShortbow,
                ItemIds.ApprenticeStaff,
                ItemIds.CoastalPotion,
                ItemIds.ManaElixir,
                ItemIds.TidalPearl
            };

            HashSet<ulong> uniqueHashes = new HashSet<ulong>();
            for (int i = 0; i < playerCount; i++)
            {
                string username = $"E2EPlayer{i + 1}";
                string password = $"CoastPass!{i + 100}";
                playerNames[i] = $"AriaPeer{i + 1}";

                AuthResult reg = isolatedAuth.Register(username, password);
                Assert.IsTrue(reg.Success, $"Account registration for {username} should succeed: {reg.Message}");
                Assert.IsNotNull(reg.Account);

                // Verify duplicate registration is rejected and wrong password fails
                AuthResult dupReg = isolatedAuth.Register(username, password);
                Assert.IsFalse(dupReg.Success, $"Duplicate registration for {username} must fail.");

                AuthResult badLogin = isolatedAuth.Login(username, "WrongPassword!", false);
                Assert.IsFalse(badLogin.Success, $"Wrong password for {username} must fail.");

                AuthResult goodLogin = isolatedAuth.Login(username, password, false);
                Assert.IsTrue(goodLogin.Success, $"Valid login for {username} should succeed.");

                appearances[i] = CharacterAppearanceData.CreateRandom(1001 + i * 7919).Sanitized();
                appearanceHashes[i] = appearances[i].ComputeStableHash();
                uniqueHashes.Add(appearanceHashes[i]);

                CharacterSlotData slot = CharacterSlotData.CreateNew(0, playerNames[i], appearances[i]);
                Assert.IsTrue(isolatedSave.SaveCharacter(goodLogin.Account.AccountId, slot), $"Saving character {playerNames[i]} should succeed.");

                IReadOnlyList<CharacterSlotData> reloaded = isolatedSave.LoadCharacters(goodLogin.Account.AccountId);
                Assert.AreEqual(1, reloaded.Count, $"Reloaded character count for {username} should be 1.");
                Assert.AreEqual(playerNames[i], reloaded[0].DisplayName);
                Assert.AreEqual(appearances[i], reloaded[0].Appearance);

                TravelerSpriteComposer.ComposedSpriteSet composed = CharacterSpriteCache.GetOrBuild(appearances[i]);
                Assert.IsNotNull(composed);
                Assert.AreEqual(12, composed.WalkFrames.Length);
                Assert.IsNotNull(composed.Portrait64);
            }

            Assert.AreEqual(playerCount, uniqueHashes.Count, "All 8 custom characters should have distinct appearance hashes.");

            // Verify 8-player radial portal spawn spread produces 8 distinct positions
            Vector3 portalOrigin = new Vector3(0f, 0.015f, 0.9f);
            Vector3[] expectedSpawns = new Vector3[playerCount];
            for (int i = 0; i < playerCount; i++)
            {
                expectedSpawns[i] = portalOrigin + CoastalZoneRoomPolicy.GetPortalSpawnOffset(i);
                for (int j = 0; j < i; j++)
                {
                    float dist = Vector3.Distance(expectedSpawns[i], expectedSpawns[j]);
                    Assert.Greater(dist, 0.5f, $"Radial spawn slots {i} and {j} must not overlap.");
                }
            }

            // --- Part B: 8 Live Photon Fusion 2 Shared Mode Runners in 1 Room ---
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalCrossing);

            Assert.IsTrue(
                PhotonAppSettings.TryGetGlobal(out PhotonAppSettings globalSettings)
                && globalSettings != null
                && globalSettings.AppSettings != null
                && !string.IsNullOrWhiteSpace(globalSettings.AppSettings.AppIdFusion),
                "Photon AppIdFusion must be configured in Assets/Photon/Fusion/Resources/PhotonAppSettings.asset.");

            NetworkObject travelerPrefab = LoadNetworkPrefab(TravelerPrefabPath);
            NetworkObject worldRecordPrefab = LoadNetworkPrefab(WorldRecordPrefabPath);
            CoastalSessionConfig sessionConfig = LoadSessionConfigAsset(SessionConfigAssetPath);

            Assert.IsNotNull(travelerPrefab, $"Could not load NetworkedTraveler prefab at '{TravelerPrefabPath}'.");
            Assert.IsNotNull(worldRecordPrefab, $"Could not load CoastalWorldRecord prefab at '{WorldRecordPrefabPath}'.");

            // Runtime-only cloned NetworkProjectConfig with PeerModes.Multiple.
            // Does NOT modify NetworkProjectConfig.fusion on disk.
            NetworkProjectConfig multiPeerConfig = NetworkProjectConfig.Deserialize(
                NetworkProjectConfig.Serialize(NetworkProjectConfig.Global));
            multiPeerConfig.PrefabTable = NetworkProjectConfig.Global.PrefabTable;
            multiPeerConfig.PeerMode = NetworkProjectConfig.PeerModes.Multiple;

            string roomName = CoastalZoneRoomPolicy.BuildRoomName(
                "E2E8P_" + Guid.NewGuid().ToString("N").Substring(0, 6),
                "coastal_crossing");

            CoastalZoneRoomPolicy.TryParseRoomName(roomName, out string parsedCh, out string parsedZn);
            Dictionary<string, SessionProperty> sessionProps = CoastalZoneRoomPolicy.BuildSessionProperties(
                parsedCh,
                parsedZn,
                CoastalZoneRoomPolicy.PhotonAppVersion);

            // Keep background ticking enabled as CoastalSessionRunner does
            Application.runInBackground = true;

            // Connect Peer 0 first so the Shared Mode room is deterministically created with Peer 0 as Master Client,
            // then connect Peers 1..7 into the exact same Shared Mode room.
            for (int i = 0; i < playerCount; i++)
            {
                var client = new MultiPeerTestClient(
                    slotIndex: i,
                    displayName: playerNames[i],
                    appearance: appearances[i],
                    level: i + 1,
                    heldItemId: heldItems[i],
                    spawnPos: expectedSpawns[i],
                    travelerPrefab: travelerPrefab,
                    worldRecordPrefab: worldRecordPrefab,
                    sessionConfig: sessionConfig);
                _activePeerClients.Add(client);

                var cloud = new FusionAppSettings();
                globalSettings.AppSettings.CopyTo(cloud);
                cloud.FixedRegion = "asia";
                cloud.AppVersion = CoastalZoneRoomPolicy.PhotonAppVersion;

                Task<StartGameResult> startTask = client.StartSharedAsync(
                    roomName,
                    playerCount,
                    sessionProps,
                    cloud,
                    multiPeerConfig);

                if (i == 0)
                {
                    yield return WaitForTask(startTask, 20f);
                    Assert.IsTrue(startTask.IsCompleted, "Peer 0 StartGame timed out after 20s.");
                    Assert.IsTrue(startTask.Result.Ok,
                        $"Peer 0 failed to join Shared Mode room '{roomName}': {startTask.Result.ShutdownReason} / {startTask.Result.ErrorMessage}");
                }
            }

            // Wait for Peers 1..7 to finish StartGame
            float joinElapsed = 0f;
            while (joinElapsed < 30f)
            {
                bool allDone = true;
                for (int i = 1; i < _activePeerClients.Count; i++)
                {
                    if (_activePeerClients[i].StartTask == null || !_activePeerClients[i].StartTask.IsCompleted)
                    {
                        allDone = false;
                        break;
                    }
                }

                if (allDone) break;
                joinElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            for (int i = 0; i < _activePeerClients.Count; i++)
            {
                var c = _activePeerClients[i];
                Assert.IsNotNull(c.StartTask, $"Peer {i} StartTask should not be null.");
                Assert.IsTrue(c.StartTask.IsCompleted, $"Peer {i} StartGame did not complete within 30s.");
                Assert.IsTrue(c.StartTask.Result.Ok,
                    $"Peer {i} ({c.DisplayName}) failed to join Shared Mode room '{roomName}': {c.StartTask.Result.ShutdownReason} / {c.StartTask.Result.ErrorMessage}");
            }

            // Wait until all 8 peers see 8 active players, all 8 travelers spawned, and CoastalWorldRecord initialized & ready
            float syncElapsed = 0f;
            bool allSynced = false;
            while (syncElapsed < 20f)
            {
                allSynced = true;
                for (int i = 0; i < _activePeerClients.Count; i++)
                {
                    var c = _activePeerClients[i];
                    if (c.Runner == null || !c.Runner.IsRunning || c.CountActivePlayers() < playerCount)
                    {
                        allSynced = false;
                        break;
                    }

                    CoastalWorldRecord rec = FindWorldRecordForRunner(c.Runner);
                    if (rec == null || !rec.IsInitialized || !rec.IsInteractionAllowed || !rec.Ready)
                    {
                        allSynced = false;
                        break;
                    }

                    if (CountTravelersForRunner(c.Runner) < playerCount)
                    {
                        allSynced = false;
                        break;
                    }
                }

                if (allSynced) break;
                syncElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(allSynced, "All 8 live Shared Mode peers should see 8 players, 8 NetworkedTravelers, and ready CoastalWorldRecords.");

            // Verify Name, Level, HeldItem, Appearance, and Radial Spawn Spread replicated to Peer 0
            MultiPeerTestClient peer0 = _activePeerClients[0];
            MultiPeerTestClient peer1 = _activePeerClients[1];
            MultiPeerTestClient peer3 = _activePeerClients[3];
            MultiPeerTestClient peer7 = _activePeerClients[7];

            // Wait briefly for initial Networked property replication (DisplayName, NetworkLevel, NetworkHeldItemId, NetworkAppearance)
            float propElapsed = 0f;
            bool propsReplicated = false;
            while (propElapsed < 8f)
            {
                List<NetworkedTraveler> travelersOnPeer0 = FindTravelersForRunner(peer0.Runner);
                if (travelersOnPeer0.Count == playerCount)
                {
                    HashSet<string> seenNames = new HashSet<string>(StringComparer.Ordinal);
                    int validAppearances = 0;
                    int validHeldItems = 0;
                    int validLevels = 0;
                    for (int i = 0; i < travelersOnPeer0.Count; i++)
                    {
                        var t = travelersOnPeer0[i];
                        string dn = t.DisplayName.ToString();
                        if (!string.IsNullOrWhiteSpace(dn)) seenNames.Add(dn);
                        if (t.NetworkAppearance.IsInitialized != 0) validAppearances++;
                        if (!string.IsNullOrWhiteSpace(t.NetworkHeldItemId.ToString())) validHeldItems++;
                        if (t.NetworkLevel >= 1 && t.NetworkLevel <= playerCount) validLevels++;
                    }

                    if (seenNames.Count == playerCount && validAppearances == playerCount && validHeldItems == playerCount && validLevels == playerCount)
                    {
                        propsReplicated = true;
                        break;
                    }
                }

                propElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(propsReplicated, "Peer 0 should observe all 8 peers' replicated DisplayName, NetworkLevel, NetworkHeldItemId, and NetworkAppearance.");

            // Verify Live Chat from Peer 0 -> Peer 7
            CoastalWorldRecord record0 = FindWorldRecordForRunner(peer0.Runner);
            CoastalWorldRecord record1 = FindWorldRecordForRunner(peer1.Runner);
            CoastalWorldRecord record3 = FindWorldRecordForRunner(peer3.Runner);
            CoastalWorldRecord record7 = FindWorldRecordForRunner(peer7.Runner);
            Assert.IsNotNull(record0);
            Assert.IsNotNull(record1);
            Assert.IsNotNull(record3);
            Assert.IsNotNull(record7);

            string chatBody = "Hello 8P Shared Room";
            record0.Chat(chatBody);

            bool chatReceived = false;
            float chatElapsed = 0f;
            while (chatElapsed < 8f)
            {
                foreach (string msg in record7.Messages)
                {
                    if (msg.IndexOf(chatBody, StringComparison.Ordinal) >= 0)
                    {
                        chatReceived = true;
                        break;
                    }
                }

                if (chatReceived) break;
                chatElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(chatReceived, "Peer 7 should receive live Shared Mode chat sent by Peer 0.");

            // Verify Live Bilateral Trade between Peer 0 and Peer 1
            bool tradeCommittedObserved = false;
            Action<PlayerRef, PlayerRef, string, int, string, int> onTrade = (seller, buyer, sItem, sQty, bItem, bQty) =>
            {
                if (seller == peer0.Runner.LocalPlayer && buyer == peer1.Runner.LocalPlayer)
                {
                    tradeCommittedObserved = true;
                }
            };
            record0.OnTradeCommitted += onTrade;

            try
            {
                // Wait for record0.Ready after chat command processed
                yield return WaitUntil(() => record0.Ready && record1.Ready, 6f, "Peer 0 and Peer 1 records should become Ready after chat.");

                record0.OfferItem(peer1.Runner.LocalPlayer, ItemIds.SeaShell, 1, ItemIds.TidalPearl, 1);

                List<TradeOfferSnapshot> incomingOnPeer1 = new List<TradeOfferSnapshot>();
                yield return WaitUntil(() =>
                {
                    record1.CopyIncomingOffers(peer1.Runner.LocalPlayer, incomingOnPeer1);
                    return incomingOnPeer1.Count > 0 && record1.Ready;
                }, 8f, "Peer 1 should observe the incoming trade offer from Peer 0.");

                TradeOfferSnapshot offer = incomingOnPeer1[0];
                Assert.AreEqual(peer0.Runner.LocalPlayer, offer.Seller);
                Assert.AreEqual(ItemIds.SeaShell, offer.OfferedItemId);
                Assert.AreEqual(ItemIds.TidalPearl, offer.RequestedItemId);

                record1.AcceptOffer(offer.Seller, offer.OfferId);

                yield return WaitUntil(() => tradeCommittedObserved, 8f, "Bilateral trade commit event should fire on Peer 0.");

                int p0Slot = record0.BagIndex(peer0.Runner.LocalPlayer);
                int p1Slot = record0.BagIndex(peer1.Runner.LocalPlayer);
                Assert.GreaterOrEqual(p0Slot, 0);
                Assert.GreaterOrEqual(p1Slot, 0);
                Assert.AreEqual(2, record0.Bags[p0Slot].Shells, "Seller shells should decrement from 3 to 2.");
                Assert.AreEqual(3, record0.Bags[p0Slot].Pearls, "Seller pearls should increment from 2 to 3.");
                Assert.AreEqual(4, record0.Bags[p1Slot].Shells, "Buyer shells should increment from 3 to 4.");
                Assert.AreEqual(1, record0.Bags[p1Slot].Pearls, "Buyer pearls should decrement from 2 to 1.");
            }
            finally
            {
                record0.OnTradeCommitted -= onTrade;
            }

            // Verify Live ForestNodeCharges Replication (non-master Peer 3 sequenced NetworkedTraveler request -> Master FixedUpdateNetwork -> Peer 7)
            Assert.IsTrue(record3.TryHarvestForestNode(slotIndex: 0, maxCharges: 2, out _),
                "Non-master Peer 3 should submit sequenced ForestNode harvest request cleanly.");

            yield return WaitUntil(() =>
                record7.TryGetForestNodeCharges(0, out int rem) && rem == 1,
                10f,
                "Peer 7 should observe ForestNodeCharges[0] == 1 after Master processes Peer 3 sequenced harvest.");

            // Verify Live Master Client Ownership & Handover
            MultiPeerTestClient masterClient = null;
            for (int i = 0; i < _activePeerClients.Count; i++)
            {
                if (_activePeerClients[i].Runner != null && _activePeerClients[i].Runner.IsSharedModeMasterClient)
                {
                    masterClient = _activePeerClients[i];
                    break;
                }
            }

            Assert.IsNotNull(masterClient, "Exactly one peer should be the Shared Mode Master Client.");
            CoastalWorldRecord masterRecord = FindWorldRecordForRunner(masterClient.Runner);
            Assert.IsNotNull(masterRecord);
            Assert.IsTrue(masterRecord.Object.HasStateAuthority, "Master Client must hold StateAuthority on CoastalWorldRecord.");

            // Disconnect current Master Client and verify handover to one of the remaining 7 peers
            yield return WaitForTask(masterClient.ShutdownAsync(), 8f);
            _activePeerClients.Remove(masterClient);

            MultiPeerTestClient newMaster = null;
            yield return WaitUntil(() =>
            {
                for (int i = 0; i < _activePeerClients.Count; i++)
                {
                    var candidate = _activePeerClients[i];
                    if (candidate.Runner != null && candidate.Runner.IsRunning && candidate.Runner.IsSharedModeMasterClient)
                    {
                        CoastalWorldRecord rec = FindWorldRecordForRunner(candidate.Runner);
                        if (rec != null && rec.Object != null && rec.Object.IsValid && rec.Object.HasStateAuthority)
                        {
                            newMaster = candidate;
                            return true;
                        }
                    }
                }
                return false;
            }, 12f, "A remaining peer should become Master Client and acquire CoastalWorldRecord StateAuthority after departure.");

            Assert.IsNotNull(newMaster, "New Master Client should be elected after previous Master Client left.");
            CoastalWorldRecord newMasterRecord = FindWorldRecordForRunner(newMaster.Runner);
            Assert.IsTrue(newMasterRecord.TryGetForestNodeCharges(0, out int retainedCharges) && retainedCharges == 1,
                "Retained CoastalWorldRecord must preserve ForestNodeCharges across Master Client handover.");

            yield return ShutdownAllPeerClients();
            AssertNoRuntimeErrors("Test02_EightPlayers_CreateAccountsAndJoinOneLiveSharedModeSession");
        }

        // =====================================================================
        // TEST 3: MOVEMENT, 2.5D DEPTH SORTING, HELD ITEM FLIP & FISHING SYSTEM
        // =====================================================================
        [UnityTest]
        public IEnumerator Test03_MovementDepthSortingHeldItemAndFishingSystem()
        {
            InitializeIsolatedGuestSession("e2e_fish");
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalVillage);

            CoastalGameHudController hud = UnityEngine.Object.FindFirstObjectByType<CoastalGameHudController>();
            if (hud != null) hud.CloseAllModals();
            yield return null;

            TravelerMotor motor = UnityEngine.Object.FindFirstObjectByType<TravelerMotor>();
            TravelerView view = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            TravelerHeldItemView heldView = UnityEngine.Object.FindFirstObjectByType<TravelerHeldItemView>();
            FishingController fishing = UnityEngine.Object.FindFirstObjectByType<FishingController>();
            PlayerInventory inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            PlayerVitals vitals = UnityEngine.Object.FindFirstObjectByType<PlayerVitals>();

            Assert.IsNotNull(motor, "11_CoastalVillage should have TravelerMotor.");
            Assert.IsNotNull(view, "11_CoastalVillage should have TravelerView.");
            Assert.IsNotNull(heldView, "11_CoastalVillage should have TravelerHeldItemView.");
            Assert.IsNotNull(fishing, "11_CoastalVillage should have FishingController.");
            Assert.IsNotNull(inventory, "11_CoastalVillage should have PlayerInventory.");
            Assert.IsNotNull(vitals, "11_CoastalVillage should have PlayerVitals.");

            // 1. Movement & 4-way facing
            motor.enabled = false;
            Vector3 startPos = motor.transform.position;
            for (int i = 0; i < 6; i++) motor.Step(Vector2.right, 0.02f);
            Assert.Greater(motor.transform.position.x, startPos.x + 0.1f, "Stepping East should increase X.");
            Assert.AreEqual(2, view.CurrentFacing, "Stepping East should set facing = 2.");

            for (int i = 0; i < 6; i++) motor.Step(Vector2.left, 0.02f);
            Assert.AreEqual(3, view.CurrentFacing, "Stepping West should set facing = 3.");

            for (int i = 0; i < 6; i++) motor.Step(Vector2.up, 0.02f);
            Assert.AreEqual(1, view.CurrentFacing, "Stepping North should set facing = 1.");

            for (int i = 0; i < 6; i++) motor.Step(Vector2.down, 0.02f);
            Assert.AreEqual(0, view.CurrentFacing, "Stepping South should set facing = 0.");
            motor.enabled = true;

            // 2. Upright 2.5D depth sorting alignment
            Assert.IsNotNull(view.portrait, "TravelerView portrait SpriteRenderer should be assigned.");
            Vector3 euler = view.portrait.transform.localRotation.eulerAngles;
            float pitchDelta = Mathf.DeltaAngle(0f, euler.x);
            float yawDelta = Mathf.DeltaAngle(TravelerView.CameraYawDegrees, euler.y);
            Assert.LessOrEqual(Mathf.Abs(pitchDelta), 0.1f, "TravelerView must stand upright (0 deg X pitch) for 2.5D depth sorting.");
            Assert.LessOrEqual(Mathf.Abs(yawDelta), 0.1f, "TravelerView Y yaw must match CameraYawDegrees (-9 deg).");
            Assert.AreEqual(TravelerView.UprightPitchScaleCompensation, view.portrait.transform.localScale.y, 0.01f,
                "TravelerView Y scale should match 1 / cos(37 deg) pitch compensation.");
            Assert.IsNotNull(view.portrait.sharedMaterial, "TravelerView should have Aetherlands/TravelerSprite material.");
            Assert.AreEqual(TravelerView.TravelerShaderName, view.portrait.sharedMaterial.shader.name);

            // 3. TravelerHeldItemView East/West localScale.x flip & rod-tip tracking
            inventory.Model.SelectHotbar(0); // Slot 0 = fishing_rod
            yield return null;
            Assert.IsTrue(heldView.HasHeldItem && heldView.IsHoldingTool, "Selecting slot 0 should equip fishing_rod tool.");

            Transform heldChild = heldView.transform.Find("HeldItem");
            Assert.IsNotNull(heldChild, "TravelerHeldItemView should have a HeldItem child transform.");
            SpriteRenderer heldRenderer = heldChild.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(heldRenderer);

            view.SetFacing(2); // East
            heldView.SyncPoseImmediate(0.016f);
            Assert.Greater(heldChild.localScale.x, 0f, "Facing East must have positive HeldItem localScale.x.");
            Assert.IsFalse(heldRenderer.flipX, "HeldItem must keep flipX = false (shader uses localScale.x).");

            view.SetFacing(3); // West
            heldView.SyncPoseImmediate(0.016f);
            Assert.Less(heldChild.localScale.x, 0f, "Facing West must mirror HeldItem via negative localScale.x.");
            Assert.IsFalse(heldRenderer.flipX, "HeldItem must keep flipX = false when facing West.");

            // 4. Fishing Rod-Only Gate
            inventory.Model.SelectHotbar(1); // Slot 1 = coastal_potion (not rod)
            yield return null;
            Assert.IsFalse(fishing.IsFishingRodEquipped, "Selecting non-rod slot must mark IsFishingRodEquipped = false.");
            Assert.IsFalse(fishing.TryBeginCastCharge(true), "Casting must be blocked when Fishing Rod is not equipped.");

            // 5. Water Spot Detection on East Fishing Pier + Mana Cost + Live Rod-Tip Charging Animation
            inventory.Model.SelectHotbar(0); // Re-equip fishing_rod
            yield return null;
            Assert.IsTrue(fishing.IsFishingRodEquipped, "Re-selecting slot 0 must restore IsFishingRodEquipped = true.");

            TeleportTraveler(motor.transform, new Vector3(18.5f, 0.1f, 0f));
            view.SetFacing(2); // East toward open water off East Pier
            yield return null;
            heldView.SyncPoseImmediate(0.016f);
            Assert.IsTrue(heldView.TryGetRodTipWorldPosition(out Vector3 idleTip), "TryGetRodTipWorldPosition should succeed while holding rod.");

            bool foundWater = CoastalWaterSpotDetector.TryFindWaterSpot(
                motor.transform.position,
                Vector3.right,
                0.5f,
                fishing.config,
                out Vector3 waterSpot);
            Assert.IsTrue(foundWater, "CoastalWaterSpotDetector should detect water off the East Fishing Pier.");
            Assert.Greater(waterSpot.x, motor.transform.position.x, "Detected water spot should lie East of the pier.");

            int manaBeforeCast = vitals.Model.CurrentMana;
            int expectedCastCost = vitals.Model.Settings.FishingCastManaCost;
            Assert.IsTrue(fishing.TryBeginCastCharge(true), "TryBeginCastCharge should succeed with rod equipped and mana available.");
            Assert.AreEqual(FishingState.ChargingCast, fishing.State);
            Assert.AreEqual(manaBeforeCast - expectedCastCost, vitals.Model.CurrentMana, "Casting must spend FishingCastManaCost.");

            // Let live FishingController.Update() drive TravelerHeldItemView ChargingCast wind-up animation
            for (int f = 0; f < 6; f++)
            {
                yield return null;
            }
            Assert.IsTrue(heldView.TryGetRodTipWorldPosition(out Vector3 chargeTip));
            Assert.Greater(Vector3.Distance(idleTip, chargeTip), 0.02f, "Rod tip world position should animate during live ChargingCast.");

            // 6. Full Deterministic Fishing Flow (Cast -> Bite -> Minigame -> Catch -> Inventory + XP)
            FishingConfig activeCfg = fishing.config != null ? fishing.config : FishingConfig.CreateRuntimeDefault();
            FishingFlowMachine flow = new FishingFlowMachine(activeCfg.ToRules(), activeCfg.BuildSpecList(), new SeededFishingRandom(4242));

            Assert.IsTrue(flow.BeginCharge(true));
            flow.Step(true, 0.4f);
            Assert.IsTrue(flow.ReleaseCast());
            Assert.AreEqual(FishingState.Casting, flow.State);

            // Advance until bite cue triggers
            int safetySteps = 0;
            while (flow.State != FishingState.WaitingForBite || !flow.IsBiteCueActive)
            {
                flow.Step(false, 0.05f);
                if (++safetySteps > 400) Assert.Fail("FishingFlowMachine did not reach bite cue within 20s simulated time.");
            }

            Assert.IsTrue(flow.PressHook(), "PressHook during bite cue should start HookedMinigame.");
            Assert.AreEqual(FishingState.HookedMinigame, flow.State);

            // Play the Stardew minigame by tracking the fish position until Caught
            safetySteps = 0;
            while (flow.State == FishingState.HookedMinigame)
            {
                bool holdReel = flow.ActiveMinigame.FishPosition > flow.ActiveMinigame.BarCenter;
                flow.Step(holdReel, 0.02f);
                if (++safetySteps > 1500) Assert.Fail("Fishing minigame did not finish within 30s simulated time.");
            }

            Assert.AreEqual(FishingState.Caught, flow.State, "Tracking the fish in minigame should result in Caught.");
            Assert.IsTrue(flow.HasLastCatch);
            CaughtFishResult caught = flow.LastCatch;

            int xpBefore = vitals.Model.CurrentXp;
            int fishCountBefore = inventory.Model.GetCount(caught.Species.Id);
            Assert.IsTrue(inventory.AddCaughtFish(caught.Species.Id, caught.SizeCm, caught.IsPerfect));
            vitals.GrantFishingXp((int)caught.Species.Rarity, caught.IsPerfect, out int xpGained, out _);

            Assert.AreEqual(fishCountBefore + 1, inventory.Model.GetCount(caught.Species.Id), "Caught fish should be added to inventory.");
            Assert.Greater(xpGained, 0, "Catching a fish should grant positive XP.");
            Assert.Greater(vitals.Model.CurrentXp + (vitals.Model.Level - 1) * 100, xpBefore, "Player XP should increase after catch.");

            AssertNoRuntimeErrors("Test03_MovementDepthSortingHeldItemAndFishingSystem");
        }

        // =====================================================================
        // TEST 4: ECONOMY, VITALS & ALL UI PANELS (ZERO EXCEPTIONS)
        // =====================================================================
        [UnityTest]
        public IEnumerator Test04_EconomyVitalsAndAllUiPanelsZeroExceptions()
        {
            InitializeIsolatedGuestSession("e2e_econ");
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalVillage);

            PlayerInventory inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            PlayerVitals vitals = UnityEngine.Object.FindFirstObjectByType<PlayerVitals>();
            CoastalGameHudController hud = UnityEngine.Object.FindFirstObjectByType<CoastalGameHudController>();

            Assert.IsNotNull(inventory, "PlayerInventory must exist.");
            Assert.IsNotNull(vitals, "PlayerVitals must exist.");
            Assert.IsNotNull(hud, "CoastalGameHudController must exist.");

            // 1. Economy: 36-slot inventory, 9-slot hotbar, Shop buy/sell/sell-all-fish, bilateral trade
            Assert.AreEqual(36, InventoryModel.TotalSlotCount, "Inventory must have 36 total slots.");
            Assert.AreEqual(9, InventoryModel.HotbarSlotCount, "Hotbar must have 9 slots.");

            inventory.Model.AddGold(500);
            int goldBeforeBuy = inventory.Model.Gold;
            Assert.IsTrue(inventory.TryBuy(ItemIds.IronShortsword, 1, out int swordCost), "Buying iron_shortsword should succeed.");
            Assert.Greater(swordCost, 0);
            Assert.AreEqual(goldBeforeBuy - swordCost, inventory.Model.Gold);
            Assert.AreEqual(1, inventory.Model.GetCount(ItemIds.IronShortsword));

            Assert.IsTrue(inventory.TryBuy(ItemIds.ManaElixir, 2, out int elixirCost), "Buying 2 mana_elixir should succeed.");
            Assert.Greater(elixirCost, 0);
            Assert.AreEqual(2, inventory.Model.GetCount(ItemIds.ManaElixir));

            // Add fish & Sell All Fish
            Assert.IsTrue(inventory.AddCaughtFish(ItemIds.Anchovy, 20f, false));
            Assert.IsTrue(inventory.AddCaughtFish(ItemIds.AetherTuna, 65f, true));
            int goldBeforeSellFish = inventory.Model.Gold;
            Assert.IsTrue(inventory.SellAllFish(out int soldFishCount, out int earnedFishGold), "SellAllFish should sell all caught fish.");
            Assert.AreEqual(2, soldFishCount);
            Assert.Greater(earnedFishGold, 0);
            Assert.AreEqual(goldBeforeSellFish + earnedFishGold, inventory.Model.Gold);
            Assert.AreEqual(0, inventory.Model.GetCount(ItemIds.Anchovy));
            Assert.AreEqual(0, inventory.Model.GetCount(ItemIds.AetherTuna));

            // Individual item sell & bilateral trade apply
            Assert.IsTrue(inventory.Model.TryAddItem(ItemIds.SeaShell, 3, 99));
            Assert.IsTrue(inventory.TrySell(ItemIds.SeaShell, 1, out int shellEarned));
            Assert.Greater(shellEarned, 0);
            Assert.AreEqual(2, inventory.Model.GetCount(ItemIds.SeaShell));

            int pearlsBeforeTrade = inventory.Model.GetCount(ItemIds.TidalPearl);
            Assert.IsTrue(inventory.ApplyCommittedTrade(true, ItemIds.SeaShell, 1, ItemIds.TidalPearl, 1),
                "ApplyCommittedTrade should swap 1 SeaShell for 1 TidalPearl.");
            Assert.AreEqual(1, inventory.Model.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(pearlsBeforeTrade + 1, inventory.Model.GetCount(ItemIds.TidalPearl));

            // 2. Vitals: HP, Mana regen, Level/XP, coastal_potion, mana_elixir, Downed & Revive
            int maxHp = vitals.Model.MaxHp;
            int taken = vitals.TakeDamage(35);
            Assert.AreEqual(35, taken);
            Assert.AreEqual(maxHp - 35, vitals.Model.CurrentHp);

            Assert.IsTrue(vitals.ConsumePotionEffect(out int healedHp, out _), "coastal_potion should heal damaged player.");
            Assert.Greater(healedHp, 0);

            Assert.IsTrue(vitals.Model.TrySpendMana(45), "Spending 45 mana should succeed.");
            int manaAfterSpend = vitals.Model.CurrentMana;
            yield return new WaitForSeconds(1.1f);
            Assert.Greater(vitals.Model.CurrentMana, manaAfterSpend, "Passive mana regeneration should restore mana over time.");

            Assert.IsTrue(vitals.ConsumeManaElixirEffect(out int elixirMana), "mana_elixir should restore mana.");
            Assert.Greater(elixirMana, 0);

            int levelBefore = vitals.Model.Level;
            int maxHpBefore = vitals.Model.MaxHp;
            vitals.Model.AddExperience(300);
            Assert.Greater(vitals.Model.Level, levelBefore, "Adding 300 XP should level up the traveler.");
            Assert.Greater(vitals.Model.MaxHp, maxHpBefore, "Leveling up should increase MaxHp.");

            // Downed & Revive
            vitals.TakeDamage(vitals.Model.CurrentHp + 50);
            Assert.IsTrue(vitals.IsDowned, "Lethal damage must transition PlayerVitals into IsDowned.");
            vitals.Revive(0.4f);
            Assert.IsFalse(vitals.IsDowned, "Revive must clear IsDowned.");
            Assert.GreaterOrEqual(vitals.Model.CurrentHp, 1, "Revived player must have positive HP.");

            // 3. UI Panels: cycle every modal and HUD view with 0 runtime exceptions
            hud.OpenInventory();
            yield return null;
            Assert.AreEqual(CoastalUiModal.Inventory, hud.ActiveModal);

            hud.OpenShop();
            yield return null;
            Assert.AreEqual(CoastalUiModal.Shop, hud.ActiveModal);

            hud.OpenSocialTrade();
            yield return null;
            Assert.AreEqual(CoastalUiModal.SocialTrade, hud.ActiveModal);

            hud.OpenLogin();
            yield return null;
            Assert.AreEqual(CoastalUiModal.Login, hud.ActiveModal);

            hud.CloseAllModals();
            yield return null;
            Assert.AreEqual(CoastalUiModal.None, hud.ActiveModal);

            // Verify HUD Canvas and FishingOverlayView exist cleanly
            Assert.IsNotNull(GameObject.Find("CoastalHudCanvas"), "CoastalHudCanvas should exist.");
            FishingOverlayView fishingOverlay = UnityEngine.Object.FindFirstObjectByType<FishingOverlayView>();
            Assert.IsNotNull(fishingOverlay, "FishingOverlayView should exist.");

            AssertNoRuntimeErrors("Test04_EconomyVitalsAndAllUiPanelsZeroExceptions");
        }

        // =====================================================================
        // TEST 5: WHISPERING FOREST NODES, ALL 4 WEAPONS, ALL 4 ENEMIES, BOSS BAR & DOWNED
        // =====================================================================
        [UnityTest]
        public IEnumerator Test05_WhisperingForest_NodesAll4WeaponsAll4EnemiesBossBarAndDowned()
        {
            InitializeIsolatedGuestSession("e2e_combat");
            yield return LoadSceneSingleAndSettle(AppSceneNames.WhisperingForest);

            CoastalGameHudController hud = UnityEngine.Object.FindFirstObjectByType<CoastalGameHudController>();
            if (hud != null) hud.CloseAllModals();
            yield return null;

            // --- Part A: Forest Resource Nodes + Backtrack Persistence ---
            ForestResourceNode[] nodes = UnityEngine.Object.FindObjectsByType<ForestResourceNode>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(nodes.Length, 9, "12_WhisperingForest should contain 9 ForestResourceNode instances.");

            ForestResourceNode targetNode = nodes[0];
            for (int i = 1; i < nodes.Length; i++)
            {
                if (nodes[i].slotIndex < targetNode.slotIndex)
                {
                    targetNode = nodes[i];
                }
            }

            string nodeKey = targetNode.worldKey;
            int guard = 0;
            while (!targetNode.IsDepleted && guard++ < 10)
            {
                Assert.IsTrue(targetNode.TryHarvest(), $"Harvesting '{nodeKey}' should succeed.");
            }
            Assert.IsTrue(targetNode.IsDepleted, $"Node '{nodeKey}' should be depleted.");

            // Backtrack to 11_CoastalVillage and return to 12_WhisperingForest
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_village", "from_forest");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;
            Assert.AreEqual(AppSceneNames.CoastalVillage, SceneManager.GetActiveScene().name);

            AppSessionRoot.Instance.Transitions.TravelToZone("whispering_forest", "from_village");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;
            Assert.AreEqual(AppSceneNames.WhisperingForest, SceneManager.GetActiveScene().name);

            hud = UnityEngine.Object.FindFirstObjectByType<CoastalGameHudController>();
            if (hud != null) hud.CloseAllModals();
            yield return null;

            ForestResourceNode[] reloadedNodes = UnityEngine.Object.FindObjectsByType<ForestResourceNode>(FindObjectsSortMode.None);
            ForestResourceNode reloadedTarget = null;
            for (int i = 0; i < reloadedNodes.Length; i++)
            {
                if (string.Equals(reloadedNodes[i].worldKey, nodeKey, StringComparison.Ordinal))
                {
                    reloadedTarget = reloadedNodes[i];
                    break;
                }
            }
            Assert.IsNotNull(reloadedTarget);
            Assert.IsTrue(reloadedTarget.IsDepleted, $"Node '{nodeKey}' must remain depleted after backtracking.");

            // --- Part B: Action RPG Combat (All 4 Weapons, All 4 Enemies, Dodge, Special, Boss Bar, Downed/Revive) ---
            PlayerCombatController playerCombat = UnityEngine.Object.FindFirstObjectByType<PlayerCombatController>();
            PlayerInventory inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            PlayerVitals vitals = UnityEngine.Object.FindFirstObjectByType<PlayerVitals>();
            CombatVfxPool vfxPool = UnityEngine.Object.FindFirstObjectByType<CombatVfxPool>();
            FloatingTextPool textPool = UnityEngine.Object.FindFirstObjectByType<FloatingTextPool>();

            Assert.IsNotNull(playerCombat, "12_WhisperingForest must contain PlayerCombatController.");
            Assert.IsNotNull(inventory);
            Assert.IsNotNull(vitals);
            Assert.IsNotNull(vfxPool, "12_WhisperingForest must contain CombatVfxPool.");
            Assert.IsNotNull(textPool, "12_WhisperingForest must contain FloatingTextPool.");

            CombatEnemyController[] enemies = UnityEngine.Object.FindObjectsByType<CombatEnemyController>(FindObjectsSortMode.None);
            CombatEnemyController crab = null;
            CombatEnemyController spore = null;
            CombatEnemyController guardian = null;
            CombatEnemyController boss = null;

            for (int i = 0; i < enemies.Length; i++)
            {
                enemies[i].EnsureInitialized();
                switch (enemies[i].Archetype)
                {
                    case EnemyArchetype.ShoreCrab: if (crab == null) crab = enemies[i]; break;
                    case EnemyArchetype.SporeCreature: if (spore == null) spore = enemies[i]; break;
                    case EnemyArchetype.ArmoredGuardian: if (guardian == null) guardian = enemies[i]; break;
                    case EnemyArchetype.ReefWardenBoss: if (boss == null) boss = enemies[i]; break;
                }
            }

            Assert.IsNotNull(crab, "12_WhisperingForest must have ShoreCrab.");
            Assert.IsNotNull(spore, "12_WhisperingForest must have SporeCreature.");
            Assert.IsNotNull(guardian, "12_WhisperingForest must have ArmoredGuardian.");
            Assert.IsNotNull(boss, "12_WhisperingForest must have ReefWardenBoss.");
            Assert.IsTrue(boss.IsBoss);

            // Set up virtual keyboard & mouse for live Dodge, Primary Attack (all 4 weapons), and Special Skill
            _virtualKeyboard = InputSystem.AddDevice<Keyboard>();
            _virtualMouse = InputSystem.AddDevice<Mouse>();
            _virtualKeyboard.MakeCurrent();
            _virtualMouse.MakeCurrent();
            yield return null;

            // Equip all 4 starter weapons into hotbar slots 2..5
            string[] weapons =
            {
                CombatItemIds.IronShortsword,
                CombatItemIds.FlintShiv,
                CombatItemIds.OakShortbow,
                CombatItemIds.ApprenticeStaff
            };
            for (int w = 0; w < weapons.Length; w++)
            {
                inventory.Model.SetSlot(2 + w, weapons[w], 1);
            }

            // Position virtual mouse at screen center so EventSystem.IsPointerOverGameObject() is false
            Vector2 centerScreen = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            InputSystem.QueueStateEvent(_virtualMouse, new MouseState { position = centerScreen, buttons = 0 });
            yield return null;

            // 1. Test Dodge Roll (LeftShift -> i-frames)
            // Note: do NOT call InputSystem.Update() before yield return null, otherwise Unity's next-frame
            // InputSystem update clears wasPressedThisFrame before MonoBehaviour.Update() runs.
            InputSystem.QueueStateEvent(_virtualKeyboard, new KeyboardState(Key.LeftShift));
            yield return null;
            Assert.IsTrue(playerCombat.IsDodgeRolling, "Pressing LeftShift should trigger Dodge Roll.");
            Assert.IsTrue(playerCombat.IsInvulnerable, "Dodge Roll should grant i-frames.");
            InputSystem.QueueStateEvent(_virtualKeyboard, new KeyboardState());
            yield return new WaitForSeconds(PlayerCombatController.DodgeIFrameSeconds + 0.05f);
            Assert.IsFalse(playerCombat.IsDodgeRolling, "Dodge Roll i-frames should expire after DodgeIFrameSeconds.");

            // 2. Test live Primary Attacks with all 4 starter weapons against live enemies
            CombatEnemyController[] targets = { crab, spore, guardian, boss };
            for (int w = 0; w < weapons.Length; w++)
            {
                inventory.Model.SelectHotbar(2 + w);
                vitals.Model.Heal(vitals.Model.MaxHp);
                vitals.Model.RestoreMana(vitals.Model.MaxMana);
                CombatEnemyController target = targets[w];

                // Position player directly South of the enemy and aim mouse at the enemy's screen position
                TeleportTraveler(playerCombat.transform, target.transform.position + Vector3.back * 1.15f);
                yield return null;

                Camera mainCam = Camera.main;
                Vector2 mousePos = mainCam != null
                    ? (Vector2)mainCam.WorldToScreenPoint(target.transform.position)
                    : centerScreen;

                int hpBefore = target.CurrentHp;

                // Release first, then press LMB without premature InputSystem.Update() so wasPressedThisFrame fires in Update()
                InputSystem.QueueStateEvent(_virtualMouse, new MouseState { position = mousePos, buttons = 0 });
                yield return null;

                InputSystem.QueueStateEvent(_virtualMouse, new MouseState { position = mousePos }.WithButton(MouseButton.Left, true));
                yield return null;

                InputSystem.QueueStateEvent(_virtualMouse, new MouseState { position = mousePos, buttons = 0 });
                yield return null;

                Assert.Less(target.CurrentHp, hpBefore,
                    $"Primary attack with '{weapons[w]}' should damage {target.Archetype} (HP stayed {target.CurrentHp}).");

                // Wait for weapon primary cooldown to clear before next weapon test
                yield return new WaitForSeconds(0.8f);
            }

            // 3. Test Weapon Special Skill (Q key with Iron Shortsword WhirlwindCleave)
            inventory.Model.SelectHotbar(2); // IronShortsword
            vitals.Model.Heal(vitals.Model.MaxHp);
            vitals.Model.RestoreMana(vitals.Model.MaxMana);
            TeleportTraveler(playerCombat.transform, guardian.transform.position + Vector3.back * 1.1f);
            yield return null;

            int guardianHpBeforeSpecial = guardian.CurrentHp;
            InputSystem.QueueStateEvent(_virtualKeyboard, new KeyboardState(Key.Q));
            yield return null;
            InputSystem.QueueStateEvent(_virtualKeyboard, new KeyboardState());
            yield return null;

            Assert.Greater(playerCombat.SpecialCooldownRemaining, 0f, "Pressing Q should trigger Weapon Special cooldown.");
            Assert.Less(guardian.CurrentHp, guardianHpBeforeSpecial, "WhirlwindCleave special should damage nearby ArmoredGuardian.");

            // 4. Test attackSeqId Dedupe + BossHealthBarView Event + Boss Phase 2 Transition
            bool bossBarNotifiedVisible = false;
            int observedBossPhase = 1;
            Action<bool, string, int, int, int> onBossChanged = (visible, name, hp, maxHp, phase) =>
            {
                if (visible)
                {
                    bossBarNotifiedVisible = true;
                    observedBossPhase = phase;
                }
            };
            CombatEnemyController.OnBossStatusChanged += onBossChanged;

            try
            {
                int bossHpStart = boss.CurrentHp;
                Assert.IsTrue(boss.ApplyAuthoritativeDamage(20, false, Vector3.forward, attackSeqId: 9001));
                Assert.AreEqual(bossHpStart - 20, boss.CurrentHp);
                Assert.IsFalse(boss.ApplyAuthoritativeDamage(20, false, Vector3.forward, attackSeqId: 9001),
                    "Duplicate attackSeqId must be rejected by RecentHitLedger.");
                Assert.AreEqual(bossHpStart - 20, boss.CurrentHp);
                Assert.IsTrue(bossBarNotifiedVisible, "Hitting ReefWardenBoss must notify BossHealthBarView.");

                // Push Boss below 50% HP to verify Phase 2 transition
                int damageToPhase2 = Mathf.Max(1, boss.CurrentHp - (boss.MaxHp / 2) + 5);
                Assert.IsTrue(boss.ApplyAuthoritativeDamage(damageToPhase2, true, Vector3.forward, attackSeqId: 9002));
                Assert.AreEqual(2, boss.BossPhase, "ReefWardenBoss must enter Phase 2 below 50% HP.");
                Assert.AreEqual(2, observedBossPhase, "BossHealthBarView callback should receive Phase 2.");
            }
            finally
            {
                CombatEnemyController.OnBossStatusChanged -= onBossChanged;
            }

            // 5. Test Player Downed & Co-op Revive
            playerCombat.ReceiveEnemyDamage(9999, Vector3.back * 2f);
            Assert.IsTrue(playerCombat.IsDowned, "Lethal enemy damage must put PlayerCombatController into Downed state.");
            Assert.Greater(playerCombat.DownedRemainingSeconds, 0f);

            playerCombat.CompleteCoopRevive(0.4f);
            Assert.IsFalse(playerCombat.IsDowned, "CompleteCoopRevive must clear Downed state.");
            Assert.IsTrue(playerCombat.IsInvulnerable, "CompleteCoopRevive must grant post-revive i-frames.");
            Assert.Greater(vitals.Model.CurrentHp, 0, "Revived player must have positive HP.");

            // 6. Test M5 Crafting, Equipment Stats & Procedural Audio
            inventory.Model.AddGold(100);
            Assert.IsTrue(inventory.Model.TryAddItem(ItemIds.AncientOakWood, 4, 99), "Should add AncientOakWood for M5 crafting test.");
            Assert.IsTrue(inventory.Model.TryAddItem(ItemIds.SeaShell, 2, 99), "Should add SeaShell for M5 crafting test.");
            Assert.IsTrue(inventory.TryCraftById("craft_oak_buckler", out string craftReason),
                $"M5 Crafting craft_oak_buckler should succeed (reason: {craftReason}).");
            Assert.GreaterOrEqual(inventory.Model.GetCount(ItemIds.OakBuckler), 1, "Crafted OakBuckler should be in inventory.");

            int bucklerSlot = -1;
            for (int s = 0; s < inventory.Model.SlotCount; s++)
            {
                if (inventory.Model.GetSlot(s).ItemId == ItemIds.OakBuckler)
                {
                    bucklerSlot = s;
                    break;
                }
            }
            Assert.GreaterOrEqual(bucklerSlot, 0, "Should locate crafted OakBuckler in an inventory slot.");
            Assert.IsTrue(inventory.TryEquipFromSlot(bucklerSlot, out string equipReason),
                $"Equipping OakBuckler should succeed (reason: {equipReason}).");
            GearStats equippedStats = inventory.GetTotalEquipmentStats();
            Assert.Greater(equippedStats.DefBonus, 0, "Equipping OakBuckler should grant positive DefBonus.");

            CoastalAudioManager audioMgr = CoastalAudioManager.EnsureInstance();
            Assert.IsNotNull(audioMgr, "CoastalAudioManager.EnsureInstance() should return a valid instance.");
            audioMgr.PlaySfx(SfxKind.CraftAnvil);
            audioMgr.PlayBgm(BgmTrack.BossArena);
            bool initialMuted = audioMgr.IsMuted;
            audioMgr.ToggleMute();
            Assert.AreEqual(!initialMuted, audioMgr.IsMuted, "ToggleMute should flip IsMuted.");
            audioMgr.SetMuted(initialMuted);

            AssertNoRuntimeErrors("Test05_WhisperingForest_NodesAll4WeaponsAll4EnemiesBossBarAndDowned");
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        private void InitializeIsolatedGuestSession(string tagPrefix)
        {
            AppSessionRoot session = AppSessionRoot.EnsureInitialized();
            session.IsMultiplayerMode = false;
            session.PendingPortalId = PersistenceSchema.DefaultPortalId;

            string tag = tagPrefix + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            AuthResult auth = session.AuthService.LoginAsGuest(tag);
            Assert.IsTrue(auth.Success, "Isolated guest login should succeed.");
            _createdDefaultProfileAccountIds.Add(auth.Account.AccountId);

            CharacterAppearanceData appearance = CharacterAppearanceData.CreateRandom(7319).Sanitized();
            CharacterSlotData hero = CharacterSlotData.CreateNew(0, "E2EHero", appearance);
            Assert.IsTrue(session.SaveService.SaveCharacter(auth.Account.AccountId, hero));
            session.SetActiveCharacter(hero);
        }

        private void HandleLogMessage(string condition, string stackTrace, UnityEngine.LogType type)
        {
            if (type == UnityEngine.LogType.Exception || type == UnityEngine.LogType.Error || type == UnityEngine.LogType.Assert)
            {
                _capturedRuntimeErrors.Add($"[{type}] {condition}\n{stackTrace}");
            }
        }

        private void AssertNoRuntimeErrors(string testName)
        {
            if (_capturedRuntimeErrors.Count > 0)
            {
                Assert.Fail($"{testName} recorded {_capturedRuntimeErrors.Count} runtime error(s)/exception(s):\n"
                    + string.Join("\n---\n", _capturedRuntimeErrors));
            }
        }

        private static void AssertSingleGameplayEntities(string sceneLabel)
        {
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<AppSessionRoot>(FindObjectsSortMode.None).Length,
                $"{sceneLabel}: expected exactly 1 AppSessionRoot.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<TravelerView>(FindObjectsSortMode.None).Length,
                $"{sceneLabel}: expected exactly 1 TravelerView.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<TravelerMotor>(FindObjectsSortMode.None).Length,
                $"{sceneLabel}: expected exactly 1 TravelerMotor.");
        }

        private static void AssertNearSpawnPoint(string portalId)
        {
            ZoneSpawnPoint sp = ZoneSpawnPoint.FindBest(portalId);
            Assert.IsNotNull(sp, $"Expected ZoneSpawnPoint '{portalId}' in active scene.");
            TravelerView traveler = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            Assert.IsNotNull(traveler);
            float dist = Vector3.Distance(traveler.transform.position, sp.transform.position);
            Assert.LessOrEqual(dist, 0.75f,
                $"Traveler at {traveler.transform.position} should spawn near '{portalId}' at {sp.transform.position}.");
        }

        private static void AssertAppearanceApplied(CharacterAppearanceData expected)
        {
            TravelerView traveler = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            Assert.IsNotNull(traveler);
            TravelerSpriteComposer.ComposedSpriteSet expectedSet = CharacterSpriteCache.GetOrBuild(expected);
            Assert.AreEqual(expectedSet.WalkFrames, traveler.frames, "TravelerView frames should match active character appearance.");
        }

        private static void TeleportTraveler(Transform target, Vector3 worldPos)
        {
            CharacterController cc = target.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            target.position = worldPos;
            if (cc != null) cc.enabled = true;
        }

        private static IEnumerator LoadSceneSingleAndSettle(string sceneName)
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, $"Failed to load scene '{sceneName}'.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return null;
        }

        private static IEnumerator WaitForTransitionComplete(SceneTransitionManager transitions, float timeoutSeconds)
        {
            Assert.IsNotNull(transitions);
            float elapsed = 0f;
            while (transitions.IsTransitioning && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsFalse(transitions.IsTransitioning, $"Scene transition did not complete within {timeoutSeconds:F1}s.");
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

        private static IEnumerator WaitUntil(Func<bool> predicate, float timeoutSeconds, string failMessage)
        {
            float elapsed = 0f;
            while (!predicate() && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(predicate(), $"{failMessage} (timed out after {timeoutSeconds:F1}s)");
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
            return FindTravelersForRunner(runner).Count;
        }

        private static List<NetworkedTraveler> FindTravelersForRunner(NetworkRunner runner)
        {
            var list = new List<NetworkedTraveler>(8);
            if (runner == null) return list;
            NetworkedTraveler[] all = UnityEngine.Object.FindObjectsByType<NetworkedTraveler>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].Runner == runner)
                {
                    list.Add(all[i]);
                }
            }
            return list;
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

        private IEnumerator ShutdownAllPeerClients()
        {
            for (int i = _activePeerClients.Count - 1; i >= 0; i--)
            {
                MultiPeerTestClient client = _activePeerClients[i];
                if (client != null)
                {
                    yield return WaitForTask(client.ShutdownAsync(), 5f);
                }
            }
            _activePeerClients.Clear();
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
                    // Best-effort cleanup of temp test folders.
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
        // MULTI-PEER SHARED MODE TEST CLIENT (8 PEERS IN 1 SESSION)
        // =====================================================================
        private sealed class MultiPeerTestClient : INetworkRunnerCallbacks
        {
            public readonly int SlotIndex;
            public readonly string DisplayName;
            public readonly CharacterAppearanceData Appearance;
            public readonly int Level;
            public readonly string HeldItemId;

            private readonly Vector3 _spawnPos;
            private readonly NetworkObject _travelerPrefab;
            private readonly NetworkObject _worldRecordPrefab;
            private readonly CoastalSessionConfig _sessionConfig;

            private GameObject _runnerGo;
            private bool _localSpawned;
            private bool _worldRecordSpawned;

            public NetworkRunner Runner { get; private set; }
            public Task<StartGameResult> StartTask { get; private set; }

            public MultiPeerTestClient(
                int slotIndex,
                string displayName,
                CharacterAppearanceData appearance,
                int level,
                string heldItemId,
                Vector3 spawnPos,
                NetworkObject travelerPrefab,
                NetworkObject worldRecordPrefab,
                CoastalSessionConfig sessionConfig)
            {
                SlotIndex = slotIndex;
                DisplayName = displayName;
                Appearance = appearance.Sanitized();
                Level = level;
                HeldItemId = heldItemId;
                _spawnPos = spawnPos;
                _travelerPrefab = travelerPrefab;
                _worldRecordPrefab = worldRecordPrefab;
                _sessionConfig = sessionConfig;
            }

            public Task<StartGameResult> StartSharedAsync(
                string roomName,
                int maxPlayers,
                Dictionary<string, SessionProperty> sessionProperties,
                FusionAppSettings cloudSettings,
                NetworkProjectConfig multiPeerConfig)
            {
                _runnerGo = new GameObject($"E2EPeerRunner_{SlotIndex}_{DisplayName}");
                Runner = _runnerGo.AddComponent<NetworkRunner>();
                Runner.ProvideInput = true;
                Runner.AddCallbacks(this);

                TestMultiPeerSceneManager sceneManager = _runnerGo.AddComponent<TestMultiPeerSceneManager>();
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

            public async Task ShutdownAsync()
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
                        // Ignore shutdown exceptions on already-failed runners.
                    }
                }

                // Wait for any in-flight StartGame task to finish before destroying the runner GameObject
                // so no async Fusion tasks leak into subsequent PlayMode tests.
                if (StartTask != null && !StartTask.IsCompleted)
                {
                    try
                    {
                        await Task.WhenAny(StartTask, Task.Delay(3000));
                    }
                    catch
                    {
                        // Ignore cancelled StartGame task exceptions.
                    }
                }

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
                    // Do not call CoastalPlayerProfile.SetLocalDisplayName here: its static event
                    // would overwrite every already-spawned multi-peer NetworkedTraveler's DisplayName.
                    NetworkedTraveler.LocalPreferredAppearance = Appearance;

                    NetworkObject avatarObj = runner.Spawn(_travelerPrefab, _spawnPos, Quaternion.identity, player);
                    if (avatarObj != null)
                    {
                        _localSpawned = true;
                        runner.SetPlayerObject(player, avatarObj);

                        NetworkedTraveler traveler = avatarObj.GetComponent<NetworkedTraveler>();
                        if (traveler != null)
                        {
                            traveler.SetDisplayName(DisplayName);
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
        // LIGHTWEIGHT MULTI-PEER SCENE MANAGER (AVOIDS LOADING 8 FULL COPIES OF GAMEPLAY SCENES)
        // =====================================================================
        private sealed class TestMultiPeerSceneManager : MonoBehaviour, INetworkSceneManager
        {
            private static int s_peerSceneCounter;

            private Scene _peerScene;
            private SceneRef _loadedSceneRef;

            public bool IsBusy => false;
            public Scene MainRunnerScene => _peerScene;

            public void Initialize(NetworkRunner runner)
            {
                _peerScene = SceneManager.CreateScene(
                    $"E2EPeerScene_{++s_peerSceneCounter}",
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
