using System;

namespace Aetherlands.Economy
{
    public enum TradeOfferStatus
    {
        Pending = 0,
        Accepted = 1,
        Declined = 2,
        Cancelled = 3
    }

    public enum TradeResult
    {
        Success = 0,
        InvalidOffer = 1,
        NotPending = 2,
        UnauthorizedActor = 3,
        SameParty = 4,
        ItemNotTradeable = 5,
        InsufficientSenderAssets = 6,
        InsufficientRecipientAssets = 7,
        SenderInventoryFull = 8,
        RecipientInventoryFull = 9
    }

    /// <summary>
    /// Value snapshot of a bilateral item/gold trade offer between two parties.
    /// </summary>
    public struct TradeOfferData
    {
        public int OfferId;
        public string SenderId;
        public string RecipientId;
        public string OfferedItemId;
        public int OfferedQuantity;
        public int OfferedGold;
        public string RequestedItemId;
        public int RequestedQuantity;
        public int RequestedGold;
        public TradeOfferStatus Status;

        public bool IsPending => Status == TradeOfferStatus.Pending;
        public bool IsGift => (OfferedQuantity > 0 || OfferedGold > 0) && RequestedQuantity == 0 && RequestedGold == 0;
    }

    /// <summary>
    /// Pure C# validation and atomic resolution rules for bilateral player trades.
    /// Verifies both parties' ownership, tradeability, and inventory space.
    /// </summary>
    public static class BilateralTradeRules
    {
        public static bool Create(
            int offerId,
            string senderId,
            string recipientId,
            InventoryModel senderInventory,
            IItemCatalog catalog,
            string offeredItemId,
            int offeredQuantity,
            int offeredGold,
            string requestedItemId,
            int requestedQuantity,
            int requestedGold,
            out TradeOfferData offer,
            out TradeResult result)
        {
            offer = default;

            if (offerId <= 0 ||
                string.IsNullOrEmpty(senderId) ||
                string.IsNullOrEmpty(recipientId) ||
                senderInventory == null ||
                catalog == null)
            {
                result = TradeResult.InvalidOffer;
                return false;
            }

            if (string.Equals(senderId, recipientId, StringComparison.Ordinal))
            {
                result = TradeResult.SameParty;
                return false;
            }

            if (offeredQuantity < 0 || offeredGold < 0 || requestedQuantity < 0 || requestedGold < 0)
            {
                result = TradeResult.InvalidOffer;
                return false;
            }

            bool hasOffer = offeredQuantity > 0 || offeredGold > 0;
            bool hasRequest = requestedQuantity > 0 || requestedGold > 0;
            if (!hasOffer && !hasRequest)
            {
                result = TradeResult.InvalidOffer;
                return false;
            }

            if (offeredQuantity > 0)
            {
                if (!catalog.TryGetSpec(offeredItemId, out ItemSpec offeredSpec) || !offeredSpec.Tradeable)
                {
                    result = TradeResult.ItemNotTradeable;
                    return false;
                }

                if (senderInventory.GetCount(offeredSpec.Id) < offeredQuantity)
                {
                    result = TradeResult.InsufficientSenderAssets;
                    return false;
                }
            }

            if (offeredGold > 0 && senderInventory.Gold < offeredGold)
            {
                result = TradeResult.InsufficientSenderAssets;
                return false;
            }

            if (requestedQuantity > 0)
            {
                if (!catalog.TryGetSpec(requestedItemId, out ItemSpec requestedSpec) || !requestedSpec.Tradeable)
                {
                    result = TradeResult.ItemNotTradeable;
                    return false;
                }
            }

            offer = new TradeOfferData
            {
                OfferId = offerId,
                SenderId = senderId,
                RecipientId = recipientId,
                OfferedItemId = offeredQuantity > 0 ? offeredItemId : string.Empty,
                OfferedQuantity = offeredQuantity,
                OfferedGold = offeredGold,
                RequestedItemId = requestedQuantity > 0 ? requestedItemId : string.Empty,
                RequestedQuantity = requestedQuantity,
                RequestedGold = requestedGold,
                Status = TradeOfferStatus.Pending
            };

            result = TradeResult.Success;
            return true;
        }

