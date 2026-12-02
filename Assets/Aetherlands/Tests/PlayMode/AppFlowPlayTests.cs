using System;
using System.Collections;
using System.IO;
using Aetherlands.AppFlow;
using Aetherlands.Character;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Persistence;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aetherlands.Coast.Tests
{
    public sealed class AppFlowPlayTests
    {
        static int cleanupSceneCounter;

        CharacterAppearanceData customAppearance;
        string createdAccountId;
        string saveRootDirectory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (AppSessionRoot.Instance != null)
            {
                UnityEngine.Object.Destroy(AppSessionRoot.Instance.gameObject);
                yield return null;
            }

            CharacterSpriteCache.Clear();
            WorldNodeStateRegistry.ResetAll();

            var session = AppSessionRoot.EnsureInitialized();
            session.IsMultiplayerMode = false;
            session.PendingPortalId = PersistenceSchema.DefaultPortalId;
            saveRootDirectory = session.FileStore != null ? session.FileStore.RootDirectory : null;

            string guestTag = "playtest_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            AuthResult auth = session.AuthService.LoginAsGuest(guestTag);
            Assert.IsTrue(auth.Success, "Guest login should succeed.");
            Assert.IsNotNull(auth.Account, "Guest account summary should not be null.");
            createdAccountId = auth.Account.AccountId;

            customAppearance = new CharacterAppearanceData
            {
                BodyType = 1,
                SkinToneIndex = 4,
                EyeStyle = 2,
                HairStyle = 5,
                ShirtStyle = 3,
                PantsStyle = 2,
                BootsStyle = 1,
                HatStyle = 2,
                AccessoryStyle = 3,
                EyeColor = new Color32(44, 118, 168, 255),
                HairColor = new Color32(196, 128, 54, 255),
                ShirtColor = new Color32(191, 91, 67, 255),
                PantsColor = new Color32(52, 77, 99, 255),
                BootsColor = new Color32(114, 166, 79, 255),
                HatColor = new Color32(230, 184, 92, 255),
                AccessoryColor = new Color32(138, 92, 154, 255)
            }.Sanitized();

            CharacterSlotData hero = CharacterSlotData.CreateNew(0, "PlayTestHero", customAppearance);
            Assert.IsTrue(session.SaveService.SaveCharacter(createdAccountId, hero), "Saving custom guest character should succeed.");
            session.SetActiveCharacter(hero);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (AppSessionRoot.Instance != null)
            {
                UnityEngine.Object.Destroy(AppSessionRoot.Instance.gameObject);
                yield return null;
            }

            NetworkedTraveler.LocalPreferredAppearance = CharacterAppearanceData.CreateDefaultTraveler();
            CharacterSpriteCache.Clear();
            WorldNodeStateRegistry.ResetAll();

            CleanupTestSaveFiles();

            // Leave a clean empty active scene so subsequent PlayMode tests (e.g. CrossingTests)
            // never encounter leftover gameplay roots, cameras, or EventSystems.
            Scene emptyScene = SceneManager.CreateScene("AppFlowPlayTests_Empty_" + (++cleanupSceneCounter));
            SceneManager.SetActiveScene(emptyScene);

            int loadedCount = SceneManager.sceneCount;
            var scenesToUnload = new Scene[loadedCount];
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
        }

        [UnityTest]
        public IEnumerator GuestCharacter_LoadsCoastalCrossing_AppliesAppearanceAndStarterInventory()
        {
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalCrossing);

            Assert.AreEqual(AppSceneNames.CoastalCrossing, SceneManager.GetActiveScene().name);

            ZoneSceneBootstrapper bootstrapper = UnityEngine.Object.FindFirstObjectByType<ZoneSceneBootstrapper>();
            Assert.IsNotNull(bootstrapper, "10_CoastalCrossing should contain a ZoneSceneBootstrapper.");
            Assert.AreEqual("coastal_crossing", bootstrapper.zoneId);

            TravelerView traveler = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            Assert.IsNotNull(traveler, "10_CoastalCrossing should contain a TravelerView.");
            Assert.IsNotNull(traveler.portrait, "TravelerView portrait SpriteRenderer should be assigned.");

            TravelerSpriteComposer.ComposedSpriteSet expectedSprites = CharacterSpriteCache.GetOrBuild(customAppearance);
            Assert.AreEqual(expectedSprites.WalkFrames, traveler.frames, "ZoneSceneBootstrapper should apply the custom character appearance frames.");
            Assert.IsNotNull(traveler.portrait.sprite, "TravelerView portrait should display an active sprite.");
            Assert.AreEqual(customAppearance, NetworkedTraveler.LocalPreferredAppearance, "NetworkedTraveler.LocalPreferredAppearance should match custom appearance.");

            PlayerInventory inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(inventory, "10_CoastalCrossing should contain a PlayerInventory.");
            Assert.AreEqual(50, inventory.Model.Gold, "Starter Gold should match CharacterSlotData.CreateNew (50).");
            Assert.AreEqual(1, inventory.Model.GetCount(ItemIds.FishingRod), "Starter inventory should contain 1 Fishing Rod.");
            Assert.AreEqual(2, inventory.Model.GetCount(ItemIds.CoastalPotion), "Starter inventory should contain 2 Coastal Potions.");
            Assert.AreEqual(ItemIds.FishingRod, inventory.Model.GetSlot(0).ItemId);
            Assert.AreEqual(ItemIds.CoastalPotion, inventory.Model.GetSlot(1).ItemId);
        }

        [UnityTest]
        public IEnumerator TravelBetweenCrossingAndVillage_SpawnsAtPortalsAndPreservesState()
        {
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalCrossing);
            Assert.AreEqual(AppSceneNames.CoastalCrossing, SceneManager.GetActiveScene().name);

            // Mutate live inventory & gold before traveling so preservation across scenes is explicitly verified.
            PlayerInventory crossingInventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(crossingInventory);
            crossingInventory.Model.AddGold(125);
            Assert.IsTrue(crossingInventory.Model.TryAddItem(ItemIds.TidalPearl, 3, 99), "Adding Tidal Pearls to inventory should succeed.");
            Assert.AreEqual(175, crossingInventory.Model.Gold);
            Assert.AreEqual(3, crossingInventory.Model.GetCount(ItemIds.TidalPearl));

            // Travel from 10_CoastalCrossing -> 11_CoastalVillage
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_village", "from_crossing");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.CoastalVillage, SceneManager.GetActiveScene().name, "Active scene should be 11_CoastalVillage.");

            GameObject spawnFromCrossing = GameObject.Find("Spawn_FromCrossing");
            Assert.IsNotNull(spawnFromCrossing, "11_CoastalVillage should contain Spawn_FromCrossing.");

            TravelerView villageTraveler = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            Assert.IsNotNull(villageTraveler, "11_CoastalVillage should contain a TravelerView.");
            float distToVillageSpawn = Vector3.Distance(villageTraveler.transform.position, spawnFromCrossing.transform.position);
            Assert.LessOrEqual(distToVillageSpawn, 0.5f,
                $"Traveler at {villageTraveler.transform.position} should spawn near Spawn_FromCrossing at {spawnFromCrossing.transform.position}.");

            // Verify Gold, Inventory, and Appearance were preserved into Coastal Village
            PlayerInventory villageInventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(villageInventory, "11_CoastalVillage should contain a PlayerInventory.");
            Assert.AreEqual(175, villageInventory.Model.Gold, "Gold should be preserved across zone transition.");
            Assert.AreEqual(1, villageInventory.Model.GetCount(ItemIds.FishingRod), "Fishing Rod should be preserved.");
            Assert.AreEqual(2, villageInventory.Model.GetCount(ItemIds.CoastalPotion), "Coastal Potions should be preserved.");
            Assert.AreEqual(3, villageInventory.Model.GetCount(ItemIds.TidalPearl), "Added Tidal Pearls should be preserved.");

            TravelerSpriteComposer.ComposedSpriteSet expectedSprites = CharacterSpriteCache.GetOrBuild(customAppearance);
            Assert.AreEqual(expectedSprites.WalkFrames, villageTraveler.frames, "Custom appearance frames should be preserved in Coastal Village.");
            Assert.AreEqual(customAppearance, AppSessionRoot.Instance.ActiveCharacter.Appearance);
            Assert.AreEqual(customAppearance, NetworkedTraveler.LocalPreferredAppearance);

            // Travel back from 11_CoastalVillage -> 10_CoastalCrossing
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_crossing", "from_village");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.CoastalCrossing, SceneManager.GetActiveScene().name, "Active scene should return to 10_CoastalCrossing.");

            GameObject spawnFromVillage = GameObject.Find("Spawn_FromVillage");
            Assert.IsNotNull(spawnFromVillage, "10_CoastalCrossing should contain Spawn_FromVillage.");

            TravelerView returnTraveler = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            Assert.IsNotNull(returnTraveler, "10_CoastalCrossing should contain a TravelerView after returning.");
            float distToCrossingSpawn = Vector3.Distance(returnTraveler.transform.position, spawnFromVillage.transform.position);
            Assert.LessOrEqual(distToCrossingSpawn, 0.5f,
                $"Traveler at {returnTraveler.transform.position} should spawn near Spawn_FromVillage at {spawnFromVillage.transform.position}.");

            PlayerInventory returnInventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            Assert.IsNotNull(returnInventory);
            Assert.AreEqual(175, returnInventory.Model.Gold, "Gold should remain preserved when returning to Coastal Crossing.");
            Assert.AreEqual(3, returnInventory.Model.GetCount(ItemIds.TidalPearl), "Inventory items should remain preserved on return.");
            Assert.AreEqual(expectedSprites.WalkFrames, returnTraveler.frames, "Custom appearance frames should remain preserved on return.");
        }

        [UnityTest]
        public IEnumerator VillageToWhisperingForest_DepletesNodeAndRetainsStateOnBacktrack()
        {
            yield return LoadSceneSingleAndSettle(AppSceneNames.CoastalVillage);
            Assert.AreEqual(AppSceneNames.CoastalVillage, SceneManager.GetActiveScene().name, "Active scene should be 11_CoastalVillage.");

            GameObject forestGateObj = GameObject.Find("Portal_ForestGateM3");
            Assert.IsNotNull(forestGateObj, "11_CoastalVillage should contain Portal_ForestGateM3.");
            ZonePortalTrigger forestGate = forestGateObj.GetComponent<ZonePortalTrigger>();
            Assert.IsNotNull(forestGate, "Portal_ForestGateM3 should have a ZonePortalTrigger.");
            Assert.IsFalse(forestGate.isLocked, "Portal_ForestGateM3 should be unlocked in M3.");
            Assert.AreEqual("whispering_forest", forestGate.targetZoneId);
            Assert.AreEqual("from_village", forestGate.targetPortalId);

            // Travel from 11_CoastalVillage -> 12_WhisperingForest
            AppSessionRoot.Instance.Transitions.TravelToZone("whispering_forest", "from_village");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.WhisperingForest, SceneManager.GetActiveScene().name, "Active scene should be 12_WhisperingForest.");

            ZoneSpawnPoint forestSpawn = ZoneSpawnPoint.FindBest("from_village");
            Assert.IsNotNull(forestSpawn, "12_WhisperingForest should contain a 'from_village' ZoneSpawnPoint.");
            Assert.AreEqual("from_village", forestSpawn.portalId);

            TravelerView forestTraveler = UnityEngine.Object.FindFirstObjectByType<TravelerView>();
            Assert.IsNotNull(forestTraveler, "12_WhisperingForest should contain a TravelerView.");
            float distToForestSpawn = Vector3.Distance(forestTraveler.transform.position, forestSpawn.transform.position);
            Assert.LessOrEqual(distToForestSpawn, 0.5f,
                $"Traveler at {forestTraveler.transform.position} should spawn near Spawn_FromVillage at {forestSpawn.transform.position}.");

            ForestResourceNode[] initialNodes = UnityEngine.Object.FindObjectsByType<ForestResourceNode>(FindObjectsSortMode.None);
            Assert.IsNotNull(initialNodes);
            Assert.Greater(initialNodes.Length, 0, "12_WhisperingForest should contain ForestResourceNode instances.");

            ForestResourceNode targetNode = initialNodes[0];
            for (int i = 1; i < initialNodes.Length; i++)
            {
                if (initialNodes[i].slotIndex < targetNode.slotIndex)
                {
                    targetNode = initialNodes[i];
                }
            }

            string targetWorldKey = targetNode.worldKey;
            Assert.IsFalse(string.IsNullOrWhiteSpace(targetWorldKey), "Target ForestResourceNode should have a valid worldKey.");
            Assert.IsFalse(targetNode.IsDepleted, $"Target node '{targetWorldKey}' should start intact.");

            int harvestAttempts = 0;
            while (!targetNode.IsDepleted && harvestAttempts < 10)
            {
                harvestAttempts++;
                Assert.IsTrue(targetNode.TryHarvest(), $"Harvest #{harvestAttempts} on '{targetWorldKey}' should succeed.");
            }

            Assert.IsTrue(targetNode.IsDepleted, $"Node '{targetWorldKey}' should be completely depleted.");
            Assert.AreEqual(0, targetNode.RemainingCharges);
            Assert.IsFalse(targetNode.TryHarvest(), "Harvesting an already depleted node must return false.");

            // Backtrack from 12_WhisperingForest -> 11_CoastalVillage
            AppSessionRoot.Instance.Transitions.TravelToZone("coastal_village", "from_forest");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.CoastalVillage, SceneManager.GetActiveScene().name, "Active scene should return to 11_CoastalVillage.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<AppSessionRoot>(FindObjectsSortMode.None).Length,
                "Must not create duplicate AppSessionRoot instances when backtracking to Coastal Village.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<TravelerView>(FindObjectsSortMode.None).Length,
                "Must not create duplicate TravelerView instances when backtracking to Coastal Village.");

            // Return from 11_CoastalVillage -> 12_WhisperingForest
            AppSessionRoot.Instance.Transitions.TravelToZone("whispering_forest", "from_village");
            yield return WaitForTransitionComplete(AppSessionRoot.Instance.Transitions, 10f);
            yield return null;

            Assert.AreEqual(AppSceneNames.WhisperingForest, SceneManager.GetActiveScene().name, "Active scene should be 12_WhisperingForest after returning.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<AppSessionRoot>(FindObjectsSortMode.None).Length,
                "Must have exactly one AppSessionRoot after returning to Whispering Forest.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<TravelerView>(FindObjectsSortMode.None).Length,
                "Must have exactly one TravelerView after returning to Whispering Forest.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<TravelerMotor>(FindObjectsSortMode.None).Length,
                "Must have exactly one TravelerMotor after returning to Whispering Forest.");

            ForestResourceNode[] reloadedNodes = UnityEngine.Object.FindObjectsByType<ForestResourceNode>(FindObjectsSortMode.None);
            ForestResourceNode reloadedTarget = null;
            for (int i = 0; i < reloadedNodes.Length; i++)
            {
                if (string.Equals(reloadedNodes[i].worldKey, targetWorldKey, StringComparison.Ordinal))
                {
                    reloadedTarget = reloadedNodes[i];
                    break;
                }
            }

            Assert.IsNotNull(reloadedTarget, $"Reloaded 12_WhisperingForest should still contain node '{targetWorldKey}'.");
            Assert.IsTrue(reloadedTarget.IsDepleted, $"Node '{targetWorldKey}' must remain depleted after backtracking.");
            Assert.AreEqual(0, reloadedTarget.RemainingCharges);
            Assert.IsFalse(reloadedTarget.TryHarvest(), "Reloaded depleted node must reject further harvests.");
            if (reloadedTarget.intactVisual != null)
            {
                Assert.IsFalse(reloadedTarget.intactVisual.activeSelf, "Depleted node intactVisual should be inactive after reload.");
            }
            if (reloadedTarget.depletedVisual != null)
            {
                Assert.IsTrue(reloadedTarget.depletedVisual.activeSelf, "Depleted node depletedVisual should be active after reload.");
            }
        }

        [UnityTest]
        public IEnumerator WhisperingForest_LoadsCombatRigAndAppliesAuthoritativeDamageWithDedupe()
        {
            yield return LoadSceneSingleAndSettle(AppSceneNames.WhisperingForest);
            Assert.AreEqual(AppSceneNames.WhisperingForest, SceneManager.GetActiveScene().name, "Active scene should be 12_WhisperingForest.");

            PlayerCombatController playerCombat = UnityEngine.Object.FindFirstObjectByType<PlayerCombatController>();
            Assert.IsNotNull(playerCombat, "12_WhisperingForest should contain a PlayerCombatController.");

            CombatVfxPool vfxPool = UnityEngine.Object.FindFirstObjectByType<CombatVfxPool>();
            Assert.IsNotNull(vfxPool, "12_WhisperingForest should contain a CombatVfxPool.");

            FloatingTextPool textPool = UnityEngine.Object.FindFirstObjectByType<FloatingTextPool>();
            Assert.IsNotNull(textPool, "12_WhisperingForest should contain a FloatingTextPool.");

            CombatEnemyController[] enemies = UnityEngine.Object.FindObjectsByType<CombatEnemyController>(FindObjectsSortMode.None);
            Assert.IsNotNull(enemies);
            Assert.GreaterOrEqual(enemies.Length, 6, "12_WhisperingForest should contain at least 6 CombatEnemyController instances.");

            bool hasBoss = false;
            CombatEnemyController targetEnemy = null;
            for (int i = 0; i < enemies.Length; i++)
            {
                enemies[i].EnsureInitialized();
                if (enemies[i].IsBoss)
                {
                    hasBoss = true;
                }
                else if (targetEnemy == null && !enemies[i].IsDead)
                {
                    targetEnemy = enemies[i];
                }
            }

            Assert.IsTrue(hasBoss, "12_WhisperingForest should contain the Reef Warden boss.");
            Assert.IsNotNull(targetEnemy, "12_WhisperingForest should contain an active non-boss enemy.");

            int initialHp = targetEnemy.CurrentHp;
            Assert.Greater(initialHp, 20, "Target enemy should start with > 20 HP.");

            // First authoritative hit with attackSeqId 42 reduces HP cleanly.
            bool firstHit = targetEnemy.ApplyAuthoritativeDamage(12, false, Vector3.forward * 2f, attackSeqId: 42);
            Assert.IsTrue(firstHit, "First authoritative hit should apply.");
            Assert.AreEqual(initialHp - 12, targetEnemy.CurrentHp, "Enemy HP should decrease by 12.");

            // Duplicate attackSeqId 42 must be deduped and not reduce HP again.
            bool duplicateHit = targetEnemy.ApplyAuthoritativeDamage(12, false, Vector3.forward * 2f, attackSeqId: 42);
            Assert.IsFalse(duplicateHit, "Duplicate attackSeqId must be rejected.");
            Assert.AreEqual(initialHp - 12, targetEnemy.CurrentHp, "Deduped hit must not modify enemy HP.");

            // Distinct attackSeqId 43 applies normally.
            bool secondHit = targetEnemy.ApplyAuthoritativeDamage(15, true, Vector3.right * 2f, attackSeqId: 43);
            Assert.IsTrue(secondHit, "Distinct attackSeqId should apply.");
            Assert.AreEqual(Mathf.Max(0, initialHp - 27), targetEnemy.CurrentHp, "Enemy HP should reflect both distinct hits.");
        }

        static IEnumerator LoadSceneSingleAndSettle(string sceneName)
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, $"Failed to start async load for scene '{sceneName}'.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            // Allow Start() on ZoneSceneBootstrapper and scene controllers to execute.
            yield return null;
            yield return null;
        }

        static IEnumerator WaitForTransitionComplete(SceneTransitionManager transitions, float timeoutSeconds)
        {
            Assert.IsNotNull(transitions, "SceneTransitionManager should not be null.");
            float elapsed = 0f;
            while (transitions.IsTransitioning && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsFalse(transitions.IsTransitioning, $"Scene transition did not complete within {timeoutSeconds:F1}s.");
        }

        void CleanupTestSaveFiles()
        {
            if (string.IsNullOrWhiteSpace(saveRootDirectory) || string.IsNullOrWhiteSpace(createdAccountId))
            {
                return;
            }

            string baseName = "chars_" + AtomicJsonFileStore.SanitizeFileSegment(createdAccountId) + ".json";
            TryDeleteFile(Path.Combine(saveRootDirectory, baseName));
            TryDeleteFile(Path.Combine(saveRootDirectory, baseName + ".bak"));
            TryDeleteFile(Path.Combine(saveRootDirectory, baseName + ".tmp"));
        }

        static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Best-effort cleanup of temp PlayMode test files.
            }
        }
    }
}
