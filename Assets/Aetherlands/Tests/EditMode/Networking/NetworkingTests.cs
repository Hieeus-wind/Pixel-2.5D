using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Networking.Tests
{
    public sealed class NetworkingTests
    {
        [Test]
        public void VersionGate_AcceptsMatchingGeneratorAndContentVersions()
        {
            CoastalVersionValidationResult result = CoastalVersionGate.Validate("1", "m2-coast-1", "1", "m2-coast-1");

            Assert.IsTrue(result.IsCompatible);
            Assert.IsTrue(result.GeneratorMatches);
            Assert.IsTrue(result.ContentMatches);
        }

        [Test]
        public void VersionGate_RejectsGeneratorMismatch()
        {
            CoastalVersionValidationResult result = CoastalVersionGate.Validate("1", "m2-coast-1", "2", "m2-coast-1");

            Assert.IsFalse(result.IsCompatible);
            Assert.IsFalse(result.GeneratorMatches);
            Assert.IsTrue(result.ContentMatches);
        }

        [Test]
        public void VersionGate_RejectsContentMismatch()
        {
            CoastalVersionValidationResult result = CoastalVersionGate.Validate("1", "m2-coast-1", "1", "m2-coast-2");

            Assert.IsFalse(result.IsCompatible);
            Assert.IsTrue(result.GeneratorMatches);
            Assert.IsFalse(result.ContentMatches);
        }

        [Test]
        public void VersionGate_RejectsEmptyVersions()
        {
            CoastalVersionValidationResult missingGen = CoastalVersionGate.Validate("", "m2-coast-1", "1", "m2-coast-1");
            CoastalVersionValidationResult missingContent = CoastalVersionGate.Validate("1", "   ", "1", "m2-coast-1");

            Assert.IsFalse(missingGen.IsCompatible);
            Assert.IsFalse(missingContent.IsCompatible);
        }

        [Test]
        public void SpawnPolicy_AllowsOnlyLocalPlayerWithoutExistingObject()
        {
            Assert.IsTrue(CoastalSpawnPolicy.ShouldSpawnForJoinedPlayer(joinedPlayerId: 3, localPlayerId: 3, hasExistingPlayerObject: false));
            Assert.IsFalse(CoastalSpawnPolicy.ShouldSpawnForJoinedPlayer(joinedPlayerId: 3, localPlayerId: 3, hasExistingPlayerObject: true));
            Assert.IsFalse(CoastalSpawnPolicy.ShouldSpawnForJoinedPlayer(joinedPlayerId: 4, localPlayerId: 3, hasExistingPlayerObject: false));
        }

        [Test]
        public void SpawnPolicy_ComputesDistinctDeckSafePositionsForEightPeers()
        {
            Vector3 origin = new Vector3(0f, 0.015f, 0.9f);
            HashSet<Vector3> uniquePositions = new HashSet<Vector3>();

            for (int slot = 0; slot < CoastalSessionConfig.DefaultMaxPlayers; slot++)
            {
                Vector3 pos = CoastalSpawnPolicy.ComputeSpawnPosition(origin, slot, 0.85f);
                Assert.IsTrue(uniquePositions.Add(pos), $"Duplicate spawn position at peer slot {slot}.");
                Assert.LessOrEqual(Mathf.Abs(pos.x - origin.x), 1.1f + 0.0001f, $"Peer slot {slot} exceeds deck railing width.");
                Assert.AreEqual(origin.y, pos.y, 0.0001f);
            }
        }

        [Test]
        public void MasterClientReconciliation_WaitsForStateAuthorityAndIsIdempotent()
        {
            MasterClientReconciliationState state = new MasterClientReconciliationState();

            bool withoutAuthority = state.TryReconcile(
                hasStateAuthority: false,
                currentMasterPlayerId: 1,
                liveWorldKeys: new[] { "coastal-world-record", "player:1" });

            Assert.IsFalse(withoutAuthority);
            Assert.IsFalse(state.IsReconciled);
            Assert.AreEqual(0, state.ActiveSessionRevision);

            bool firstReconcile = state.TryReconcile(
                hasStateAuthority: true,
                currentMasterPlayerId: 1,
                liveWorldKeys: new[] { "coastal-world-record", "player:1" });

            Assert.IsTrue(firstReconcile);
            Assert.IsTrue(state.IsReconciled);
            Assert.AreEqual(1, state.ActiveSessionRevision);
            Assert.AreEqual(2, state.ActiveWorldKeys.Count);

            bool repeatSameMaster = state.TryReconcile(
                hasStateAuthority: true,
                currentMasterPlayerId: 1,
                liveWorldKeys: new[] { "coastal-world-record", "player:1", "player:2" });

            Assert.IsFalse(repeatSameMaster);
            Assert.AreEqual(1, state.ActiveSessionRevision);
            Assert.AreEqual(3, state.ActiveWorldKeys.Count);
        }

        [Test]
        public void MasterClientReconciliation_HandoffRebuildsIndicesAndDeduplicatesActions()
        {
            MasterClientReconciliationState state = new MasterClientReconciliationState();
            state.SyncFromAuthoritativeRevision(4);

            bool handoff = state.TryReconcile(
                hasStateAuthority: true,
                currentMasterPlayerId: 2,
                liveWorldKeys: new[] { "coastal-world-record", "player:2" });

            Assert.IsTrue(handoff);
            Assert.AreEqual(5, state.ActiveSessionRevision);
            Assert.AreEqual(2, state.LastReconciledMasterId);
            CollectionAssert.AreEquivalent(new[] { "coastal-world-record", "player:2" }, state.ActiveWorldKeys);

            Assert.IsTrue(state.TryRegisterAction("p2:cast:001"));
            Assert.IsFalse(state.TryRegisterAction("p2:cast:001"));
            Assert.IsTrue(state.HasProcessedAction("p2:cast:001"));
        }

        [Test]
        public void NetworkedTraveler_FacingEncodeDecodeRoundTripsAllFourDirections()
        {
            Assert.AreEqual(0, NetworkedTraveler.EncodeFacing(Vector2.down));
            Assert.AreEqual(1, NetworkedTraveler.EncodeFacing(Vector2.up));
            Assert.AreEqual(2, NetworkedTraveler.EncodeFacing(Vector2.right));
            Assert.AreEqual(3, NetworkedTraveler.EncodeFacing(Vector2.left));

            Assert.AreEqual(Vector2.down, NetworkedTraveler.DecodeFacingIntent(0));
            Assert.AreEqual(Vector2.up, NetworkedTraveler.DecodeFacingIntent(1));
            Assert.AreEqual(Vector2.right, NetworkedTraveler.DecodeFacingIntent(2));
            Assert.AreEqual(Vector2.left, NetworkedTraveler.DecodeFacingIntent(3));
        }

        [Test]
        public void PlayerProfile_Sanitize_StripsControlsRichTextAndClampsTo16Chars()
        {
            string cleaned = CoastalPlayerProfile.SanitizeDisplayName("  <b>Captain\r\n   Mariner</b>ExtraLongName  ");
            Assert.AreEqual("bCaptain Mariner", cleaned);
            Assert.LessOrEqual(cleaned.Length, CoastalPlayerProfile.MaxNameLength);

            string trimmed = CoastalPlayerProfile.SanitizeDisplayName("   Luna   Wave   ");
            Assert.AreEqual("Luna Wave", trimmed);
        }

        [Test]
        public void PlayerProfile_Sanitize_FallsBackWhenEmptyOrOnlyInvalidChars()
        {
            string fallback = CoastalPlayerProfile.SanitizeDisplayName("   \r\n<>   ", "Fallback-01");
            Assert.AreEqual("Fallback-01", fallback);

            string defaultFallback = CoastalPlayerProfile.SanitizeDisplayName("", "");
            Assert.AreEqual(CoastalPlayerProfile.DefaultNamePrefix, defaultFallback);
        }

        [Test]
        public void PlayerProfile_DefaultNamesAndPrefsKeys_AreDistinctAcrossEditorClonePaths()
        {
            string mainPath = @"D:\3D\Pixel 2.5D\Assets";
            string clone1Path = @"D:\3D\Pixel 2.5D\Library\VP\mppmca21\Assets";
            string clone2Path = @"D:\3D\Pixel 2.5D\Library\VP\mppm89f0\Assets";

            string mainName = CoastalPlayerProfile.ComputeDefaultDisplayName(mainPath);
            string clone1Name = CoastalPlayerProfile.ComputeDefaultDisplayName(clone1Path);
            string clone2Name = CoastalPlayerProfile.ComputeDefaultDisplayName(clone2Path);

            Assert.AreEqual(mainName, CoastalPlayerProfile.ComputeDefaultDisplayName("d:/3d/pixel 2.5d/assets"));
            Assert.AreNotEqual(mainName, clone1Name);
            Assert.AreNotEqual(mainName, clone2Name);
            Assert.AreNotEqual(clone1Name, clone2Name);
            Assert.LessOrEqual(mainName.Length, CoastalPlayerProfile.MaxNameLength);
            Assert.LessOrEqual(clone1Name.Length, CoastalPlayerProfile.MaxNameLength);

            Assert.AreNotEqual(
                CoastalPlayerProfile.ComputePrefsKey(mainPath),
                CoastalPlayerProfile.ComputePrefsKey(clone1Path));
        }

        [Test]
        public void TradePolicy_EvaluatesAcceptDeclineCancelAndRejectsUnauthorizedActors()
        {
            const int seller = 1;
            const int recipient = 2;
            const int bystander = 3;

            Assert.AreEqual(TradeResolutionOutcome.Accepted, CoastalTradePolicy.EvaluateResolution(seller, recipient, recipient, accept: true));
            Assert.AreEqual(TradeResolutionOutcome.Declined, CoastalTradePolicy.EvaluateResolution(seller, recipient, recipient, accept: false));
            Assert.AreEqual(TradeResolutionOutcome.Cancelled, CoastalTradePolicy.EvaluateResolution(seller, recipient, seller, accept: false));

            // Seller cannot accept their own offer; third parties cannot accept, decline, or cancel.
            Assert.AreEqual(TradeResolutionOutcome.Invalid, CoastalTradePolicy.EvaluateResolution(seller, recipient, seller, accept: true));
            Assert.AreEqual(TradeResolutionOutcome.Invalid, CoastalTradePolicy.EvaluateResolution(seller, recipient, bystander, accept: true));
            Assert.AreEqual(TradeResolutionOutcome.Invalid, CoastalTradePolicy.EvaluateResolution(seller, recipient, bystander, accept: false));
        }

        [Test]
        public void TradePolicy_ValidatesOfferSpecBounds()
        {
            Assert.IsTrue(CoastalTradePolicy.IsValidOfferSpec(1, 2, "anchovy", 2, "sea_shell", 1));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 1, "anchovy", 1, "sea_shell", 1));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "", 1, "sea_shell", 1));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "anchovy", 0, "sea_shell", 1));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "anchovy", 1, "sea_shell", 100));
        }

        [Test]
        public void TradePolicy_AllowsOneSidedGiftOffersAndRejectsInvalidGiftSpecs()
        {
            // Valid one-sided gift: offered item >= 1, requested item empty & qty == 0.
            Assert.IsTrue(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 3, "", 0));
            Assert.IsTrue(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 1, null, 0));
            Assert.IsTrue(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 1, "   ", 0));

            Assert.IsTrue(CoastalTradePolicy.IsGiftOffer("sea_shell", 3, "", 0));
            Assert.IsFalse(CoastalTradePolicy.IsGiftOffer("sea_shell", 3, "tidal_pearl", 1));
            Assert.IsFalse(CoastalTradePolicy.IsGiftOffer("", 0, "", 0));

            // Empty offers, self-gifts, mismatched request fields, and out-of-bounds quantities are rejected.
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "", 0, "", 0));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 0, "", 0));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 1, "sea_shell", 1, "", 0));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 1, "tidal_pearl", 0));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 1, "", 2));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 100, "", 0));
            Assert.IsFalse(CoastalTradePolicy.IsValidOfferSpec(1, 2, "sea_shell", 1, "", -1));
        }

        [Test]
        public void TradeOfferSnapshot_IsGift_DistinguishesGiftFromBilateralOffer()
        {
            TradeOfferSnapshot gift = new TradeOfferSnapshot(1, default, default, "sea_shell", 2, "", 0);
            TradeOfferSnapshot bilateral = new TradeOfferSnapshot(2, default, default, "sea_shell", 2, "tidal_pearl", 1);

            Assert.IsTrue(gift.IsGift);
            Assert.IsFalse(bilateral.IsGift);
        }

        [Test]
        public void TradePolicy_MasterHandover_PreservesActiveOneSidedGiftOffers()
        {
            List<CoastalTradePolicy.ReconciledOfferRecord> records = new List<CoastalTradePolicy.ReconciledOfferRecord>
            {
                new CoastalTradePolicy.ReconciledOfferRecord
                {
                    OwnerId = 2,
                    RecipientId = 3,
                    OfferId = 9,
                    OfferedItemId = "sea_shell",
                    OfferedQty = 2,
                    RequestedItemId = "",
                    RequestedQty = 0
                }
            };

            HashSet<int> onlinePeers = new HashSet<int> { 2, 3 };
            int reconciledNextOfferId = CoastalTradePolicy.ReconcileOffersForOnlinePeers(records, onlinePeers, currentNextOfferId: 5);

            Assert.AreEqual(2, records[0].OwnerId);
            Assert.AreEqual(3, records[0].RecipientId);
            Assert.AreEqual(9, records[0].OfferId);
            Assert.AreEqual("sea_shell", records[0].OfferedItemId);
            Assert.AreEqual(2, records[0].OfferedQty);
            Assert.AreEqual("", records[0].RequestedItemId);
            Assert.AreEqual(0, records[0].RequestedQty);
            Assert.AreEqual(9, reconciledNextOfferId);
        }

        [Test]
        public void TradePolicy_MasterHandover_PreservesActiveOnlineOffersAndCleansDisconnectedPeers()
        {
            List<CoastalTradePolicy.ReconciledOfferRecord> records = new List<CoastalTradePolicy.ReconciledOfferRecord>
            {
                // Departed previous Master Client (peer 1) had an offer to peer 2 -> should be removed.
                new CoastalTradePolicy.ReconciledOfferRecord
                {
                    OwnerId = 1,
                    RecipientId = 2,
                    OfferId = 4,
                    OfferedItemId = "sea_shell",
                    OfferedQty = 1,
                    RequestedItemId = "tidal_pearl",
                    RequestedQty = 1
                },
                // Online peer 2 offering fish to online peer 3 -> MUST be preserved across Master Client handover!
                new CoastalTradePolicy.ReconciledOfferRecord
                {
                    OwnerId = 2,
                    RecipientId = 3,
                    OfferId = 7,
                    OfferedItemId = "lantern_bass",
                    OfferedQty = 1,
                    RequestedItemId = "tidal_pearl",
                    RequestedQty = 2
                },
                // Online peer 3 had an offer targeting departed peer 1 -> owner kept, orphaned offer cleared.
                new CoastalTradePolicy.ReconciledOfferRecord
                {
                    OwnerId = 3,
                    RecipientId = 1,
                    OfferId = 6,
                    OfferedItemId = "coastal_bait",
                    OfferedQty = 3,
                    RequestedItemId = "sea_shell",
                    RequestedQty = 1
                }
            };

            HashSet<int> onlinePeers = new HashSet<int> { 2, 3 };
            int reconciledNextOfferId = CoastalTradePolicy.ReconcileOffersForOnlinePeers(records, onlinePeers, currentNextOfferId: 5);

            // Disconnected owner cleared.
            Assert.AreEqual(0, records[0].OwnerId);
            Assert.AreEqual(0, records[0].OfferId);

            // Valid offer between online peers preserved intact.
            Assert.AreEqual(2, records[1].OwnerId);
            Assert.AreEqual(3, records[1].RecipientId);
            Assert.AreEqual(7, records[1].OfferId);
            Assert.AreEqual("lantern_bass", records[1].OfferedItemId);
            Assert.AreEqual(1, records[1].OfferedQty);
            Assert.AreEqual("tidal_pearl", records[1].RequestedItemId);
            Assert.AreEqual(2, records[1].RequestedQty);

            // Online owner kept, orphaned offer targeting departed peer cleared.
            Assert.AreEqual(3, records[2].OwnerId);
            Assert.AreEqual(0, records[2].RecipientId);
            Assert.AreEqual(0, records[2].OfferId);

            // NextOfferId advances past highest surviving active offer ID.
            Assert.AreEqual(7, reconciledNextOfferId);
        }

        [Test]
        public void RoomNamePolicy_NormalizesTrimsStripsControlsAndFallsBackOnEmpty()
        {
            Assert.AreEqual("Harbor-01", CoastalRoomNamePolicy.NormalizeRoomName("  Harbor-01\r\n  ", "Aetherlands-Coast"));
            Assert.AreEqual("Aetherlands-Coast", CoastalRoomNamePolicy.NormalizeRoomName("   \t\r\n  ", "Aetherlands-Coast"));
            Assert.AreEqual(CoastalSessionConfig.DefaultRoom, CoastalRoomNamePolicy.NormalizeRoomName("", ""));

            string longName = new string('R', 50);
            string normalized = CoastalRoomNamePolicy.NormalizeRoomName(longName, "Aetherlands-Coast");
            Assert.AreEqual(CoastalRoomNamePolicy.MaxRoomNameLength, normalized.Length);
        }

        [Test]
        public void SessionTransitionPolicy_AllowsRetryFromLocalOrErrorAndGuardsBusyStates()
        {
            Assert.IsTrue(CoastalSessionTransitionPolicy.CanStartJoin(CoastalSessionState.LocalSolo));
            Assert.IsTrue(CoastalSessionTransitionPolicy.CanStartJoin(CoastalSessionState.Error));
            Assert.IsFalse(CoastalSessionTransitionPolicy.CanStartJoin(CoastalSessionState.Connecting));
            Assert.IsFalse(CoastalSessionTransitionPolicy.CanStartJoin(CoastalSessionState.Connected));
            Assert.IsFalse(CoastalSessionTransitionPolicy.CanStartJoin(CoastalSessionState.Disconnecting));

            Assert.IsTrue(CoastalSessionTransitionPolicy.ShouldReportConnectFailure(isAttemptCurrent: true, isShuttingDown: false));
            Assert.IsFalse(CoastalSessionTransitionPolicy.ShouldReportConnectFailure(isAttemptCurrent: false, isShuttingDown: false));
            Assert.IsFalse(CoastalSessionTransitionPolicy.ShouldReportConnectFailure(isAttemptCurrent: true, isShuttingDown: true));
        }

        [Test]
        public void SessionRunner_SyncStateToListener_ReplaysCurrentStateImmediately()
        {
            GameObject go = new GameObject("TestSessionRunner");
            try
            {
                CoastalSessionRunner runner = go.AddComponent<CoastalSessionRunner>();
                CoastalSessionState observed = (CoastalSessionState)(-1);
                runner.SyncStateToListener(state => observed = state);

                Assert.AreEqual(CoastalSessionState.LocalSolo, observed);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
