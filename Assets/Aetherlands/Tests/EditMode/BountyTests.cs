using Aetherlands.Coast;
using Aetherlands.Quests;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Coast.EditTests
{
    public sealed class BountyTests
    {
        [TearDown]
        public void TearDown()
        {
            GameLocalization.SetLanguage(GameLanguage.English);
            PlayerPrefs.DeleteKey(GameLocalization.PrefKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void BountyCatalog_HasSixDefinitionsAndRotatesThreeDailyBountiesDeterministically()
        {
            Assert.AreEqual(6, BountyCatalog.AllBounties.Count);

            BountyDefinition[] day0 = BountyCatalog.GetDailyBounties(0);
            BountyDefinition[] day1 = BountyCatalog.GetDailyBounties(1);
            BountyDefinition[] day2 = BountyCatalog.GetDailyBounties(2);
            BountyDefinition[] negDay = BountyCatalog.GetDailyBounties(-1);

            Assert.AreEqual(3, day0.Length);
            Assert.AreEqual(3, day1.Length);
            Assert.AreEqual(3, day2.Length);
            Assert.AreEqual(3, negDay.Length);

            // Each day has 1 Fishing, 1 Forest Gathering, and 1 Co-op Combat/Boss bounty.
            Assert.AreEqual(BountyKind.CatchFish, day0[0].Kind);
            Assert.AreEqual(BountyKind.HarvestResource, day0[1].Kind);
            Assert.IsTrue(day0[2].IsCoopBounty);

            Assert.AreEqual(BountyKind.CatchFish, day1[0].Kind);
            Assert.AreEqual(BountyKind.HarvestResource, day1[1].Kind);
            Assert.IsTrue(day1[2].IsCoopBounty);
            Assert.AreEqual(BountyKind.DefeatBoss, day1[2].Kind);

            // Day 0 rotates to distinct bounties on Day 1 and wraps cleanly on Day 2.
            Assert.AreNotEqual(day0[0].Id, day1[0].Id);
            Assert.AreNotEqual(day0[1].Id, day1[1].Id);
            Assert.AreNotEqual(day0[2].Id, day1[2].Id);

            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(day0[i].Id, day2[i].Id);
                Assert.AreEqual(day1[i].Id, negDay[i].Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(day0[i].TitleEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(day0[i].TitleVi));
                Assert.IsFalse(string.IsNullOrWhiteSpace(day1[i].DescriptionEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(day1[i].DescriptionVi));
            }
        }

        [Test]
        public void BountyTracker_RecordProgress_UpdatesMatchingKindAndClampsToTargetCount()
        {
            var tracker = new BountyTrackerModel(0);
            int changedEvents = 0;
            tracker.OnBountiesChanged += () => changedEvents++;

            ActiveBountyState fishBounty = tracker.ActiveBounties[0];
            Assert.AreEqual(BountyKind.CatchFish, fishBounty.Definition.Kind);
            Assert.AreEqual(0, fishBounty.Progress);
            Assert.IsFalse(fishBounty.IsCompleted);

            // Non-positive progress does nothing
            Assert.AreEqual(0, tracker.RecordProgress(BountyKind.CatchFish, 0));
            Assert.AreEqual(0, tracker.RecordProgress(BountyKind.CatchFish, -2));
            Assert.AreEqual(0, changedEvents);

            // Partial progress
            Assert.AreEqual(1, tracker.RecordProgress(BountyKind.CatchFish, 2));
            Assert.AreEqual(2, fishBounty.Progress);
            Assert.IsFalse(fishBounty.IsCompleted);
            Assert.AreEqual(1, changedEvents);

            // Overshoot clamps cleanly to TargetCount
            Assert.AreEqual(1, tracker.RecordProgress(BountyKind.CatchFish, 99));
            Assert.AreEqual(fishBounty.Definition.TargetCount, fishBounty.Progress);
            Assert.IsTrue(fishBounty.IsCompleted);
            Assert.IsTrue(fishBounty.CanClaim);
            Assert.AreEqual(2, changedEvents);

            // Further progress after completion does not fire redundant events
            Assert.AreEqual(0, tracker.RecordProgress(BountyKind.CatchFish, 1));
            Assert.AreEqual(2, changedEvents);
        }

        [Test]
        public void BountyTracker_TryClaimReward_IsIdempotentAndRequiresCompletion()
        {
            var tracker = new BountyTrackerModel(0);
            ActiveBountyState gatherBounty = tracker.ActiveBounties[1];
            string bountyId = gatherBounty.Definition.Id;

            // Cannot claim before completion
            Assert.IsFalse(tracker.TryClaimReward(bountyId, out BountyDefinition earlyReward));
            Assert.IsNull(earlyReward);
            Assert.IsFalse(gatherBounty.IsClaimed);

            // Complete and claim once
            tracker.RecordProgress(BountyKind.HarvestResource, gatherBounty.Definition.TargetCount);
            Assert.IsTrue(gatherBounty.CanClaim);
            Assert.AreEqual(1, tracker.ClaimableCount);

            Assert.IsTrue(tracker.TryClaimReward(bountyId, out BountyDefinition claimedReward));
            Assert.IsNotNull(claimedReward);
            Assert.AreEqual(bountyId, claimedReward.Id);
            Assert.IsTrue(gatherBounty.IsClaimed);
            Assert.IsFalse(gatherBounty.CanClaim);
            Assert.AreEqual(0, tracker.ClaimableCount);

            // Second claim attempt must fail (idempotent)
            Assert.IsFalse(tracker.TryClaimReward(bountyId, out BountyDefinition duplicateReward));
            Assert.IsNull(duplicateReward);
        }

        [Test]
        public void BountyTracker_EnsureDay_ResetsProgressAndClaimsOnRollover()
        {
            var tracker = new BountyTrackerModel(0);
            int changedEvents = 0;
            tracker.OnBountiesChanged += () => changedEvents++;

            // Progress and claim Day 0 fishing bounty
            ActiveBountyState day0Fish = tracker.ActiveBounties[0];
            tracker.RecordProgress(BountyKind.CatchFish, day0Fish.Definition.TargetCount);
            Assert.IsTrue(tracker.TryClaimReward(day0Fish.Definition.Id, out _));
            Assert.IsTrue(day0Fish.IsClaimed);

            // Calling EnsureDay with same day is a no-op
            int eventsBeforeSameDay = changedEvents;
            Assert.IsFalse(tracker.EnsureDay(0));
            Assert.AreEqual(eventsBeforeSameDay, changedEvents);
            Assert.IsTrue(tracker.ActiveBounties[0].IsClaimed);

            // Rolling over to Day 1 resets all 3 bounties cleanly
            Assert.IsTrue(tracker.EnsureDay(1));
            Assert.AreEqual(1, tracker.CurrentDayIndex);
            Assert.AreEqual(eventsBeforeSameDay + 1, changedEvents);
            Assert.AreEqual(3, tracker.ActiveBounties.Count);
            Assert.AreNotEqual(day0Fish.Definition.Id, tracker.ActiveBounties[0].Definition.Id);

            for (int i = 0; i < tracker.ActiveBounties.Count; i++)
            {
                Assert.AreEqual(0, tracker.ActiveBounties[i].Progress);
                Assert.IsFalse(tracker.ActiveBounties[i].IsClaimed);
                Assert.IsFalse(tracker.ActiveBounties[i].IsCompleted);
            }
        }

        [Test]
        public void GameLocalization_NewItemsAndWeatherNames_ReturnExpectedEnAndVi()
        {
            var newItems = new (string id, string en, string vi)[]
            {
                ("aether_lantern", "Aether Lantern", "Đèn Lồng Aether"),
                ("moonshard", "Moonshard", "Mảnh Ánh Trăng"),
                ("moonlight_squid", "Moonlight Squid", "Mực Ánh Trăng"),
                ("abyssal_angler", "Abyssal Angler", "Cá Đèn Lồng Vực Sâu"),
                ("starlight_koi", "Starlight Koi", "Cá Koi Ánh Sao")
            };

            GameLocalization.SetLanguage(GameLanguage.English);
            foreach (var item in newItems)
            {
                Assert.AreEqual(item.en, GameLocalization.GetItemName(item.id, item.en));
            }
            Assert.AreEqual("Clear", GameLocalization.GetWeatherName(WeatherKind.Clear));
            Assert.AreEqual("Rain", GameLocalization.GetWeatherName(WeatherKind.Rain));
            Assert.AreEqual("Coastal Fog", GameLocalization.GetWeatherName(WeatherKind.CoastalFog));
            Assert.AreEqual("Aether Storm", GameLocalization.GetWeatherName(WeatherKind.AetherStorm));

            GameLocalization.SetLanguage(GameLanguage.Vietnamese);
            foreach (var item in newItems)
            {
                Assert.AreEqual(item.vi, GameLocalization.GetItemName(item.id, item.en));
            }
            Assert.AreEqual("Quang đãng", GameLocalization.GetWeatherName(WeatherKind.Clear));
            Assert.AreEqual("Mưa rào", GameLocalization.GetWeatherName(WeatherKind.Rain));
            Assert.AreEqual("Sương mù biển", GameLocalization.GetWeatherName(WeatherKind.CoastalFog));
            Assert.AreEqual("Bão Aether", GameLocalization.GetWeatherName(WeatherKind.AetherStorm));
        }
    }
}
