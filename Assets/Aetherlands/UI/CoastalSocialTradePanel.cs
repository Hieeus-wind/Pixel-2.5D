using System;
using System.Collections.Generic;
using Aetherlands.Coast;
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
            public readonly UnityEngine.UI.Text TradeBtnLabel;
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
                NameText.rectTransform.offsetMax = new Vector2(-80f, -2f);

                TradeBtn = CoastalUiFactory.CreateButton("TradeBtn", Root.transform, sprites.TealButton, font, GameLocalization.T("Trade", "Giao dịch"), 11, CoastalUiPixelArt.SelectIceWhite, () => onTradeClicked?.Invoke(this), out var btnRect, out TradeBtnLabel);
                btnRect.anchorMin = new Vector2(1f, 0.5f);
                btnRect.anchorMax = new Vector2(1f, 0.5f);
                btnRect.pivot = new Vector2(1f, 0.5f);
                btnRect.anchoredPosition = new Vector2(-6f, 0f);
                btnRect.sizeDelta = new Vector2(68f, 28f);
            }
        }

        sealed class OfferRowView
        {
            public readonly GameObject Root;
            public readonly UnityEngine.UI.Text SummaryText;
            public readonly UnityEngine.UI.Button PrimaryBtn;
            public readonly UnityEngine.UI.Text PrimaryLabel;
            public readonly UnityEngine.UI.Button SecondaryBtn;
            public readonly UnityEngine.UI.Text SecondaryLabel;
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

                PrimaryBtn = CoastalUiFactory.CreateButton("PrimaryBtn", Root.transform, sprites.TealButton, font, GameLocalization.T("Accept", "Chấp nhận"), 11, CoastalUiPixelArt.Cream, () => onPrimary?.Invoke(this), out var pRect, out PrimaryLabel);
                pRect.anchorMin = new Vector2(0f, 0f);
                pRect.anchorMax = new Vector2(0.48f, 0f);
                pRect.pivot = new Vector2(0f, 0f);
                pRect.anchoredPosition = new Vector2(8f, 6f);
                pRect.sizeDelta = new Vector2(-12f, 24f);

                SecondaryBtn = CoastalUiFactory.CreateButton("SecondaryBtn", Root.transform, sprites.CoralButton, font, GameLocalization.T("Decline", "Từ chối"), 11, CoastalUiPixelArt.Cream, () => onSecondary?.Invoke(this), out var sRect, out SecondaryLabel);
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
        readonly UnityEngine.UI.Text titleText;
        readonly UnityEngine.UI.Text headerStatusText;
        readonly UnityEngine.UI.Text lobbyBtnLabel;

        // Roster column.
        readonly UnityEngine.UI.Text rosterCaptionText;
        readonly RectTransform rosterContent;
        readonly UnityEngine.UI.Text rosterEmptyText;
        readonly List<PlayerRowView> playerRowPool = new List<PlayerRowView>(8);

        // Chat column.
        readonly UnityEngine.UI.Text chatCaptionText;
        readonly UnityEngine.UI.Text chatFeedText;
        readonly UnityEngine.UI.InputField chatInput;
        readonly UnityEngine.UI.Button sendChatBtn;
        readonly UnityEngine.UI.Text sendChatBtnLabel;

        // Trade column.
        readonly UnityEngine.UI.Text tradeCaptionText;
        readonly UnityEngine.UI.Text tradePartnerText;
        readonly UnityEngine.UI.Text offerPickerCaption;
        readonly UnityEngine.UI.Image offerIcon;
        readonly UnityEngine.UI.Text offerLabel;
        readonly UnityEngine.UI.Text requestPickerCaption;
        readonly UnityEngine.UI.Button giftToggleBtn;
        readonly UnityEngine.UI.Image giftToggleBtnImage;
        readonly UnityEngine.UI.Text giftToggleBtnLabel;
        readonly UnityEngine.UI.Image requestIcon;
        readonly UnityEngine.UI.Text requestLabel;
        readonly UnityEngine.UI.Button sendOfferBtn;
        readonly UnityEngine.UI.Text sendOfferBtnLabel;
        readonly UnityEngine.UI.Text offersHeaderLabel;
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

            titleText = CoastalUiFactory.CreateText("Title", header.transform, font, GameLocalization.T("HARBOR ROSTER, CHAT & TRADE", "DANH SÁCH, TRÒ CHUYỆN & GIAO DỊCH"), 18, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(titleText.rectTransform, 16f, 2f, 340f, 2f);

            headerStatusText = CoastalUiFactory.CreateText("RoomStatus", header.transform, font, GameLocalization.T("Solo Mode", "Chơi Đơn"), 13, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleRight, FontStyle.Bold, false);
            headerStatusText.rectTransform.anchorMin = new Vector2(1f, 0f);
            headerStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerStatusText.rectTransform.pivot = new Vector2(1f, 0.5f);
            headerStatusText.rectTransform.anchoredPosition = new Vector2(-150f, 0f);
            headerStatusText.rectTransform.sizeDelta = new Vector2(220f, 0f);

            var lobbyBtn = CoastalUiFactory.CreateButton("RoomLobbyBtn", header.transform, sprites.SilverButton, font, GameLocalization.T("Room Lobby", "Phòng Chung"), 12, CoastalUiPixelArt.InkOutline, onOpenLobbyClicked, out var lobbyRect, out lobbyBtnLabel);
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
            var rosterCol = CreateColumn(window.transform, "RosterColumn", 16f, 240f, GameLocalization.T("ONLINE TRAVELERS", "NGƯỜI CHƠI TRỰC TUYẾN"), out rosterCaptionText);
            CoastalUiFactory.CreateScrollView("RosterScroll", rosterCol.transform, sprites.RecessedSlot, out var rosterScrollRect, out rosterContent);
            CoastalUiFactory.Stretch(rosterScrollRect, 0f, 0f, 0f, 24f);

            rosterEmptyText = CoastalUiFactory.CreateText("RosterEmpty", rosterScrollRect.transform, font, GameLocalization.T("Join a Shared Room [M] to see other travelers.", "Vào Phòng Chung [M] để gặp người chơi khác."), 12, CoastalUiPixelArt.Parchment, TextAnchor.MiddleCenter, FontStyle.Italic, true);
            CoastalUiFactory.Stretch(rosterEmptyText.rectTransform, 12f, 12f, 12f, 12f);

            // Column 2 (Center, 294px): Room Chat.
            var chatCol = CreateColumn(window.transform, "ChatColumn", 268f, 294f, GameLocalization.T("ROOM CHAT", "TRÒ CHUYỆN PHÒNG"), out chatCaptionText);
            var chatScroll = CoastalUiFactory.CreateScrollView("ChatScroll", chatCol.transform, sprites.RecessedSlot, out var chatScrollRect, out var chatContent);
            CoastalUiFactory.Stretch(chatScrollRect, 0f, 44f, 0f, 24f);

            chatFeedText = CoastalUiFactory.CreateText("ChatFeed", chatContent.transform, font, GameLocalization.T("No messages yet.", "Chưa có tin nhắn."), 13, CoastalUiPixelArt.Cream, TextAnchor.UpperLeft, FontStyle.Normal, false);
            var feedLe = chatFeedText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            feedLe.flexibleWidth = 1f;

            chatInput = CoastalUiFactory.CreateInputField("ChatInput", chatCol.transform, sprites.InputFieldBg, font, GameLocalization.T("Type message...", "Nhập tin nhắn..."), string.Empty, 13, 64, out var chatInputRect);
            chatInput.onSubmit.AddListener(_ => HandleSendChat());
            chatInputRect.anchorMin = new Vector2(0f, 0f);
            chatInputRect.anchorMax = new Vector2(1f, 0f);
            chatInputRect.pivot = new Vector2(0f, 0f);
            chatInputRect.anchoredPosition = new Vector2(0f, 0f);
            chatInputRect.sizeDelta = new Vector2(-74f, 36f);

            sendChatBtn = CoastalUiFactory.CreateButton("SendChatBtn", chatCol.transform, sprites.TealButton, font, GameLocalization.T("Send", "Gửi"), 13, CoastalUiPixelArt.Cream, HandleSendChat, out var sendChatRect, out sendChatBtnLabel);
            sendChatRect.anchorMin = new Vector2(1f, 0f);
            sendChatRect.anchorMax = new Vector2(1f, 0f);
            sendChatRect.pivot = new Vector2(1f, 0f);
            sendChatRect.anchoredPosition = new Vector2(0f, 0f);
            sendChatRect.sizeDelta = new Vector2(68f, 36f);

            // Column 3 (Right, 310px): Trade & Gift Box.
            var tradeCol = CreateColumn(window.transform, "TradeColumn", 574f, 310f, GameLocalization.T("TRADE & GIFTS", "GIAO DỊCH & TẶNG ĐỒ"), out tradeCaptionText);

            // Offer builder card (top half).
            var builderCard = CoastalUiFactory.CreatePanel("TradeBuilderCard", tradeCol.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var builderRect);
            builderRect.anchorMin = new Vector2(0f, 1f);
            builderRect.anchorMax = new Vector2(1f, 1f);
            builderRect.pivot = new Vector2(0.5f, 1f);
            builderRect.anchoredPosition = new Vector2(0f, -24f);
            builderRect.sizeDelta = new Vector2(0f, 198f);

            tradePartnerText = CoastalUiFactory.CreateText("PartnerLabel", builderCard.transform, font, GameLocalization.T("Partner: Select a player on the left", "Đối tác: Chọn người chơi bên trái"), 12, CoastalUiPixelArt.SilverHighlight, TextAnchor.UpperLeft, FontStyle.Bold, false);
            tradePartnerText.rectTransform.anchorMin = new Vector2(0f, 1f);
            tradePartnerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            tradePartnerText.rectTransform.pivot = new Vector2(0f, 1f);
            tradePartnerText.rectTransform.anchoredPosition = new Vector2(10f, -8f);
            tradePartnerText.rectTransform.sizeDelta = new Vector2(-20f, 20f);

            BuildItemPickerRow(builderCard.transform, "YOU OFFER (x1)", GameLocalization.T("YOU OFFER (x1)", "BẠN ĐỀ NGHỊ (x1)"), -32f, () => CycleOffer(-1), () => CycleOffer(1), out offerPickerCaption, out offerIcon, out offerLabel);
            BuildItemPickerRow(builderCard.transform, "YOU REQUEST (x1)", GameLocalization.T("YOU REQUEST (x1)", "BẠN YÊU CẦU (x1)"), -92f, () => CycleRequest(-1), () => CycleRequest(1), out requestPickerCaption, out requestIcon, out requestLabel);
            requestPickerCaption.rectTransform.sizeDelta = new Vector2(-124f, 16f);

            giftToggleBtn = CoastalUiFactory.CreateButton("GiftToggleBtn", builderCard.transform, sprites.SilverButton, font, GameLocalization.T("Gift Mode", "Chế độ Tặng"), 10, CoastalUiPixelArt.InkOutline, HandleToggleGiftMode, out var giftRect, out giftToggleBtnLabel);
            giftToggleBtnImage = giftToggleBtn.GetComponent<UnityEngine.UI.Image>();
            giftRect.anchorMin = new Vector2(1f, 1f);
            giftRect.anchorMax = new Vector2(1f, 1f);
            giftRect.pivot = new Vector2(1f, 1f);
            giftRect.anchoredPosition = new Vector2(-10f, -90f);
            giftRect.sizeDelta = new Vector2(104f, 18f);

            sendOfferBtn = CoastalUiFactory.CreateButton("SendOfferBtn", builderCard.transform, sprites.GoldButton, font, GameLocalization.T("Offer", "Đề nghị"), 13, CoastalUiPixelArt.InkDeep, HandleSendOffer, out var sendOfferRect, out sendOfferBtnLabel);
            sendOfferRect.anchorMin = new Vector2(0f, 0f);
            sendOfferRect.anchorMax = new Vector2(1f, 0f);
            sendOfferRect.pivot = new Vector2(0.5f, 0f);
            sendOfferRect.anchoredPosition = new Vector2(0f, 10f);
            sendOfferRect.sizeDelta = new Vector2(-20f, 34f);

            // Active offers list (bottom half).
            offersHeaderLabel = CoastalUiFactory.CreateText("OffersLabel", tradeCol.transform, font, GameLocalization.T("ACTIVE OFFERS", "ĐỀ NGHỊ ĐANG MỞ"), 11, CoastalUiPixelArt.LanternGlow, TextAnchor.UpperLeft, FontStyle.Bold, true);
            offersHeaderLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            offersHeaderLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            offersHeaderLabel.rectTransform.pivot = new Vector2(0f, 1f);
            offersHeaderLabel.rectTransform.anchoredPosition = new Vector2(0f, -230f);
            offersHeaderLabel.rectTransform.sizeDelta = new Vector2(0f, 18f);

            CoastalUiFactory.CreateScrollView("OffersScroll", tradeCol.transform, sprites.RecessedSlot, out var offersScrollRect, out offersContent);
            CoastalUiFactory.Stretch(offersScrollRect, 0f, 26f, 0f, 250f);

            offersEmptyText = CoastalUiFactory.CreateText("OffersEmpty", offersScrollRect.transform, font, GameLocalization.T("No incoming or outgoing offers.", "Không có đề nghị giao dịch nào."), 12, CoastalUiPixelArt.Parchment, TextAnchor.MiddleCenter, FontStyle.Italic, true);
            CoastalUiFactory.Stretch(offersEmptyText.rectTransform, 10f, 10f, 10f, 10f);

            tradeFeedbackText = CoastalUiFactory.CreateText("TradeFeedback", tradeCol.transform, font, string.Empty, 12, CoastalUiPixelArt.MintFoam, TextAnchor.LowerLeft, FontStyle.Normal, false);
            tradeFeedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            tradeFeedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            tradeFeedbackText.rectTransform.pivot = new Vector2(0f, 0f);
            tradeFeedbackText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            tradeFeedbackText.rectTransform.sizeDelta = new Vector2(0f, 20f);

            rootObj.SetActive(false);
        }

        GameObject CreateColumn(Transform windowTransform, string name, float leftX, float width, string caption, out UnityEngine.UI.Text captionText)
        {
            var col = new GameObject(name);
            col.transform.SetParent(windowTransform, false);
            var rect = col.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(leftX, -24f);
            rect.sizeDelta = new Vector2(width, -76f);

            captionText = CoastalUiFactory.CreateText("Caption", col.transform, font, caption, 12, CoastalUiPixelArt.Parchment, TextAnchor.UpperLeft, FontStyle.Bold, true);
            captionText.rectTransform.anchorMin = new Vector2(0f, 1f);
            captionText.rectTransform.anchorMax = new Vector2(1f, 1f);
            captionText.rectTransform.pivot = new Vector2(0f, 1f);
            captionText.rectTransform.anchoredPosition = new Vector2(2f, -2f);
            captionText.rectTransform.sizeDelta = new Vector2(0f, 20f);
            return col;
        }

        void BuildItemPickerRow(
            Transform parent,
            string rowKey,
            string displayTitle,
            float yOffset,
            Action onPrev,
            Action onNext,
            out UnityEngine.UI.Text captionText,
            out UnityEngine.UI.Image iconImg,
            out UnityEngine.UI.Text nameText)
        {
            captionText = CoastalUiFactory.CreateText(rowKey + "_Cap", parent, font, displayTitle, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.UpperLeft, FontStyle.Bold, false);
            captionText.rectTransform.anchorMin = new Vector2(0f, 1f);
            captionText.rectTransform.anchorMax = new Vector2(1f, 1f);
            captionText.rectTransform.pivot = new Vector2(0f, 1f);
            captionText.rectTransform.anchoredPosition = new Vector2(10f, yOffset);
            captionText.rectTransform.sizeDelta = new Vector2(-20f, 16f);

            var row = CoastalUiFactory.CreatePanel(rowKey + "_Row", parent, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out var rowRect);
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

        public void RefreshLocalization(PlayerInventory inventory, CoastalSessionRunner runner)
        {
            if (titleText != null) titleText.text = GameLocalization.T("HARBOR ROSTER, CHAT & TRADE", "DANH SÁCH, TRÒ CHUYỆN & GIAO DỊCH");
            if (lobbyBtnLabel != null) lobbyBtnLabel.text = GameLocalization.T("Room Lobby", "Phòng Chung");
            if (rosterCaptionText != null) rosterCaptionText.text = GameLocalization.T("ONLINE TRAVELERS", "NGƯỜI CHƠI TRỰC TUYẾN");
            if (rosterEmptyText != null) rosterEmptyText.text = GameLocalization.T("Join a Shared Room [M] to see other travelers.", "Vào Phòng Chung [M] để gặp người chơi khác.");
            if (chatCaptionText != null) chatCaptionText.text = GameLocalization.T("ROOM CHAT", "TRÒ CHUYỆN PHÒNG");
            if (chatInput != null && chatInput.placeholder is UnityEngine.UI.Text chatPh)
            {
                chatPh.text = GameLocalization.T("Type message...", "Nhập tin nhắn...");
            }
            if (sendChatBtnLabel != null) sendChatBtnLabel.text = GameLocalization.T("Send", "Gửi");
            if (tradeCaptionText != null) tradeCaptionText.text = GameLocalization.T("TRADE & GIFTS", "GIAO DỊCH & TẶNG ĐỒ");
            if (offerPickerCaption != null) offerPickerCaption.text = GameLocalization.T("YOU OFFER (x1)", "BẠN ĐỀ NGHỊ (x1)");
            if (offersHeaderLabel != null) offersHeaderLabel.text = GameLocalization.T("ACTIVE OFFERS", "ĐỀ NGHỊ ĐANG MỞ");
            if (offersEmptyText != null) offersEmptyText.text = GameLocalization.T("No incoming or outgoing offers.", "Không có đề nghị giao dịch nào.");
            Refresh(inventory, runner);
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
                string hostTag = runner.IsMasterClient ? GameLocalization.T(" [Host]", " [Chủ phòng]") : string.Empty;
                headerStatusText.text = string.Concat(runner.ActiveRoomName, " (", runner.PeerCount.ToString(), "/", runner.MaxPlayers.ToString(), ")", hostTag);
            }
            else
            {
                headerStatusText.text = GameLocalization.T("Solo Mode (Offline)", "Chơi Đơn (Ngoại tuyến)");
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
                    if (player == master) suffix += GameLocalization.T(" [Host]", " [Chủ phòng]");
                    if (player == local) suffix += GameLocalization.T(" (You)", " (Bạn)");
                    row.NameText.text = string.Concat(display, suffix);
                    if (row.TradeBtnLabel != null)
                    {
                        row.TradeBtnLabel.text = GameLocalization.T("Trade", "Giao dịch");
                    }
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
                chatFeedText.text = GameLocalization.T("Join a Shared Room [M] to chat with nearby travelers.", "Vào Phòng Chung [M] để trò chuyện cùng người chơi gần đây.");
                return;
            }

            record.CopyChatMessages(chatBuffer);
            if (chatBuffer.Count == 0)
            {
                chatFeedText.text = GameLocalization.T("Harbor chat is quiet. Say hello!", "Kênh trò chuyện đang yên ắng. Hãy chào mọi người!");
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
                tradePartnerText.text = GameLocalization.TF("Partner: {0}", "Đối tác: {0}", runner.GetPeerDisplayName(selectedPartner));
                tradePartnerText.color = CoastalUiPixelArt.XpGreenLight;
            }
            else
            {
                tradePartnerText.text = GameLocalization.T("Partner: Click [Trade] beside a player", "Đối tác: Nhấn [Giao dịch] bên cạnh người chơi");
                tradePartnerText.color = CoastalUiPixelArt.MutedText;
            }

            // Offer picker display.
            if (ownedTradeableIds.Count > 0)
            {
                offerItemCursor = ((offerItemCursor % ownedTradeableIds.Count) + ownedTradeableIds.Count) % ownedTradeableIds.Count;
                string offerId = ownedTradeableIds[offerItemCursor];
                int owned = inventory.Model.GetCount(offerId);
                string display = ResolveItemName(inventory, offerId);
                offerIcon.sprite = sprites.GetItemIcon(offerId);
                offerIcon.enabled = offerIcon.sprite != null;
                offerLabel.text = string.Concat(display, " (x", owned.ToString(), ")");
            }
            else
            {
                offerIcon.enabled = false;
                offerLabel.text = GameLocalization.T("No tradeable items", "Không có đồ giao dịch");
            }

            // Request picker display (index 0 = Gift / Nothing requested; 1..N = catalog tradeable item).
            int totalRequestOptions = catalogTradeableIds.Count + 1;
            requestItemCursor = ((requestItemCursor % totalRequestOptions) + totalRequestOptions) % totalRequestOptions;
            bool isGiftMode = requestItemCursor == 0;

            if (isGiftMode)
            {
                if (requestPickerCaption != null)
                {
                    requestPickerCaption.text = GameLocalization.T("YOU REQUEST (GIFT)", "BẠN YÊU CẦU (TẶNG)");
                }
                requestIcon.enabled = false;
                requestLabel.rectTransform.offsetMin = new Vector2(38f, 2f);
                requestLabel.text = GameLocalization.T("Gift (Nothing requested)", "Tặng (Không yêu cầu trả lại)");
                requestLabel.color = CoastalUiPixelArt.MintFoam;
                if (giftToggleBtnImage != null) giftToggleBtnImage.sprite = sprites.TealButton;
                if (giftToggleBtnLabel != null)
                {
                    giftToggleBtnLabel.text = GameLocalization.T("Gift: ON", "Tặng: BẬT");
                    giftToggleBtnLabel.color = CoastalUiPixelArt.SelectIceWhite;
                }
                if (sendOfferBtnLabel != null)
                {
                    sendOfferBtnLabel.text = GameLocalization.T("Send Gift", "Gửi Quà Tặng");
                }
            }
            else
            {
                if (requestPickerCaption != null)
                {
                    requestPickerCaption.text = GameLocalization.T("YOU REQUEST (x1)", "BẠN YÊU CẦU (x1)");
                }
                string reqId = catalogTradeableIds[requestItemCursor - 1];
                string display = ResolveItemName(inventory, reqId);
                requestIcon.sprite = sprites.GetItemIcon(reqId);
                requestIcon.enabled = requestIcon.sprite != null;
                requestLabel.rectTransform.offsetMin = new Vector2(70f, 2f);
                requestLabel.text = display;
                requestLabel.color = CoastalUiPixelArt.SelectIceWhite;
                if (giftToggleBtnImage != null) giftToggleBtnImage.sprite = sprites.SilverButton;
                if (giftToggleBtnLabel != null)
                {
                    giftToggleBtnLabel.text = GameLocalization.T("Gift Mode", "Chế độ Tặng");
                    giftToggleBtnLabel.color = CoastalUiPixelArt.InkOutline;
                }
                if (sendOfferBtnLabel != null)
                {
                    sendOfferBtnLabel.text = GameLocalization.T("Offer", "Đề nghị");
                }
            }

            sendOfferBtn.interactable = exchangeReady
                && selectedPartner != PlayerRef.None
                && ownedTradeableIds.Count > 0
                && (isGiftMode || catalogTradeableIds.Count > 0);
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
                    if (outgoing.IsGift)
                    {
                        row.SummaryText.text = GameLocalization.TF(
                            "Gift to {0}: {1}x {2} (Nothing requested)",
                            "Tặng {0}: {1}x {2} (Không yêu cầu trả lại)",
                            recipientName, outgoing.OfferedQty, offerName);
                    }
                    else
                    {
                        string reqName = ResolveItemName(inventory, outgoing.RequestedItemId);
                        row.SummaryText.text = GameLocalization.TF(
                            "Outgoing to {0}: {1}x {2} -> {3}x {4}",
                            "Gửi đến {0}: {1}x {2} -> {3}x {4}",
                            recipientName, outgoing.OfferedQty, offerName, outgoing.RequestedQty, reqName);
                    }
                    row.PrimaryBtn.GetComponent<UnityEngine.UI.Image>().sprite = sprites.CoralButton;
                    row.PrimaryLabel.text = GameLocalization.T("Cancel", "Hủy");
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
                    if (inc.IsGift)
                    {
                        row.SummaryText.text = GameLocalization.TF(
                            "{0} gifts you {1}x {2} (Nothing requested)",
                            "{0} tặng bạn {1}x {2} (Không yêu cầu trả lại)",
                            sellerName, inc.OfferedQty, offerName);
                    }
                    else
                    {
                        string reqName = ResolveItemName(inventory, inc.RequestedItemId);
                        row.SummaryText.text = GameLocalization.TF(
                            "{0} offers {1}x {2} for {3}x {4}",
                            "{0} đề nghị {1}x {2} đổi {3}x {4}",
                            sellerName, inc.OfferedQty, offerName, inc.RequestedQty, reqName);
                    }
                    row.PrimaryBtn.GetComponent<UnityEngine.UI.Image>().sprite = sprites.TealButton;
                    row.PrimaryLabel.text = GameLocalization.T("Accept", "Chấp nhận");
                    if (row.SecondaryLabel != null)
                    {
                        row.SecondaryLabel.text = GameLocalization.T("Decline", "Từ chối");
                    }
                    bool canAccept = inc.IsGift
                        ? CanReceiveGift(inventory, inc.OfferedItemId, inc.OfferedQty)
                        : (inventory != null
                            && inventory.Model.GetCount(inc.RequestedItemId) >= inc.RequestedQty
                            && CanReceiveAfterTrade(inventory, inc.RequestedItemId, inc.RequestedQty, inc.OfferedItemId, inc.OfferedQty));
                    row.PrimaryBtn.interactable = canAccept;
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
                ? GameLocalization.TF("Selected {0} for trade.", "Đã chọn {0} để giao dịch.", boundRunner.GetPeerDisplayName(selectedPartner))
                : GameLocalization.T("Partner selected.", "Đã chọn đối tác.");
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

        void HandleToggleGiftMode()
        {
            if (requestItemCursor == 0 && catalogTradeableIds.Count > 0)
            {
                requestItemCursor = 1;
            }
            else
            {
                requestItemCursor = 0;
            }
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
            if (selectedPartner == PlayerRef.None || ownedTradeableIds.Count == 0) return;

            string offerId = ownedTradeableIds[offerItemCursor];
            if (boundInventory == null || boundInventory.Model.GetCount(offerId) < 1)
            {
                tradeFeedbackText.text = GameLocalization.T("You no longer own that item.", "Bạn không còn sở hữu vật phẩm đó.");
                tradeFeedbackText.color = CoastalUiPixelArt.CoralLight;
                return;
            }

            if (requestItemCursor == 0)
            {
                record.OfferGift(selectedPartner, offerId, 1);
                tradeFeedbackText.text = GameLocalization.T("Gift offer sent!", "Đã gửi lời tặng quà!");
                tradeFeedbackText.color = CoastalUiPixelArt.MintFoam;
                Refresh(boundInventory, boundRunner);
                return;
            }

            if (catalogTradeableIds.Count == 0) return;
            string reqId = catalogTradeableIds[requestItemCursor - 1];
            record.OfferItem(selectedPartner, offerId, 1, reqId, 1);
            tradeFeedbackText.text = GameLocalization.T("Trade offer sent!", "Đã gửi đề nghị giao dịch!");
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
                tradeFeedbackText.text = row.Offer.IsGift
                    ? GameLocalization.T("Gift offer cancelled.", "Đã hủy lời tặng quà.")
                    : GameLocalization.T("Outgoing offer cancelled.", "Đã hủy đề nghị giao dịch.");
                tradeFeedbackText.color = CoastalUiPixelArt.Parchment;
            }
            else if (row.Offer.IsGift)
            {
                if (!CanReceiveGift(boundInventory, row.Offer.OfferedItemId, row.Offer.OfferedQty))
                {
                    tradeFeedbackText.text = GameLocalization.T("Your pack is full! Free a slot to accept.", "Túi đã đầy! Hãy dọn ô trống để nhận.");
                    tradeFeedbackText.color = CoastalUiPixelArt.CoralLight;
                    return;
                }

                record.AcceptOffer(row.Offer.Seller, row.Offer.OfferId);
                tradeFeedbackText.text = GameLocalization.T("Accepted gift!", "Đã nhận quà tặng!");
                tradeFeedbackText.color = CoastalUiPixelArt.CatchGreenLight;
            }
            else
            {
                if (boundInventory == null || boundInventory.Model.GetCount(row.Offer.RequestedItemId) < row.Offer.RequestedQty)
                {
                    tradeFeedbackText.text = GameLocalization.T("Missing requested item in your pack.", "Thiếu vật phẩm yêu cầu trong túi.");
                    tradeFeedbackText.color = CoastalUiPixelArt.CoralLight;
                    return;
                }

                if (!CanReceiveAfterTrade(boundInventory, row.Offer.RequestedItemId, row.Offer.RequestedQty, row.Offer.OfferedItemId, row.Offer.OfferedQty))
                {
                    tradeFeedbackText.text = GameLocalization.T("Your pack is full! Free a slot to accept.", "Túi đã đầy! Hãy dọn ô trống để nhận.");
                    tradeFeedbackText.color = CoastalUiPixelArt.CoralLight;
                    return;
                }

                record.AcceptOffer(row.Offer.Seller, row.Offer.OfferId);
                tradeFeedbackText.text = GameLocalization.T("Accepted trade offer!", "Đã chấp nhận giao dịch!");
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
                tradeFeedbackText.text = row.Offer.IsGift
                    ? GameLocalization.T("Declined gift offer.", "Đã từ chối quà tặng.")
                    : GameLocalization.T("Declined trade offer.", "Đã từ chối giao dịch.");
                tradeFeedbackText.color = CoastalUiPixelArt.Parchment;
                Refresh(boundInventory, boundRunner);
            }
        }

        static bool CanReceiveGift(PlayerInventory inventory, string itemId, int qty)
        {
            if (inventory == null || string.IsNullOrEmpty(itemId) || qty <= 0) return false;
            inventory.EnsureInitialized();
            int maxStack = 99;
            if (inventory.Catalog != null && inventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                maxStack = spec.MaxStack;
            }
            return inventory.Model.CanAddItem(itemId, qty, maxStack);
        }

        static bool CanReceiveAfterTrade(PlayerInventory inventory, string removeId, int removeQty, string addId, int addQty)
        {
            if (inventory == null || string.IsNullOrEmpty(addId) || addQty <= 0) return false;
            inventory.EnsureInitialized();
            int maxStack = 99;
            if (inventory.Catalog != null && inventory.Catalog.TryGetSpec(addId, out ItemSpec spec))
            {
                maxStack = spec.MaxStack;
            }
            return inventory.Model.CanReceiveAfterRemoving(removeId, removeQty, addId, addQty, maxStack);
        }

        static string ResolveItemName(PlayerInventory inventory, string itemId)
        {
            if (inventory != null && inventory.Catalog != null && inventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                return GameLocalization.GetItemName(itemId, spec.DisplayName);
            }
            return string.IsNullOrEmpty(itemId)
                ? GameLocalization.T("Item", "Vật phẩm")
                : GameLocalization.GetItemName(itemId, itemId);
        }
    }
}
