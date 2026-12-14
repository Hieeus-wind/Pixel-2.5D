using System;
using System.Collections.Generic;
using Fusion;

namespace Aetherlands.Networking
{
    public struct TravelerBag : INetworkStruct
    {
        public PlayerRef Owner;
        public int Shells;
        public int Pearls;
        public PlayerRef OfferedTo;
        public int OfferId;
        public int Processed;
        public NetworkBool GivesPearl;
        public NetworkString<_32> OfferedItemId;
        public int OfferedQty;
        public NetworkString<_32> RequestedItemId;
        public int RequestedQty;
    }

    public struct CommittedTradeRecord : INetworkStruct
    {
        public int TradeSequence;
        public PlayerRef Seller;
        public PlayerRef Buyer;
        public NetworkString<_32> SellerItemId;
        public int SellerQty;
        public NetworkString<_32> BuyerItemId;
        public int BuyerQty;
    }

    public readonly struct TradeOfferSnapshot
    {
        public readonly int OfferId;
        public readonly PlayerRef Seller;
        public readonly PlayerRef Recipient;
        public readonly string OfferedItemId;
        public readonly int OfferedQty;
        public readonly string RequestedItemId;
        public readonly int RequestedQty;

        public bool IsGift => CoastalTradePolicy.IsGiftOffer(OfferedItemId, OfferedQty, RequestedItemId, RequestedQty);

        public TradeOfferSnapshot(
            int offerId,
            PlayerRef seller,
            PlayerRef recipient,
            string offeredItemId,
            int offeredQty,
            string requestedItemId,
            int requestedQty)
        {
            OfferId = offerId;
            Seller = seller;
            Recipient = recipient;
            OfferedItemId = offeredItemId;
            OfferedQty = offeredQty;
            RequestedItemId = requestedItemId;
            RequestedQty = requestedQty;
        }
    }

    public sealed partial class CoastalWorldRecord
    {
        public const string ShellItemId = "sea_shell";
        public const string PearlItemId = "tidal_pearl";

        [Networked, Capacity(8)] public NetworkArray<TravelerBag> Bags => default;
        [Networked] private int NextOfferId { get; set; }
        [Networked, Capacity(12)] private NetworkArray<NetworkString<_128>> ChatLog => default;
        [Networked] private int ChatCount { get; set; }
        [Networked, Capacity(8)] private NetworkArray<CommittedTradeRecord> CommittedTrades => default;
        [Networked] private int CommittedTradeCount { get; set; }

        private int _observedCommittedTradeCount;
        private int _observedExchangeFingerprint;
        private bool _exchangeObservationInitialized;

        public event Action OnExchangeUpdated;

        /// <summary>
        /// Fired on every peer when an authoritative bilateral trade is committed by the Master Client.
        /// Parameters: (seller, buyer, sellerItemId, sellerQty, buyerItemId, buyerQty).
        /// </summary>
        public event Action<PlayerRef, PlayerRef, string, int, string, int> OnTradeCommitted;

        public IEnumerable<string> Messages
        {
            get
            {
                for (int i = Math.Max(0, ChatCount - ChatLog.Length); i < ChatCount; i++)
                {
                    yield return ChatLog[i % ChatLog.Length].ToString();
                }
            }
        }

        public bool Ready
        {
            get
            {
                if (Runner == null || !Runner.IsRunning)
                {
                    return false;
                }

                int slot = BagIndex(Runner.LocalPlayer);
                if (slot < 0 || !Runner.TryGetPlayerObject(Runner.LocalPlayer, out NetworkObject avatar) || avatar == null)
                {
                    return false;
                }

                NetworkedTraveler traveler = avatar.GetComponent<NetworkedTraveler>();
                return traveler != null && traveler.RequestSequence == Bags[slot].Processed;
            }
        }

        public void CopyChatMessages(List<string> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            int start = Math.Max(0, ChatCount - ChatLog.Length);
            for (int i = start; i < ChatCount; i++)
            {
                destination.Add(ChatLog[i % ChatLog.Length].ToString());
            }
        }

        public void CopyActiveOffers(List<TradeOfferSnapshot> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            for (int i = 0; i < Bags.Length; i++)
            {
                TravelerBag bag = Bags[i];
                if (bag.Owner == PlayerRef.None || bag.OfferedTo == PlayerRef.None || bag.OfferId <= 0)
                {
                    continue;
                }

                destination.Add(BuildOfferSnapshot(bag));
            }
        }

