using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using Aetherlands.Combat;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Persistence;
using Aetherlands.Vitals;
using Fusion;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// In-Game [F10] Admin Console (Admin-only, 100% procedural Silver-Steel & Slate-Navy UI).
    /// 3 tabs: World & Players, Economy & Character, Audit & Commands.
    /// Routes world commands through NetworkedTraveler / CoastalWorldRecord in Shared Mode
    /// (with local fallback in Solo) and records every action in admin_audit.json.
    /// </summary>
    public sealed class CoastalAdminConsolePanel : IDisposable
    {
        sealed class DestroyHook : MonoBehaviour
        {
            public Action OnDestroyed;
            void OnDestroy() => OnDestroyed?.Invoke();
        }

        sealed class PeerRowView
        {
            public readonly GameObject Root;
            public readonly Text InfoText;
            public readonly Button MuteBtn;
            public readonly Text MuteLabel;
            public readonly Button KickBtn;
            public readonly Text KickLabel;
            public int PeerPlayerId;
            public string PeerName;

            public PeerRowView(
                Transform parent,
                CoastalUiSpriteBank sprites,
                Font font,
                Action<PeerRowView> onMuteClicked,
                Action<PeerRowView> onKickClicked)
            {
                Root = CoastalUiFactory.CreatePanel("AdminPeerRow", parent, sprites.SlateInnerBox, Image.Type.Sliced, false, out _);
                var le = Root.AddComponent<LayoutElement>();
                le.preferredHeight = 36f;
                le.minHeight = 36f;

                InfoText = CoastalUiFactory.CreateText("PeerInfo", Root.transform, font, string.Empty, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
                InfoText.rectTransform.anchorMin = new Vector2(0f, 0f);
                InfoText.rectTransform.anchorMax = new Vector2(1f, 1f);
                InfoText.rectTransform.offsetMin = new Vector2(10f, 2f);
                InfoText.rectTransform.offsetMax = new Vector2(-158f, -2f);

                MuteBtn = CoastalUiFactory.CreateButton("MuteBtn", Root.transform, sprites.SilverButton, font, GameLocalization.T("Mute", "Cấm chat"), 11, CoastalUiPixelArt.InkOutline, () => onMuteClicked?.Invoke(this), out var mRect, out MuteLabel);
                mRect.anchorMin = new Vector2(1f, 0.5f);
                mRect.anchorMax = new Vector2(1f, 0.5f);
                mRect.pivot = new Vector2(1f, 0.5f);
                mRect.anchoredPosition = new Vector2(-76f, 0f);
                mRect.sizeDelta = new Vector2(74f, 26f);

                KickBtn = CoastalUiFactory.CreateButton("KickBtn", Root.transform, sprites.CoralButton, font, GameLocalization.T("Kick", "Đuổi"), 11, CoastalUiPixelArt.SelectIceWhite, () => onKickClicked?.Invoke(this), out var kRect, out KickLabel);
                kRect.anchorMin = new Vector2(1f, 0.5f);
                kRect.anchorMax = new Vector2(1f, 0.5f);
                kRect.pivot = new Vector2(1f, 0.5f);
                kRect.anchoredPosition = new Vector2(-6f, 0f);
                kRect.sizeDelta = new Vector2(64f, 26f);
            }
        }

        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly Action onClose;

        readonly GameObject rootObj;
        readonly Text titleText;
        readonly Text langBtnLabel;
        readonly Text statusBannerText;

        // Tab buttons & containers
        readonly Image[] tabImages = new Image[3];
        readonly Text[] tabLabels = new Text[3];
        readonly GameObject[] tabPages = new GameObject[3];
        int activeTabIndex;

        // Tab 0: World & Players
        readonly Text roomMetaText;
        readonly Transform peerListContent;
        readonly Text peerEmptyText;
        readonly List<PeerRowView> peerRowPool = new List<PeerRowView>(8);
        readonly Text worldActHdrText;
        readonly Text resetNodesBtnLabel;
        readonly Text respawnEnemiesBtnLabel;
        readonly Text clearGrantsBtnLabel;
        readonly Text refreshPeersBtnLabel;
        readonly Text timeOfDayHdrText;
        readonly Text timeDawnBtnLabel;
        readonly Text timeNoonBtnLabel;
        readonly Text timeSunsetBtnLabel;
        readonly Text timeNightBtnLabel;
        readonly Text weatherHdrText;
        readonly Text weatherClearBtnLabel;
        readonly Text weatherRainBtnLabel;
        readonly Text weatherFogBtnLabel;
        readonly Text weatherStormBtnLabel;
        readonly InputField broadcastInput;
        readonly Text broadcastSendBtnLabel;

        // Tab 1: Economy & Character
        readonly Text charSummaryText;
        readonly Text addGoldBtnLabel;
        readonly Text addLevelBtnLabel;
        readonly Text fullHealBtnLabel;
        readonly Text grantHdrText;
        readonly Image grantItemIcon;
        readonly Text grantItemLabel;
        readonly Text grantQtyLabel;
        readonly Text grantItemBtnLabel;
        readonly Text teleportHdrText;
        readonly Text tpCrossingBtnLabel;
        readonly Text tpVillageBtnLabel;
        readonly Text tpForestBtnLabel;
        readonly Text tpArenaBtnLabel;
        int selectedItemIndex;
        int grantQuantity = 1;

        // Tab 2: Audit & Commands
        readonly Text cmdHintText;
        readonly InputField commandInput;
        readonly Text runCommandBtnLabel;
        readonly Text refreshAuditBtnLabel;
        readonly Text auditLogHdrText;
        readonly Text auditLogText;
        readonly StringBuilder sb = new StringBuilder(1024);

        PlayerInventory cachedInventory;
        PlayerVitals cachedVitals;
        CoastalSessionRunner cachedRunner;
        bool disposed;

        public bool IsOpen => rootObj != null && rootObj.activeSelf;

        public bool IsAnyInputFocused =>
            IsOpen && ((broadcastInput != null && broadcastInput.isFocused)
            || (commandInput != null && commandInput.isFocused));

        public CoastalAdminConsolePanel(Transform canvasTransform, CoastalUiSpriteBank spriteBank, Font uiFont, Action onCloseRequested)
        {
            sprites = spriteBank;
            font = uiFont;
            onClose = onCloseRequested;

            rootObj = CoastalUiFactory.CreatePanel("AdminConsoleBackdrop", canvasTransform, sprites.SolidWhite, Image.Type.Simple, true, out var bgRect);
            rootObj.GetComponent<Image>().color = new Color32(10, 14, 24, 150);
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var destroyHook = rootObj.AddComponent<DestroyHook>();
            destroyHook.OnDestroyed = Dispose;

            var window = CoastalUiFactory.CreatePanel("AdminConsoleWindow", rootObj.transform, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 820f, 520f);

            var clasp = CoastalUiFactory.CreatePanel("AdminClasp", window.transform, sprites.DiamondClasp, Image.Type.Simple, false, out var claspRect);
            clasp.GetComponent<Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 1f);
            claspRect.anchorMax = new Vector2(0.5f, 1f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, 6f);
            claspRect.sizeDelta = new Vector2(24f, 24f);

            // Header
            var header = CoastalUiFactory.CreatePanel("AdminHeader", window.transform, sprites.SilverHeader, Image.Type.Sliced, false, out var hRect);
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -10f);
            hRect.sizeDelta = new Vector2(-20f, 40f);

            titleText = CoastalUiFactory.CreateText("AdminTitle", header.transform, font, string.Empty, 16, CoastalUiPixelArt.Gold, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(titleText.rectTransform, 14f, 2f, 126f, 2f);

            CoastalUiFactory.CreateButton("AdminLangBtn", header.transform, sprites.SilverButton, font, "EN / VI", 11, CoastalUiPixelArt.InkOutline, () => GameLocalization.ToggleLanguage(), out var langRect, out langBtnLabel);
            langRect.anchorMin = new Vector2(1f, 0.5f);
            langRect.anchorMax = new Vector2(1f, 0.5f);
            langRect.pivot = new Vector2(1f, 0.5f);
            langRect.anchoredPosition = new Vector2(-42f, 0f);
            langRect.sizeDelta = new Vector2(72f, 26f);

            CoastalUiFactory.CreateButton("AdminCloseBtn", header.transform, sprites.CloseBadge, font, null, 12, Color.white, () => onClose?.Invoke(), out var cRect, out _);
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.anchoredPosition = new Vector2(-8f, 0f);
            cRect.sizeDelta = new Vector2(26f, 26f);

            // Tabs
            for (int i = 0; i < 3; i++)
            {
                int captured = i;
                var btn = CoastalUiFactory.CreateButton($"AdminTab_{i}", window.transform, i == 0 ? sprites.TabActiveButton : sprites.TabInactiveButton, font, "Tab", 12, CoastalUiPixelArt.SelectIceWhite, () => SelectTab(captured), out var tRect, out tabLabels[i]);
                ConfigureButtonLabel(tabLabels[i], 12, 9);
                tabImages[i] = btn.GetComponent<Image>();
                float minX = i / 3f;
                float maxX = (i + 1) / 3f;
                tRect.anchorMin = new Vector2(minX, 1f);
                tRect.anchorMax = new Vector2(maxX, 1f);
                tRect.pivot = new Vector2(0.5f, 1f);
                tRect.anchoredPosition = new Vector2(0f, -56f);
                tRect.sizeDelta = new Vector2(-16f, 32f);
            }

            // Inner body
            var body = CoastalUiFactory.CreatePanel("AdminBody", window.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var bodyRect);
            bodyRect.anchorMin = new Vector2(0f, 0f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.offsetMin = new Vector2(14f, 38f);
            bodyRect.offsetMax = new Vector2(-14f, -92f);

            // Build Tab 0: World & Players
            tabPages[0] = CreateTabPage("WorldPlayersPage", body.transform);
            roomMetaText = CoastalUiFactory.CreateText("RoomMeta", tabPages[0].transform, font, string.Empty, 12, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            roomMetaText.rectTransform.anchorMin = new Vector2(0f, 1f);
            roomMetaText.rectTransform.anchorMax = new Vector2(1f, 1f);
            roomMetaText.rectTransform.pivot = new Vector2(0.5f, 1f);
            roomMetaText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            roomMetaText.rectTransform.sizeDelta = new Vector2(-24f, 22f);

            // Left: Peer Roster Box
            var peerBox = CoastalUiFactory.CreatePanel("PeerListBox", tabPages[0].transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var pbRect);
            pbRect.anchorMin = new Vector2(0f, 0f);
            pbRect.anchorMax = new Vector2(0.58f, 1f);
            pbRect.offsetMin = new Vector2(12f, 56f);
            pbRect.offsetMax = new Vector2(-8f, -34f);

            var vlg = peerBox.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            peerListContent = peerBox.transform;

            peerEmptyText = CoastalUiFactory.CreateText("PeerEmpty", peerBox.transform, font, string.Empty, 12, CoastalUiPixelArt.MutedText, TextAnchor.MiddleCenter, FontStyle.Italic, false, false);
            var emptyLe = peerEmptyText.gameObject.AddComponent<LayoutElement>();
            emptyLe.preferredHeight = 32f;

            // Right: World Action Buttons
            var actionsBox = CoastalUiFactory.CreatePanel("WorldActionsBox", tabPages[0].transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var abRect);
            abRect.anchorMin = new Vector2(0.58f, 0f);
            abRect.anchorMax = new Vector2(1f, 1f);
            abRect.offsetMin = new Vector2(8f, 56f);
            abRect.offsetMax = new Vector2(-12f, -34f);

            worldActHdrText = CoastalUiFactory.CreateText("WorldActHdr", actionsBox.transform, font, string.Empty, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            worldActHdrText.rectTransform.anchorMin = new Vector2(0f, 1f);
            worldActHdrText.rectTransform.anchorMax = new Vector2(1f, 1f);
            worldActHdrText.rectTransform.pivot = new Vector2(0.5f, 1f);
            worldActHdrText.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            worldActHdrText.rectTransform.sizeDelta = new Vector2(-20f, 16f);

            resetNodesBtnLabel = CreateActionBtn(actionsBox.transform, "ResetNodesBtn", "Reset Nodes", sprites.TealButton, CoastalUiPixelArt.SelectIceWhite, -24f, HandleResetForestNodes, 28f);
            respawnEnemiesBtnLabel = CreateActionBtn(actionsBox.transform, "RespawnEnemiesBtn", "Respawn Boss", sprites.GoldButton, CoastalUiPixelArt.InkOutline, -56f, HandleRespawnEnemies, 28f);
            clearGrantsBtnLabel = CreateActionBtn(actionsBox.transform, "ClearGrantsBtn", "Clear Grants", sprites.SilverButton, CoastalUiPixelArt.InkOutline, -88f, HandleClearEncounterGrants, 28f);
            refreshPeersBtnLabel = CreateActionBtn(actionsBox.transform, "RefreshPeersBtn", "Refresh Peers", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, -120f, () => Refresh(cachedInventory, cachedVitals, cachedRunner), 28f);

            // Compact 4-button Time-of-Day section inside World Actions box
            timeOfDayHdrText = CoastalUiFactory.CreateText("TimeOfDayHdr", actionsBox.transform, font, string.Empty, 10, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            timeOfDayHdrText.rectTransform.anchorMin = new Vector2(0f, 1f);
            timeOfDayHdrText.rectTransform.anchorMax = new Vector2(1f, 1f);
            timeOfDayHdrText.rectTransform.pivot = new Vector2(0.5f, 1f);
            timeOfDayHdrText.rectTransform.anchoredPosition = new Vector2(0f, -152f);
            timeOfDayHdrText.rectTransform.sizeDelta = new Vector2(-20f, 15f);

            timeDawnBtnLabel = CreateHalfActionBtn(actionsBox.transform, "TimeDawnBtn", "Dawn 06:00", sprites.GoldButton, CoastalUiPixelArt.InkOutline, true, -169f, () => ExecuteSetTimeOfDay(6f), 24f);
            timeNoonBtnLabel = CreateHalfActionBtn(actionsBox.transform, "TimeNoonBtn", "Noon 12:00", sprites.SilverButton, CoastalUiPixelArt.InkOutline, false, -169f, () => ExecuteSetTimeOfDay(12f), 24f);
            timeSunsetBtnLabel = CreateHalfActionBtn(actionsBox.transform, "TimeSunsetBtn", "Sunset 18:00", sprites.CoralButton, CoastalUiPixelArt.SelectIceWhite, true, -196f, () => ExecuteSetTimeOfDay(18f), 24f);
            timeNightBtnLabel = CreateHalfActionBtn(actionsBox.transform, "TimeNightBtn", "Night 22:30", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, false, -196f, () => ExecuteSetTimeOfDay(22.5f), 24f);

            // Compact 4-button Dynamic Weather section inside World Actions box
            weatherHdrText = CoastalUiFactory.CreateText("WeatherHdr", actionsBox.transform, font, string.Empty, 10, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            weatherHdrText.rectTransform.anchorMin = new Vector2(0f, 1f);
            weatherHdrText.rectTransform.anchorMax = new Vector2(1f, 1f);
            weatherHdrText.rectTransform.pivot = new Vector2(0.5f, 1f);
            weatherHdrText.rectTransform.anchoredPosition = new Vector2(0f, -225f);
            weatherHdrText.rectTransform.sizeDelta = new Vector2(-20f, 15f);

            weatherClearBtnLabel = CreateHalfActionBtn(actionsBox.transform, "WeatherClearBtn", "Clear", sprites.SilverButton, CoastalUiPixelArt.InkOutline, true, -242f, () => ExecuteSetWeather(WeatherKind.Clear), 24f);
            weatherRainBtnLabel = CreateHalfActionBtn(actionsBox.transform, "WeatherRainBtn", "Rain", sprites.TealButton, CoastalUiPixelArt.SelectIceWhite, false, -242f, () => ExecuteSetWeather(WeatherKind.Rain), 24f);
            weatherFogBtnLabel = CreateHalfActionBtn(actionsBox.transform, "WeatherFogBtn", "Fog", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, true, -269f, () => ExecuteSetWeather(WeatherKind.CoastalFog), 24f);
            weatherStormBtnLabel = CreateHalfActionBtn(actionsBox.transform, "WeatherStormBtn", "Storm", sprites.CoralButton, CoastalUiPixelArt.SelectIceWhite, false, -269f, () => ExecuteSetWeather(WeatherKind.AetherStorm), 24f);

            // Bottom Broadcast Row
            broadcastInput = CoastalUiFactory.CreateInputField("BroadcastInput", tabPages[0].transform, sprites.InputFieldBg, font, string.Empty, string.Empty, 12, 60, out var bcRect);
            bcRect.anchorMin = new Vector2(0f, 0f);
            bcRect.anchorMax = new Vector2(1f, 0f);
            bcRect.pivot = new Vector2(0f, 0f);
            bcRect.anchoredPosition = new Vector2(12f, 10f);
            bcRect.sizeDelta = new Vector2(-140f, 36f);

            CoastalUiFactory.CreateButton("BroadcastSendBtn", tabPages[0].transform, sprites.GoldButton, font, "Send", 12, CoastalUiPixelArt.InkOutline, HandleBroadcastSubmit, out var bcsRect, out broadcastSendBtnLabel);
            ConfigureButtonLabel(broadcastSendBtnLabel, 12, 10);
            bcsRect.anchorMin = new Vector2(1f, 0f);
            bcsRect.anchorMax = new Vector2(1f, 0f);
            bcsRect.pivot = new Vector2(1f, 0f);
            bcsRect.anchoredPosition = new Vector2(-12f, 10f);
            bcsRect.sizeDelta = new Vector2(114f, 36f);

            // Build Tab 1: Economy & Character
            tabPages[1] = CreateTabPage("EconomyCharPage", body.transform);
            charSummaryText = CoastalUiFactory.CreateText("CharSummary", tabPages[1].transform, font, "--", 12, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            charSummaryText.rectTransform.anchorMin = new Vector2(0f, 1f);
            charSummaryText.rectTransform.anchorMax = new Vector2(1f, 1f);
            charSummaryText.rectTransform.pivot = new Vector2(0.5f, 1f);
            charSummaryText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            charSummaryText.rectTransform.sizeDelta = new Vector2(-24f, 22f);

            // Quick Buff Row
            addGoldBtnLabel = CreateRowBtn(tabPages[1].transform, "AddGoldBtn", "+500 Gold", sprites.GoldButton, CoastalUiPixelArt.InkOutline, 12f, -38f, 180f, 36f, () => ExecuteAddGold(500));
            addLevelBtnLabel = CreateRowBtn(tabPages[1].transform, "AddLevelBtn", "+1 Level", sprites.TealButton, CoastalUiPixelArt.SelectIceWhite, 202f, -38f, 180f, 36f, ExecuteLevelUp);
            fullHealBtnLabel = CreateRowBtn(tabPages[1].transform, "FullHealBtn", "Full Heal", sprites.SilverButton, CoastalUiPixelArt.InkOutline, 392f, -38f, 196f, 36f, ExecuteFullHeal);

            // Item Grant Box
            var grantBox = CoastalUiFactory.CreatePanel("ItemGrantBox", tabPages[1].transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var gbRect);
            gbRect.anchorMin = new Vector2(0f, 1f);
            gbRect.anchorMax = new Vector2(1f, 1f);
            gbRect.pivot = new Vector2(0.5f, 1f);
            gbRect.anchoredPosition = new Vector2(0f, -86f);
            gbRect.sizeDelta = new Vector2(-24f, 118f);

            grantHdrText = CoastalUiFactory.CreateText("GrantHdr", grantBox.transform, font, string.Empty, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            grantHdrText.rectTransform.anchorMin = new Vector2(0f, 1f);
            grantHdrText.rectTransform.anchorMax = new Vector2(1f, 1f);
            grantHdrText.rectTransform.pivot = new Vector2(0.5f, 1f);
            grantHdrText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            grantHdrText.rectTransform.sizeDelta = new Vector2(-20f, 18f);

            CreateRowBtn(grantBox.transform, "PrevItemBtn", "<", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 12f, -32f, 38f, 36f, () => StepSelectedItem(-1));

            var iconObj = CoastalUiFactory.CreatePanel("GrantItemIcon", grantBox.transform, sprites.SolidWhite, Image.Type.Simple, false, out var giRect);
            grantItemIcon = iconObj.GetComponent<Image>();
            grantItemIcon.preserveAspect = true;
            giRect.anchorMin = new Vector2(0f, 1f);
            giRect.anchorMax = new Vector2(0f, 1f);
            giRect.pivot = new Vector2(0f, 1f);
            giRect.anchoredPosition = new Vector2(58f, -34f);
            giRect.sizeDelta = new Vector2(32f, 32f);

            grantItemLabel = CoastalUiFactory.CreateText("GrantItemLabel", grantBox.transform, font, string.Empty, 13, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            grantItemLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            grantItemLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            grantItemLabel.rectTransform.pivot = new Vector2(0f, 1f);
            grantItemLabel.rectTransform.anchoredPosition = new Vector2(98f, -32f);
            grantItemLabel.rectTransform.sizeDelta = new Vector2(-154f, 36f);

            CoastalUiFactory.CreateButton("NextItemBtn", grantBox.transform, sprites.SlateButton, font, ">", 13, CoastalUiPixelArt.SelectIceWhite, () => StepSelectedItem(1), out var niRect, out _);
            niRect.anchorMin = new Vector2(1f, 1f);
            niRect.anchorMax = new Vector2(1f, 1f);
            niRect.pivot = new Vector2(1f, 1f);
            niRect.anchoredPosition = new Vector2(-12f, -32f);
            niRect.sizeDelta = new Vector2(38f, 36f);

            grantQtyLabel = CoastalUiFactory.CreateText("GrantQtyLabel", grantBox.transform, font, string.Empty, 12, CoastalUiPixelArt.Gold, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            grantQtyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            grantQtyLabel.rectTransform.anchorMax = new Vector2(0f, 0f);
            grantQtyLabel.rectTransform.pivot = new Vector2(0f, 0f);
            grantQtyLabel.rectTransform.anchoredPosition = new Vector2(12f, 12f);
            grantQtyLabel.rectTransform.sizeDelta = new Vector2(110f, 32f);

            CreateBottomBtn(grantBox.transform, "Qty1Btn", "x1", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 126f, 12f, 48f, 32f, () => SetGrantQuantity(1));
            CreateBottomBtn(grantBox.transform, "Qty5Btn", "x5", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 180f, 12f, 48f, 32f, () => SetGrantQuantity(5));
            CreateBottomBtn(grantBox.transform, "Qty10Btn", "x10", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 234f, 12f, 54f, 32f, () => SetGrantQuantity(10));

            CoastalUiFactory.CreateButton("GrantItemBtn", grantBox.transform, sprites.TealButton, font, "Grant", 12, CoastalUiPixelArt.SelectIceWhite, HandleGrantSelectedItem, out var gibRect, out grantItemBtnLabel);
            ConfigureButtonLabel(grantItemBtnLabel, 12, 10);
            gibRect.anchorMin = new Vector2(1f, 0f);
            gibRect.anchorMax = new Vector2(1f, 0f);
            gibRect.pivot = new Vector2(1f, 0f);
            gibRect.anchoredPosition = new Vector2(-12f, 12f);
            gibRect.sizeDelta = new Vector2(160f, 32f);

            // Zone Teleport Box
            var tpBox = CoastalUiFactory.CreatePanel("TeleportBox", tabPages[1].transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var tpRect);
            tpRect.anchorMin = new Vector2(0f, 0f);
            tpRect.anchorMax = new Vector2(1f, 0f);
            tpRect.pivot = new Vector2(0.5f, 0f);
            tpRect.anchoredPosition = new Vector2(0f, 12f);
            tpRect.sizeDelta = new Vector2(-24f, 118f);

            teleportHdrText = CoastalUiFactory.CreateText("TeleportHdr", tpBox.transform, font, string.Empty, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            teleportHdrText.rectTransform.anchorMin = new Vector2(0f, 1f);
            teleportHdrText.rectTransform.anchorMax = new Vector2(1f, 1f);
            teleportHdrText.rectTransform.pivot = new Vector2(0.5f, 1f);
            teleportHdrText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            teleportHdrText.rectTransform.sizeDelta = new Vector2(-20f, 18f);

            tpCrossingBtnLabel = CreateRowBtn(tpBox.transform, "TpCrossingBtn", "Coastal Crossing", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 12f, -32f, 354f, 34f, () => ExecuteTeleport(AppSceneNames.CoastalCrossingId));
            tpVillageBtnLabel = CreateRowBtn(tpBox.transform, "TpVillageBtn", "Coastal Village", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 378f, -32f, 354f, 34f, () => ExecuteTeleport(AppSceneNames.CoastalVillageId));
            tpForestBtnLabel = CreateRowBtn(tpBox.transform, "TpForestBtn", "Whispering Forest", sprites.SlateButton, CoastalUiPixelArt.SelectIceWhite, 12f, -74f, 354f, 34f, () => ExecuteTeleport(AppSceneNames.WhisperingForestId));
            tpArenaBtnLabel = CreateRowBtn(tpBox.transform, "TpArenaBtn", "Sunken Reef Arena", sprites.CoralButton, CoastalUiPixelArt.SelectIceWhite, 378f, -74f, 354f, 34f, () => ExecuteTeleport(AppSceneNames.SunkenReefArenaId));

            // Build Tab 2: Audit & Commands
            tabPages[2] = CreateTabPage("AuditCommandsPage", body.transform);

            cmdHintText = CoastalUiFactory.CreateText("CmdHint", tabPages[2].transform, font, string.Empty, 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, false, false);
            cmdHintText.rectTransform.anchorMin = new Vector2(0f, 1f);
            cmdHintText.rectTransform.anchorMax = new Vector2(1f, 1f);
            cmdHintText.rectTransform.pivot = new Vector2(0.5f, 1f);
            cmdHintText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            cmdHintText.rectTransform.sizeDelta = new Vector2(-24f, 28f);

            commandInput = CoastalUiFactory.CreateInputField("AdminCommandInput", tabPages[2].transform, sprites.InputFieldBg, font, string.Empty, string.Empty, 12, 120, out var cmdRect);
            cmdRect.anchorMin = new Vector2(0f, 1f);
            cmdRect.anchorMax = new Vector2(1f, 1f);
            cmdRect.pivot = new Vector2(0f, 1f);
            cmdRect.anchoredPosition = new Vector2(12f, -40f);
            cmdRect.sizeDelta = new Vector2(-224f, 34f);

            CoastalUiFactory.CreateButton("RunCommandBtn", tabPages[2].transform, sprites.TealButton, font, "Run", 12, CoastalUiPixelArt.SelectIceWhite, HandleCommandSubmit, out var runRect, out runCommandBtnLabel);
            ConfigureButtonLabel(runCommandBtnLabel, 12, 10);
            runRect.anchorMin = new Vector2(1f, 1f);
            runRect.anchorMax = new Vector2(1f, 1f);
            runRect.pivot = new Vector2(1f, 1f);
            runRect.anchoredPosition = new Vector2(-114f, -40f);
            runRect.sizeDelta = new Vector2(92f, 34f);

            CoastalUiFactory.CreateButton("RefreshAuditBtn", tabPages[2].transform, sprites.SlateButton, font, "Refresh", 12, CoastalUiPixelArt.SelectIceWhite, HandleRefreshAuditClicked, out var refRect, out refreshAuditBtnLabel);
            ConfigureButtonLabel(refreshAuditBtnLabel, 12, 10);
            refRect.anchorMin = new Vector2(1f, 1f);
            refRect.anchorMax = new Vector2(1f, 1f);
            refRect.pivot = new Vector2(1f, 1f);
            refRect.anchoredPosition = new Vector2(-12f, -40f);
            refRect.sizeDelta = new Vector2(96f, 34f);

            var auditBox = CoastalUiFactory.CreatePanel("AuditLogBox", tabPages[2].transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var audRect);
            audRect.anchorMin = new Vector2(0f, 0f);
            audRect.anchorMax = new Vector2(1f, 1f);
            audRect.offsetMin = new Vector2(12f, 12f);
            audRect.offsetMax = new Vector2(-12f, -84f);

            auditLogHdrText = CoastalUiFactory.CreateText("AuditLogHdr", auditBox.transform, font, string.Empty, 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            auditLogHdrText.rectTransform.anchorMin = new Vector2(0f, 1f);
            auditLogHdrText.rectTransform.anchorMax = new Vector2(1f, 1f);
            auditLogHdrText.rectTransform.pivot = new Vector2(0.5f, 1f);
            auditLogHdrText.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            auditLogHdrText.rectTransform.sizeDelta = new Vector2(-20f, 18f);

            auditLogText = CoastalUiFactory.CreateText("AuditLogText", auditBox.transform, font, string.Empty, 11, CoastalUiPixelArt.SelectIceWhite, TextAnchor.UpperLeft, FontStyle.Normal, false, false, HorizontalWrapMode.Wrap, VerticalWrapMode.Truncate);
            CoastalUiFactory.Stretch(auditLogText.rectTransform, 10f, 8f, 10f, 26f);

            // Footer Status Banner
            statusBannerText = CoastalUiFactory.CreateText("AdminStatusBanner", window.transform, font, string.Empty, 12, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            statusBannerText.rectTransform.anchorMin = new Vector2(0f, 0f);
            statusBannerText.rectTransform.anchorMax = new Vector2(1f, 0f);
            statusBannerText.rectTransform.pivot = new Vector2(0.5f, 0f);
            statusBannerText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            statusBannerText.rectTransform.sizeDelta = new Vector2(-32f, 22f);

            GameLocalization.OnLanguageChanged += HandleLanguageChanged;

            ApplyLocalization();
            SetStatus(GameLocalization.T("Ready.", "Sẵn sàng."), false);
            SelectTab(0);
            RefreshSelectedItemDisplay();
            rootObj.SetActive(false);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            ApplyLocalization();
            RefreshSelectedItemDisplay();
            if (IsOpen)
            {
                Refresh(cachedInventory, cachedVitals, cachedRunner);
            }
        }

        void ApplyLocalization()
        {
            if (titleText != null)
            {
                titleText.text = GameLocalization.T("ADMIN CONSOLE [F10]", "BẢNG QUẢN TRỊ ADMIN [F10]");
            }

            if (langBtnLabel != null)
            {
                langBtnLabel.text = GameLocalization.IsVietnamese ? "VI / EN" : "EN / VI";
            }

            if (tabLabels[0] != null) tabLabels[0].text = GameLocalization.T("WORLD & PLAYERS", "THẾ GIỚI & NGƯỜI CHƠI");
            if (tabLabels[1] != null) tabLabels[1].text = GameLocalization.T("ECONOMY & CHARACTER", "KINH TẾ & NHÂN VẬT");
            if (tabLabels[2] != null) tabLabels[2].text = GameLocalization.T("AUDIT & COMMANDS", "NHẬT KÝ & LỆNH");

            // Tab 0
            if (peerEmptyText != null)
            {
                peerEmptyText.text = GameLocalization.T("Solo mode active (no remote peers).", "Đang ở chế độ Chơi Đơn (chưa có người chơi khác).");
            }
            if (worldActHdrText != null) worldActHdrText.text = GameLocalization.T("WORLD CONTROLS", "ĐIỀU KHIỂN THẾ GIỚI");
            if (resetNodesBtnLabel != null) resetNodesBtnLabel.text = GameLocalization.T("RESET FOREST NODES", "RESET TÀI NGUYÊN RỪNG");
            if (respawnEnemiesBtnLabel != null) respawnEnemiesBtnLabel.text = GameLocalization.T("RESPAWN ENEMIES & BOSS", "HỒI SINH QUÁI & BOSS");
            if (clearGrantsBtnLabel != null) clearGrantsBtnLabel.text = GameLocalization.T("CLEAR ENCOUNTER GRANTS", "XÓA SỔ THƯỞNG BOSS");
            if (refreshPeersBtnLabel != null) refreshPeersBtnLabel.text = GameLocalization.T("REFRESH PEER LIST", "LÀM MỚI DANH SÁCH");
            if (timeOfDayHdrText != null) timeOfDayHdrText.text = GameLocalization.T("TIME OF DAY", "THỜI GIAN NGÀY / ĐÊM");
            if (timeDawnBtnLabel != null) timeDawnBtnLabel.text = GameLocalization.T("Dawn 06:00", "Bình minh 06:00");
            if (timeNoonBtnLabel != null) timeNoonBtnLabel.text = GameLocalization.T("Noon 12:00", "Trưa 12:00");
            if (timeSunsetBtnLabel != null) timeSunsetBtnLabel.text = GameLocalization.T("Sunset 18:00", "Hoàng hôn 18:00");
            if (timeNightBtnLabel != null) timeNightBtnLabel.text = GameLocalization.T("Night 22:30", "Đêm 22:30");
            if (weatherHdrText != null) weatherHdrText.text = GameLocalization.T("WEATHER", "THỜI TIẾT");
            if (weatherClearBtnLabel != null) weatherClearBtnLabel.text = GameLocalization.T("Clear", "Quang đãng");
            if (weatherRainBtnLabel != null) weatherRainBtnLabel.text = GameLocalization.T("Rain", "Mưa rào");
            if (weatherFogBtnLabel != null) weatherFogBtnLabel.text = GameLocalization.T("Fog", "Sương mù");
            if (weatherStormBtnLabel != null) weatherStormBtnLabel.text = GameLocalization.T("Storm", "Bão Aether");
            if (broadcastInput != null && broadcastInput.placeholder is Text bcPlaceholder)
            {
                bcPlaceholder.text = GameLocalization.T("Type system broadcast message...", "Nhập tin nhắn thông báo toàn phòng...");
            }
            if (broadcastSendBtnLabel != null) broadcastSendBtnLabel.text = GameLocalization.T("Broadcast", "Gửi");

            // Tab 1
            if (addGoldBtnLabel != null) addGoldBtnLabel.text = GameLocalization.T("+500 GOLD", "+500 VÀNG");
            if (addLevelBtnLabel != null) addLevelBtnLabel.text = GameLocalization.T("+1 LEVEL", "+1 CẤP");
            if (fullHealBtnLabel != null) fullHealBtnLabel.text = GameLocalization.T("FULL HEAL & MANA", "HỒI ĐẦY HP/MP");
            int itemCount = DefaultItemData.Entries != null ? DefaultItemData.Entries.Length : 30;
            if (grantHdrText != null) grantHdrText.text = GameLocalization.TF("GRANT ITEM (ALL {0} ITEMS)", "CẤP VẬT PHẨM ({0} LOẠI)", itemCount);
            if (grantItemBtnLabel != null) grantItemBtnLabel.text = GameLocalization.T("GRANT", "CẤP");
            if (teleportHdrText != null) teleportHdrText.text = GameLocalization.T("ZONE TELEPORT", "DỊCH CHUYỂN KHU VỰC");
            if (tpCrossingBtnLabel != null) tpCrossingBtnLabel.text = GameLocalization.GetZoneName(AppSceneNames.CoastalCrossingId, "Coastal Crossing");
            if (tpVillageBtnLabel != null) tpVillageBtnLabel.text = GameLocalization.GetZoneName(AppSceneNames.CoastalVillageId, "Coastal Village");
            if (tpForestBtnLabel != null) tpForestBtnLabel.text = GameLocalization.GetZoneName(AppSceneNames.WhisperingForestId, "Whispering Forest");
            if (tpArenaBtnLabel != null) tpArenaBtnLabel.text = GameLocalization.GetZoneName(AppSceneNames.SunkenReefArenaId, "Sunken Reef Arena");

            // Tab 2
            if (cmdHintText != null)
            {
                cmdHintText.text = GameLocalization.T(
                    "Commands: /give <itemId> <qty> | /gold <amt> | /tp <zoneId> | /time <0..24|dawn|noon|sunset|night> | /weather <clear|rain|fog|storm> | /broadcast <msg> | /kick <id> | /mute <id> | /resetnodes | /respawnboss",
                    "Lệnh: /give <mã> <SL> | /gold <vàng> | /tp <khu> | /time <0..24|dawn|noon|sunset|night> | /weather <clear|rain|fog|storm> | /broadcast <tin> | /kick <id> | /mute <id> | /resetnodes | /respawnboss");
            }
            if (commandInput != null && commandInput.placeholder is Text cmdPlaceholder)
            {
                cmdPlaceholder.text = GameLocalization.T("Type /command and press Enter...", "Nhập /lệnh và nhấn Enter...");
            }
            if (runCommandBtnLabel != null) runCommandBtnLabel.text = GameLocalization.T("RUN", "CHẠY");
            if (refreshAuditBtnLabel != null) refreshAuditBtnLabel.text = GameLocalization.T("REFRESH", "LÀM MỚI");
            if (auditLogHdrText != null) auditLogHdrText.text = GameLocalization.T("AUDIT LOG (RECENT ACTIONS)", "NHẬT KÝ QUẢN TRỊ (HOẠT ĐỘNG GẦN ĐÂY)");
        }

        public void SetOpen(bool open, PlayerInventory inventory, PlayerVitals vitals, CoastalSessionRunner runner)
        {
            cachedInventory = inventory;
            cachedVitals = vitals;
            cachedRunner = runner;

            if (open && (AppSessionRoot.Instance == null || !AppSessionRoot.Instance.IsCurrentUserAdmin))
            {
                open = false;
            }

            if (rootObj != null && rootObj.activeSelf != open)
            {
                rootObj.SetActive(open);
            }

            if (open)
            {
                if (rootObj != null)
                {
                    rootObj.transform.SetAsLastSibling();
                }
                ApplyLocalization();
                RefreshSelectedItemDisplay();
                Refresh(inventory, vitals, runner);
            }
        }

        public void Refresh(PlayerInventory inventory, PlayerVitals vitals, CoastalSessionRunner runner)
        {
            cachedInventory = inventory;
            cachedVitals = vitals;
            cachedRunner = runner;

            if (!IsOpen) return;

            RefreshWorldAndPeers();
            RefreshCharacterSummary();
            RefreshAuditLog();
        }

        public void SubmitCommandIfFocused()
        {
            if (!IsOpen) return;
            if (commandInput != null && commandInput.isFocused)
            {
                HandleCommandSubmit();
            }
            else if (broadcastInput != null && broadcastInput.isFocused)
            {
                HandleBroadcastSubmit();
            }
        }

        void SelectTab(int index)
        {
            activeTabIndex = Mathf.Clamp(index, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                bool active = i == activeTabIndex;
                if (tabImages[i] != null) tabImages[i].sprite = active ? sprites.TabActiveButton : sprites.TabInactiveButton;
                if (tabLabels[i] != null) tabLabels[i].color = active ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.MutedText;
                if (tabPages[i] != null) tabPages[i].SetActive(active);
            }

            if (IsOpen)
            {
                Refresh(cachedInventory, cachedVitals, cachedRunner);
            }
        }

        void RefreshWorldAndPeers()
        {
            bool inRoom = cachedRunner != null && cachedRunner.IsInSharedRoom && cachedRunner.Runner != null;
            if (roomMetaText != null)
            {
                if (inRoom)
                {
                    string role = cachedRunner.IsMasterClient
                        ? GameLocalization.T("Master Client", "Chủ Phòng")
                        : GameLocalization.T("Peer", "Thành Viên");
                    roomMetaText.text = GameLocalization.TF(
                        "Shared Room: {0}  |  Peers: {1}/{2}  |  {3}",
                        "Phòng Chung: {0}  |  Người chơi: {1}/{2}  |  {3}",
                        cachedRunner.ActiveRoomName,
                        cachedRunner.PeerCount,
                        cachedRunner.MaxPlayers,
                        role);
                }
                else
                {
                    roomMetaText.text = GameLocalization.T(
                        "Mode: Local Solo (commands apply locally)",
                        "Chế độ: Chơi Đơn (lệnh áp dụng cục bộ)");
                }
            }

            int rowCount = 0;
            CoastalWorldRecord worldRecord = CoastalWorldRecord.Active;

            if (inRoom)
            {
                PlayerRef local = cachedRunner.LocalPlayer;
                PlayerRef master = cachedRunner.MasterClient;
                foreach (PlayerRef peer in cachedRunner.Runner.ActivePlayers)
                {
                    PeerRowView row = GetOrCreatePeerRow(rowCount++);
                    row.PeerPlayerId = peer.PlayerId;
                    row.PeerName = cachedRunner.GetPeerDisplayName(peer);
                    bool isLocal = peer == local;
                    bool isMaster = peer == master;
                    bool isMuted = worldRecord != null && worldRecord.IsPlayerMuted(peer.PlayerId);

                    string tags = (isMaster ? GameLocalization.T(" [Master]", " [Chủ]") : string.Empty)
                        + (isLocal ? GameLocalization.T(" [You]", " [Bạn]") : string.Empty)
                        + (isMuted ? GameLocalization.T(" [MUTED]", " [BỊ CẤM]") : string.Empty);
                    row.InfoText.text = $"#{peer.PlayerId} {row.PeerName}{tags}";
                    row.MuteLabel.text = isMuted
                        ? GameLocalization.T("Unmute", "Bỏ cấm")
                        : GameLocalization.T("Mute", "Cấm chat");
                    row.KickLabel.text = GameLocalization.T("Kick", "Đuổi");
                    row.MuteBtn.interactable = !isLocal;
                    row.KickBtn.interactable = !isLocal;
                }
            }

            for (int i = rowCount; i < peerRowPool.Count; i++)
            {
                peerRowPool[i].Root.SetActive(false);
            }

            if (peerEmptyText != null)
            {
                peerEmptyText.gameObject.SetActive(rowCount == 0);
            }
        }

        PeerRowView GetOrCreatePeerRow(int index)
        {
            while (peerRowPool.Count <= index)
            {
                peerRowPool.Add(new PeerRowView(peerListContent, sprites, font, HandlePeerMuteToggle, HandlePeerKick));
            }
            peerRowPool[index].Root.SetActive(true);
            return peerRowPool[index];
        }

        void RefreshCharacterSummary()
        {
            if (charSummaryText == null) return;
            string charName = AppSessionRoot.Instance != null && AppSessionRoot.Instance.ActiveCharacter != null
                ? AppSessionRoot.Instance.ActiveCharacter.DisplayName
                : CoastalPlayerProfile.LocalDisplayName;
            int level = cachedVitals != null ? cachedVitals.Model.Level : 1;
            int hp = cachedVitals != null ? cachedVitals.Model.CurrentHp : 0;
            int maxHp = cachedVitals != null ? cachedVitals.Model.MaxHp : 0;
            int mp = cachedVitals != null ? cachedVitals.Model.CurrentMana : 0;
            int maxMp = cachedVitals != null ? cachedVitals.Model.MaxMana : 0;
            int gold = cachedInventory != null ? cachedInventory.Model.Gold : 0;

            charSummaryText.text = GameLocalization.TF(
                "{0}  |  Lv.{1}  |  HP {2}/{3}  |  MP {4}/{5}  |  {6} G",
                "{0}  |  Cấp {1}  |  Máu {2}/{3}  |  MP {4}/{5}  |  {6} Vàng",
                charName, level, hp, maxHp, mp, maxMp, gold);
        }

        void RefreshSelectedItemDisplay()
        {
            if (DefaultItemData.Entries == null || DefaultItemData.Entries.Length == 0) return;
            selectedItemIndex = ((selectedItemIndex % DefaultItemData.Entries.Length) + DefaultItemData.Entries.Length) % DefaultItemData.Entries.Length;
            ItemSpec spec = DefaultItemData.Entries[selectedItemIndex].Spec;
            if (grantItemIcon != null)
            {
                grantItemIcon.sprite = sprites.GetItemIcon(spec.Id);
                grantItemIcon.enabled = grantItemIcon.sprite != null;
            }
            if (grantItemLabel != null)
            {
                string itemName = GameLocalization.GetItemName(spec.Id, spec.DisplayName);
                grantItemLabel.text = $"{itemName}  ({spec.Id})  [{selectedItemIndex + 1}/{DefaultItemData.Entries.Length}]";
            }
            if (grantQtyLabel != null)
            {
                grantQtyLabel.text = GameLocalization.TF("Quantity: x{0}", "Số lượng: x{0}", grantQuantity);
            }
        }

        void RefreshAuditLog()
        {
            if (auditLogText == null) return;
            var admin = AppSessionRoot.Instance != null ? AppSessionRoot.Instance.Admin : null;
            if (admin == null)
            {
                auditLogText.text = GameLocalization.T("Admin service unavailable.", "Dịch vụ quản trị chưa sẵn sàng.");
                return;
            }

            var entries = admin.GetAuditLog(14);
            if (entries == null || entries.Count == 0)
            {
                auditLogText.text = GameLocalization.T("No audit entries recorded yet.", "Chưa có bản ghi nhật ký nào.");
                return;
            }

            sb.Length = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                AdminAuditEntry e = entries[i];
                string ts = !string.IsNullOrEmpty(e.TimestampUtc) && e.TimestampUtc.Length >= 19
                    ? e.TimestampUtc.Substring(11, 8)
                    : e.TimestampUtc;
                sb.Append('[').Append(ts).Append("] ")
                  .Append(e.ActorUsername).Append(" (").Append(e.Surface).Append(") ")
                  .Append(e.Action).Append(" -> ").Append(e.TargetId);
                if (!string.IsNullOrEmpty(e.Details))
                {
                    sb.Append(" : ").Append(e.Details);
                }
                if (i > 0) sb.Append('\n');
            }
            auditLogText.text = sb.ToString();
        }

        void HandleRefreshAuditClicked()
        {
            RefreshAuditLog();
            SetStatus(GameLocalization.T("Audit log refreshed.", "Đã làm mới nhật ký quản trị."), false);
        }

        void StepSelectedItem(int delta)
        {
            selectedItemIndex += delta;
            RefreshSelectedItemDisplay();
        }

        void SetGrantQuantity(int qty)
        {
            grantQuantity = Mathf.Max(1, qty);
            RefreshSelectedItemDisplay();
        }

        void HandleGrantSelectedItem()
        {
            if (DefaultItemData.Entries == null || DefaultItemData.Entries.Length == 0) return;
            ItemSpec spec = DefaultItemData.Entries[selectedItemIndex].Spec;
            ExecuteGiveItem(spec.Id, grantQuantity);
        }

        void HandlePeerMuteToggle(PeerRowView row)
        {
            if (row == null) return;
            bool muted = CoastalWorldRecord.Active != null && CoastalWorldRecord.Active.IsPlayerMuted(row.PeerPlayerId);
            AdminWorldCommandKind kind = muted ? AdminWorldCommandKind.UnmutePlayer : AdminWorldCommandKind.MutePlayer;
            DispatchWorldCommand(kind, row.PeerPlayerId, row.PeerName);
            RecordAudit(muted ? "UnmutePlayer" : "MutePlayer", row.PeerPlayerId.ToString(), row.PeerName);
            SetStatus(muted
                ? GameLocalization.TF("Unmuted peer #{0} ({1}).", "Đã bỏ cấm chat người chơi #{0} ({1}).", row.PeerPlayerId, row.PeerName)
                : GameLocalization.TF("Muted peer #{0} ({1}).", "Đã cấm chat người chơi #{0} ({1}).", row.PeerPlayerId, row.PeerName),
                false);
            RefreshWorldAndPeers();
        }

        void HandlePeerKick(PeerRowView row)
        {
            if (row == null) return;
            DispatchWorldCommand(AdminWorldCommandKind.KickPlayer, row.PeerPlayerId, row.PeerName);
            RecordAudit("KickPlayer", row.PeerPlayerId.ToString(), row.PeerName);
            SetStatus(GameLocalization.TF("Kick command sent for peer #{0} ({1}).", "Đã gửi lệnh đuổi người chơi #{0} ({1}).", row.PeerPlayerId, row.PeerName), false);
            RefreshWorldAndPeers();
        }

        void HandleResetForestNodes()
        {
            DispatchWorldCommand(AdminWorldCommandKind.ResetForestNodes, 0, string.Empty);
            RecordAudit("ResetForestNodes", "world", "Reset all forest resource nodes");
            SetStatus(GameLocalization.T("Forest resource nodes reset to intact.", "Đã đặt lại toàn bộ tài nguyên rừng."), false);
        }

        void HandleRespawnEnemies()
        {
            DispatchWorldCommand(AdminWorldCommandKind.RespawnEnemies, 0, string.Empty);
            RecordAudit("RespawnEnemies", "world", "Respawned enemies and boss");
            SetStatus(GameLocalization.T("Respawned all enemies & boss.", "Đã hồi sinh toàn bộ quái & Boss."), false);
        }

        void HandleClearEncounterGrants()
        {
            DispatchWorldCommand(AdminWorldCommandKind.ClearEncounterGrants, 0, string.Empty);
            RecordAudit("ClearEncounterGrants", "world", "Cleared idempotent encounter grants");
            SetStatus(GameLocalization.T("Cleared encounter reward grants.", "Đã xóa sổ thưởng Boss."), false);
        }

        void HandleBroadcastSubmit()
        {
            string msg = broadcastInput != null ? broadcastInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(msg))
            {
                SetStatus(GameLocalization.T("Enter a broadcast message first.", "Vui lòng nhập nội dung thông báo trước."), true);
                return;
            }

            DispatchWorldCommand(AdminWorldCommandKind.BroadcastSystem, 0, msg);
            RecordAudit("BroadcastSystem", "room", msg);
            if (broadcastInput != null) broadcastInput.text = string.Empty;
            SetStatus(GameLocalization.TF("Broadcast sent: {0}", "Đã gửi thông báo: {0}", msg), false);
        }

        void HandleCommandSubmit()
        {
            string raw = commandInput != null ? commandInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(raw)) return;
            if (commandInput != null) commandInput.text = string.Empty;

            ExecuteSlashCommand(raw);
            RefreshAuditLog();
        }

        void ExecuteSlashCommand(string raw)
        {
            string[] parts = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;

            string cmd = parts[0].ToLowerInvariant();
            switch (cmd)
            {
                case "/give":
                    if (parts.Length < 2)
                    {
                        SetStatus(GameLocalization.T("Usage: /give <itemId> [qty]", "Cú pháp: /give <mãVậtPhẩm> [sốLượng]"), true);
                        return;
                    }
                    int qty = parts.Length >= 3 && int.TryParse(parts[2], out int parsedQty) ? Mathf.Max(1, parsedQty) : 1;
                    ExecuteGiveItem(parts[1].Trim().ToLowerInvariant(), qty);
                    break;

                case "/gold":
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int goldAmt))
                    {
                        SetStatus(GameLocalization.T("Usage: /gold <amount>", "Cú pháp: /gold <sốVàng>"), true);
                        return;
                    }
                    ExecuteAddGold(goldAmt);
                    break;

                case "/tp":
                    if (parts.Length < 2)
                    {
                        SetStatus(GameLocalization.T("Usage: /tp <zoneId>", "Cú pháp: /tp <mãKhuVực>"), true);
                        return;
                    }
                    ExecuteTeleport(parts[1]);
                    break;

                case "/broadcast":
                    if (parts.Length < 2)
                    {
                        SetStatus(GameLocalization.T("Usage: /broadcast <message>", "Cú pháp: /broadcast <nộiDung>"), true);
                        return;
                    }
                    string bMsg = raw.Substring(parts[0].Length).Trim();
                    DispatchWorldCommand(AdminWorldCommandKind.BroadcastSystem, 0, bMsg);
                    RecordAudit("BroadcastSystem", "room", bMsg);
                    SetStatus(GameLocalization.TF("Broadcast sent: {0}", "Đã gửi thông báo: {0}", bMsg), false);
                    break;

                case "/kick":
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int kickId))
                    {
                        SetStatus(GameLocalization.T("Usage: /kick <peerId>", "Cú pháp: /kick <mãNgườiChơi>"), true);
                        return;
                    }
                    DispatchWorldCommand(AdminWorldCommandKind.KickPlayer, kickId, string.Empty);
                    RecordAudit("KickPlayer", kickId.ToString(), "Slash command");
                    SetStatus(GameLocalization.TF("Kick command sent for peer #{0}.", "Đã gửi lệnh đuổi người chơi #{0}.", kickId), false);
                    break;

                case "/mute":
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int muteId))
                    {
                        SetStatus(GameLocalization.T("Usage: /mute <peerId>", "Cú pháp: /mute <mãNgườiChơi>"), true);
                        return;
                    }
                    DispatchWorldCommand(AdminWorldCommandKind.MutePlayer, muteId, string.Empty);
                    RecordAudit("MutePlayer", muteId.ToString(), "Slash command");
                    SetStatus(GameLocalization.TF("Muted peer #{0}.", "Đã cấm chat người chơi #{0}.", muteId), false);
                    break;

                case "/unmute":
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int unmuteId))
                    {
                        SetStatus(GameLocalization.T("Usage: /unmute <peerId>", "Cú pháp: /unmute <mãNgườiChơi>"), true);
                        return;
                    }
                    DispatchWorldCommand(AdminWorldCommandKind.UnmutePlayer, unmuteId, string.Empty);
                    RecordAudit("UnmutePlayer", unmuteId.ToString(), "Slash command");
                    SetStatus(GameLocalization.TF("Unmuted peer #{0}.", "Đã bỏ cấm chat người chơi #{0}.", unmuteId), false);
                    break;

                case "/resetnodes":
                    HandleResetForestNodes();
                    break;

                case "/respawnboss":
                case "/respawnenemies":
                    HandleRespawnEnemies();
                    break;

                case "/time":
                    if (parts.Length < 2 || !TryParseTimeArg(parts[1], out float parsedHours))
                    {
                        SetStatus(GameLocalization.T(
                            "Usage: /time <0..24|dawn|noon|sunset|night>",
                            "Cú pháp: /time <0..24|dawn|noon|sunset|night>"), true);
                        return;
                    }
                    ExecuteSetTimeOfDay(parsedHours);
                    break;

                case "/weather":
                    if (parts.Length < 2 || !TryParseWeatherArg(parts[1], out WeatherKind parsedWeather))
                    {
                        SetStatus(GameLocalization.T(
                            "Usage: /weather <clear|rain|fog|storm>",
                            "Cú pháp: /weather <clear|rain|fog|storm>"), true);
                        return;
                    }
                    ExecuteSetWeather(parsedWeather);
                    break;

                default:
                    SetStatus(GameLocalization.TF("Unknown command '{0}'.", "Lệnh không hợp lệ '{0}'.", cmd), true);
                    break;
            }
        }

        void ExecuteGiveItem(string itemId, int qty)
        {
            if (cachedInventory == null)
            {
                SetStatus(GameLocalization.T("PlayerInventory unavailable.", "Không tìm thấy túi đồ nhân vật."), true);
                return;
            }

            cachedInventory.EnsureInitialized();
            int maxStack = 99;
            string englishFallback = itemId;
            if (cachedInventory.Catalog != null && cachedInventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                maxStack = spec.MaxStack;
                englishFallback = spec.DisplayName;
            }
            string displayName = GameLocalization.GetItemName(itemId, englishFallback);

            if (cachedInventory.Model.TryAddItem(itemId, qty, maxStack))
            {
                RecordAudit("GrantItem", itemId, $"qty={qty}");
                SetStatus(GameLocalization.TF("Granted {0}x {1}.", "Đã cấp {0}x {1}.", qty, displayName), false);
                RefreshCharacterSummary();
            }
            else
            {
                SetStatus(GameLocalization.TF("Failed to grant {0} (inventory full or invalid).", "Không thể cấp {0} (túi đầy hoặc mã không hợp lệ).", itemId), true);
            }
        }

        void ExecuteAddGold(int amount)
        {
            if (cachedInventory == null)
            {
                SetStatus(GameLocalization.T("PlayerInventory unavailable.", "Không tìm thấy túi đồ nhân vật."), true);
                return;
            }

            cachedInventory.EnsureInitialized();
            if (amount >= 0)
            {
                cachedInventory.Model.AddGold(amount);
            }
            else
            {
                cachedInventory.Model.TrySpendGold(-amount);
            }

            RecordAudit("AdjustGold", "self", $"delta={amount}, total={cachedInventory.Model.Gold}");
            string signed = (amount >= 0 ? "+" : "") + amount;
            SetStatus(GameLocalization.TF(
                "Gold updated ({0} G -> {1} G).",
                "Đã cập nhật vàng ({0} Vàng -> {1} Vàng).",
                signed, cachedInventory.Model.Gold), false);
            RefreshCharacterSummary();
        }

        void ExecuteLevelUp()
        {
            if (cachedVitals == null)
            {
                SetStatus(GameLocalization.T("PlayerVitals unavailable.", "Không tìm thấy chỉ số nhân vật."), true);
                return;
            }

            cachedVitals.EnsureInitialized();
            int needed = Mathf.Max(1, cachedVitals.Model.XpToNextLevel - cachedVitals.Model.CurrentXp);
            cachedVitals.Model.AddExperience(needed);
            RecordAudit("LevelUp", "self", $"newLevel={cachedVitals.Model.Level}");
            SetStatus(GameLocalization.TF("Leveled up to Lv.{0}!", "Đã tăng lên Cấp {0}!", cachedVitals.Model.Level), false);
            RefreshCharacterSummary();
        }

        void ExecuteFullHeal()
        {
            if (cachedVitals == null)
            {
                SetStatus(GameLocalization.T("PlayerVitals unavailable.", "Không tìm thấy chỉ số nhân vật."), true);
                return;
            }

            cachedVitals.EnsureInitialized();
            if (cachedVitals.Model.IsDowned)
            {
                cachedVitals.Model.Revive(1f);
            }
            cachedVitals.Model.Heal(cachedVitals.Model.MaxHp);
            cachedVitals.Model.RestoreMana(cachedVitals.Model.MaxMana);
            RecordAudit("FullHeal", "self", $"HP={cachedVitals.Model.CurrentHp}, MP={cachedVitals.Model.CurrentMana}");
            SetStatus(GameLocalization.T("Restored full HP & Mana.", "Đã hồi đầy Máu và Mana."), false);
            RefreshCharacterSummary();
        }

        void ExecuteTeleport(string rawZone)
        {
            string zoneId = ResolveZoneAlias(rawZone);
            var transitions = AppSessionRoot.Instance != null ? AppSessionRoot.Instance.Transitions : null;
            if (transitions == null)
            {
                SetStatus(GameLocalization.T("SceneTransitionManager unavailable.", "Không tìm thấy bộ chuyển cảnh."), true);
                return;
            }

            RecordAudit("Teleport", zoneId, "Admin zone teleport");
            onClose?.Invoke();
            transitions.TravelToZone(zoneId, "default");
        }

        void ExecuteSetTimeOfDay(float hours)
        {
            DayNightCycleController cycle = DayNightCycleController.EnsureInstance();
            cycle.SetTimeOfDay(hours);

            CoastalWorldRecord record = CoastalWorldRecord.Active;
            if (record != null && record.Object != null && record.Object.IsValid && record.Object.HasStateAuthority)
            {
                record.SetAuthoritativeTimeOfDay(cycle.TimeOfDayHours);
            }

            string clock = DayNightCycleController.FormatClock(cycle.TimeOfDayHours);
            string phaseName = GetLocalizedPhaseName(cycle.CurrentPhase);
            RecordAudit("SetTimeOfDay", "world", $"hours={cycle.TimeOfDayHours:0.##} ({clock})");
            SetStatus(GameLocalization.TF(
                "World time set to {0} ({1}).",
                "Đã đặt thời gian thế giới thành {0} ({1}).",
                clock, phaseName), false);
        }

        static bool TryParseTimeArg(string arg, out float hours)
        {
            hours = 12f;
            if (string.IsNullOrWhiteSpace(arg)) return false;

            string clean = arg.Trim().ToLowerInvariant();
            switch (clean)
            {
                case "dawn":
                case "binhminh":
                    hours = 6f;
                    return true;
                case "noon":
                case "day":
                case "trua":
                    hours = 12f;
                    return true;
                case "sunset":
                case "dusk":
                case "hoanghon":
                    hours = 18f;
                    return true;
                case "night":
                case "midnight":
                case "dem":
                    hours = 22.5f;
                    return true;
            }

            if (float.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && !float.IsNaN(parsed)
                && !float.IsInfinity(parsed))
            {
                hours = parsed;
                return true;
            }

            return false;
        }

        static string GetLocalizedPhaseName(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Dawn: return GameLocalization.T("Dawn", "Bình Minh");
                case DayPhase.Sunset: return GameLocalization.T("Sunset", "Hoàng Hôn");
                case DayPhase.Night: return GameLocalization.T("Night", "Đêm");
                default: return GameLocalization.T("Day", "Ban Ngày");
            }
        }

        void ExecuteSetWeather(WeatherKind kind)
        {
            WeatherController weather = WeatherController.EnsureInstance();
            weather.SetWeather(kind);

            bool inShared = cachedRunner != null && cachedRunner.IsInSharedRoom;
            if (inShared)
            {
                DispatchWorldCommand(AdminWorldCommandKind.SetWeather, (int)kind, kind.ToString().ToLowerInvariant());
            }

            string weatherName = GetLocalizedWeatherName(kind);
            RecordAudit("SetWeather", "world", kind.ToString());
            SetStatus(GameLocalization.TF(
                "World weather set to {0}.",
                "Đã đặt thời tiết thế giới thành {0}.",
                weatherName), false);
        }

        static bool TryParseWeatherArg(string arg, out WeatherKind kind)
        {
            kind = WeatherKind.Clear;
            if (string.IsNullOrWhiteSpace(arg)) return false;

            string clean = arg.Trim().ToLowerInvariant();
            switch (clean)
            {
                case "clear":
                case "0":
                case "quang":
                    kind = WeatherKind.Clear;
                    return true;
                case "rain":
                case "1":
                case "mua":
                    kind = WeatherKind.Rain;
                    return true;
                case "fog":
                case "coastalfog":
                case "2":
                case "suong":
                    kind = WeatherKind.CoastalFog;
                    return true;
                case "storm":
                case "aetherstorm":
                case "3":
                case "bao":
                    kind = WeatherKind.AetherStorm;
                    return true;
                default:
                    return false;
            }
        }

        static string GetLocalizedWeatherName(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Rain: return GameLocalization.T("Rain", "Mưa");
                case WeatherKind.CoastalFog: return GameLocalization.T("Coastal Fog", "Sương Mù Biển");
                case WeatherKind.AetherStorm: return GameLocalization.T("Aether Storm", "Bão Aether");
                default: return GameLocalization.T("Clear", "Quang Đãng");
            }
        }

        static string ResolveZoneAlias(string raw)
        {
            string clean = (raw ?? string.Empty).Trim().ToLowerInvariant();
            if (clean.Contains("village") || clean == "11" || clean == "11_coastalvillage") return AppSceneNames.CoastalVillageId;
            if (clean.Contains("forest") || clean == "12" || clean == "12_whisperingforest") return AppSceneNames.WhisperingForestId;
            if (clean.Contains("reef") || clean.Contains("arena") || clean.Contains("boss") || clean == "13" || clean == "13_sunkenreefarena") return AppSceneNames.SunkenReefArenaId;
            return AppSceneNames.CoastalCrossingId;
        }

        void DispatchWorldCommand(AdminWorldCommandKind kind, int targetPlayerId, string argText)
        {
            bool inShared = cachedRunner != null && cachedRunner.IsInSharedRoom;
            if (inShared)
            {
                CoastalWorldRecord record = CoastalWorldRecord.Active;
                if (record != null && record.HasStateAuthority)
                {
                    record.ExecuteAdminCommand(kind, targetPlayerId, argText);
                    return;
                }

                if (cachedRunner.LocalTraveler != null)
                {
                    cachedRunner.LocalTraveler.SubmitAdminCommand(kind, targetPlayerId, argText);
                    return;
                }
            }

            // Solo fallback
            if (kind == AdminWorldCommandKind.ResetForestNodes)
            {
                WorldNodeStateRegistry.ResetAll();
            }
            else if (kind == AdminWorldCommandKind.RespawnEnemies)
            {
                for (int i = 0; i < CombatEnemyController.ActiveEnemies.Count; i++)
                {
                    CombatEnemyController enemy = CombatEnemyController.ActiveEnemies[i];
                    if (enemy != null)
                    {
                        enemy.ForceRespawnNow();
                    }
                }
            }
        }

        void RecordAudit(string action, string targetId, string details)
        {
            var session = AppSessionRoot.Instance;
            if (session == null || session.Admin == null) return;
            string actor = session.CurrentAccount != null ? session.CurrentAccount.Username : "admin";
            session.Admin.RecordAudit(actor, "InGameConsole", action, targetId, details);
        }

        void SetStatus(string msg, bool isError)
        {
            if (statusBannerText == null) return;
            statusBannerText.text = msg ?? string.Empty;
            statusBannerText.color = isError ? CoastalUiPixelArt.CoralLight : CoastalUiPixelArt.MintFoam;
        }

        static GameObject CreateTabPage(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(rect, 0f, 0f, 0f, 0f);
            return go;
        }

        static void ConfigureButtonLabel(Text lbl, int maxFontSize, int minFontSize = 10)
        {
            if (lbl == null) return;
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = new Vector2(6f, 2f);
            lbl.rectTransform.offsetMax = new Vector2(-6f, -2f);
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            lbl.verticalOverflow = VerticalWrapMode.Overflow;
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = Mathf.Min(minFontSize, maxFontSize);
            lbl.resizeTextMaxSize = maxFontSize;
        }

        Text CreateActionBtn(Transform parent, string name, string label, Sprite sprite, Color textColor, float yOffset, Action onClick, float height = 36f)
        {
            string safeLabel = string.IsNullOrEmpty(label) ? " " : label;
            CoastalUiFactory.CreateButton(name, parent, sprite, font, safeLabel, 11, textColor, onClick, out var r, out var lbl);
            ConfigureButtonLabel(lbl, 11, 9);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, yOffset);
            r.sizeDelta = new Vector2(-20f, height);
            return lbl;
        }

        Text CreateHalfActionBtn(Transform parent, string name, string label, Sprite sprite, Color textColor, bool isLeft, float yOffset, Action onClick, float height = 28f)
        {
            string safeLabel = string.IsNullOrEmpty(label) ? " " : label;
            CoastalUiFactory.CreateButton(name, parent, sprite, font, safeLabel, 10, textColor, onClick, out var r, out var lbl);
            ConfigureButtonLabel(lbl, 10, 9);
            r.anchorMin = new Vector2(isLeft ? 0f : 0.5f, 1f);
            r.anchorMax = new Vector2(isLeft ? 0.5f : 1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(isLeft ? 3f : -3f, yOffset);
            r.sizeDelta = new Vector2(-14f, height);
            return lbl;
        }

        Text CreateRowBtn(Transform parent, string name, string label, Sprite sprite, Color textColor, float x, float y, float w, float h, Action onClick)
        {
            string safeLabel = string.IsNullOrEmpty(label) ? " " : label;
            CoastalUiFactory.CreateButton(name, parent, sprite, font, safeLabel, 12, textColor, onClick, out var r, out var lbl);
            ConfigureButtonLabel(lbl, 12, 10);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return lbl;
        }

        Text CreateBottomBtn(Transform parent, string name, string label, Sprite sprite, Color textColor, float x, float y, float w, float h, Action onClick)
        {
            string safeLabel = string.IsNullOrEmpty(label) ? " " : label;
            CoastalUiFactory.CreateButton(name, parent, sprite, font, safeLabel, 12, textColor, onClick, out var r, out var lbl);
            ConfigureButtonLabel(lbl, 12, 10);
            r.anchorMin = new Vector2(0f, 0f);
            r.anchorMax = new Vector2(0f, 0f);
            r.pivot = new Vector2(0f, 0f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return lbl;
        }
    }
}
