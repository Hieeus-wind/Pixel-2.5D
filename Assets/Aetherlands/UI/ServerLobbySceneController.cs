using System.Collections.Generic;
using Aetherlands.AppFlow;
using Aetherlands.Character;
using Aetherlands.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Controller for 03_ServerLobby matching mockup_03_lobby_v2:
    /// Left: Active Traveler Card | Center: Live Photon Fusion Room List + Region | Right: Channel / Start Zone / Join Multiplayer / Play Solo.
    /// </summary>
    public sealed class ServerLobbySceneController : MonoBehaviour
    {
        static readonly string[] Regions = { "asia", "us", "eu", "auto" };
        static readonly string[] ZoneIds = { "coastal_crossing", "coastal_village", "whispering_forest" };

        CoastalUiSpriteBank sprites;
        AppSessionRoot session;
        CoastalLobbyBrowser lobbyBrowser;
        Font font;

        int regionIndex;
        int startZoneIndex;

        Text regionBtnLabel;
        Text lobbyStatusText;
        Transform roomListContainer;
        InputField channelInput;
        Text startZoneLabel;

        void Start()
        {
            session = AppSessionRoot.EnsureInitialized();
            LoadingScreenOverlay.EnsureCreated(session);
            CoastalUiFactory.EnsureEventSystem();
            session.EnsureDirectPlayFallback();

            sprites = new CoastalUiSpriteBank();
            font = CoastalUiFactory.ResolveFont();

            for (int i = 0; i < Regions.Length; i++)
            {
                if (string.Equals(Regions[i], session.ActiveRegion, System.StringComparison.OrdinalIgnoreCase))
                {
                    regionIndex = i;
                    break;
                }
            }

            for (int i = 0; i < ZoneIds.Length; i++)
            {
                if (string.Equals(ZoneIds[i], session.ActiveZoneId, System.StringComparison.OrdinalIgnoreCase))
                {
                    startZoneIndex = i;
                    break;
                }
            }

            lobbyBrowser = gameObject.AddComponent<CoastalLobbyBrowser>();
            lobbyBrowser.OnRoomsUpdated += RebuildRoomList;
            lobbyBrowser.OnStatusChanged += HandleStatusChanged;

            BuildUi();
            _ = lobbyBrowser.ConnectToLobbyAsync(Regions[regionIndex]);
        }

        void OnDestroy()
        {
            if (lobbyBrowser != null)
            {
                lobbyBrowser.OnRoomsUpdated -= RebuildRoomList;
                lobbyBrowser.OnStatusChanged -= HandleStatusChanged;
            }
            sprites?.Dispose();
        }

        void BuildUi()
        {
            var canvasGo = new GameObject("ServerLobbyCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var dim = CoastalUiFactory.CreatePanel("Backdrop", canvasGo.transform, sprites.SolidWhite, Image.Type.Simple, true, out var dimRect);
            dim.GetComponent<Image>().color = new Color32(12, 16, 26, 145);
            CoastalUiFactory.Stretch(dimRect, 0f, 0f, 0f, 0f);

            var window = CoastalUiFactory.CreatePanel("LobbyWindow", canvasGo.transform, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 1120f, 594f);

            var clasp = CoastalUiFactory.CreatePanel("TopDiamondClasp", window.transform, sprites.DiamondClasp, Image.Type.Simple, false, out var claspRect);
            clasp.GetComponent<Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 1f);
            claspRect.anchorMax = new Vector2(0.5f, 1f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, 6f);
            claspRect.sizeDelta = new Vector2(26f, 26f);

            var header = CoastalUiFactory.CreatePanel("Header", window.transform, sprites.SilverHeader, Image.Type.Sliced, false, out var hRect);
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -12f);
            hRect.sizeDelta = new Vector2(-24f, 44f);

            var title = CoastalUiFactory.CreateText("Title", header.transform, font, "SERVER CHANNELS & SHARED ROOMS", 19, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(title.rectTransform, 16f, 2f, 16f, 2f);

            // LEFT COLUMN: ACTIVE CHARACTER CARD
            var leftCard = CoastalUiFactory.CreatePanel("LeftCharCard", window.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var lRect);
            lRect.anchorMin = new Vector2(0f, 0f);
            lRect.anchorMax = new Vector2(0f, 1f);
            lRect.offsetMin = new Vector2(18f, 18f);
            lRect.offsetMax = new Vector2(278f, -68f);

            var activeChar = session.ActiveCharacter;
            var charSprites = CharacterSpriteCache.GetOrBuild(activeChar != null ? activeChar.Appearance : CharacterAppearanceData.CreateDefaultTraveler());

            var prevBox = CoastalUiFactory.CreatePanel("CharPrevBox", leftCard.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var pbRect);
            pbRect.anchorMin = new Vector2(0.10f, 0.48f);
            pbRect.anchorMax = new Vector2(0.90f, 0.94f);
            pbRect.offsetMin = Vector2.zero;
            pbRect.offsetMax = Vector2.zero;

            var prevImg = CoastalUiFactory.CreatePanel("CharSprite", prevBox.transform, charSprites.FullBodyPreview, Image.Type.Simple, false, out var piRect);
            prevImg.GetComponent<Image>().preserveAspect = true;
            CoastalUiFactory.Stretch(piRect, 14f, 14f, 14f, 14f);

            string charName = activeChar != null ? activeChar.DisplayName : "Traveler";
            int level = activeChar != null ? Mathf.Max(1, activeChar.Level) : 1;
            int gold = activeChar != null ? activeChar.Gold : 50;
            string lastZone = ZoneRegistry.ResolveDisplayName(activeChar != null ? activeChar.LastZoneId : "coastal_crossing");

            var infoTxt = CoastalUiFactory.CreateText("CharInfo", leftCard.transform, font, $"{charName}   Lv.{level}\n<color=#F5C445>Gold: {gold} G</color>\n<color=#A8B6CC>Last: {lastZone}</color>", 13, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            infoTxt.supportRichText = true;
            infoTxt.rectTransform.anchorMin = new Vector2(0.05f, 0.25f);
            infoTxt.rectTransform.anchorMax = new Vector2(0.95f, 0.46f);
            infoTxt.rectTransform.offsetMin = Vector2.zero;
            infoTxt.rectTransform.offsetMax = Vector2.zero;

            CoastalUiFactory.CreateButton("ChangeCharBtn", leftCard.transform, sprites.SlateButton, font, "CHANGE CHARACTER", 12, CoastalUiPixelArt.SelectIceWhite, () => LeaveLobbyTo(AppSceneNames.Character), out var ccRect, out _);
            ccRect.anchorMin = new Vector2(0.08f, 0.13f);
            ccRect.anchorMax = new Vector2(0.92f, 0.21f);
            ccRect.offsetMin = Vector2.zero;
            ccRect.offsetMax = Vector2.zero;

            CoastalUiFactory.CreateButton("SignOutBtn", leftCard.transform, sprites.SlateButton, font, "SIGN OUT", 12, CoastalUiPixelArt.SelectIceWhite, HandleSignOut, out var soRect, out _);
            soRect.anchorMin = new Vector2(0.08f, 0.03f);
            soRect.anchorMax = new Vector2(0.92f, 0.11f);
            soRect.offsetMin = Vector2.zero;
            soRect.offsetMax = Vector2.zero;

            // CENTER COLUMN: ACTIVE ROOMS LIST
            var centerCard = CoastalUiFactory.CreatePanel("CenterRoomCard", window.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var cRect);
            cRect.anchorMin = new Vector2(0f, 0f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.offsetMin = new Vector2(292f, 18f);
            cRect.offsetMax = new Vector2(-312f, -68f);

            var roomsHdr = CoastalUiFactory.CreateText("RoomsHdr", centerCard.transform, font, "ACTIVE ROOMS", 14, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            roomsHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            roomsHdr.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            roomsHdr.rectTransform.pivot = new Vector2(0f, 1f);
            roomsHdr.rectTransform.anchoredPosition = new Vector2(16f, -14f);
            roomsHdr.rectTransform.sizeDelta = new Vector2(0f, 30f);

            CoastalUiFactory.CreateButton("RegionBtn", centerCard.transform, sprites.SlateButton, font, $"Region: {Regions[regionIndex].ToUpperInvariant()}", 12, CoastalUiPixelArt.SelectIceWhite, CycleRegion, out var regRect, out regionBtnLabel);
            regRect.anchorMin = new Vector2(1f, 1f);
            regRect.anchorMax = new Vector2(1f, 1f);
            regRect.pivot = new Vector2(1f, 1f);
            regRect.anchoredPosition = new Vector2(-128f, -12f);
            regRect.sizeDelta = new Vector2(138f, 32f);

            CoastalUiFactory.CreateButton("RefreshBtn", centerCard.transform, sprites.SilverButton, font, "REFRESH", 12, CoastalUiPixelArt.SelectIceWhite, RefreshLobby, out var refRect, out _);
            refRect.anchorMin = new Vector2(1f, 1f);
            refRect.anchorMax = new Vector2(1f, 1f);
            refRect.pivot = new Vector2(1f, 1f);
            refRect.anchoredPosition = new Vector2(-14f, -12f);
            refRect.sizeDelta = new Vector2(104f, 32f);

            var listHost = CoastalUiFactory.CreatePanel("RoomListHost", centerCard.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var lhRect);
            lhRect.anchorMin = new Vector2(0f, 0f);
            lhRect.anchorMax = new Vector2(1f, 1f);
            lhRect.offsetMin = new Vector2(14f, 42f);
            lhRect.offsetMax = new Vector2(-14f, -56f);

            var vlg = listHost.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            roomListContainer = listHost.transform;

            lobbyStatusText = CoastalUiFactory.CreateText("LobbyStatus", centerCard.transform, font, "Connecting to Photon Shared Lobby...", 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, false, true);
            lobbyStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            lobbyStatusText.rectTransform.anchorMax = new Vector2(1f, 0f);
            lobbyStatusText.rectTransform.pivot = new Vector2(0.5f, 0f);
            lobbyStatusText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            lobbyStatusText.rectTransform.sizeDelta = new Vector2(-28f, 24f);

            // RIGHT COLUMN: JOIN / CREATE & PLAY SOLO
            var rightCard = CoastalUiFactory.CreatePanel("RightJoinCard", window.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var rRect);
            rRect.anchorMin = new Vector2(1f, 0f);
            rRect.anchorMax = new Vector2(1f, 1f);
            rRect.offsetMin = new Vector2(-298f, 18f);
            rRect.offsetMax = new Vector2(-18f, -68f);

            var joinHdr = CoastalUiFactory.CreateText("JoinHdr", rightCard.transform, font, "JOIN OR CREATE", 14, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            joinHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            joinHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            joinHdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            joinHdr.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            joinHdr.rectTransform.sizeDelta = new Vector2(-32f, 28f);

            CreateRightLabel(rightCard.transform, "CHANNEL NAME", -56f);
            channelInput = CoastalUiFactory.CreateInputField("ChannelInput", rightCard.transform, sprites.InputFieldBg, font, "Harbor-1", session.ActiveChannelName, 13, 20, out var chRect);
            chRect.anchorMin = new Vector2(0f, 1f);
            chRect.anchorMax = new Vector2(1f, 1f);
            chRect.pivot = new Vector2(0.5f, 1f);
            chRect.anchoredPosition = new Vector2(0f, -78f);
            chRect.sizeDelta = new Vector2(-32f, 36f);

            CreateRightLabel(rightCard.transform, "START ZONE", -128f);
            CoastalUiFactory.CreateButton("ZoneSelectBtn", rightCard.transform, sprites.SlateButton, font, $"<  {ZoneRegistry.ResolveDisplayName(ZoneIds[startZoneIndex])}  >", 12, CoastalUiPixelArt.SelectIceWhite, CycleStartZone, out var zsRect, out startZoneLabel);
            zsRect.anchorMin = new Vector2(0f, 1f);
            zsRect.anchorMax = new Vector2(1f, 1f);
            zsRect.pivot = new Vector2(0.5f, 1f);
            zsRect.anchoredPosition = new Vector2(0f, -150f);
            zsRect.sizeDelta = new Vector2(-32f, 36f);

            CreateRightLabel(rightCard.transform, "CAPACITY", -200f);
            var capBox = CoastalUiFactory.CreatePanel("CapBox", rightCard.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var capRect);
            capRect.anchorMin = new Vector2(0f, 1f);
            capRect.anchorMax = new Vector2(1f, 1f);
            capRect.pivot = new Vector2(0.5f, 1f);
            capRect.anchoredPosition = new Vector2(0f, -222f);
            capRect.sizeDelta = new Vector2(-32f, 34f);
            var capTxt = CoastalUiFactory.CreateText("CapTxt", capBox.transform, font, "8 Players (Fusion Shared Mode)", 11, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(capTxt.rectTransform, 6f, 2f, 6f, 2f);

            CoastalUiFactory.CreateButton("JoinMpBtn", rightCard.transform, sprites.TealButton, font, "JOIN MULTIPLAYER", 14, CoastalUiPixelArt.SelectIceWhite, HandleJoinMultiplayer, out var jmRect, out _);
            jmRect.anchorMin = new Vector2(0f, 0f);
            jmRect.anchorMax = new Vector2(1f, 0f);
            jmRect.pivot = new Vector2(0.5f, 0f);
            jmRect.anchoredPosition = new Vector2(0f, 94f);
            jmRect.sizeDelta = new Vector2(-32f, 44f);

            var orTxt = CoastalUiFactory.CreateText("OrTxt", rightCard.transform, font, "or explore offline:", 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
            orTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            orTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
            orTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            orTxt.rectTransform.anchoredPosition = new Vector2(0f, 64f);
            orTxt.rectTransform.sizeDelta = new Vector2(-32f, 20f);

            CoastalUiFactory.CreateButton("PlaySoloBtn", rightCard.transform, sprites.SlateButton, font, "PLAY SOLO (OFFLINE)", 13, CoastalUiPixelArt.SelectIceWhite, HandlePlaySolo, out var soloRect, out _);
            soloRect.anchorMin = new Vector2(0f, 0f);
            soloRect.anchorMax = new Vector2(1f, 0f);
            soloRect.pivot = new Vector2(0.5f, 0f);
            soloRect.anchoredPosition = new Vector2(0f, 18f);
            soloRect.sizeDelta = new Vector2(-32f, 40f);

            RebuildRoomList(lobbyBrowser.Rooms);
        }

        void CreateRightLabel(Transform parent, string text, float y)
        {
            var lbl = CoastalUiFactory.CreateText("RLbl_" + text, parent, font, text, 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, y);
            lbl.rectTransform.sizeDelta = new Vector2(-32f, 18f);
        }

        void RebuildRoomList(IReadOnlyList<LobbyRoomEntry> rooms)
        {
            if (roomListContainer == null) return;
            for (int i = roomListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(roomListContainer.GetChild(i).gameObject);
            }

            if (rooms == null || rooms.Count == 0)
            {
                var emptyRow = new GameObject("EmptyRooms");
                emptyRow.transform.SetParent(roomListContainer, false);
                var le = emptyRow.AddComponent<LayoutElement>();
                le.preferredHeight = 96f;
                var txt = CoastalUiFactory.CreateText("Txt", emptyRow.transform, font, "No active rooms listed yet.\nEnter a Channel Name on the right to create a new Shared Room, or click Play Solo.", 12, CoastalUiPixelArt.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
                CoastalUiFactory.Stretch(txt.rectTransform, 14f, 8f, 14f, 8f);
                return;
            }

            int maxRows = Mathf.Min(rooms.Count, 6);
            for (int i = 0; i < maxRows; i++)
            {
                var room = rooms[i];
                var row = CoastalUiFactory.CreatePanel($"Room_{i}", roomListContainer, sprites.SlateButton, Image.Type.Sliced, false, out _);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 56f;

                var info = CoastalUiFactory.CreateText("Info", row.transform, font, $"{room.ChannelName}\n<color=#83C7AA>Zone: {ZoneRegistry.ResolveDisplayName(room.ZoneId)}</color>", 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
                info.supportRichText = true;
                CoastalUiFactory.Stretch(info.rectTransform, 12f, 4f, 168f, 4f);

                var count = CoastalUiFactory.CreateText("Count", row.transform, font, $"{room.PlayerCount}/{room.MaxPlayers}", 12, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
                count.rectTransform.anchorMin = new Vector2(1f, 0f);
                count.rectTransform.anchorMax = new Vector2(1f, 1f);
                count.rectTransform.pivot = new Vector2(1f, 0.5f);
                count.rectTransform.anchoredPosition = new Vector2(-104f, 0f);
                count.rectTransform.sizeDelta = new Vector2(56f, 0f);

                string targetChannel = room.ChannelName;
                string targetZone = room.ZoneId;
                CoastalUiFactory.CreateButton("JoinRowBtn", row.transform, sprites.TealButton, font, "JOIN", 12, CoastalUiPixelArt.SelectIceWhite, () => EnterGameplay(true, targetChannel, targetZone), out var jRect, out _);
                jRect.anchorMin = new Vector2(1f, 0.5f);
                jRect.anchorMax = new Vector2(1f, 0.5f);
                jRect.pivot = new Vector2(1f, 0.5f);
                jRect.anchoredPosition = new Vector2(-10f, 0f);
                jRect.sizeDelta = new Vector2(84f, 34f);
            }
        }

        void HandleStatusChanged(string msg)
        {
            if (lobbyStatusText != null) lobbyStatusText.text = msg;
        }

        void CycleRegion()
        {
            regionIndex = (regionIndex + 1) % Regions.Length;
            if (regionBtnLabel != null) regionBtnLabel.text = $"Region: {Regions[regionIndex].ToUpperInvariant()}";
            RefreshLobby();
        }

        void RefreshLobby()
        {
            if (lobbyBrowser != null)
            {
                _ = lobbyBrowser.ConnectToLobbyAsync(Regions[regionIndex]);
            }
        }

        void CycleStartZone()
        {
            startZoneIndex = (startZoneIndex + 1) % ZoneIds.Length;
            if (startZoneLabel != null) startZoneLabel.text = $"<  {ZoneRegistry.ResolveDisplayName(ZoneIds[startZoneIndex])}  >";
        }

        void HandleJoinMultiplayer()
        {
            string ch = channelInput != null ? channelInput.text : CoastalZoneRoomPolicy.DefaultChannel;
            EnterGameplay(true, ch, ZoneIds[startZoneIndex]);
        }

        void HandlePlaySolo()
        {
            string ch = channelInput != null ? channelInput.text : CoastalZoneRoomPolicy.DefaultChannel;
            EnterGameplay(false, ch, ZoneIds[startZoneIndex]);
        }

        async void EnterGameplay(bool multiplayer, string channelName, string zoneId)
        {
            if (lobbyBrowser != null)
            {
                await lobbyBrowser.ShutdownAsync();
            }

            session.IsMultiplayerMode = multiplayer;
            session.PersistChannelPreference(channelName, Regions[regionIndex], zoneId);
            string portalId = string.Equals(zoneId, "coastal_village", System.StringComparison.OrdinalIgnoreCase)
                ? "from_crossing"
                : (string.Equals(zoneId, "whispering_forest", System.StringComparison.OrdinalIgnoreCase) ? "from_village" : "default");
            session.Transitions.TravelToZone(zoneId, portalId);
        }

        async void LeaveLobbyTo(string sceneName)
        {
            if (lobbyBrowser != null)
            {
                await lobbyBrowser.ShutdownAsync();
            }
            session.Transitions.LoadSceneSimple(sceneName, "Loading...");
        }

        async void HandleSignOut()
        {
            if (lobbyBrowser != null)
            {
                await lobbyBrowser.ShutdownAsync();
            }
            session.AuthService?.Logout();
            session.SetActiveCharacter(null);
            session.Transitions.LoadSceneSimple(AppSceneNames.Auth, "Signing out...");
        }
    }
}