        public void CopyIncomingOffers(PlayerRef recipient, List<TradeOfferSnapshot> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            if (recipient == PlayerRef.None)
            {
                return;
            }

            for (int i = 0; i < Bags.Length; i++)
            {
                TravelerBag bag = Bags[i];
                if (bag.Owner == PlayerRef.None || bag.OfferedTo != recipient || bag.OfferId <= 0)
                {
                    continue;
                }

                destination.Add(BuildOfferSnapshot(bag));
            }
        }

        public bool TryGetOutgoingOffer(PlayerRef seller, out TradeOfferSnapshot offer)
        {
            offer = default;
            if (seller == PlayerRef.None)
            {
                return false;
            }

            int index = BagIndex(seller);
            if (index < 0)
            {
                return false;
            }

            TravelerBag bag = Bags[index];
            if (bag.OfferedTo == PlayerRef.None || bag.OfferId <= 0)
            {
                return false;
            }

            offer = BuildOfferSnapshot(bag);
            return true;
        }

        private void Submit(SocialCommand command)
        {
            if (!Ready || !IsInteractionAllowed)
            {
                return;
            }

            if (Runner.TryGetPlayerObject(Runner.LocalPlayer, out NetworkObject avatar) && avatar != null)
            {
                NetworkedTraveler traveler = avatar.GetComponent<NetworkedTraveler>();
                if (traveler != null)
                {
                    traveler.Submit(command);
                }
            }
        }

        /// <summary>
        /// Quick legacy Shell/Pearl 1-for-1 trade offer.
        /// </summary>
        public void Offer(PlayerRef target, bool pearl)
        {
            OfferItem(
                target,
                pearl ? PearlItemId : ShellItemId,
                1,
                pearl ? ShellItemId : PearlItemId,
                1);
        }

        /// <summary>
        /// Proposes a one-sided gift (offered item with nothing requested in return) to another online peer.
        /// Recipient still explicitly Accepts or Declines (or sender Cancels).
        /// </summary>
        public void OfferGift(PlayerRef target, string offeredItemId, int offeredQty = 1)
        {
            OfferItem(target, offeredItemId, offeredQty, string.Empty, 0);
        }

        /// <summary>
        /// Proposes a general bilateral item trade or one-sided gift (requestedQty = 0, requestedItemId = empty)
        /// to another online peer.
        /// </summary>
        public void OfferItem(
            PlayerRef target,
            string offeredItemId,
            int offeredQty,
            string requestedItemId,
            int requestedQty)
        {
            if (Runner == null || !Runner.IsRunning)
            {
                return;
            }

            string cleanOffered = offeredItemId != null ? offeredItemId.Trim() : string.Empty;
            string cleanRequested = requestedQty > 0 && requestedItemId != null ? requestedItemId.Trim() : string.Empty;

            if (!CoastalTradePolicy.IsValidOfferSpec(
                Runner.LocalPlayer.RawEncoded,
                target.RawEncoded,
                cleanOffered,
                offeredQty,
                cleanRequested,
                requestedQty))
            {
                return;
            }

            bool isLegacyPearl = IsLegacyShellPearlTrade(cleanOffered, offeredQty, cleanRequested, requestedQty, out bool givesPearl) && givesPearl;
            Submit(new SocialCommand
            {
                Kind = 1,
                Target = target,
                Flag = isLegacyPearl,
                OfferedItemId = cleanOffered,
                OfferedQty = offeredQty,
                RequestedItemId = cleanRequested,
                RequestedQty = requestedQty
            });
        }

        public void Resolve(PlayerRef seller, int id, bool accept)
        {
            Submit(new SocialCommand
            {
                Kind = 2,
                Target = seller,
                OfferId = id,
                Flag = accept
            });
        }

        public void AcceptOffer(PlayerRef seller, int offerId) => Resolve(seller, offerId, accept: true);
        public void DeclineOffer(PlayerRef seller, int offerId) => Resolve(seller, offerId, accept: false);

        public void CancelOffer(int offerId)
        {
            if (Runner == null || !Runner.IsRunning)
            {
                return;
            }

            Resolve(Runner.LocalPlayer, offerId, accept: false);
        }

        public void CancelOwnOffer()
        {
            if (Runner == null || !Runner.IsRunning)
            {
                return;
            }

            if (TryGetOutgoingOffer(Runner.LocalPlayer, out TradeOfferSnapshot activeOffer))
            {
                CancelOffer(activeOffer.OfferId);
            }
        }

        public void Chat(string body) => Submit(new SocialCommand { Kind = 3, Body = body });

