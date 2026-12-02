using Aetherlands.AppFlow;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.AppFlow.Tests
{
    public sealed class WorldNodeStateTests
    {
        [SetUp]
        public void SetUp()
        {
            WorldNodeStateRegistry.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            WorldNodeStateRegistry.ResetAll();
        }

        [Test]
        public void ZoneRegistry_ResolvesWhisperingForestSceneAndDisplayName()
        {
            Assert.AreEqual("12_WhisperingForest", AppSceneNames.WhisperingForest);
            Assert.AreEqual(AppSceneNames.WhisperingForest, ZoneRegistry.ResolveSceneName("whispering_forest"));
            Assert.AreEqual("Whispering Forest", ZoneRegistry.ResolveDisplayName("whispering_forest"));

            ZoneRegistry registry = ScriptableObject.CreateInstance<ZoneRegistry>();
            try
            {
                ZoneDefinition byId = registry.FindById("whispering_forest");
                Assert.IsNotNull(byId, "ZoneRegistry should contain 'whispering_forest'.");
                Assert.AreEqual("Whispering Forest", byId.DisplayName);
                Assert.AreEqual(AppSceneNames.WhisperingForest, byId.SceneName);
                Assert.AreEqual("from_village", byId.DefaultPortalId);
                Assert.IsTrue(byId.IsUnlocked);

                ZoneDefinition byScene = registry.FindBySceneName(AppSceneNames.WhisperingForest);
                Assert.IsNotNull(byScene);
                Assert.AreEqual("whispering_forest", byScene.ZoneId);
            }
            finally
            {
                Object.DestroyImmediate(registry);
            }
        }

        [Test]
        public void WorldNodeStateRegistry_TracksChargesAndPreventsHarvestingPastZero()
        {
            const string oakKey = "whispering_forest:oak_0";
            const string herbKey = "whispering_forest:herb_0";

            WorldNodeStateRegistry.RegisterNode(oakKey, 0, 2);
            WorldNodeStateRegistry.RegisterNode(herbKey, 3, 2);

            Assert.AreEqual(2, WorldNodeStateRegistry.GetRemainingCharges(oakKey, 2));
            Assert.IsFalse(WorldNodeStateRegistry.IsDepleted(oakKey, 2));

            Assert.IsTrue(WorldNodeStateRegistry.TryHarvest(oakKey, 2, out int remaining1));
            Assert.AreEqual(1, remaining1);
            Assert.AreEqual(1, WorldNodeStateRegistry.GetRemainingCharges(oakKey, 2));
            Assert.IsFalse(WorldNodeStateRegistry.IsDepleted(oakKey, 2));

            Assert.IsTrue(WorldNodeStateRegistry.TryHarvest(oakKey, 2, out int remaining2));
            Assert.AreEqual(0, remaining2);
            Assert.AreEqual(0, WorldNodeStateRegistry.GetRemainingCharges(oakKey, 2));
            Assert.IsTrue(WorldNodeStateRegistry.IsDepleted(oakKey, 2));

            // Attempting to harvest past 0 must fail and remain at 0.
            Assert.IsFalse(WorldNodeStateRegistry.TryHarvest(oakKey, 2, out int remaining3));
            Assert.AreEqual(0, remaining3);
            Assert.AreEqual(0, WorldNodeStateRegistry.GetRemainingCharges(oakKey, 2));

            // Unrelated node must remain untouched.
            Assert.AreEqual(2, WorldNodeStateRegistry.GetRemainingCharges(herbKey, 2));
            Assert.IsFalse(WorldNodeStateRegistry.IsDepleted(herbKey, 2));
        }

        [Test]
        public void WorldNodeStateRegistry_RetainsDepletedStateAcrossSimulatedReload()
        {
            const string crystalKey = "whispering_forest:crystal_0";

            WorldNodeStateRegistry.RegisterNode(crystalKey, 6, 2);
            Assert.IsTrue(WorldNodeStateRegistry.TryHarvest(crystalKey, 2, out _));
            Assert.IsTrue(WorldNodeStateRegistry.TryHarvest(crystalKey, 2, out int rem));
            Assert.AreEqual(0, rem);
            Assert.IsTrue(WorldNodeStateRegistry.IsDepleted(crystalKey, 2));

            // Simulate scene unload/reload re-registering the same stable world key.
            WorldNodeStateRegistry.RegisterNode(crystalKey, 6, 2);

            Assert.AreEqual(0, WorldNodeStateRegistry.GetRemainingCharges(crystalKey, 2));
            Assert.IsTrue(WorldNodeStateRegistry.IsDepleted(crystalKey, 2));
            Assert.IsFalse(WorldNodeStateRegistry.TryHarvest(crystalKey, 2, out int postReloadRem));
            Assert.AreEqual(0, postReloadRem);
        }

        [Test]
        public void WorldNodeStateRegistry_AppliesNetworkSnapshotsCleanly()
        {
            const string oakKey = "whispering_forest:oak_0";
            const string herbKey = "whispering_forest:herb_0";
            const string crystalKey = "whispering_forest:crystal_0";
            const string lateCrystalKey = "whispering_forest:crystal_1";

            WorldNodeStateRegistry.RegisterNode(oakKey, 0, 2);
            WorldNodeStateRegistry.RegisterNode(herbKey, 3, 2);

            // Encoding: 0 = untouched/default, N+1 = N remaining charges (1 = depleted).
            var snapshot = new byte[WorldNodeStateRegistry.MaxNetworkSlots];
            snapshot[0] = 1; // depleted (0 remaining)
            snapshot[3] = 2; // 1 charge remaining
            snapshot[6] = 0; // untouched
            snapshot[7] = 1; // depleted before node is registered (late-join scenario)

            WorldNodeStateRegistry.ApplyNetworkSnapshot(snapshot);

            Assert.AreEqual(0, WorldNodeStateRegistry.GetRemainingCharges(oakKey, 2));
            Assert.IsTrue(WorldNodeStateRegistry.IsDepleted(oakKey, 2));

            Assert.AreEqual(1, WorldNodeStateRegistry.GetRemainingCharges(herbKey, 2));
            Assert.IsFalse(WorldNodeStateRegistry.IsDepleted(herbKey, 2));

            // Registering an untouched slot starts at full charges.
            WorldNodeStateRegistry.RegisterNode(crystalKey, 6, 2);
            Assert.AreEqual(2, WorldNodeStateRegistry.GetRemainingCharges(crystalKey, 2));
            Assert.IsFalse(WorldNodeStateRegistry.IsDepleted(crystalKey, 2));

            // Registering a slot that already has a pending network snapshot adopts the snapshot immediately.
            WorldNodeStateRegistry.RegisterNode(lateCrystalKey, 7, 2);
            Assert.AreEqual(0, WorldNodeStateRegistry.GetRemainingCharges(lateCrystalKey, 2));
            Assert.IsTrue(WorldNodeStateRegistry.IsDepleted(lateCrystalKey, 2));
        }
    }
}
