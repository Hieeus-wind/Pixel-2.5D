using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Economy.Tests
{
    public sealed class EconomyTests
    {
        private ItemCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = ItemCatalog.CreateRuntimeDefault();
        }

        [TearDown]
        public void TearDown()
        {
            if (_catalog != null)
            {
                Object.DestroyImmediate(_catalog);
                _catalog = null;
            }
        }

        [Test]
        public void HotbarSelection_WrapsPositiveAndNegativeAndFiresEvent()
        {
            var inv = new InventoryModel();
            int eventCount = 0;
            int lastReported = -1;
            inv.OnHotbarChanged += idx =>
            {
                eventCount++;
                lastReported = idx;
            };

            inv.SelectHotbar(0);
            Assert.AreEqual(0, eventCount);

            inv.SelectHotbar(8);
            Assert.AreEqual(8, inv.SelectedHotbarIndex);
            Assert.AreEqual(8, lastReported);
            Assert.AreEqual(1, eventCount);

            inv.SelectHotbar(9);
            Assert.AreEqual(0, inv.SelectedHotbarIndex);

            inv.SelectHotbar(-1);
            Assert.AreEqual(8, inv.SelectedHotbarIndex);

            inv.StepHotbar(1);
            Assert.AreEqual(0, inv.SelectedHotbarIndex);

            inv.StepHotbar(-2);
            Assert.AreEqual(7, inv.SelectedHotbarIndex);
            Assert.AreEqual(5, eventCount);
        }

        [Test]
        public void Inventory_StackingAndMultiSlotOverflow_SplitsAcrossSlots()
        {
            var inv = new InventoryModel();

            Assert.IsTrue(inv.TryAddItem(ItemIds.SeaShell, 25, 10));
            Assert.AreEqual(10, inv.GetSlot(0).Count);
            Assert.AreEqual(10, inv.GetSlot(1).Count);
            Assert.AreEqual(5, inv.GetSlot(2).Count);
            Assert.AreEqual(25, inv.GetCount(ItemIds.SeaShell));

            Assert.IsTrue(inv.TryAddItem(ItemIds.SeaShell, 8, 10));
            Assert.AreEqual(10, inv.GetSlot(2).Count);
            Assert.AreEqual(3, inv.GetSlot(3).Count);
            Assert.AreEqual(33, inv.GetCount(ItemIds.SeaShell));
        }

        [Test]
        public void Inventory_FullOverflow_RejectsAtomicAddAndSupportsAddItemUpTo()
        {
            var inv = new InventoryModel();
            Assert.IsTrue(inv.TryAddItem(ItemIds.FishingRod, InventoryModel.TotalSlotCount, 1));
            Assert.AreEqual(InventoryModel.TotalSlotCount, inv.GetCount(ItemIds.FishingRod));

            // Full inventory rejects atomic add cleanly.
            Assert.IsFalse(inv.TryAddItem(ItemIds.FishingRod, 1, 1));
            Assert.AreEqual(InventoryModel.TotalSlotCount, inv.GetCount(ItemIds.FishingRod));

            // Free one slot; atomic add of 2 must still fail without mutating.
            Assert.IsTrue(inv.TryRemoveAtSlot(35, 1));
            Assert.IsFalse(inv.TryAddItem(ItemIds.FishingRod, 2, 1));
            Assert.AreEqual(InventoryModel.TotalSlotCount - 1, inv.GetCount(ItemIds.FishingRod));

            // Partial add fills the remaining slot cleanly.
            int added = inv.AddItemUpTo(ItemIds.FishingRod, 5, 1);
            Assert.AreEqual(1, added);
            Assert.AreEqual(InventoryModel.TotalSlotCount, inv.GetCount(ItemIds.FishingRod));
        }

        [Test]
        public void Inventory_SwapOrMergeSlots_MergesSameItemAndSwapsDifferent()
        {
            var inv = new InventoryModel();
            inv.SetSlot(0, ItemIds.SeaShell, 7);
            inv.SetSlot(1, ItemIds.SeaShell, 8);
            inv.SetSlot(2, ItemIds.TidalPearl, 2);

            // Merge slot 0 into slot 1 up to maxStack 10.
            Assert.IsTrue(inv.SwapOrMergeSlots(0, 1, 10));
            Assert.AreEqual(5, inv.GetSlot(0).Count);
            Assert.AreEqual(10, inv.GetSlot(1).Count);

            // Different items swap cleanly.
            Assert.IsTrue(inv.SwapOrMergeSlots(0, 2, 10));
            Assert.AreEqual(ItemIds.TidalPearl, inv.GetSlot(0).ItemId);
            Assert.AreEqual(2, inv.GetSlot(0).Count);
            Assert.AreEqual(ItemIds.SeaShell, inv.GetSlot(2).ItemId);
            Assert.AreEqual(5, inv.GetSlot(2).Count);

            // Swap with empty slot moves the stack.
            Assert.IsTrue(inv.SwapOrMergeSlots(0, 9, 10));
            Assert.IsTrue(inv.GetSlot(0).IsEmpty);
            Assert.AreEqual(ItemIds.TidalPearl, inv.GetSlot(9).ItemId);
            Assert.AreEqual(2, inv.GetSlot(9).Count);
        }

        [Test]
        public void Shop_TryBuyAndTrySell_EnforcesCatalogPricesAndGold()
        {
            var inv = new InventoryModel();
            inv.AddGold(40);

            // Buy 2 coastal_bait (15g each = 30g).
            Assert.IsTrue(ShopTransactionRules.TryBuy(inv, _catalog, ItemIds.CoastalBait, 2, out int cost));
            Assert.AreEqual(30, cost);
            Assert.AreEqual(10, inv.Gold);
            Assert.AreEqual(2, inv.GetCount(ItemIds.CoastalBait));

            // Insufficient gold for another coastal_bait (15g > 10g).
            Assert.IsFalse(ShopTransactionRules.TryBuy(inv, _catalog, ItemIds.CoastalBait, 1, out cost));
            Assert.AreEqual(0, cost);
            Assert.AreEqual(10, inv.Gold);
            Assert.AreEqual(2, inv.GetCount(ItemIds.CoastalBait));

            // Unbuyable items (fishing rod, fish) cannot be purchased.
            inv.AddGold(500);
            Assert.IsFalse(ShopTransactionRules.TryBuy(inv, _catalog, ItemIds.FishingRod, 1, out _));
            Assert.IsFalse(ShopTransactionRules.TryBuy(inv, _catalog, ItemIds.Anchovy, 1, out _));

            // Sell 1 coastal_bait (sell price 5g).
            Assert.IsTrue(ShopTransactionRules.TrySell(inv, _catalog, ItemIds.CoastalBait, 1, out int earned));
            Assert.AreEqual(5, earned);
            Assert.AreEqual(515, inv.Gold);
            Assert.AreEqual(1, inv.GetCount(ItemIds.CoastalBait));

            // Unsellable starter tool cannot be sold.
            inv.SetSlot(0, ItemIds.FishingRod, 1);
            Assert.IsFalse(ShopTransactionRules.TrySell(inv, _catalog, ItemIds.FishingRod, 1, out _));
        }

        [Test]
        public void Shop_SellAllByCategory_SellsOnlyFishAndKeepsOtherItems()
        {
            var inv = new InventoryModel();
            inv.SetSlot(0, ItemIds.FishingRod, 1);
            inv.SetSlot(1, ItemIds.SeaShell, 3);
            inv.TryAddItem(ItemIds.Anchovy, 2, 99);      // 2 * 12 = 24
            inv.TryAddItem(ItemIds.LanternBass, 1, 99);  // 1 * 85 = 85
            inv.TryAddItem(ItemIds.AetherTuna, 1, 99);   // 1 * 160 = 160

            bool sold = ShopTransactionRules.SellAllByCategory(
                inv,
                _catalog,
                ItemCategory.Fish,
                out int itemsSold,
                out int totalEarned);

            Assert.IsTrue(sold);
            Assert.AreEqual(4, itemsSold);
            Assert.AreEqual(269, totalEarned);
            Assert.AreEqual(269, inv.Gold);
            Assert.AreEqual(0, inv.GetCount(ItemIds.Anchovy));
            Assert.AreEqual(0, inv.GetCount(ItemIds.LanternBass));
            Assert.AreEqual(0, inv.GetCount(ItemIds.AetherTuna));
            Assert.AreEqual(1, inv.GetCount(ItemIds.FishingRod));
            Assert.AreEqual(3, inv.GetCount(ItemIds.SeaShell));

            // Selling again when no fish remain returns false.
            Assert.IsFalse(ShopTransactionRules.SellAllByCategory(inv, _catalog, ItemCategory.Fish, out itemsSold, out totalEarned));
            Assert.AreEqual(0, itemsSold);
            Assert.AreEqual(0, totalEarned);
        }

        [Test]
        public void BilateralTrade_CreateAndAccept_TransfersAssetsAtomically()
        {
            var sender = new InventoryModel();
            sender.TryAddItem(ItemIds.SeaShell, 3, 99);
            sender.AddGold(25);

            var recipient = new InventoryModel();
            recipient.TryAddItem(ItemIds.TidalPearl, 2, 99);
            recipient.AddGold(10);

            bool created = BilateralTradeRules.Create(
                offerId: 1,
                senderId: "alice",
                recipientId: "bob",
                senderInventory: sender,
                catalog: _catalog,
                offeredItemId: ItemIds.SeaShell,
                offeredQuantity: 2,
                offeredGold: 10,
                requestedItemId: ItemIds.TidalPearl,
                requestedQuantity: 1,
                requestedGold: 0,
                out TradeOfferData offer,
                out TradeResult createResult);

            Assert.IsTrue(created);
            Assert.AreEqual(TradeResult.Success, createResult);
            Assert.AreEqual(TradeOfferStatus.Pending, offer.Status);

            // Sender cannot accept own offer.
            Assert.IsFalse(BilateralTradeRules.Accept(ref offer, "alice", sender, recipient, _catalog, out TradeResult selfAccept));
            Assert.AreEqual(TradeResult.UnauthorizedActor, selfAccept);
            Assert.AreEqual(TradeOfferStatus.Pending, offer.Status);

            // Recipient accepts cleanly.
            Assert.IsTrue(BilateralTradeRules.Accept(ref offer, "bob", sender, recipient, _catalog, out TradeResult acceptResult));
            Assert.AreEqual(TradeResult.Success, acceptResult);
            Assert.AreEqual(TradeOfferStatus.Accepted, offer.Status);

            Assert.AreEqual(1, sender.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(1, sender.GetCount(ItemIds.TidalPearl));
            Assert.AreEqual(15, sender.Gold);

            Assert.AreEqual(2, recipient.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(1, recipient.GetCount(ItemIds.TidalPearl));
            Assert.AreEqual(20, recipient.Gold);

            // Re-accepting fails with NotPending.
            Assert.IsFalse(BilateralTradeRules.Accept(ref offer, "bob", sender, recipient, _catalog, out TradeResult repeatResult));
            Assert.AreEqual(TradeResult.NotPending, repeatResult);
        }

        [Test]
        public void BilateralTrade_DeclineAndCancel_EnforcesPermissions()
        {
            var sender = new InventoryModel();
            sender.TryAddItem(ItemIds.SeaShell, 2, 99);

            Assert.IsTrue(BilateralTradeRules.Create(
                10, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 1, 0, ItemIds.TidalPearl, 1, 0,
                out TradeOfferData offer1, out _));

            // Sender cannot decline; recipient can.
            Assert.IsFalse(BilateralTradeRules.Decline(ref offer1, "alice", out TradeResult res));
            Assert.AreEqual(TradeResult.UnauthorizedActor, res);
            Assert.IsTrue(BilateralTradeRules.Decline(ref offer1, "bob", out res));
            Assert.AreEqual(TradeResult.Success, res);
            Assert.AreEqual(TradeOfferStatus.Declined, offer1.Status);

            Assert.IsTrue(BilateralTradeRules.Create(
                11, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 1, 0, ItemIds.TidalPearl, 1, 0,
                out TradeOfferData offer2, out _));

            // Recipient cannot cancel; sender can.
            Assert.IsFalse(BilateralTradeRules.Cancel(ref offer2, "bob", out res));
            Assert.AreEqual(TradeResult.UnauthorizedActor, res);
            Assert.IsTrue(BilateralTradeRules.Cancel(ref offer2, "alice", out res));
            Assert.AreEqual(TradeResult.Success, res);
            Assert.AreEqual(TradeOfferStatus.Cancelled, offer2.Status);
            Assert.AreEqual(2, sender.GetCount(ItemIds.SeaShell));
        }

        [Test]
        public void BilateralTrade_RejectsNonTradeableAndInsufficientAssets()
        {
            var sender = new InventoryModel();
            sender.SetSlot(0, ItemIds.FishingRod, 1);
            sender.TryAddItem(ItemIds.SeaShell, 1, 99);

            var recipient = new InventoryModel();

            // Fishing rod is not tradeable.
            Assert.IsFalse(BilateralTradeRules.Create(
                20, "alice", "bob", sender, _catalog,
                ItemIds.FishingRod, 1, 0, ItemIds.SeaShell, 1, 0,
                out _, out TradeResult res));
            Assert.AreEqual(TradeResult.ItemNotTradeable, res);

            // Sender lacks requested quantity.
            Assert.IsFalse(BilateralTradeRules.Create(
                21, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 5, 0, ItemIds.TidalPearl, 1, 0,
                out _, out res));
            Assert.AreEqual(TradeResult.InsufficientSenderAssets, res);

            // Valid offer, but recipient lacks requested pearl at Accept time.
            Assert.IsTrue(BilateralTradeRules.Create(
                22, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 1, 0, ItemIds.TidalPearl, 1, 0,
                out TradeOfferData offer, out _));
            Assert.IsFalse(BilateralTradeRules.Accept(ref offer, "bob", sender, recipient, _catalog, out res));
            Assert.AreEqual(TradeResult.InsufficientRecipientAssets, res);
            Assert.AreEqual(TradeOfferStatus.Pending, offer.Status);
        }

        [Test]
        public void BilateralTrade_GiftItemOnly_TransfersAtomicallyWithNothingDeductedFromRecipient()
        {
            var sender = new InventoryModel();
            sender.TryAddItem(ItemIds.SeaShell, 3, 99);
            sender.AddGold(20);

            var recipient = new InventoryModel();
            recipient.TryAddItem(ItemIds.TidalPearl, 2, 99);
            recipient.AddGold(10);

            Assert.IsTrue(BilateralTradeRules.Create(
                30, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 2, 0,
                string.Empty, 0, 0,
                out TradeOfferData offer, out TradeResult createRes));
            Assert.AreEqual(TradeResult.Success, createRes);
            Assert.IsTrue(offer.IsGift);
            Assert.AreEqual(string.Empty, offer.RequestedItemId);
            Assert.AreEqual(0, offer.RequestedQuantity);
            Assert.AreEqual(0, offer.RequestedGold);

            Assert.IsTrue(BilateralTradeRules.Accept(ref offer, "bob", sender, recipient, _catalog, out TradeResult acceptRes));
            Assert.AreEqual(TradeResult.Success, acceptRes);
            Assert.AreEqual(TradeOfferStatus.Accepted, offer.Status);

            Assert.AreEqual(1, sender.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(20, sender.Gold);

            Assert.AreEqual(2, recipient.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(2, recipient.GetCount(ItemIds.TidalPearl));
            Assert.AreEqual(10, recipient.Gold);
        }

        [Test]
        public void BilateralTrade_GiftGoldOnly_TransfersGoldWithNothingDeductedFromRecipient()
        {
            var sender = new InventoryModel();
            sender.AddGold(50);

            var recipient = new InventoryModel();
            recipient.TryAddItem(ItemIds.SeaShell, 1, 99);
            recipient.AddGold(10);

            Assert.IsTrue(BilateralTradeRules.Create(
                31, "alice", "bob", sender, _catalog,
                string.Empty, 0, 35,
                string.Empty, 0, 0,
                out TradeOfferData offer, out TradeResult createRes));
            Assert.AreEqual(TradeResult.Success, createRes);
            Assert.IsTrue(offer.IsGift);

            Assert.IsTrue(BilateralTradeRules.Accept(ref offer, "bob", sender, recipient, _catalog, out TradeResult acceptRes));
            Assert.AreEqual(TradeResult.Success, acceptRes);
            Assert.AreEqual(15, sender.Gold);
            Assert.AreEqual(45, recipient.Gold);
            Assert.AreEqual(1, recipient.GetCount(ItemIds.SeaShell));
        }

        [Test]
        public void BilateralTrade_GiftItemAndGold_TransfersAtomicallyWithNothingRequested()
        {
            var sender = new InventoryModel();
            sender.TryAddItem(ItemIds.CoastalBait, 4, 99);
            sender.AddGold(40);

            var recipient = new InventoryModel();
            recipient.AddGold(5);

            Assert.IsTrue(BilateralTradeRules.Create(
                32, "alice", "bob", sender, _catalog,
                ItemIds.CoastalBait, 3, 25,
                string.Empty, 0, 0,
                out TradeOfferData offer, out TradeResult createRes));
            Assert.AreEqual(TradeResult.Success, createRes);
            Assert.IsTrue(offer.IsGift);

            Assert.IsTrue(BilateralTradeRules.Accept(ref offer, "bob", sender, recipient, _catalog, out TradeResult acceptRes));
            Assert.AreEqual(TradeResult.Success, acceptRes);
            Assert.AreEqual(1, sender.GetCount(ItemIds.CoastalBait));
            Assert.AreEqual(15, sender.Gold);
            Assert.AreEqual(3, recipient.GetCount(ItemIds.CoastalBait));
            Assert.AreEqual(30, recipient.Gold);
        }

        [Test]
        public void BilateralTrade_GiftValidation_EnforcesOwnershipTradeabilitySpaceEmptyAndDeclineCancel()
        {
            var sender = new InventoryModel();
            sender.SetSlot(0, ItemIds.FishingRod, 1);
            sender.TryAddItem(ItemIds.SeaShell, 2, 99);
            sender.AddGold(15);

            var recipient = new InventoryModel();

            // Empty offer (nothing offered and nothing requested) must be rejected.
            Assert.IsFalse(BilateralTradeRules.Create(
                40, "alice", "bob", sender, _catalog,
                string.Empty, 0, 0,
                string.Empty, 0, 0,
                out _, out TradeResult res));
            Assert.AreEqual(TradeResult.InvalidOffer, res);

            // Non-tradeable gift item must be rejected.
            Assert.IsFalse(BilateralTradeRules.Create(
                41, "alice", "bob", sender, _catalog,
                ItemIds.FishingRod, 1, 0,
                string.Empty, 0, 0,
                out _, out res));
            Assert.AreEqual(TradeResult.ItemNotTradeable, res);

            // Insufficient sender item or gold must be rejected.
            Assert.IsFalse(BilateralTradeRules.Create(
                42, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 5, 0,
                string.Empty, 0, 0,
                out _, out res));
            Assert.AreEqual(TradeResult.InsufficientSenderAssets, res);

            Assert.IsFalse(BilateralTradeRules.Create(
                43, "alice", "bob", sender, _catalog,
                string.Empty, 0, 50,
                string.Empty, 0, 0,
                out _, out res));
            Assert.AreEqual(TradeResult.InsufficientSenderAssets, res);

            // Recipient with full inventory cannot accept an item gift.
            var fullRecipient = new InventoryModel();
            Assert.IsTrue(fullRecipient.TryAddItem(ItemIds.FishingRod, InventoryModel.TotalSlotCount, 1));
            Assert.IsTrue(BilateralTradeRules.Create(
                44, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 1, 0,
                string.Empty, 0, 0,
                out TradeOfferData giftToFull, out _));
            Assert.IsFalse(BilateralTradeRules.Accept(ref giftToFull, "bob", sender, fullRecipient, _catalog, out res));
            Assert.AreEqual(TradeResult.RecipientInventoryFull, res);
            Assert.AreEqual(TradeOfferStatus.Pending, giftToFull.Status);
            Assert.AreEqual(2, sender.GetCount(ItemIds.SeaShell));

            // Recipient can Decline a gift; sender retains assets.
            Assert.IsTrue(BilateralTradeRules.Decline(ref giftToFull, "bob", out res));
            Assert.AreEqual(TradeResult.Success, res);
            Assert.AreEqual(TradeOfferStatus.Declined, giftToFull.Status);
            Assert.AreEqual(2, sender.GetCount(ItemIds.SeaShell));

            // Sender can Cancel a gift; recipient receives nothing.
            Assert.IsTrue(BilateralTradeRules.Create(
                45, "alice", "bob", sender, _catalog,
                ItemIds.SeaShell, 1, 10,
                string.Empty, 0, 0,
                out TradeOfferData cancelledGift, out _));
            Assert.IsTrue(BilateralTradeRules.Cancel(ref cancelledGift, "alice", out res));
            Assert.AreEqual(TradeResult.Success, res);
            Assert.AreEqual(TradeOfferStatus.Cancelled, cancelledGift.Status);
            Assert.AreEqual(2, sender.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(15, sender.Gold);
            Assert.AreEqual(0, recipient.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(0, recipient.Gold);
        }

        [Test]
        public void ItemCatalog_RuntimeDefault_HasAll30ItemsAndExactCoastalFishIds()
        {
            Assert.AreEqual(30, _catalog.AllItems.Count);
            Assert.AreEqual(10, _catalog.ShopBuyableItems.Count);

            string[] expectedFish =
            {
                ItemIds.Anchovy,
                ItemIds.Sardine,
                ItemIds.CoastalBream,
                ItemIds.CoralSnapper,
                ItemIds.LanternBass,
                ItemIds.AetherTuna
            };

            int previousSellPrice = 0;
            for (int i = 0; i < expectedFish.Length; i++)
            {
                Assert.IsTrue(_catalog.TryGetSpec(expectedFish[i], out ItemSpec spec), "Missing fish: " + expectedFish[i]);
                Assert.AreEqual(ItemCategory.Fish, spec.Category);
                Assert.Greater(spec.SellPrice, previousSellPrice, "Expected strictly rising fish sell price for " + expectedFish[i]);
                previousSellPrice = spec.SellPrice;
            }

            string[] expectedM5Materials =
            {
                ItemIds.AncientOakWood,
                ItemIds.ForestHerb,
                ItemIds.BlueCrystal
            };

            for (int i = 0; i < expectedM5Materials.Length; i++)
            {
                Assert.IsTrue(_catalog.TryGetSpec(expectedM5Materials[i], out ItemSpec matSpec), "Missing material: " + expectedM5Materials[i]);
                Assert.AreEqual(ItemCategory.Material, matSpec.Category);
            }

            string[] expectedM5Gear =
            {
                ItemIds.CrystalBlade,
                ItemIds.OakBuckler,
                ItemIds.ReefMail,
                ItemIds.TidecallerRing
            };

            for (int i = 0; i < expectedM5Gear.Length; i++)
            {
                Assert.IsTrue(_catalog.TryGetSpec(expectedM5Gear[i], out ItemSpec gearSpec), "Missing gear: " + expectedM5Gear[i]);
                Assert.AreEqual(ItemCategory.Equipment, gearSpec.Category);
                Assert.AreEqual(1, gearSpec.MaxStack);
            }

            Assert.IsTrue(_catalog.TryGetSpec(ItemIds.HerbalTonic, out ItemSpec tonicSpec));
            Assert.AreEqual(ItemCategory.Consumable, tonicSpec.Category);

            // Nocturnal Ecology & Handheld Aether Lantern items
            Assert.IsTrue(_catalog.TryGetSpec(ItemIds.AetherLantern, out ItemSpec lanternSpec));
            Assert.AreEqual(ItemCategory.Tool, lanternSpec.Category);
            Assert.AreEqual(1, lanternSpec.MaxStack);
            Assert.Greater(lanternSpec.SellPrice, 0);

            Assert.IsTrue(_catalog.TryGetSpec(ItemIds.Moonshard, out ItemSpec moonshardSpec));
            Assert.AreEqual(ItemCategory.Material, moonshardSpec.Category);
            Assert.Greater(moonshardSpec.SellPrice, 0);

            string[] expectedNocturnalFish =
            {
                ItemIds.MoonlightSquid,
                ItemIds.AbyssalAngler,
                ItemIds.StarlightKoi
            };

            int prevNocturnalSellPrice = 0;
            for (int i = 0; i < expectedNocturnalFish.Length; i++)
            {
                Assert.IsTrue(_catalog.TryGetSpec(expectedNocturnalFish[i], out ItemSpec nocturnalSpec),
                    "Missing nocturnal fish: " + expectedNocturnalFish[i]);
                Assert.AreEqual(ItemCategory.Fish, nocturnalSpec.Category);
                Assert.Greater(nocturnalSpec.SellPrice, prevNocturnalSellPrice,
                    "Expected strictly rising nocturnal fish sell price for " + expectedNocturnalFish[i]);
                prevNocturnalSellPrice = nocturnalSpec.SellPrice;
            }
        }

        [Test]
        public void PlayerInventory_StarterKitAndAddCaughtFish_WorksWithDefaultCatalog()
        {
            var go = new GameObject("TestPlayerInventory");
            try
            {
                PlayerInventory playerInv = go.AddComponent<PlayerInventory>();
                playerInv.EnsureInitialized();

                Assert.IsNotNull(playerInv.Catalog);
                Assert.AreEqual(ItemIds.FishingRod, playerInv.Model.GetSlot(0).ItemId);
                Assert.AreEqual(1, playerInv.Model.GetSlot(0).Count);
                Assert.AreEqual(ItemIds.CoastalBait, playerInv.Model.GetSlot(1).ItemId);
                Assert.AreEqual(5, playerInv.Model.GetSlot(1).Count);
                Assert.AreEqual(ItemIds.SeaShell, playerInv.Model.GetSlot(2).ItemId);
                Assert.AreEqual(3, playerInv.Model.GetSlot(2).Count);
                Assert.AreEqual(ItemIds.TidalPearl, playerInv.Model.GetSlot(3).ItemId);
                Assert.AreEqual(2, playerInv.Model.GetSlot(3).Count);
                Assert.AreEqual(50, playerInv.Model.Gold);

                bool added = playerInv.AddCaughtFish(ItemIds.LanternBass, 60f, true, out int bonusGold);
                Assert.IsTrue(added);
                Assert.AreEqual(1, playerInv.Model.GetCount(ItemIds.LanternBass));
                Assert.Greater(bonusGold, 0);
                Assert.AreEqual(50 + bonusGold, playerInv.Model.Gold);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ItemPixelArt_CreatesValidUiAndWorldHandSpritesForAll30ItemsAndDisposesCleanly()
        {
            var owned = new List<Object>(120);
            try
            {
                Assert.AreEqual(30, DefaultItemData.Entries.Length);

                for (int i = 0; i < DefaultItemData.Entries.Length; i++)
                {
                    string itemId = DefaultItemData.Entries[i].Spec.Id;

                    Sprite uiSprite = ItemPixelArt.CreateUiSprite(itemId, owned);
                    Sprite handSprite = ItemPixelArt.CreateWorldHandSprite(itemId, owned);

                    Assert.IsNotNull(uiSprite, "UI sprite was null for " + itemId);
                    Assert.IsNotNull(uiSprite.texture, "UI texture was null for " + itemId);
                    Assert.AreEqual(ItemPixelArt.SpriteSize, uiSprite.texture.width, itemId);
                    Assert.AreEqual(ItemPixelArt.SpriteSize, uiSprite.texture.height, itemId);
                    Assert.AreEqual(FilterMode.Point, uiSprite.texture.filterMode, itemId);
                    Assert.AreEqual(ItemPixelArt.UiPixelsPerUnit, uiSprite.pixelsPerUnit, 0.001f, itemId);

                    Assert.IsNotNull(handSprite, "Hand sprite was null for " + itemId);
                    Assert.IsNotNull(handSprite.texture, "Hand texture was null for " + itemId);
                    Assert.AreEqual(ItemPixelArt.SpriteSize, handSprite.texture.width, itemId);
                    Assert.AreEqual(ItemPixelArt.SpriteSize, handSprite.texture.height, itemId);
                    Assert.AreEqual(FilterMode.Point, handSprite.texture.filterMode, itemId);
                    Assert.AreEqual(ItemPixelArt.WorldHandPixelsPerUnit, handSprite.pixelsPerUnit, 0.001f, itemId);

                    bool expectedTool = itemId == ItemIds.FishingRod;
                    Assert.AreEqual(expectedTool, ItemPixelArt.IsToolItem(itemId), itemId);

                    Color32[] pixels = uiSprite.texture.GetPixels32();
                    int opaqueCount = 0;
                    for (int p = 0; p < pixels.Length; p++)
                    {
                        if (pixels[p].a > 0)
                        {
                            opaqueCount++;
                        }
                    }

                    Assert.Greater(opaqueCount, 30, "Expected rich pixel art (>30 opaque pixels) for " + itemId);
                }

                Assert.AreEqual(120, owned.Count, "Expected 60 textures + 60 sprites tracked in ownedResources.");
            }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--)
                {
                    if (owned[i] != null)
                    {
                        Object.DestroyImmediate(owned[i]);
                    }
                }

                owned.Clear();
            }
        }

        [Test]
        public void CraftingRules_SuccessMissingIngredientsGoldAndFullBag_AreAtomic()
        {
            Assert.GreaterOrEqual(CraftingCatalog.DefaultRecipes.Length, 7);
            Assert.IsTrue(CraftingCatalog.TryGetRecipe("craft_crystal_blade", out CraftingRecipeDefinition bladeRecipe));

            var inv = new InventoryModel();
            inv.AddGold(100);
            inv.TryAddItem(ItemIds.BlueCrystal, 2, 99); // Needs 3
            inv.TryAddItem(ItemIds.AncientOakWood, 2, 99);
            inv.TryAddItem(ItemIds.TidalPearl, 1, 99);

            // Missing 1 BlueCrystal -> atomic fail
            Assert.IsFalse(CraftingRules.CanCraft(inv, bladeRecipe));
            Assert.IsFalse(CraftingRules.TryCraft(inv, bladeRecipe, out string reason, _catalog));
            Assert.IsFalse(string.IsNullOrEmpty(reason));
            Assert.AreEqual(100, inv.Gold);
            Assert.AreEqual(2, inv.GetCount(ItemIds.BlueCrystal));
            Assert.AreEqual(0, inv.GetCount(ItemIds.CrystalBlade));

            // Add 3rd BlueCrystal -> craft succeeds
            inv.TryAddItem(ItemIds.BlueCrystal, 1, 99);
            Assert.IsTrue(CraftingRules.CanCraft(inv, bladeRecipe));
            Assert.IsTrue(CraftingRules.TryCraft(inv, bladeRecipe, out reason, _catalog));
            Assert.AreEqual(65, inv.Gold);
            Assert.AreEqual(0, inv.GetCount(ItemIds.BlueCrystal));
            Assert.AreEqual(0, inv.GetCount(ItemIds.AncientOakWood));
            Assert.AreEqual(0, inv.GetCount(ItemIds.TidalPearl));
            Assert.AreEqual(1, inv.GetCount(ItemIds.CrystalBlade));

            // Full bag with leftover ingredient stacks -> rejects atomically
            Assert.IsTrue(CraftingCatalog.TryGetRecipe("craft_oak_buckler", out CraftingRecipeDefinition bucklerRecipe));
            var fullInv = new InventoryModel();
            fullInv.AddGold(100);
            fullInv.SetSlot(0, ItemIds.AncientOakWood, 10); // Consumes 3 -> 7 remain (slot stays occupied)
            fullInv.SetSlot(1, ItemIds.SeaShell, 10);       // Consumes 2 -> 8 remain (slot stays occupied)
            for (int i = 2; i < InventoryModel.TotalSlotCount; i++)
            {
                fullInv.SetSlot(i, ItemIds.FishingRod, 1);
            }

            Assert.IsFalse(CraftingRules.CanCraft(fullInv, bucklerRecipe));
            Assert.IsFalse(CraftingRules.TryCraft(fullInv, bucklerRecipe, out _, _catalog));
            Assert.AreEqual(100, fullInv.Gold);
            Assert.AreEqual(10, fullInv.GetCount(ItemIds.AncientOakWood));
            Assert.AreEqual(0, fullInv.GetCount(ItemIds.OakBuckler));

            // Full bag where exact ingredient stack is consumed -> frees a slot -> succeeds!
            fullInv.SetSlot(0, ItemIds.AncientOakWood, 3);
            Assert.IsTrue(CraftingRules.CanCraft(fullInv, bucklerRecipe));
            Assert.IsTrue(CraftingRules.TryCraft(fullInv, bucklerRecipe, out _, _catalog));
            Assert.AreEqual(85, fullInv.Gold);
            Assert.AreEqual(0, fullInv.GetCount(ItemIds.AncientOakWood));
            Assert.AreEqual(8, fullInv.GetCount(ItemIds.SeaShell));
            Assert.AreEqual(1, fullInv.GetCount(ItemIds.OakBuckler));
        }

        [Test]
        public void EquipmentModel_EquipSwapUnequipAndGearStats_WorkAcrossAllSlots()
        {
            var inv = new InventoryModel();
            var equip = new EquipmentModel();
            int changedEvents = 0;
            equip.OnEquipmentChanged += () => changedEvents++;

            inv.SetSlot(0, ItemIds.IronShortsword, 1);
            inv.SetSlot(1, ItemIds.CrystalBlade, 1);
            inv.SetSlot(2, ItemIds.ReefMail, 1);
            inv.SetSlot(3, ItemIds.TidecallerRing, 1);
            inv.SetSlot(4, ItemIds.SeaShell, 3);

            // Non-equippable item fails cleanly
            Assert.IsFalse(equip.TryEquipFromInventory(inv, 4, out _, _catalog));
            Assert.AreEqual(GearStats.Zero, equip.GetTotalStats());
            Assert.AreEqual(0, changedEvents);

            // Equip M4 IronShortsword (+5 ATK)
            Assert.IsTrue(equip.TryEquipFromInventory(inv, 0, out _, _catalog));
            Assert.AreEqual(ItemIds.IronShortsword, equip.EquippedWeaponId);
            Assert.IsTrue(inv.GetSlot(0).IsEmpty);
            Assert.AreEqual(new GearStats(5, 0, 0, 0), equip.GetTotalStats());

            // Swap Weapon to M5 CrystalBlade (+12 ATK) -> IronShortsword returns to slot 1
            Assert.IsTrue(equip.TryEquipFromInventory(inv, 1, out _, _catalog));
            Assert.AreEqual(ItemIds.CrystalBlade, equip.EquippedWeaponId);
            Assert.AreEqual(ItemIds.IronShortsword, inv.GetSlot(1).ItemId);
            Assert.AreEqual(new GearStats(12, 0, 0, 0), equip.GetTotalStats());

            // Equip ReefMail (+14 DEF, +30 MaxHP) and TidecallerRing (+6 ATK, +20 MaxMana)
            Assert.IsTrue(equip.TryEquipFromInventory(inv, 2, out _, _catalog));
            Assert.IsTrue(equip.TryEquipFromInventory(inv, 3, out _, _catalog));
            Assert.AreEqual(new GearStats(18, 14, 30, 20), equip.GetTotalStats());
            Assert.AreEqual(4, changedEvents);

            // Unequip Armor -> ReefMail returns to inventory and stats drop
            Assert.IsTrue(equip.TryUnequipToInventory(inv, EquipmentSlotType.Armor, out _, _catalog));
            Assert.AreEqual(string.Empty, equip.EquippedArmorId);
            Assert.AreEqual(1, inv.GetCount(ItemIds.ReefMail));
            Assert.AreEqual(new GearStats(18, 0, 0, 20), equip.GetTotalStats());
            Assert.AreEqual(5, changedEvents);
        }

        [Test]
        public void PlayerInventory_CraftAndEquipWorkflow_FiresEventsAndPreservesStarterKit()
        {
            var go = new GameObject("TestPlayerInventoryM5");
            try
            {
                PlayerInventory playerInv = go.AddComponent<PlayerInventory>();
                playerInv.EnsureInitialized();

                int equipEvents = 0;
                playerInv.OnEquipmentChanged += () => equipEvents++;

                // Starter kit remains unchanged
                Assert.AreEqual(ItemIds.FishingRod, playerInv.Model.GetSlot(0).ItemId);
                Assert.AreEqual(50, playerInv.Model.Gold);
                Assert.AreEqual(GearStats.Zero, playerInv.GetTotalEquipmentStats());

                // Grant materials and craft Oak Buckler
                playerInv.Model.TryAddItem(ItemIds.AncientOakWood, 3, 99);
                Assert.IsTrue(playerInv.TryCraftById("craft_oak_buckler", out string craftReason), craftReason);
                Assert.AreEqual(1, playerInv.Model.GetCount(ItemIds.OakBuckler));

                int bucklerSlot = -1;
                for (int i = 0; i < InventoryModel.TotalSlotCount; i++)
                {
                    if (playerInv.Model.GetSlot(i).ItemId == ItemIds.OakBuckler)
                    {
                        bucklerSlot = i;
                        break;
                    }
                }

                Assert.GreaterOrEqual(bucklerSlot, 0);
                Assert.IsTrue(playerInv.TryEquipFromSlot(bucklerSlot, out _));
                Assert.AreEqual(1, equipEvents);
                Assert.AreEqual(new GearStats(0, 8, 0, 0), playerInv.GetTotalEquipmentStats());

                Assert.IsTrue(playerInv.TryUnequip(EquipmentSlotType.Armor, out _));
                Assert.AreEqual(2, equipEvents);
                Assert.AreEqual(GearStats.Zero, playerInv.GetTotalEquipmentStats());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CraftingRules_AetherLanternRecipe_ConsumesOakWoodAndBlueCrystalAtomically()
        {
            Assert.IsTrue(CraftingCatalog.TryGetRecipe("craft_aether_lantern", out CraftingRecipeDefinition lanternRecipe));
            Assert.AreEqual(ItemIds.AetherLantern, lanternRecipe.OutputItemId);
            Assert.AreEqual(1, lanternRecipe.OutputQuantity);

            var inv = new InventoryModel();
            inv.AddGold(50);
            inv.TryAddItem(ItemIds.AncientOakWood, 2, 99);
            inv.TryAddItem(ItemIds.BlueCrystal, 1, 99);

            Assert.IsTrue(CraftingRules.CanCraft(inv, lanternRecipe, out _, _catalog));
            Assert.IsTrue(CraftingRules.TryCraft(inv, lanternRecipe, out string reason, _catalog), reason);
            Assert.AreEqual(1, inv.GetCount(ItemIds.AetherLantern));
            Assert.AreEqual(0, inv.GetCount(ItemIds.AncientOakWood));
            Assert.AreEqual(0, inv.GetCount(ItemIds.BlueCrystal));
            Assert.AreEqual(50 - lanternRecipe.GoldCost, inv.Gold);
        }
    }
}