        private bool Online(PlayerRef player)
        {
            if (Runner == null || player == PlayerRef.None)
            {
                return false;
            }

            foreach (PlayerRef active in Runner.ActivePlayers)
            {
                if (active == player)
                {
                    return true;
                }
            }

            return false;
        }

        public int BagIndex(PlayerRef player)
        {
            for (int i = 0; i < Bags.Length; i++)
            {
                if (Bags[i].Owner == player)
                {
                    return i;
                }
            }

            return -1;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !IsInitialized || Runner == null)
            {
                return;
            }

            ReconcileBagsForOnlinePeers();

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                int slot = BagIndex(player);
                if (slot >= 0)
                {
                    if (!Runner.TryGetPlayerObject(player, out NetworkObject avatar) || avatar == null || avatar.StateAuthority != player)
                    {
                        continue;
                    }

                    NetworkedTraveler traveler = avatar.GetComponent<NetworkedTraveler>();
                    TravelerBag bag = Bags[slot];
                    if (traveler == null || traveler.RequestSequence != unchecked(bag.Processed + 1))
                    {
                        continue;
                    }

                    bag.Processed = traveler.RequestSequence;
                    Bags.Set(slot, bag);

                    SocialCommand command = traveler.Request;
                    switch (command.Kind)
                    {
                        case 1:
                            ApplyOffer(command, player);
                            break;
                        case 2:
                            ApplyResolution(command.Target, command.OfferId, command.Flag, player);
                            break;
                        case 3:
                            AppendChat(command.Body, player);
                            break;
                    }

                    continue;
                }

                int empty = BagIndex(PlayerRef.None);
                if (empty >= 0)
                {
                    Bags.Set(empty, new TravelerBag { Owner = player, Shells = 3, Pearls = 2 });
                }
            }

