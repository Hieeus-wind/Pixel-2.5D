using System;
using System.Collections.Generic;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Fusion;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Multiplayer Roster, Room Chat & Bilateral Trade Modal (toggle T).
    /// Displays online players (DisplayName + [Host] badge + Trade button),
    /// room chat feed + input + Send button, and bilateral Trade Box
    /// (select offered item from inventory, select requested item, Send Offer,
    /// incoming Accept/Decline offers, outgoing Cancel offer).
    /// </summary>
    public sealed class CoastalSocialTradePanel
    {
        sealed class PlayerRowView
        {
            public readonly GameObject Root;
            public readonly UnityEngine.UI.Text NameText;
            public readonly UnityEngine.UI.Button TradeBtn;
            public PlayerRef Player;

            public PlayerRowView(Transform parent, CoastalUiSpriteBank sprites, Font font, Action<PlayerRowView> onTradeClicked)
            {
                Root = CoastalUiFactory.CreatePanel("PlayerRow", parent, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out _);
                var le = Root.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 40f;
                le.minHeight = 40f;

                NameText = CoastalUiFactory.CreateText("PlayerName", Root.transform, font, string.Empty, 13, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
                NameText.rectTransform.anchorMin = new Vector2(0f, 0f);
                NameText.rectTransform.anchorMax = new Vector2(1f, 1f);
                NameText.rectTransform.offsetMin = new Vector2(10f, 2f);
                NameText.rectTransform.offsetMax = new Vector2(-74f, -2f);

                TradeBtn = CoastalUiFactory.CreateButton("TradeBtn", Root.transform, sprites.TealButton, font, "Trade", 12, CoastalUiPixelArt.SelectIceWhite, () => onTradeClicked?.Invoke(this), out var btnRect, out _);
                btnRect.anchorMin = new Vector2(1f, 0.5f);
                btnRect.anchorMax = new Vector2(1f, 0.5f);
                btnRect.pivot = new Vector2(1f, 0.5f);
                btnRect.anchoredPosition = new Vector2(-6f, 0f);
                btnRect.sizeDelta = new Vector2(62f, 28f);
            }
        }

        sealed class OfferRowView
        {
            public readonly GameObject Root;
            public readonly UnityEngine.UI.Text SummaryText;
            public readonly UnityEngine.UI.Button PrimaryBtn;
            public readonly UnityEngine.UI.Text PrimaryLabel;
            public readonly UnityEngine.UI.Button SecondaryBtn;
            public TradeOfferSnapshot Offer;
            public bool IsOutgoing;

            public OfferRowView(
                Transform parent,
                CoastalUiSpriteBank sprites,
                Font font,
                Action<OfferRowView> onPrimary,
                Action<OfferRowView> onSecondary)
            {
                Root = CoastalUiFactory.CreatePanel("OfferRow", parent, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out _);
                var le = Root.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 68f;
                le.minHeight = 68f;

                SummaryText = CoastalUiFactory.CreateText(
                    "OfferSummary",
                    Root.transform,
                    font,
                    string.Empty,
                    12,
                    CoastalUiPixelArt.SelectIceWhite,
                    TextAnchor.UpperLeft,
                    FontStyle.Bold,
                    true,
                    false,
                    HorizontalWrapMode.Wrap,
                    VerticalWrapMode.Truncate);
                SummaryText.rectTransform.anchorMin = new Vector2(0f, 1f);
                SummaryText.rectTransform.anchorMax = new Vector2(1f, 1f);
                SummaryText.rectTransform.pivot = new Vector2(0.5f, 1f);
                SummaryText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
                SummaryText.rectTransform.sizeDelta = new Vector2(-20f, 30f);

                PrimaryBtn = CoastalUiFactory.CreateButton("PrimaryBtn", Root.transform, sprites.TealButton, font, "Accept", 11, CoastalUiPixelArt.Cream, () => onPrimary?.Invoke(this), out var pRect, out PrimaryLabel);
                pRect.anchorMin = new Vector2(0f, 0f);
                pRect.anchorMax = new Vector2(0.48f, 0f);
                pRect.pivot = new Vector2(0f, 0f);
                pRect.anchoredPosition = new Vector2(8f, 6f);
                pRect.sizeDelta = new Vector2(-12f, 24f);

                SecondaryBtn = CoastalUiFactory.CreateButton("SecondaryBtn", Root.transform, sprites.CoralButton, font, "Decline", 11, CoastalUiPixelArt.Cream, () => onSecondary?.Invoke(this), out var sRect, out _);
                sRect.anchorMin = new Vector2(0.52f, 0f);
                sRect.anchorMax = new Vector2(1f, 0f);
                sRect.pivot = new Vector2(1f, 0f);
                sRect.anchoredPosition = new Vector2(-8f, 6f);
                sRect.sizeDelta = new Vector2(-12f, 24f);
            }
        }

        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly GameObject rootObj;
        readonly UnityEngine.UI.Text headerStatusText;

        // Roster column.
        readonly RectTransform rosterContent;
        readonly UnityEngine.UI.Text rosterEmptyText;
        readonly List<PlayerRowView> playerRowPool = new List<PlayerRowView>(8);

        // Chat column.
        readonly UnityEngine.UI.Text chatFeedText;
        readonly UnityEngine.UI.InputField chatInput;
        readonly UnityEngine.UI.Button sendChatBtn;

        // Trade column.
        readonly UnityEngine.UI.Text tradePartnerText;
        readonly UnityEngine.UI.Image offerIcon;
        readonly UnityEngine.UI.Text offerLabel;
        readonly UnityEngine.UI.Image requestIcon;
        readonly UnityEngine.UI.Text requestLabel;
        readonly UnityEngine.UI.Button sendOfferBtn;
        readonly RectTransform offersContent;
        readonly UnityEngine.UI.Text offersEmptyText;
        readonly UnityEngine.UI.Text tradeFeedbackText;
        readonly List<OfferRowView> offerRowPool = new List<OfferRowView>(8);

        // Reusable zero-alloc buffers.
        readonly List<string> chatBuffer = new List<string>(16);
        readonly List<TradeOfferSnapshot> incomingBuffer = new List<TradeOfferSnapshot>(8);
        readonly List<string> ownedTradeableIds = new List<string>(16);
        readonly List<string> catalogTradeableIds = new List<string>(16);
        readonly HashSet<string> scratchSeenIds = new HashSet<string>();

        PlayerInventory boundInventory;
        CoastalSessionRunner boundRunner;
        PlayerRef selectedPartner = PlayerRef.None;
        int offerItemCursor;
        int requestItemCursor;

        public bool IsOpen => rootObj.activeSelf;
        public bool IsAnyInputFocused => rootObj.activeSelf && chatInput != null && chatInput.isFocused;

        public CoastalSocialTradePanel(
            Transform canvasRoot,
            CoastalUiSpriteBank spriteBank,
            Font uiFont,
            Action onOpenLobbyClicked,
            Action onCloseClicked)
        {
            sprites = spriteBank;
            font = uiFont;

            rootObj = CoastalUiFactory.CreatePanel("SocialTradeBackdrop", canvasRoot, sprites.SolidWhite, UnityEngine.UI.Image.Type.Simple, true, out var bgRect);
            rootObj.GetComponent<UnityEngine.UI.Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var window = CoastalUiFactory.CreatePanel("SocialTradeWindow", rootObj.transform, sprites.SilverPanel, UnityEngine.UI.Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 900f, 492f);
            winRect.anchoredPosition = new Vector2(0f, -24f);

            var topClasp = CoastalUiFactory.CreatePanel("TopDiamondClasp", window.transform, sprites.DiamondClasp, UnityEngine.UI.Image.Type.Simple, false, out var claspRect);
            topClasp.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 1f);
            claspRect.anchorMax = new Vector2(0.5f, 1f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, 8f);
            claspRect.sizeDelta = new Vector2(26f, 26f);

            // Header bar.
            var header = CoastalUiFactory.CreatePanel("Header", window.transform, sprites.SilverHeader, UnityEngine.UI.Image.Type.Sliced, false, out var headerRect);
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -10f);
            headerRect.sizeDelta = new Vector2(-20f, 44f);

            var title = CoastalUiFactory.CreateText("Title", header.transform, font, "HARBOR ROSTER, CHAT & TRADE", 19, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(title.rectTransform, 16f, 2f, 340f, 2f);

            headerStatusText = CoastalUiFactory.CreateText("RoomStatus", header.transform, font, "Solo Mode", 13, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleRight, FontStyle.Bold, false);
            headerStatusText.rectTransform.anchorMin = new Vector2(1f, 0f);
            headerStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerStatusText.rectTransform.pivot = new Vector2(1f, 0.5f);
            headerStatusText.rectTransform.anchoredPosition = new Vector2(-150f, 0f);
            headerStatusText.rectTransform.sizeDelta = new Vector2(220f, 0f);

            var lobbyBtn = CoastalUiFactory.CreateButton("RoomLobbyBtn", header.transform, sprites.SilverButton, font, "Room Lobby", 12, CoastalUiPixelArt.InkOutline, onOpenLobbyClicked, out var lobbyRect, out _);
            lobbyRect.anchorMin = new Vector2(1f, 0.5f);
            lobbyRect.anchorMax = new Vector2(1f, 0.5f);
            lobbyRect.pivot = new Vector2(1f, 0.5f);
            lobbyRect.anchoredPosition = new Vector2(-46f, 0f);
            lobbyRect.sizeDelta = new Vector2(94f, 28f);

            var closeBtn = CoastalUiFactory.CreateButton("CloseBtn", header.transform, sprites.CloseBadge, font, null, 12, Color.white, onCloseClicked, out var closeRect, out _);
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);
            closeRect.sizeDelta = new Vector2(28f, 28f);

            // Column 1 (Left, 240px): Online Roster.
            var rosterCol = CreateColumn(window.transform, "RosterColumn", 16f, 240f, "ONLINE TRAVELERS");
            CoastalUiFactory.CreateScrollView("RosterScroll", rosterCol.transform, sprites.RecessedSlot, out var rosterScrollRect, out rosterContent);
            CoastalUiFactory.Stretch(rosterScrollRect, 0f, 0f, 0f, 24f);

            rosterEmptyText = CoastalUiFactory.CreateText("RosterEmpty", rosterScrollRect.transform, font, "Join a Shared Room [M] to see other travelers.", 12, CoastalUiPixelArt.Parchment, TextAnchor.MiddleCenter, FontStyle.Italic, true);
            CoastalUiFactory.Stretch(rosterEmptyText.rectTransform, 12f, 12f, 12f, 12f);

            // Column 2 (Center, 294px): Room Chat.
            var chatCol = CreateColumn(window.transform, "ChatColumn", 268f, 294f, "ROOM CHAT");
            var chatScroll = CoastalUiFactory.CreateScrollView("ChatScroll", chatCol.transform, sprites.RecessedSlot, out var chatScrollRect, out var chatContent);
            CoastalUiFactory.Stretch(chatScrollRect, 0f, 44f, 0f, 24f);

            chatFeedText = CoastalUiFactory.CreateText("ChatFeed", chatContent.transform, font, "No messages yet.", 13, CoastalUiPixelArt.Cream, TextAnchor.UpperLeft, FontStyle.Normal, false);
            var feedLe = chatFeedText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            feedLe.flexibleWidth = 1f;

            chatInput = CoastalUiFactory.CreateInputField("ChatInput", chatCol.transform, sprites.InputFieldBg, font, "Type message...", string.Empty, 13, 64, out var chatInputRect);
            chatInput.onSubmit.AddListener(_ => HandleSendChat());
            chatInputRect.anchorMin = new Vector2(0f, 0f);
            chatInputRect.anchorMax = new Vector2(1f, 0f);
            chatInputRect.pivot = new Vector2(0f, 0f);
            chatInputRect.anchoredPosition = new Vector2(0f, 0f);
            chatInputRect.sizeDelta = new Vector2(-74f, 36f);

            sendChatBtn = CoastalUiFactory.CreateButton("SendChatBtn", chatCol.transform, sprites.TealButton, font, "Send", 13, CoastalUiPixelArt.Cream, HandleSendChat, out var sendChatRect, out _);
            sendChatRect.anchorMin = new Vector2(1f, 0f);
            sendChatRect.anchorMax = new Vector2(1f, 0f);
            sendChatRect.pivot = new Vector2(1f, 0f);
            sendChatRect.anchoredPosition = new Vector2(0f, 0f);
            sendChatRect.sizeDelta = new Vector2(68f, 36f);

            // Column 3 (Right, 310px): Bilateral Trade Box.
            var tradeCol = CreateColumn(window.transform, "TradeColumn", 574f, 310f, "BILATERAL TRADE");

            // Offer builder card (top half).
            var builderCard = CoastalUiFactory.CreatePanel("TradeBuilderCard", tradeCol.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var builderRect);
            builderRect.anchorMin = new Vector2(0f, 1f);
            builderRect.anchorMax = new Vector2(1f, 1f);
            builderRect.pivot = new Vector2(0.5f, 1f);
            builderRect.anchoredPosition = new Vector2(0f, -24f);
            builderRect.sizeDelta = new Vector2(0f, 198f);

            tradePartnerText = CoastalUiFactory.CreateText("PartnerLabel", builderCard.transform, font, "Partner: Select a player on the left", 12, CoastalUiPixelArt.SilverHighlight, TextAnchor.UpperLeft, FontStyle.Bold, false);
            tradePartnerText.rectTransform.anchorMin = new Vector2(0f, 1f);
            tradePartnerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            tradePartnerText.rectTransform.pivot = new Vector2(0f, 1f);
            tradePartnerText.rectTransform.anchoredPosition = new Vector2(10f, -8f);
            tradePartnerText.rectTransform.sizeDelta = new Vector2(-20f, 20f);

            BuildItemPickerRow(builderCard.transform, "YOU OFFER (x1)", -32f, () => CycleOffer(-1), () => CycleOffer(1), out offerIcon, out offerLabel);
            BuildItemPickerRow(builderCard.transform, "YOU REQUEST (x1)", -92f, () => CycleRequest(-1), () => CycleRequest(1), out requestIcon, out requestLabel);

            sendOfferBtn = CoastalUiFactory.CreateButton("SendOfferBtn", builderCard.transform, sprites.GoldButton, font, "Send Trade Offer", 13, CoastalUiPixelArt.InkDeep, HandleSendOffer, out var sendOfferRect, out _);
            sendOfferRect.anchorMin = new Vector2(0f, 0f);
            sendOfferRect.anchorMax = new Vector2(1f, 0f);
            sendOfferRect.pivot = new Vector2(0.5f, 0f);
            sendOfferRect.anchoredPosition = new Vector2(0f, 10f);
            sendOfferRect.sizeDelta = new Vector2(-20f, 34f);

            // Active offers list (bottom half).
            var offersLabel = CoastalUiFactory.CreateText("OffersLabel", tradeCol.transform, font, "ACTIVE OFFERS", 11, CoastalUiPixelArt.LanternGlow, TextAnchor.UpperLeft, FontStyle.Bold, true);
            offersLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            offersLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            offersLabel.rectTransform.pivot = new Vector2(0f, 1f);
            offersLabel.rectTransform.anchoredPosition = new Vector2(0f, -230f);
            offersLabel.rectTransform.sizeDelta = new Vector2(0f, 18f);

            CoastalUiFactory.CreateScrollView("OffersScroll", tradeCol.transform, sprites.RecessedSlot, out var offersScrollRect, out offersContent);
            CoastalUiFactory.Stretch(offersScrollRect, 0f, 26f, 0f, 250f);

            offersEmptyText = CoastalUiFactory.CreateText("OffersEmpty", offersScrollRect.transform, font, "No incoming or outgoing offers.", 12, CoastalUiPixelArt.Parchment, TextAnchor.MiddleCenter, FontStyle.Italic, true);
            CoastalUiFactory.Stretch(offersEmptyText.rectTransform, 10f, 10f, 10f, 10f);

            tradeFeedbackText = CoastalUiFactory.CreateText("TradeFeedback", tradeCol.transform, font, string.Empty, 12, CoastalUiPixelArt.MintFoam, TextAnchor.LowerLeft, FontStyle.Normal, false);
            tradeFeedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            tradeFeedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            tradeFeedbackText.rectTransform.pivot = new Vector2(0f, 0f);
            tradeFeedbackText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            tradeFeedbackText.rectTransform.sizeDelta = new Vector2(0f, 20f);

            rootObj.SetActive(false);
        }

        GameObject CreateColumn(Transform windowTransform, string name, float leftX, float width, string caption)
        {
            var col = new GameObject(name);
            col.transform.SetParent(windowTransform, false);
            var rect = col.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(leftX, -24f);
            rect.sizeDelta = new Vector2(width, -76f);

            var label = CoastalUiFactory.CreateText("Caption", col.transform, font, caption, 12, CoastalUiPixelArt.Parchment, TextAnchor.UpperLeft, FontStyle.Bold, true);
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(2f, -2f);
            label.rectTransform.sizeDelta = new Vector2(0f, 20f);
            return col;
        }

        void BuildItemPickerRow(
            Transform parent,
            string title,
            float yOffset,
            Action onPrev,
            Action onNext,
            out UnityEngine.UI.Image iconImg,
            out UnityEngine.UI.Text nameText)
        {
            var caption = CoastalUiFactory.CreateText(title + "_Cap", parent, font, title, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.UpperLeft, FontStyle.Bold, false);
            caption.rectTransform.anchorMin = new Vector2(0f, 1f);
            caption.rectTransform.anchorMax = new Vector2(1f, 1f);
            caption.rectTransform.pivot = new Vector2(0f, 1f);
            caption.rectTransform.anchoredPosition = new Vector2(10f, yOffset);
            caption.rectTransform.sizeDelta = new Vector2(-20f, 16f);

            var row = CoastalUiFactory.CreatePanel(title + "_Row", parent, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out var rowRect);
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(0f, yOffset - 18f);
            rowRect.sizeDelta = new Vector2(-20f, 36f);

            CoastalUiFactory.CreateButton("Prev", row.transform, sprites.SilverButton, font, "<", 13, CoastalUiPixelArt.InkOutline, onPrev, out var prevRect, out _);
            prevRect.anchorMin = new Vector2(0f, 0.5f);
            prevRect.anchorMax = new Vector2(0f, 0.5f);
            prevRect.pivot = new Vector2(0f, 0.5f);
            prevRect.anchoredPosition = new Vector2(4f, 0f);
            prevRect.sizeDelta = new Vector2(28f, 28f);

            var iconGo = CoastalUiFactory.CreatePanel("Icon", row.transform, null, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            iconImg = iconGo.GetComponent<UnityEngine.UI.Image>();
            iconImg.preserveAspect = true;
            iconImg.enabled = false;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(38f, 0f);
            iconRect.sizeDelta = new Vector2(26f, 26f);

            nameText = CoastalUiFactory.CreateText("Name", row.transform, font, "None", 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            nameText.rectTransform.anchorMin = new Vector2(0f, 0f);
            nameText.rectTransform.anchorMax = new Vector2(1f, 1f);
            nameText.rectTransform.offsetMin = new Vector2(70f, 2f);
            nameText.rectTransform.offsetMax = new Vector2(-36f, -2f);

            CoastalUiFactory.CreateButton("Next", row.transform, sprites.SilverButton, font, ">", 13, CoastalUiPixelArt.InkOutline, onNext, out var nextRect, out _);
            nextRect.anchorMin = new Vector2(1f, 0.5f);
            nextRect.anchorMax = new Vector2(1f, 0.5f);
            nextRect.pivot = new Vector2(1f, 0.5f);
            nextRect.anchoredPosition = new Vector2(-4f, 0f);
            nextRect.sizeDelta = new Vector2(28f, 28f);
        }

        public void SetOpen(bool open, PlayerInventory inventory, CoastalSessionRunner runner)
        {
            boundInventory = inventory;
            boundRunner = runner;
            if (rootObj.activeSelf != open)
            {
                rootObj.SetActive(open);
            }
            if (open)
            {
                Refresh(inventory, runner);
            }
        }

        public void SubmitChatIfFocused()
        {
            if (IsAnyInputFocused)
            {
                HandleSendChat();
            }
        }

        public void Refresh(PlayerInventory inventory, CoastalSessionRunner runner)
        {
            boundInventory = inventory;
            boundRunner = runner;
            if (!rootObj.activeSelf) return;

            bool inRoom = runner != null && runner.IsInSharedRoom && runner.Runner != null;
            CoastalWorldRecord record = CoastalWorldRecord.Active;
            bool exchangeReady = inRoom && record != null && record.Ready && record.IsInteractionAllowed;

            if (inRoom)
            {
                string hostTag = runner.IsMasterClient ? " [Host]" : string.Empty;
                headerStatusText.text = string.Concat(runner.ActiveRoomName, " (", runner.PeerCount.ToString(), "/", runner.MaxPlayers.ToString(), ")", hostTag);
            }
            else
            {
                headerStatusText.text = "Solo Mode (Offline)";
            }

            RefreshRoster(runner, inRoom);
            RefreshChat(record, exchangeReady);
            RefreshTradeBuilder(inventory, runner, exchangeReady);
            RefreshOffers(inventory, runner, record, exchangeReady);
        }

        void RefreshRoster(CoastalSessionRunner runner, bool inRoom)
        {
            int activeCount = 0;
            bool partnerStillOnline = false;

            if (inRoom)
            {
                PlayerRef local = runner.LocalPlayer;
                PlayerRef master = runner.MasterClient;

                foreach (PlayerRef player in runner.Runner.ActivePlayers)
                {
                    if (player == selectedPartner && player != local)
                    {
                        partnerStillOnline = true;
                    }

                    PlayerRowView row = GetOrCreatePlayerRow(activeCount++);
                    row.Player = player;
                    string display = runner.GetPeerDisplayName(player);
                    string suffix = string.Empty;
                    if (player == master) suffix += " [Host]";
                    if (player == local) suffix += " (You)";
                    row.NameText.text = string.Concat(display, suffix);
                    row.TradeBtn.gameObject.SetActive(player != local);
                }
            }

            if (!partnerStillOnline)
            {
                selectedPartner = PlayerRef.None;
            }

            for (int i = activeCount; i < playerRowPool.Count; i++)
            {
                if (playerRowPool[i].Root.activeSelf)
                {
                    playerRowPool[i].Root.SetActive(false);
                }
            }

            rosterEmptyText.gameObject.SetActive(activeCount == 0);
        }

        void RefreshChat(CoastalWorldRecord record, bool exchangeReady)
        {
            sendChatBtn.interactable = exchangeReady;
            chatInput.interactable = exchangeReady;

            if (!exchangeReady || record == null)
            {
                chatFeedText.text = "Join a Shared Room [M] to chat with nearby travelers.";
                return;
            }

            record.CopyChatMessages(chatBuffer);
            if (chatBuffer.Count == 0)
            {
                chatFeedText.text = "Harbor chat is quiet. Say hello!";
                return;
            }

            chatFeedText.text = string.Join("\n", chatBuffer);
        }

        void RefreshTradeBuilder(PlayerInventory inventory, CoastalSessionRunner runner, bool exchangeReady)
        {
            ownedTradeableIds.Clear();
            catalogTradeableIds.Clear();
            scratchSeenIds.Clear();

            if (inventory != null)
            {
                inventory.EnsureInitialized();
                InventoryModel model = inventory.Model;
                ItemCatalog catalog = inventory.Catalog;

                for (int i = 0; i < model.SlotCount; i++)
                {
                    InventorySlot slot = model.GetSlot(i);
                    if (slot.IsEmpty || !scratchSeenIds.Add(slot.ItemId)) continue;
                    if (catalog != null && catalog.TryGetSpec(slot.ItemId, out ItemSpec spec) && spec.Tradeable)
                    {
                        ownedTradeableIds.Add(spec.Id);
                    }
                }

                if (catalog != null && catalog.AllItems != null)
                {
                    for (int i = 0; i < catalog.AllItems.Count; i++)
                    {
                        ItemSpec spec = catalog.AllItems[i];
                        if (spec.IsValid && spec.Tradeable)
                        {
                            catalogTradeableIds.Add(spec.Id);
                        }
                    }
                }
            }

            // Partner label.
            if (selectedPartner != PlayerRef.None && runner != null)
            {
                tradePartnerText.text = string.Concat("Partner: ", runner.GetPeerDisplayName(selectedPartner));
                tradePartnerText.color = CoastalUiPixelArt.XpGreenLight;
            }
            else
            {
                tradePartnerText.text = "Partner: Click [Trade] beside a player";
                tradePartnerText.color = CoastalUiPixelArt.MutedText;
            }

            // Offer picker display.
            if (ownedTradeableIds.Count > 0)
            {
                offerItemCursor = ((offerItemCursor % ownedTradeableIds.Count) + ownedTradeableIds.Count) % ownedTradeableIds.Count;
                string offerId = ownedTradeableIds[offerItemCursor];
                int owned = inventory.Model.GetCount(offerId);
                string display = inventory.Catalog.TryGetSpec(offerId, out ItemSpec sp) ? sp.DisplayName : offerId;
                offerIcon.sprite = sprites.GetItemIcon(offerId);
                offerIcon.enabled = offerIcon.sprite != null;
                offerLabel.text = string.Concat(display, " (x", owned.ToString(), ")");
            }
            else
            {
                offerIcon.enabled = false;
                offerLabel.text = "No tradeable items";
            }

            // Request picker display.
            if (catalogTradeableIds.Count > 0)
            {
                requestItemCursor = ((requestItemCursor % catalogTradeableIds.Count) + catalogTradeableIds.Count) % catalogTradeableIds.Count;
                string reqId = catalogTradeableIds[requestItemCursor];
                string display = inventory != null && inventory.Catalog.TryGetSpec(reqId, out ItemSpec sp) ? sp.DisplayName : reqId;
                requestIcon.sprite = sprites.GetItemIcon(reqId);
                requestIcon.enabled = requestIcon.sprite != null;
                requestLabel.text = display;
            }
            else
            {
                requestIcon.enabled = false;
                requestLabel.text = "None";
            }

            sendOfferBtn.interactable = exchangeReady
                && selectedPartner != PlayerRef.None
                && ownedTradeableIds.Count > 0
                && catalogTradeableIds.Count > 0;
        }

        void RefreshOffers(PlayerInventory inventory, CoastalSessionRunner runner, CoastalWorldRecord record, bool exchangeReady)
        {
            int activeRows = 0;

            if (exchangeReady && runner != null && record != null)
            {
                PlayerRef local = runner.LocalPlayer;

                if (record.TryGetOutgoingOffer(local, out TradeOfferSnapshot outgoing))
                {
                    OfferRowView row = GetOrCreateOfferRow(activeRows++);
                    row.Offer = outgoing;
                    row.IsOutgoing = true;
                    string recipientName = runner.GetPeerDisplayName(outgoing.Recipient);
                    string offerName = ResolveItemName(inventory, outgoing.OfferedItemId);
                    string reqName = ResolveItemName(inventory, outgoing.RequestedItemId);
                    row.SummaryText.text = string.Concat("Outgoing to ", recipientName, ": ", outgoing.OfferedQty.ToString(), "x ", offerName, " -> ", outgoing.RequestedQty.ToString(), "x ", reqName);
                    row.PrimaryBtn.GetComponent<UnityEngine.UI.Image>().sprite = sprites.CoralButton;
                    row.PrimaryLabel.text = "Cancel Offer";
                    row.PrimaryBtn.interactable = true;
                    row.SecondaryBtn.gameObject.SetActive(false);
                }

                record.CopyIncomingOffers(local, incomingBuffer);
                for (int i = 0; i < incomingBuffer.Count; i++)
                {
                    TradeOfferSnapshot inc = incomingBuffer[i];
                    OfferRowView row = GetOrCreateOfferRow(activeRows++);
                    row.Offer = inc;
                    row.IsOutgoing = false;
                    string sellerName = runner.GetPeerDisplayName(inc.Seller);
                    string offerName = ResolveItemName(inventory, inc.OfferedItemId);
                    string reqName = ResolveItemName(inventory, inc.RequestedItemId);
                    row.SummaryText.text = string.Concat(sellerName, " offers ", inc.OfferedQty.ToString(), "x ", offerName, " for ", inc.RequestedQty.ToString(), "x ", reqName);
                    row.PrimaryBtn.GetComponent<UnityEngine.UI.Image>().sprite = sprites.TealButton;
                    row.PrimaryLabel.text = "Accept";
                    bool canAfford = inventory != null && inventory.Model.GetCount(inc.RequestedItemId) >= inc.RequestedQty;
                    row.PrimaryBtn.interactable = canAfford;
                    row.SecondaryBtn.gameObject.SetActive(true);
                }
            }

            for (int i = activeRows; i < offerRowPool.Count; i++)
            {
                if (offerRowPool[i].Root.activeSelf)
                {
                    offerRowPool[i].Root.SetActive(false);
                }
            }

            offersEmptyText.gameObject.SetActive(activeRows == 0);
        }

        PlayerRowView GetOrCreatePlayerRow(int index)
        {
            while (playerRowPool.Count <= index)
            {
                playerRowPool.Add(new PlayerRowView(rosterContent, sprites, font, HandlePlayerTradeSelected));
            }
            PlayerRowView row = playerRowPool[index];
            if (!row.Root.activeSelf) row.Root.SetActive(true);
            return row;
        }

        OfferRowView GetOrCreateOfferRow(int index)
        {
            while (offerRowPool.Count <= index)
            {
                offerRowPool.Add(new OfferRowView(offersContent, sprites, font, HandleOfferPrimary, HandleOfferSecondary));
            }
            OfferRowView row = offerRowPool[index];
            if (!row.Root.activeSelf) row.Root.SetActive(true);
            return row;
        }

        void HandlePlayerTradeSelected(PlayerRowView row)
        {
            selectedPartner = row.Player;
            tradeFeedbackText.text = boundRunner != null
                ? string.Concat("Selected ", boundRunner.GetPeerDisplayName(selectedPartner), " for trade.")
                : "Partner selected.";
            tradeFeedbackText.color = CoastalUiPixelArt.MintFoam;
            Refresh(boundInventory, boundRunner);
        }

        void CycleOffer(int delta)
        {
            offerItemCursor += delta;
            Refresh(boundInventory, boundRunner);
        }

        void CycleRequest(int delta)
        {
            requestItemCursor += delta;
            Refresh(boundInventory, boundRunner);
        }

        void HandleSendChat()
        {
            CoastalWorldRecord record = CoastalWorldRecord.Active;
            if (record == null || !record.Ready || !record.IsInteractionAllowed) return;
            string body = chatInput.text;
            if (string.IsNullOrWhiteSpace(body)) return;

            record.Chat(body.Trim());
            chatInput.text = string.Empty;
            Refresh(boundInventory, boundRunner);
        }

        void HandleSendOffer()
        {
            CoastalWorldRecord record = CoastalWorldRecord.Active;
            if (record == null || !record.Ready || !record.IsInteractionAllowed) return;
            if (selectedPartner == PlayerRef.None || ownedTradeableIds.Count == 0 || catalogTradeableIds.Count == 0) return;

            string offerId = ownedTradeableIds[offerItemCursor];
            string reqId = catalogTradeableIds[requestItemCursor];
            if (boundInventory == null || boundInventory.Model.GetCount(offerId) < 1)
            {
                tradeFeedbackText.text = "You no longer own that item.";
                tradeFeedbackText.color = CoastalUiPixelArt.CoralLight;
                return;
            }

            record.OfferItem(selectedPartner, offerId, 1, reqId, 1);
            tradeFeedbackText.text = "Trade offer sent!";
            tradeFeedbackText.color = CoastalUiPixelArt.LanternGlow;
            Refresh(boundInventory, boundRunner);
        }

        void HandleOfferPrimary(OfferRowView row)
        {
            CoastalWorldRecord record = CoastalWorldRecord.Active;
            if (record == null || !record.Ready || !record.IsInteractionAllowed) return;

            if (row.IsOutgoing)
            {
                record.CancelOffer(row.Offer.OfferId);
                tradeFeedbackText.text = "Outgoing offer cancelled.";
                tradeFeedbackText.color = CoastalUiPixelArt.Parchment;
            }
            else
            {
                if (boundInventory == null || boundInventory.Model.GetCount(row.Offer.RequestedItemId) < row.Offer.RequestedQty)
                {
                    tradeFeedbackText.text = "Missing requested item in your pack.";
                    tradeFeedbackText.color = CoastalUiPixelArt.CoralLight;
                    return;
                }

                record.AcceptOffer(row.Offer.Seller, row.Offer.OfferId);
                tradeFeedbackText.text = "Accepted trade offer!";
                tradeFeedbackText.color = CoastalUiPixelArt.CatchGreenLight;
            }

            Refresh(boundInventory, boundRunner);
        }

        void HandleOfferSecondary(OfferRowView row)
        {
            CoastalWorldRecord record = CoastalWorldRecord.Active;
            if (record == null || !record.Ready || !record.IsInteractionAllowed) return;
            if (!row.IsOutgoing)
            {
                record.DeclineOffer(row.Offer.Seller, row.Offer.OfferId);
                tradeFeedbackText.text = "Declined trade offer.";
                tradeFeedbackText.color = CoastalUiPixelArt.Parchment;
                Refresh(boundInventory, boundRunner);
            }
        }

        static string ResolveItemName(PlayerInventory inventory, string itemId)
        {
            if (inventory != null && inventory.Catalog != null && inventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                return spec.DisplayName;
            }
            return string.IsNullOrEmpty(itemId) ? "Item" : itemId;
        }
    }
}
