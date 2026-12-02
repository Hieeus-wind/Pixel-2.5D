using System;
using Aetherlands.Networking;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Login & Shared Room Lobby Modal (shown on game start and reopenable via [M] Room).
    /// Allows setting Player Display Name, Room Name (default Aetherlands-Coast),
    /// entering Solo Play or joining/leaving a Photon Fusion 2 Shared Mode room,
    /// with live connection status and error feedback.
    /// </summary>
    public sealed class CoastalLoginPanel
    {
        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly GameObject rootObj;
        readonly RectTransform windowRect;
        readonly RectTransform statusBoxRect;
        readonly GameObject appFlowFooter;
        readonly UnityEngine.UI.InputField displayNameInput;
        readonly UnityEngine.UI.InputField roomNameInput;
        readonly UnityEngine.UI.Button soloButton;
        readonly UnityEngine.UI.Button joinButton;
        readonly UnityEngine.UI.Button serverLobbyButton;
        readonly UnityEngine.UI.Button changeCharacterButton;
        readonly UnityEngine.UI.Image joinButtonImage;
        readonly UnityEngine.UI.Text joinButtonLabel;
        readonly UnityEngine.UI.Text statusText;
        readonly UnityEngine.UI.Text roomInfoText;

        CoastalSessionRunner boundRunner;
        readonly Action onEnterSolo;
        readonly Action onDismiss;
        readonly Action onReturnToLobby;
        readonly Action onChangeCharacter;

        public bool IsOpen => rootObj.activeSelf;
        public bool IsAnyInputFocused =>
            rootObj.activeSelf && ((displayNameInput != null && displayNameInput.isFocused) || (roomNameInput != null && roomNameInput.isFocused));

        public CoastalLoginPanel(
            Transform canvasRoot,
            CoastalUiSpriteBank spriteBank,
            Font uiFont,
            Action onEnterSoloClicked,
            Action onCloseClicked,
            Action onReturnToLobbyClicked = null,
            Action onChangeCharacterClicked = null)
        {
            sprites = spriteBank;
            font = uiFont;
            onEnterSolo = onEnterSoloClicked;
            onDismiss = onCloseClicked;
            onReturnToLobby = onReturnToLobbyClicked;
            onChangeCharacter = onChangeCharacterClicked;

            rootObj = CoastalUiFactory.CreatePanel("LoginModalBackdrop", canvasRoot, sprites.SolidWhite, UnityEngine.UI.Image.Type.Simple, true, out var bgRect);
            rootObj.GetComponent<UnityEngine.UI.Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var window = CoastalUiFactory.CreatePanel("LoginWindow", rootObj.transform, sprites.SilverPanel, UnityEngine.UI.Image.Type.Sliced, true, out windowRect);
            CoastalUiFactory.SetCenter(windowRect, 520f, 488f);

            var topClasp = CoastalUiFactory.CreatePanel("TopDiamondClasp", window.transform, sprites.DiamondClasp, UnityEngine.UI.Image.Type.Simple, false, out var claspRect);
            topClasp.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 1f);
            claspRect.anchorMax = new Vector2(0.5f, 1f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, 8f);
            claspRect.sizeDelta = new Vector2(26f, 26f);

            // Header.
            var header = CoastalUiFactory.CreatePanel("Header", window.transform, sprites.SilverHeader, UnityEngine.UI.Image.Type.Sliced, false, out var headerRect);
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -10f);
            headerRect.sizeDelta = new Vector2(-20f, 44f);

            var title = CoastalUiFactory.CreateText("Title", header.transform, font, "AETHERLANDS COAST", 20, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(title.rectTransform, 16f, 4f, 48f, 4f);

            var closeBtn = CoastalUiFactory.CreateButton("CloseBtn", header.transform, sprites.CloseBadge, font, null, 12, Color.white, () => onDismiss?.Invoke(), out var closeRect, out _);
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);
            closeRect.sizeDelta = new Vector2(28f, 28f);

            // Slate-navy form card.
            var card = CoastalUiFactory.CreatePanel("LoginCard", window.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var cardRect);
            cardRect.anchorMin = new Vector2(0f, 0f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.offsetMin = new Vector2(16f, 16f);
            cardRect.offsetMax = new Vector2(-16f, -62f);

            var subtitle = CoastalUiFactory.CreateText(
                "Subtitle",
                card.transform,
                font,
                "Choose your traveler name and join the shared coastal crossing or explore solo.",
                13,
                CoastalUiPixelArt.MutedText,
                TextAnchor.UpperLeft,
                FontStyle.Normal,
                true,
                false,
                HorizontalWrapMode.Wrap,
                VerticalWrapMode.Truncate);
            subtitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            subtitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            subtitle.rectTransform.sizeDelta = new Vector2(-32f, 36f);

            // Display Name field.
            var nameLabel = CoastalUiFactory.CreateText("NameLabel", card.transform, font, "TRAVELER NAME", 12, CoastalUiPixelArt.SilverHighlight, TextAnchor.UpperLeft, FontStyle.Bold, false, true);
            nameLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            nameLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            nameLabel.rectTransform.pivot = new Vector2(0f, 1f);
            nameLabel.rectTransform.anchoredPosition = new Vector2(16f, -56f);
            nameLabel.rectTransform.sizeDelta = new Vector2(-32f, 20f);

            displayNameInput = CoastalUiFactory.CreateInputField(
                "DisplayNameInput",
                card.transform,
                sprites.InputFieldBg,
                font,
                "Enter Display Name...",
                CoastalPlayerProfile.LocalDisplayName,
                15,
                CoastalPlayerProfile.MaxNameLength,
                out var nameInputRect);
            nameInputRect.anchorMin = new Vector2(0f, 1f);
            nameInputRect.anchorMax = new Vector2(1f, 1f);
            nameInputRect.pivot = new Vector2(0.5f, 1f);
            nameInputRect.anchoredPosition = new Vector2(0f, -78f);
            nameInputRect.sizeDelta = new Vector2(-32f, 38f);

            // Room Name field.
            var roomLabel = CoastalUiFactory.CreateText("RoomLabel", card.transform, font, "SHARED ROOM NAME", 12, CoastalUiPixelArt.SilverHighlight, TextAnchor.UpperLeft, FontStyle.Bold, false, true);
            roomLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            roomLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            roomLabel.rectTransform.pivot = new Vector2(0f, 1f);
            roomLabel.rectTransform.anchoredPosition = new Vector2(16f, -126f);
            roomLabel.rectTransform.sizeDelta = new Vector2(-32f, 20f);

            roomNameInput = CoastalUiFactory.CreateInputField(
                "RoomNameInput",
                card.transform,
                sprites.InputFieldBg,
                font,
                CoastalSessionConfig.DefaultRoom,
                CoastalSessionConfig.DefaultRoom,
                15,
                32,
                out var roomInputRect);
            roomInputRect.anchorMin = new Vector2(0f, 1f);
            roomInputRect.anchorMax = new Vector2(1f, 1f);
            roomInputRect.pivot = new Vector2(0.5f, 1f);
            roomInputRect.anchoredPosition = new Vector2(0f, -148f);
            roomInputRect.sizeDelta = new Vector2(-32f, 38f);

            // Action Buttons row: [Play Solo] + [Join Shared Room].
            soloButton = CoastalUiFactory.CreateButton(
                "PlaySoloBtn",
                card.transform,
                sprites.SilverButton,
                font,
                "Play Solo",
                15,
                CoastalUiPixelArt.InkOutline,
                HandlePlaySolo,
                out var soloRect,
                out _);
            soloRect.anchorMin = new Vector2(0f, 1f);
            soloRect.anchorMax = new Vector2(0.48f, 1f);
            soloRect.pivot = new Vector2(0f, 1f);
            soloRect.anchoredPosition = new Vector2(16f, -200f);
            soloRect.sizeDelta = new Vector2(-20f, 42f);

            joinButton = CoastalUiFactory.CreateButton(
                "JoinSharedBtn",
                card.transform,
                sprites.TealButton,
                font,
                "Join Shared Room",
                15,
                CoastalUiPixelArt.SelectIceWhite,
                HandleJoinOrLeave,
                out var joinRect,
                out joinButtonLabel);
            joinButtonImage = joinButton.GetComponent<UnityEngine.UI.Image>();
            joinRect.anchorMin = new Vector2(0.52f, 1f);
            joinRect.anchorMax = new Vector2(1f, 1f);
            joinRect.pivot = new Vector2(1f, 1f);
            joinRect.anchoredPosition = new Vector2(-16f, -200f);
            joinRect.sizeDelta = new Vector2(-20f, 42f);

            // Status panel above the bottom footer strip with generous inner padding.
            var statusBox = CoastalUiFactory.CreatePanel("StatusBox", card.transform, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out statusBoxRect);
            statusBoxRect.anchorMin = new Vector2(0f, 0f);
            statusBoxRect.anchorMax = new Vector2(1f, 0f);
            statusBoxRect.pivot = new Vector2(0.5f, 0f);
            statusBoxRect.anchoredPosition = new Vector2(0f, 64f);
            statusBoxRect.sizeDelta = new Vector2(-32f, 86f);

            roomInfoText = CoastalUiFactory.CreateText("RoomInfo", statusBox.transform, font, "Mode: Local Solo", 13, CoastalUiPixelArt.LanternGlow, TextAnchor.UpperLeft, FontStyle.Bold, true);
            roomInfoText.rectTransform.anchorMin = new Vector2(0f, 1f);
            roomInfoText.rectTransform.anchorMax = new Vector2(1f, 1f);
            roomInfoText.rectTransform.pivot = new Vector2(0f, 1f);
            roomInfoText.rectTransform.anchoredPosition = new Vector2(12f, -10f);
            roomInfoText.rectTransform.sizeDelta = new Vector2(-24f, 22f);

            statusText = CoastalUiFactory.CreateText(
                "StatusMessage",
                statusBox.transform,
                font,
                "Ready to sail.",
                12,
                CoastalUiPixelArt.MintFoam,
                TextAnchor.UpperLeft,
                FontStyle.Normal,
                true,
                false,
                HorizontalWrapMode.Wrap,
                VerticalWrapMode.Truncate);
            statusText.rectTransform.anchorMin = new Vector2(0f, 1f);
            statusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            statusText.rectTransform.pivot = new Vector2(0f, 1f);
            statusText.rectTransform.anchoredPosition = new Vector2(12f, -36f);
            statusText.rectTransform.sizeDelta = new Vector2(-24f, 42f);

            // Bottom App Flow navigation footer: [SERVER LOBBY] + [CHANGE CHARACTER].
            appFlowFooter = new GameObject("AppFlowFooter", typeof(RectTransform));
            appFlowFooter.transform.SetParent(card.transform, false);
            var footerRect = appFlowFooter.GetComponent<RectTransform>();
            footerRect.anchorMin = new Vector2(0f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.anchoredPosition = new Vector2(0f, 14f);
            footerRect.sizeDelta = new Vector2(-32f, 38f);

            serverLobbyButton = CoastalUiFactory.CreateButton(
                "ServerLobbyBtn",
                appFlowFooter.transform,
                sprites.SilverButton,
                font,
                "SERVER LOBBY",
                13,
                CoastalUiPixelArt.InkOutline,
                HandleReturnToLobby,
                out var lobbyRect,
                out _);
            lobbyRect.anchorMin = new Vector2(0f, 0f);
            lobbyRect.anchorMax = new Vector2(0.485f, 1f);
            lobbyRect.offsetMin = Vector2.zero;
            lobbyRect.offsetMax = Vector2.zero;

            changeCharacterButton = CoastalUiFactory.CreateButton(
                "ChangeCharacterBtn",
                appFlowFooter.transform,
                sprites.SilverButton,
                font,
                "CHANGE CHARACTER",
                13,
                CoastalUiPixelArt.InkOutline,
                HandleChangeCharacter,
                out var charRect,
                out _);
            charRect.anchorMin = new Vector2(0.515f, 0f);
            charRect.anchorMax = new Vector2(1f, 1f);
            charRect.offsetMin = Vector2.zero;
            charRect.offsetMax = Vector2.zero;

            SetAppFlowButtonsVisible(onReturnToLobby != null || onChangeCharacter != null);

            displayNameInput.onSubmit.AddListener(_ => HandleInputSubmitted());
            roomNameInput.onSubmit.AddListener(_ => HandleInputSubmitted());

            rootObj.SetActive(false);
        }

        public void SetAppFlowButtonsVisible(bool visible)
        {
            bool show = visible && (onReturnToLobby != null || onChangeCharacter != null);
            if (appFlowFooter != null && appFlowFooter.activeSelf != show)
            {
                appFlowFooter.SetActive(show);
            }

            if (windowRect != null)
            {
                windowRect.sizeDelta = new Vector2(520f, show ? 488f : 436f);
            }

            if (statusBoxRect != null)
            {
                statusBoxRect.anchoredPosition = new Vector2(0f, show ? 64f : 14f);
            }
        }

        public void SetOpen(bool open, CoastalSessionRunner runner)
        {
            boundRunner = runner;
            if (rootObj.activeSelf != open)
            {
                rootObj.SetActive(open);
            }

            if (open)
            {
                string currentName = runner != null ? runner.LocalDisplayName : CoastalPlayerProfile.LocalDisplayName;
                if (!string.IsNullOrEmpty(currentName))
                {
                    displayNameInput.text = currentName;
                }

                if (runner != null && !string.IsNullOrEmpty(runner.ActiveRoomName))
                {
                    roomNameInput.text = runner.ActiveRoomName;
                }
                else if (string.IsNullOrWhiteSpace(roomNameInput.text))
                {
                    roomNameInput.text = CoastalSessionConfig.DefaultRoom;
                }

                Refresh(runner);
            }
        }

        public void Refresh(CoastalSessionRunner runner)
        {
            boundRunner = runner;
            if (!rootObj.activeSelf) return;

            if (runner == null)
            {
                roomInfoText.text = "Mode: Local Solo (No Session Runner)";
                statusText.text = "Click Play Solo to explore the coastal crossing.";
                statusText.color = CoastalUiPixelArt.Parchment;
                joinButton.interactable = false;
                joinButtonLabel.text = "Join Shared Room";
                joinButtonImage.sprite = sprites.TealButton;
                soloButton.interactable = true;
                if (serverLobbyButton != null) serverLobbyButton.interactable = true;
                if (changeCharacterButton != null) changeCharacterButton.interactable = true;
                displayNameInput.interactable = true;
                roomNameInput.interactable = false;
                return;
            }

            CoastalSessionState state = runner.State;
            bool isConnected = runner.IsInSharedRoom;
            bool isConnecting = state == CoastalSessionState.Connecting;
            bool isDisconnecting = state == CoastalSessionState.Disconnecting;
            bool isBusy = isConnecting || isDisconnecting;

            soloButton.interactable = !isDisconnecting;
            joinButton.interactable = !isBusy && (isConnected || runner.IsPhotonAppIdConfigured);
            if (serverLobbyButton != null) serverLobbyButton.interactable = !isBusy;
            if (changeCharacterButton != null) changeCharacterButton.interactable = !isBusy;
            displayNameInput.interactable = !isBusy;
            roomNameInput.interactable = !isBusy && !isConnected;

            if (isConnected)
            {
                joinButtonLabel.text = "Leave Room";
                joinButtonImage.sprite = sprites.CoralButton;
                string hostTag = runner.IsMasterClient ? " [Host]" : string.Empty;
                roomInfoText.text = string.Concat("Room: ", runner.ActiveRoomName, "  |  Peers: ", runner.PeerCount.ToString(), "/", runner.MaxPlayers.ToString(), hostTag);
            }
            else if (isConnecting)
            {
                joinButtonLabel.text = "Connecting...";
                joinButtonImage.sprite = sprites.TealButton;
                roomInfoText.text = string.Concat("Joining: ", runner.ActiveRoomName, "  |  Capacity: ", runner.MaxPlayers.ToString());
            }
            else if (isDisconnecting)
            {
                joinButtonLabel.text = "Leaving...";
                joinButtonImage.sprite = sprites.CoralButton;
                roomInfoText.text = "Leaving shared room...";
            }
            else
            {
                joinButtonLabel.text = state == CoastalSessionState.Error ? "Retry Join" : "Join Shared Room";
                joinButtonImage.sprite = sprites.TealButton;
                roomInfoText.text = string.Concat("State: ", state.ToString(), "  |  Capacity: ", runner.MaxPlayers.ToString());
            }

            if (!runner.IsPhotonAppIdConfigured)
            {
                statusText.text = "Photon AppIdFusion is not configured in PhotonAppSettings.";
                statusText.color = CoastalUiPixelArt.CoralLight;
            }
            else
            {
                statusText.text = string.IsNullOrEmpty(runner.LastStatusMessage) ? "Ready." : runner.LastStatusMessage;
                if (state == CoastalSessionState.Error)
                {
                    statusText.color = CoastalUiPixelArt.CoralLight;
                }
                else if (isBusy)
                {
                    statusText.color = CoastalUiPixelArt.LanternGlow;
                }
                else
                {
                    statusText.color = CoastalUiPixelArt.MintFoam;
                }
            }
        }

        public void SubmitJoinIfFocused()
        {
            if (IsAnyInputFocused)
            {
                HandleInputSubmitted();
            }
        }

        void HandleInputSubmitted()
        {
            if (!rootObj.activeSelf) return;
            ApplyDisplayName();
            if (boundRunner == null) return;
            if (boundRunner.IsInSharedRoom) return;
            if (boundRunner.State == CoastalSessionState.Connecting || boundRunner.State == CoastalSessionState.Disconnecting) return;
            if (!boundRunner.IsPhotonAppIdConfigured) return;

            HandleJoinOrLeave();
        }

        void ApplyDisplayName()
        {
            string entered = displayNameInput.text;
            string sanitized = boundRunner != null
                ? boundRunner.SetLocalDisplayName(entered)
                : CoastalPlayerProfile.SetLocalDisplayName(entered);
            displayNameInput.text = sanitized;
        }

        void HandlePlaySolo()
        {
            ApplyDisplayName();
            if (boundRunner != null && (boundRunner.IsInSharedRoom || boundRunner.State == CoastalSessionState.Connecting))
            {
                boundRunner.LeaveSharedRoom();
            }
            onEnterSolo?.Invoke();
        }

        void HandleJoinOrLeave()
        {
            if (boundRunner == null) return;
            if (boundRunner.State == CoastalSessionState.Connecting || boundRunner.State == CoastalSessionState.Disconnecting)
            {
                return;
            }

            ApplyDisplayName();

            if (boundRunner.IsInSharedRoom)
            {
                boundRunner.LeaveSharedRoom();
                Refresh(boundRunner);
                return;
            }

            string targetRoom = string.IsNullOrWhiteSpace(roomNameInput.text)
                ? CoastalSessionConfig.DefaultRoom
                : roomNameInput.text.Trim();
            roomNameInput.text = targetRoom;
            boundRunner.JoinSharedRoom(targetRoom);
            Refresh(boundRunner);
        }

        void HandleReturnToLobby()
        {
            onReturnToLobby?.Invoke();
        }

        void HandleChangeCharacter()
        {
            onChangeCharacter?.Invoke();
        }
    }
}