        public static bool Accept(
            ref TradeOfferData offer,
            string actorId,
            InventoryModel senderInventory,
            InventoryModel recipientInventory,
            IItemCatalog catalog,
            out TradeResult result)
        {
            if (senderInventory == null || recipientInventory == null || catalog == null)
            {
                result = TradeResult.InvalidOffer;
                return false;
            }

            if (offer.Status != TradeOfferStatus.Pending)
            {
                result = TradeResult.NotPending;
                return false;
            }

            if (!string.Equals(actorId, offer.RecipientId, StringComparison.Ordinal))
            {
                result = TradeResult.UnauthorizedActor;
                return false;
            }

            ItemSpec offeredSpec = default;
            if (offer.OfferedQuantity > 0)
            {
                if (!catalog.TryGetSpec(offer.OfferedItemId, out offeredSpec) || !offeredSpec.Tradeable)
                {
                    result = TradeResult.ItemNotTradeable;
                    return false;
                }

                if (senderInventory.GetCount(offeredSpec.Id) < offer.OfferedQuantity)
                {
                    result = TradeResult.InsufficientSenderAssets;
                    return false;
                }
            }

            if (offer.OfferedGold > 0 && senderInventory.Gold < offer.OfferedGold)
            {
                result = TradeResult.InsufficientSenderAssets;
                return false;
            }

            ItemSpec requestedSpec = default;
            if (offer.RequestedQuantity > 0)
            {
                if (!catalog.TryGetSpec(offer.RequestedItemId, out requestedSpec) || !requestedSpec.Tradeable)
                {
                    result = TradeResult.ItemNotTradeable;
                    return false;
                }

                if (recipientInventory.GetCount(requestedSpec.Id) < offer.RequestedQuantity)
                {
                    result = TradeResult.InsufficientRecipientAssets;
                    return false;
                }
            }

            if (offer.RequestedGold > 0 && recipientInventory.Gold < offer.RequestedGold)
            {
                result = TradeResult.InsufficientRecipientAssets;
                return false;
            }

            if (offer.RequestedQuantity > 0 &&
                !senderInventory.CanReceiveAfterRemoving(
                    offer.OfferedItemId,
                    offer.OfferedQuantity,
                    requestedSpec.Id,
                    offer.RequestedQuantity,
                    requestedSpec.MaxStack))
            {
                result = TradeResult.SenderInventoryFull;
                return false;
            }

            if (offer.OfferedQuantity > 0 &&
                !recipientInventory.CanReceiveAfterRemoving(
                    offer.RequestedItemId,
                    offer.RequestedQuantity,
                    offeredSpec.Id,
                    offer.OfferedQuantity,
                    offeredSpec.MaxStack))
            {
                result = TradeResult.RecipientInventoryFull;
                return false;
            }

            // Deduct outgoing assets from both parties first so freed slots are available.
            if (offer.OfferedQuantity > 0)
            {
                senderInventory.TryRemoveItem(offeredSpec.Id, offer.OfferedQuantity);
            }

            if (offer.OfferedGold > 0)
            {
                senderInventory.TrySpendGold(offer.OfferedGold);
            }

            if (offer.RequestedQuantity > 0)
            {
                recipientInventory.TryRemoveItem(requestedSpec.Id, offer.RequestedQuantity);
            }

            if (offer.RequestedGold > 0)
            {
                recipientInventory.TrySpendGold(offer.RequestedGold);
            }

            // Deliver incoming assets to both parties.
            if (offer.RequestedQuantity > 0)
            {
                senderInventory.TryAddItem(requestedSpec.Id, offer.RequestedQuantity, requestedSpec.MaxStack);
            }

            if (offer.RequestedGold > 0)
            {
                senderInventory.AddGold(offer.RequestedGold);
            }

            if (offer.OfferedQuantity > 0)
            {
                recipientInventory.TryAddItem(offeredSpec.Id, offer.OfferedQuantity, offeredSpec.MaxStack);
            }

            if (offer.OfferedGold > 0)
            {
                recipientInventory.AddGold(offer.OfferedGold);
            }

            offer.Status = TradeOfferStatus.Accepted;
            result = TradeResult.Success;
            return true;
        }

        public static bool Decline(
            ref TradeOfferData offer,
            string actorId,
            out TradeResult result)
        {
            if (offer.Status != TradeOfferStatus.Pending)
            {
                result = TradeResult.NotPending;
                return false;
            }

            if (!string.Equals(actorId, offer.RecipientId, StringComparison.Ordinal))
            {
                result = TradeResult.UnauthorizedActor;
                return false;
            }

            offer.Status = TradeOfferStatus.Declined;
            result = TradeResult.Success;
            return true;
        }

        public static bool Cancel(
            ref TradeOfferData offer,
            string actorId,
            out TradeResult result)
        {
            if (offer.Status != TradeOfferStatus.Pending)
            {
                result = TradeResult.NotPending;
                return false;
            }

            if (!string.Equals(actorId, offer.SenderId, StringComparison.Ordinal))
            {
                result = TradeResult.UnauthorizedActor;
                return false;
            }

            offer.Status = TradeOfferStatus.Cancelled;
            result = TradeResult.Success;
            return true;
        }
    }
}