            ProcessPeerWorldRequests();
        }

        private void ReconcileExchangeAfterMasterHandover()
        {
            if (!HasStateAuthority || Runner == null)
            {
                return;
            }

            ReconcileBagsForOnlinePeers();
        }

        private void ReconcileBagsForOnlinePeers()
        {
            int maxOfferId = NextOfferId;

            for (int i = 0; i < Bags.Length; i++)
            {
                TravelerBag bag = Bags[i];
                if (bag.Owner == PlayerRef.None)
                {
                    continue;
                }

                if (!Online(bag.Owner))
                {
                    Bags.Set(i, default);
                    continue;
                }

                if (bag.OfferedTo != PlayerRef.None && !Online(bag.OfferedTo))
                {
                    ClearOfferFields(ref bag);
                    Bags.Set(i, bag);
                    continue;
                }

                if (bag.OfferId > maxOfferId)
                {
                    maxOfferId = bag.OfferId;
                }
            }

            if (maxOfferId > NextOfferId)
            {
                NextOfferId = maxOfferId;
            }
        }

        private void ApplyOffer(SocialCommand command, PlayerRef sender)
        {
            int index = BagIndex(sender);
            PlayerRef recipient = command.Target;
            if (!HasStateAuthority || index < 0 || !Online(sender) || !Online(recipient) || recipient == sender)
            {
                return;
            }

            TravelerBag bag = Bags[index];
            if (bag.OfferedTo != PlayerRef.None)
            {
                return;
            }

            string offeredId = command.OfferedItemId.ToString().Trim();
            string requestedId = command.RequestedItemId.ToString().Trim();
            int offeredQty = command.OfferedQty;
            int requestedQty = command.RequestedQty;

            // Backwards compatibility for legacy Flag-only Shell/Pearl offers (when both sides are empty).
            if (string.IsNullOrEmpty(offeredId) && string.IsNullOrEmpty(requestedId) && offeredQty <= 0 && requestedQty <= 0)
            {
                bool givePearl = command.Flag;
                offeredId = givePearl ? PearlItemId : ShellItemId;
                requestedId = givePearl ? ShellItemId : PearlItemId;
                offeredQty = 1;
                requestedQty = 1;
            }
            else if (requestedQty == 0 && string.IsNullOrEmpty(requestedId))
            {
                // Explicit one-sided gift: keep requested side empty.
                requestedId = string.Empty;
            }

            if (!CoastalTradePolicy.IsValidOfferSpec(
                sender.RawEncoded,
                recipient.RawEncoded,
                offeredId,
                offeredQty,
                requestedId,
                requestedQty))
            {
                return;
            }

            bool isLegacyShellPearlSwap = IsLegacyShellPearlTrade(offeredId, offeredQty, requestedId, requestedQty, out bool givesPearl);
            if (isLegacyShellPearlSwap && (givesPearl ? bag.Pearls : bag.Shells) < 1)
            {
                return;
            }

            bag.OfferedTo = recipient;
            bag.GivesPearl = givesPearl;
            bag.OfferedItemId = offeredId;
            bag.OfferedQty = offeredQty;
            bag.RequestedItemId = requestedId;
            bag.RequestedQty = requestedQty;
            bag.OfferId = ++NextOfferId;
            Bags.Set(index, bag);
        }

        private void ApplyResolution(PlayerRef seller, int offerId, NetworkBool accept, PlayerRef sender)
        {
            int from = BagIndex(seller);
            int to = BagIndex(sender);
            if (!HasStateAuthority || from < 0 || to < 0 || !Online(seller) || !Online(sender))
            {
                return;
            }

            TravelerBag offer = Bags[from];
            if (offer.OfferId != offerId || offer.OfferedTo == PlayerRef.None)
            {
                return;
            }

            TradeResolutionOutcome outcome = CoastalTradePolicy.EvaluateResolution(
                seller.RawEncoded,
                offer.OfferedTo.RawEncoded,
                sender.RawEncoded,
                accept);

            if (outcome == TradeResolutionOutcome.Invalid)
            {
                return;
            }

            if (outcome == TradeResolutionOutcome.Accepted)
            {
                string sellerItemId = offer.OfferedItemId.ToString().Trim();
                string buyerItemId = offer.RequestedItemId.ToString().Trim();
                int sellerQty = offer.OfferedQty;
                int buyerQty = offer.RequestedQty;

                if (string.IsNullOrWhiteSpace(sellerItemId) && string.IsNullOrWhiteSpace(buyerItemId))
                {
                    sellerItemId = offer.GivesPearl ? PearlItemId : ShellItemId;
                    buyerItemId = offer.GivesPearl ? ShellItemId : PearlItemId;
                    sellerQty = 1;
                    buyerQty = 1;
                }
                else
                {
                    if (sellerQty < 0) sellerQty = 0;
                    if (buyerQty <= 0 || string.IsNullOrWhiteSpace(buyerItemId))
                    {
                        buyerItemId = string.Empty;
                        buyerQty = 0;
                    }
                }

                if (IsLegacyShellPearlTrade(sellerItemId, sellerQty, buyerItemId, buyerQty, out bool givesPearl))
                {
                    TravelerBag buyer = Bags[to];
                    int delta = givesPearl ? 1 : -1;
                    if (offer.Shells + delta < 0 || offer.Pearls - delta < 0 ||
                        buyer.Shells - delta < 0 || buyer.Pearls + delta < 0)
                    {
                        return;
                    }

                    offer.Shells += delta;
                    offer.Pearls -= delta;
                    buyer.Shells -= delta;
                    buyer.Pearls += delta;
                    Bags.Set(to, buyer);
                }

                int nextTradeSeq = CommittedTradeCount + 1;
                CommittedTrades.Set(CommittedTradeCount % CommittedTrades.Length, new CommittedTradeRecord
                {
                    TradeSequence = nextTradeSeq,
                    Seller = seller,
                    Buyer = sender,
                    SellerItemId = sellerItemId,
                    SellerQty = sellerQty,
                    BuyerItemId = buyerItemId,
                    BuyerQty = buyerQty
                });
                CommittedTradeCount = nextTradeSeq;
            }

            ClearOfferFields(ref offer);
            Bags.Set(from, offer);
        }

        private void AppendChat(NetworkString<_64> message, PlayerRef sender)
        {
            if (!sender.IsNone && IsPlayerMuted(sender.PlayerId))
            {
                return;
            }

            string body = message.ToString().Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (body.Length == 0)
            {
                return;
            }

            string senderLabel = ResolveSenderDisplayName(sender);
            ChatLog.Set(ChatCount % ChatLog.Length, $"{senderLabel}: {body}");
            ChatCount++;
        }

        private void AppendSystemChat(string message)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            string body = (message ?? string.Empty).Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (body.Length == 0)
            {
                return;
            }

            ChatLog.Set(ChatCount % ChatLog.Length, $"[SYSTEM] {body}");
            ChatCount++;
        }

        private string ResolveSenderDisplayName(PlayerRef sender)
        {
            if (Runner != null && Runner.TryGetPlayerObject(sender, out NetworkObject avatar) && avatar != null)
            {
                NetworkedTraveler traveler = avatar.GetComponent<NetworkedTraveler>();
                if (traveler != null)
                {
                    string replicated = traveler.DisplayName.ToString();
                    if (!string.IsNullOrWhiteSpace(replicated))
                    {
                        return replicated;
                    }
                }
            }

            return $"P{sender.PlayerId}";
        }

        private void InitializeExchangeObservation()
        {
            _observedCommittedTradeCount = CommittedTradeCount;
            _observedExchangeFingerprint = ComputeExchangeFingerprint();
            _exchangeObservationInitialized = true;
        }

        private void RefreshExchangeState(bool forceNotify)
        {
            if (!_exchangeObservationInitialized)
            {
                InitializeExchangeObservation();
            }

            int committedCount = CommittedTradeCount;
            if (committedCount > _observedCommittedTradeCount)
            {
                int start = Math.Max(_observedCommittedTradeCount, committedCount - CommittedTrades.Length);
                for (int i = start; i < committedCount; i++)
                {
                    CommittedTradeRecord trade = CommittedTrades[i % CommittedTrades.Length];
                    if (trade.Seller != PlayerRef.None && trade.Buyer != PlayerRef.None)
                    {
                        OnTradeCommitted?.Invoke(
                            trade.Seller,
                            trade.Buyer,
                            trade.SellerItemId.ToString(),
                            trade.SellerQty,
                            trade.BuyerItemId.ToString(),
                            trade.BuyerQty);
                    }
                }

                _observedCommittedTradeCount = committedCount;
            }

            int fingerprint = ComputeExchangeFingerprint();
            if (forceNotify || fingerprint != _observedExchangeFingerprint)
            {
                _observedExchangeFingerprint = fingerprint;
                OnExchangeUpdated?.Invoke();
            }
        }

        private int ComputeExchangeFingerprint()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + ChatCount;
                hash = hash * 31 + CommittedTradeCount;
                hash = hash * 31 + NextOfferId;

                for (int i = 0; i < Bags.Length; i++)
                {
                    TravelerBag bag = Bags[i];
                    hash = hash * 31 + bag.Owner.RawEncoded;
                    hash = hash * 31 + bag.Shells;
                    hash = hash * 31 + bag.Pearls;
                    hash = hash * 31 + bag.OfferedTo.RawEncoded;
                    hash = hash * 31 + bag.OfferId;
                    hash = hash * 31 + bag.Processed;
                    hash = hash * 31 + bag.OfferedQty;
                    hash = hash * 31 + bag.RequestedQty;
                }

                return hash;
            }
        }

        private static TradeOfferSnapshot BuildOfferSnapshot(in TravelerBag bag)
        {
            string offeredId = bag.OfferedItemId.ToString().Trim();
            string requestedId = bag.RequestedItemId.ToString().Trim();
            int offeredQty = bag.OfferedQty;
            int requestedQty = bag.RequestedQty;

            if (string.IsNullOrWhiteSpace(offeredId) && string.IsNullOrWhiteSpace(requestedId))
            {
                offeredId = bag.GivesPearl ? PearlItemId : ShellItemId;
                requestedId = bag.GivesPearl ? ShellItemId : PearlItemId;
                offeredQty = 1;
                requestedQty = 1;
            }
            else
            {
                if (offeredQty <= 0) offeredQty = 1;
                if (requestedQty <= 0 || string.IsNullOrWhiteSpace(requestedId))
                {
                    requestedId = string.Empty;
                    requestedQty = 0;
                }
            }

            return new TradeOfferSnapshot(
                bag.OfferId,
                bag.Owner,
                bag.OfferedTo,
                offeredId,
                offeredQty,
                requestedId,
                requestedQty);
        }

        private static void ClearOfferFields(ref TravelerBag bag)
        {
            bag.OfferedTo = PlayerRef.None;
            bag.OfferId = 0;
            bag.GivesPearl = false;
            bag.OfferedItemId = default;
            bag.OfferedQty = 0;
            bag.RequestedItemId = default;
            bag.RequestedQty = 0;
        }

        private static bool IsLegacyShellPearlTrade(
            string offeredId,
            int offeredQty,
            string requestedId,
            int requestedQty,
            out bool givesPearl)
        {
            if (offeredQty == 1 && requestedQty == 1)
            {
                if (string.Equals(offeredId, PearlItemId, StringComparison.Ordinal)
                    && string.Equals(requestedId, ShellItemId, StringComparison.Ordinal))
                {
                    givesPearl = true;
                    return true;
                }

                if (string.Equals(offeredId, ShellItemId, StringComparison.Ordinal)
                    && string.Equals(requestedId, PearlItemId, StringComparison.Ordinal))
                {
                    givesPearl = false;
                    return true;
                }
            }

            givesPearl = false;
            return false;
        }
    }
}
