using System;
using System.Collections.Generic;
using Aetherlands.AppFlow;
using Aetherlands.Character;
using Aetherlands.Coast;
using Aetherlands.Persistence;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Controller for 02_Character: manages both the 4-slot Character Select screen
    /// and the Stardew Valley-style Procedural Character Creator (mockup_02_character_v2).
    /// </summary>
    public sealed class CharacterSceneController : MonoBehaviour
    {
        static readonly string[] ColorTargetNamesEn =
        {
            "Shirt / Tunic", "Hair Color", "Pants", "Boots", "Hat", "Accessory", "Eyes"
        };

        static readonly string[] ColorTargetNamesVi =
        {
            "Áo", "Màu Tóc", "Quần", "Giày", "Mũ", "Phụ Kiện", "Mắt"
        };

        static readonly string[] FacingLabelsEn = { "South (Front)", "North (Back)", "East (Right)", "West (Left)" };
        static readonly string[] FacingLabelsVi = { "Nam (Trước)", "Bắc (Sau)", "Đông (Phải)", "Tây (Trái)" };

        CoastalUiSpriteBank sprites;
        AppSessionRoot session;
        Font font;

        GameObject selectRoot;
        GameObject creatorRoot;

        // Language toggle labels
        Text selectLangToggleLabel;
        Text creatorLangToggleLabel;

        // Character Select state
        readonly List<CharacterSlotData> loadedCharacters = new List<CharacterSlotData>();
        Transform selectGridParent;
        Text selectTitleLabel;
        Text selectAccountHeader;
        Text selectFeedback;
        GameObject changePasswordBtnObj;
        Text changePasswordBtnLabel;
        Text signOutBtnLabel;
        Text enterLobbyBtnLabel;
        int selectedSlotIndex = -1;

        // Change Password modal state
        GameObject changePwdModalRoot;
        Text changePwdTitleLabel;
        Text changePwdNoticeText;
        Text changePwdCurrentLabel;
        Text changePwdNewLabel;
        Text changePwdConfirmLabel;
        InputField changePwdCurrentInput;
        InputField changePwdNewInput;
        InputField changePwdConfirmInput;
        Text changePwdFeedback;
        GameObject changePwdCancelBtnObj;
        Text changePwdCancelBtnLabel;
        Text changePwdSaveBtnLabel;
        bool changePwdForced;

        // Stardew Creator state
        int creatingSlotIndex;
        CharacterAppearanceData draftAppearance = CharacterAppearanceData.CreateDefaultTraveler();
        TravelerSpriteComposer.ComposedSpriteSet liveDraftSprites;
        int previewFacing;
        bool previewWalking;
        float previewWalkTimer;
        int colorTargetIndex;
        bool suppressSliderCallbacks;

        Text creatorTitleLabel;
        Text prevHdrLabel;
        Text turnLeftBtnLabel;
        Text idleBtnLabel;
        Text walkBtnLabel;
        Text turnRightBtnLabel;
        Text randomizeBtnLabel;
        Text travelerNameFieldLabel;
        Text bodyTypeFieldLabel;
        Text bodyABtnLabel;
        Text bodyBBtnLabel;
        Text skinToneFieldLabel;
        Text hairFieldLabel;
        Text eyeFieldLabel;
        Text shirtFieldLabel;
        Text pantsFieldLabel;
        Text bootsFieldLabel;
        Text hatFieldLabel;
        Text accFieldLabel;
        Text colorPartFieldLabel;
        Text creatorBackBtnLabel;
        Text creatorSaveBtnLabel;

        Image previewImage;
        Text previewStatusText;
        Image idleBtnImg;
        Image walkBtnImg;
        InputField creatorNameInput;
        Image bodyABtnImg;
        Image bodyBBtnImg;
        readonly Image[] skinBorders = new Image[CharacterAppearanceData.SkinToneCount];
        Text hairValueText;
        Text eyeValueText;
        Text shirtValueText;
        Text pantsValueText;
        Text bootsValueText;
        Text hatValueText;
        Text accValueText;
        Text colorTargetText;
        Text colorPickerHeader;
        Slider sliderH;
        Slider sliderS;
        Slider sliderV;
        Text labelH;
        Text labelS;
        Text labelV;
        Text creatorFeedback;

        void Start()
        {
            session = AppSessionRoot.EnsureInitialized();
            LoadingScreenOverlay.EnsureCreated(session);
            CoastalUiFactory.EnsureEventSystem();

            if (session.CurrentAccount == null)
            {
                session.AuthService.LoginAsGuest(null);
            }

            sprites = new CoastalUiSpriteBank();
            font = CoastalUiFactory.ResolveFont();

            BuildCanvas();
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            RefreshLocalizedTexts();
            ReloadCharacters();

            if (loadedCharacters.Count == 0)
            {
                OpenCreatorForSlot(0);
            }
            else
            {
                ShowSelectView();
            }

            if (session.CurrentAccount != null && !session.CurrentAccount.IsGuest && session.CurrentAccount.MustChangePassword)
            {
                OpenChangePasswordModal(true);
            }
        }

        void OnDestroy()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
            liveDraftSprites?.Dispose();
            sprites?.Dispose();
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            RefreshLocalizedTexts();
            RefreshSelectAccountHeader();
            RebuildSelectCards();
            RefreshPreviewFrameOnly();
            RefreshCreatorUiLabels();
            if (changePwdModalRoot != null && changePwdModalRoot.activeSelf && changePwdNoticeText != null)
            {
                changePwdNoticeText.text = changePwdForced
                    ? GameLocalization.T("An Admin required a password change before continuing.", "Quản trị viên yêu cầu đổi mật khẩu trước khi tiếp tục.")
                    : GameLocalization.T("Enter your current password and choose a new password.", "Nhập mật khẩu hiện tại và chọn mật khẩu mới.");
            }
        }

        void Update()
        {
            if (creatorRoot != null && creatorRoot.activeSelf && liveDraftSprites != null && previewImage != null)
            {
                if (previewWalking)
                {
                    previewWalkTimer += Time.deltaTime * 5.5f;
                    int pose = 1 + (Mathf.FloorToInt(previewWalkTimer) % 2);
                    int idx = previewFacing * 3 + pose;
                    if (idx >= 0 && idx < liveDraftSprites.WalkFrames.Length)
                    {
                        previewImage.sprite = liveDraftSprites.WalkFrames[idx];
                    }
                }
            }
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("CharacterCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var dim = CoastalUiFactory.CreatePanel("Backdrop", canvasGo.transform, sprites.SolidWhite, Image.Type.Simple, true, out var dimRect);
            dim.GetComponent<Image>().color = new Color32(12, 16, 26, 155);
            CoastalUiFactory.Stretch(dimRect, 0f, 0f, 0f, 0f);

            BuildSelectView(canvasGo.transform);
            BuildCreatorView(canvasGo.transform);
            BuildChangePasswordModal(canvasGo.transform);
        }

        // =====================================================================
        // CHARACTER SELECT VIEW (4 SLOTS)
        // =====================================================================
        void BuildSelectView(Transform parent)
        {
            selectRoot = CoastalUiFactory.CreatePanel("SelectWindow", parent, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 1020f, 560f);

            AddTopClasp(selectRoot.transform);
            var header = AddHeader(selectRoot.transform, "SELECT YOUR TRAVELER", false, null, out selectTitleLabel);

            CoastalUiFactory.CreateButton("LanguageToggleBtn", header.transform, sprites.SilverButton, font, GameLocalization.T("EN / VI", "VI / EN"), 11, CoastalUiPixelArt.InkOutline, GameLocalization.ToggleLanguage, out var sLangRect, out selectLangToggleLabel);
            sLangRect.anchorMin = new Vector2(1f, 0.5f);
            sLangRect.anchorMax = new Vector2(1f, 0.5f);
            sLangRect.pivot = new Vector2(1f, 0.5f);
            sLangRect.anchoredPosition = new Vector2(-10f, 0f);
            sLangRect.sizeDelta = new Vector2(74f, 28f);

            selectAccountHeader = CoastalUiFactory.CreateText("AccountTag", header.transform, font, string.Empty, 12, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleRight, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(selectAccountHeader.rectTransform, 16f, 2f, 96f, 2f);

            var gridHost = CoastalUiFactory.CreatePanel("SlotsHost", selectRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var gridRect);
            gridRect.anchorMin = new Vector2(0f, 0f);
            gridRect.anchorMax = new Vector2(1f, 1f);
            gridRect.offsetMin = new Vector2(18f, 76f);
            gridRect.offsetMax = new Vector2(-18f, -66f);

            var hlg = gridHost.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 14, 14);
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            selectGridParent = gridHost.transform;

            selectFeedback = CoastalUiFactory.CreateText("SelectFeedback", selectRoot.transform, font, string.Empty, 12, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            selectFeedback.rectTransform.anchorMin = new Vector2(0f, 0f);
            selectFeedback.rectTransform.anchorMax = new Vector2(0.55f, 0f);
            selectFeedback.rectTransform.pivot = new Vector2(0f, 0f);
            selectFeedback.rectTransform.anchoredPosition = new Vector2(20f, 22f);
            selectFeedback.rectTransform.sizeDelta = new Vector2(0f, 36f);

            var chgPwdBtn = CoastalUiFactory.CreateButton("ChangePasswordBtn", selectRoot.transform, sprites.SilverButton, font, "CHANGE PASSWORD", 12, CoastalUiPixelArt.InkOutline, () => OpenChangePasswordModal(false), out var cpRect, out changePasswordBtnLabel);
            changePasswordBtnObj = chgPwdBtn.gameObject;
            cpRect.anchorMin = new Vector2(1f, 0f);
            cpRect.anchorMax = new Vector2(1f, 0f);
            cpRect.pivot = new Vector2(1f, 0f);
            cpRect.anchoredPosition = new Vector2(-414f, 18f);
            cpRect.sizeDelta = new Vector2(162f, 42f);

            CoastalUiFactory.CreateButton("SignOutBtn", selectRoot.transform, sprites.SlateButton, font, "SIGN OUT", 13, CoastalUiPixelArt.SelectIceWhite, HandleSignOut, out var soRect, out signOutBtnLabel);
            soRect.anchorMin = new Vector2(1f, 0f);
            soRect.anchorMax = new Vector2(1f, 0f);
            soRect.pivot = new Vector2(1f, 0f);
            soRect.anchoredPosition = new Vector2(-264f, 18f);
            soRect.sizeDelta = new Vector2(140f, 42f);

            CoastalUiFactory.CreateButton("EnterLobbyBtn", selectRoot.transform, sprites.TealButton, font, "CONTINUE TO LOBBY >", 13, CoastalUiPixelArt.SelectIceWhite, HandleEnterSelectedCharacter, out var goRect, out enterLobbyBtnLabel);
            goRect.anchorMin = new Vector2(1f, 0f);
            goRect.anchorMax = new Vector2(1f, 0f);
            goRect.pivot = new Vector2(1f, 0f);
            goRect.anchoredPosition = new Vector2(-20f, 18f);
            goRect.sizeDelta = new Vector2(230f, 42f);
        }

        void ReloadCharacters()
        {
            loadedCharacters.Clear();
            if (session != null && session.CurrentAccount != null && session.SaveService != null)
            {
                var list = session.SaveService.LoadCharacters(session.CurrentAccount.AccountId);
                for (int i = 0; i < list.Count; i++)
                {
                    loadedCharacters.Add(list[i]);
                }

                RefreshSelectAccountHeader();

                if (changePasswordBtnObj != null)
                {
                    changePasswordBtnObj.SetActive(!session.CurrentAccount.IsGuest);
                }
            }

            if (loadedCharacters.Count > 0 && (selectedSlotIndex < 0 || FindCharacterAtSlot(selectedSlotIndex) == null))
            {
                selectedSlotIndex = loadedCharacters[0].SlotIndex;
            }

            RebuildSelectCards();
        }

        void RefreshSelectAccountHeader()
        {
            if (selectAccountHeader == null || session == null || session.CurrentAccount == null) return;
            string roleTag = session.IsCurrentUserAdmin ? " [ADMIN]" : string.Empty;
            selectAccountHeader.text = GameLocalization.TF("Account: {0}{1}", "Tài khoản: {0}{1}", session.CurrentAccount.Username, roleTag);
        }

        CharacterSlotData FindCharacterAtSlot(int slotIdx)
        {
            for (int i = 0; i < loadedCharacters.Count; i++)
            {
                if (loadedCharacters[i].SlotIndex == slotIdx) return loadedCharacters[i];
            }
            return null;
        }

        void RebuildSelectCards()
        {
            if (selectGridParent == null) return;
            for (int i = selectGridParent.childCount - 1; i >= 0; i--)
            {
                Destroy(selectGridParent.GetChild(i).gameObject);
            }

            for (int slot = 0; slot < PersistenceSchema.MaxCharacterSlots; slot++)
            {
                int capturedSlot = slot;
                var data = FindCharacterAtSlot(slot);
                bool isSelected = data != null && selectedSlotIndex == slot;

                var card = CoastalUiFactory.CreatePanel($"Slot_{slot}", selectGridParent, isSelected ? sprites.ActiveSlotFrame : sprites.RecessedSlot, Image.Type.Sliced, true, out _);
                var cardBtn = card.AddComponent<Button>();
                cardBtn.onClick.AddListener(() =>
                {
                    if (data != null)
                    {
                        selectedSlotIndex = capturedSlot;
                        RebuildSelectCards();
                    }
                    else
                    {
                        OpenCreatorForSlot(capturedSlot);
                    }
                });

                if (data == null)
                {
                    var emptyLbl = CoastalUiFactory.CreateText("EmptyLbl", card.transform, font, GameLocalization.TF("SLOT {0}\n\n+ CREATE NEW\nTRAVELER", "Ô {0}\n\n+ TẠO NHÂN VẬT\nMỚI", slot + 1), 14, CoastalUiPixelArt.MutedText, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
                    CoastalUiFactory.Stretch(emptyLbl.rectTransform, 10f, 10f, 10f, 10f);
                }
                else
                {
                    var spriteSet = CharacterSpriteCache.GetOrBuild(data.Appearance);
                    var imgGo = CoastalUiFactory.CreatePanel("Preview", card.transform, spriteSet.FullBodyPreview, Image.Type.Simple, false, out var imgRect);
                    imgGo.GetComponent<Image>().preserveAspect = true;
                    imgRect.anchorMin = new Vector2(0.15f, 0.36f);
                    imgRect.anchorMax = new Vector2(0.85f, 0.90f);
                    imgRect.offsetMin = Vector2.zero;
                    imgRect.offsetMax = Vector2.zero;

                    var nameLbl = CoastalUiFactory.CreateText("Name", card.transform, font, $"{data.DisplayName}\nLv.{Mathf.Max(1, data.Level)}  |  {data.Gold} G", 13, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
                    nameLbl.rectTransform.anchorMin = new Vector2(0f, 0.17f);
                    nameLbl.rectTransform.anchorMax = new Vector2(1f, 0.35f);
                    nameLbl.rectTransform.offsetMin = new Vector2(6f, 0f);
                    nameLbl.rectTransform.offsetMax = new Vector2(-6f, 0f);

                    string zoneDisplay = GameLocalization.GetZoneName(data.LastZoneId, ZoneRegistry.ResolveDisplayName(data.LastZoneId));
                    var zoneLbl = CoastalUiFactory.CreateText("Zone", card.transform, font, zoneDisplay, 11, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
                    zoneLbl.rectTransform.anchorMin = new Vector2(0f, 0.10f);
                    zoneLbl.rectTransform.anchorMax = new Vector2(1f, 0.17f);
                    zoneLbl.rectTransform.offsetMin = Vector2.zero;
                    zoneLbl.rectTransform.offsetMax = Vector2.zero;

                    CoastalUiFactory.CreateButton("DeleteBtn", card.transform, sprites.CoralButton, font, GameLocalization.T("DELETE", "XÓA"), 10, CoastalUiPixelArt.SelectIceWhite, () => DeleteCharacter(data), out var delRect, out _);
                    delRect.anchorMin = new Vector2(0.18f, 0.02f);
                    delRect.anchorMax = new Vector2(0.82f, 0.09f);
                    delRect.offsetMin = Vector2.zero;
                    delRect.offsetMax = Vector2.zero;
                }
            }
        }

        void DeleteCharacter(CharacterSlotData data)
        {
            if (session == null || session.CurrentAccount == null || data == null) return;
            session.SaveService.DeleteCharacter(session.CurrentAccount.AccountId, data.CharacterId);
            ReloadCharacters();
            if (selectFeedback != null) selectFeedback.text = GameLocalization.TF("Deleted '{0}'.", "Đã xóa '{0}'.", data.DisplayName);
        }

        void HandleEnterSelectedCharacter()
        {
            var chosen = FindCharacterAtSlot(selectedSlotIndex);
            if (chosen == null)
            {
                if (selectFeedback != null) selectFeedback.text = GameLocalization.T("Please select or create a traveler first.", "Vui lòng chọn hoặc tạo nhân vật trước.");
                return;
            }

            session.SetActiveCharacter(chosen);
            session.Transitions.LoadSceneSimple(AppSceneNames.ServerLobby, GameLocalization.TF("Entering Server Lobby as {0}...", "Đang vào Sảnh Máy Chủ với {0}...", chosen.DisplayName));
        }

        void HandleSignOut()
        {
            session.AuthService?.Logout();
            session.SetActiveCharacter(null);
            session.Transitions.LoadSceneSimple(AppSceneNames.Auth, GameLocalization.T("Signing out...", "Đang đăng xuất..."));
        }

        void BuildChangePasswordModal(Transform parent)
        {
            changePwdModalRoot = CoastalUiFactory.CreatePanel("ChangePasswordModalBackdrop", parent, sprites.SolidWhite, Image.Type.Simple, true, out var bgRect);
            changePwdModalRoot.GetComponent<Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var modal = CoastalUiFactory.CreatePanel("ChangePasswordModal", changePwdModalRoot.transform, sprites.SilverPanel, Image.Type.Sliced, true, out var mRect);
            CoastalUiFactory.SetCenter(mRect, 460f, 366f);

            AddTopClasp(modal.transform);
            AddHeader(modal.transform, "CHANGE PASSWORD", false, null, out changePwdTitleLabel);

            var card = CoastalUiFactory.CreatePanel("ChangePwdCard", modal.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var cRect);
            cRect.anchorMin = new Vector2(0f, 0f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.offsetMin = new Vector2(16f, 16f);
            cRect.offsetMax = new Vector2(-16f, -62f);

            changePwdNoticeText = CoastalUiFactory.CreateText("Notice", card.transform, font, "Update your account password.", 12, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, false, false);
            changePwdNoticeText.rectTransform.anchorMin = new Vector2(0f, 1f);
            changePwdNoticeText.rectTransform.anchorMax = new Vector2(1f, 1f);
            changePwdNoticeText.rectTransform.pivot = new Vector2(0.5f, 1f);
            changePwdNoticeText.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            changePwdNoticeText.rectTransform.sizeDelta = new Vector2(-28f, 20f);

            changePwdCurrentLabel = CreatePositionedLabel(card.transform, "CURRENT PASSWORD", 14f, -36f, 240f);
            changePwdCurrentInput = CoastalUiFactory.CreateInputField("CurrentPasswordInput", card.transform, sprites.InputFieldBg, font, "Enter current password...", string.Empty, 13, 64, out var curRect);
            changePwdCurrentInput.contentType = InputField.ContentType.Password;
            curRect.anchorMin = new Vector2(0f, 1f);
            curRect.anchorMax = new Vector2(1f, 1f);
            curRect.pivot = new Vector2(0.5f, 1f);
            curRect.anchoredPosition = new Vector2(0f, -54f);
            curRect.sizeDelta = new Vector2(-28f, 34f);

            changePwdNewLabel = CreatePositionedLabel(card.transform, "NEW PASSWORD", 14f, -96f, 240f);
            changePwdNewInput = CoastalUiFactory.CreateInputField("NewPasswordInput", card.transform, sprites.InputFieldBg, font, "Enter new password (min 4 chars)...", string.Empty, 13, 64, out var newRect);
            changePwdNewInput.contentType = InputField.ContentType.Password;
            newRect.anchorMin = new Vector2(0f, 1f);
            newRect.anchorMax = new Vector2(1f, 1f);
            newRect.pivot = new Vector2(0.5f, 1f);
            newRect.anchoredPosition = new Vector2(0f, -114f);
            newRect.sizeDelta = new Vector2(-28f, 34f);

            changePwdConfirmLabel = CreatePositionedLabel(card.transform, "CONFIRM NEW PASSWORD", 14f, -156f, 240f);
            changePwdConfirmInput = CoastalUiFactory.CreateInputField("ConfirmNewPasswordInput", card.transform, sprites.InputFieldBg, font, "Re-enter new password...", string.Empty, 13, 64, out var cfmRect);
            changePwdConfirmInput.contentType = InputField.ContentType.Password;
            cfmRect.anchorMin = new Vector2(0f, 1f);
            cfmRect.anchorMax = new Vector2(1f, 1f);
            cfmRect.pivot = new Vector2(0.5f, 1f);
            cfmRect.anchoredPosition = new Vector2(0f, -174f);
            cfmRect.sizeDelta = new Vector2(-28f, 34f);

            changePwdFeedback = CoastalUiFactory.CreateText("ChangePwdFeedback", card.transform, font, string.Empty, 12, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            changePwdFeedback.rectTransform.anchorMin = new Vector2(0f, 0f);
            changePwdFeedback.rectTransform.anchorMax = new Vector2(1f, 0f);
            changePwdFeedback.rectTransform.pivot = new Vector2(0.5f, 0f);
            changePwdFeedback.rectTransform.anchoredPosition = new Vector2(0f, 56f);
            changePwdFeedback.rectTransform.sizeDelta = new Vector2(-28f, 22f);

            var cancelBtn = CoastalUiFactory.CreateButton("ChangePwdCancelBtn", card.transform, sprites.SlateButton, font, "CANCEL", 12, CoastalUiPixelArt.SelectIceWhite, CloseChangePasswordModal, out var canRect, out changePwdCancelBtnLabel);
            changePwdCancelBtnObj = cancelBtn.gameObject;
            canRect.anchorMin = new Vector2(0f, 0f);
            canRect.anchorMax = new Vector2(0.46f, 0f);
            canRect.pivot = new Vector2(0f, 0f);
            canRect.anchoredPosition = new Vector2(14f, 12f);
            canRect.sizeDelta = new Vector2(-18f, 38f);

            CoastalUiFactory.CreateButton("ChangePwdSaveBtn", card.transform, sprites.TealButton, font, "UPDATE PASSWORD", 12, CoastalUiPixelArt.SelectIceWhite, HandleChangePasswordSubmit, out var savRect, out changePwdSaveBtnLabel);
            savRect.anchorMin = new Vector2(0.50f, 0f);
            savRect.anchorMax = new Vector2(1f, 0f);
            savRect.pivot = new Vector2(1f, 0f);
            savRect.anchoredPosition = new Vector2(-14f, 12f);
            savRect.sizeDelta = new Vector2(-18f, 38f);

            changePwdModalRoot.SetActive(false);
        }

        void OpenChangePasswordModal(bool forced)
        {
            if (session == null || session.CurrentAccount == null || session.CurrentAccount.IsGuest) return;
            changePwdForced = forced;
            if (changePwdCurrentInput != null) changePwdCurrentInput.text = string.Empty;
            if (changePwdNewInput != null) changePwdNewInput.text = string.Empty;
            if (changePwdConfirmInput != null) changePwdConfirmInput.text = string.Empty;
            if (changePwdFeedback != null) changePwdFeedback.text = string.Empty;
            if (changePwdNoticeText != null)
            {
                changePwdNoticeText.text = forced
                    ? GameLocalization.T("An Admin required a password change before continuing.", "Quản trị viên yêu cầu đổi mật khẩu trước khi tiếp tục.")
                    : GameLocalization.T("Enter your current password and choose a new password.", "Nhập mật khẩu hiện tại và chọn mật khẩu mới.");
                changePwdNoticeText.color = forced ? CoastalUiPixelArt.Gold : CoastalUiPixelArt.MutedText;
            }
            if (changePwdCancelBtnObj != null) changePwdCancelBtnObj.SetActive(!forced);
            if (changePwdModalRoot != null) changePwdModalRoot.SetActive(true);
        }

        void CloseChangePasswordModal()
        {
            if (changePwdForced) return;
            if (changePwdModalRoot != null) changePwdModalRoot.SetActive(false);
        }

        void HandleChangePasswordSubmit()
        {
            if (session == null || session.CurrentAccount == null || session.AuthService == null) return;
            string currentPass = changePwdCurrentInput != null ? changePwdCurrentInput.text : string.Empty;
            string newPass = changePwdNewInput != null ? changePwdNewInput.text : string.Empty;
            string confirm = changePwdConfirmInput != null ? changePwdConfirmInput.text : string.Empty;

            if (!string.Equals(newPass, confirm, StringComparison.Ordinal))
            {
                if (changePwdFeedback != null)
                {
                    changePwdFeedback.text = GameLocalization.T("New passwords do not match.", "Mật khẩu mới không khớp.");
                    changePwdFeedback.color = CoastalUiPixelArt.CoralLight;
                }
                return;
            }

            var res = session.AuthService.ChangePassword(session.CurrentAccount.AccountId, currentPass, newPass);
            if (!res.Success)
            {
                if (changePwdFeedback != null)
                {
                    changePwdFeedback.text = res.Message;
                    changePwdFeedback.color = CoastalUiPixelArt.CoralLight;
                }
                return;
            }

            changePwdForced = false;
            if (changePwdModalRoot != null) changePwdModalRoot.SetActive(false);
            if (selectFeedback != null)
            {
                selectFeedback.text = GameLocalization.T("Password updated successfully.", "Cập nhật mật khẩu thành công.");
                selectFeedback.color = CoastalUiPixelArt.MintFoam;
            }
        }

        // =====================================================================
        // STARDEW VALLEY CHARACTER CREATOR VIEW
        // =====================================================================
        void BuildCreatorView(Transform parent)
        {
            creatorRoot = CoastalUiFactory.CreatePanel("CreatorWindow", parent, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 1080f, 624f);

            AddTopClasp(creatorRoot.transform);
            var creatorHeader = AddHeader(creatorRoot.transform, "CREATE TRAVELER", true, HandleCreatorBack, out creatorTitleLabel);

            CoastalUiFactory.CreateButton("LanguageToggleBtn", creatorHeader.transform, sprites.SilverButton, font, GameLocalization.T("EN / VI", "VI / EN"), 11, CoastalUiPixelArt.InkOutline, GameLocalization.ToggleLanguage, out var cLangRect, out creatorLangToggleLabel);
            cLangRect.anchorMin = new Vector2(1f, 0.5f);
            cLangRect.anchorMax = new Vector2(1f, 0.5f);
            cLangRect.pivot = new Vector2(1f, 0.5f);
            cLangRect.anchoredPosition = new Vector2(-46f, 0f);
            cLangRect.sizeDelta = new Vector2(74f, 28f);

            // LEFT PANE: LIVE PREVIEW STAGE
            var leftPane = CoastalUiFactory.CreatePanel("LeftPreviewPane", creatorRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var leftRect);
            leftRect.anchorMin = new Vector2(0f, 0f);
            leftRect.anchorMax = new Vector2(0f, 1f);
            leftRect.offsetMin = new Vector2(18f, 18f);
            leftRect.offsetMax = new Vector2(368f, -66f);

            prevHdrLabel = CoastalUiFactory.CreateText("PrevHdr", leftPane.transform, font, "TRAVELER PREVIEW", 13, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            prevHdrLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            prevHdrLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            prevHdrLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            prevHdrLabel.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            prevHdrLabel.rectTransform.sizeDelta = new Vector2(-16f, 24f);

            var stage = CoastalUiFactory.CreatePanel("PreviewStage", leftPane.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var stageRect);
            stageRect.anchorMin = new Vector2(0f, 1f);
            stageRect.anchorMax = new Vector2(1f, 1f);
            stageRect.pivot = new Vector2(0.5f, 1f);
            stageRect.anchoredPosition = new Vector2(0f, -38f);
            stageRect.sizeDelta = new Vector2(-32f, 290f);

            // Wooden pedestal strip under feet
            var ped = CoastalUiFactory.CreatePanel("Pedestal", stage.transform, sprites.SolidWhite, Image.Type.Simple, false, out var pedRect);
            ped.GetComponent<Image>().color = CoastalUiPixelArt.TimberMid;
            pedRect.anchorMin = new Vector2(0.18f, 0.08f);
            pedRect.anchorMax = new Vector2(0.82f, 0.14f);
            pedRect.offsetMin = Vector2.zero;
            pedRect.offsetMax = Vector2.zero;

            var pImgGo = CoastalUiFactory.CreatePanel("PreviewSprite", stage.transform, sprites.SolidWhite, Image.Type.Simple, false, out var pImgRect);
            previewImage = pImgGo.GetComponent<Image>();
            previewImage.preserveAspect = true;
            pImgRect.anchorMin = new Vector2(0.18f, 0.12f);
            pImgRect.anchorMax = new Vector2(0.82f, 0.94f);
            pImgRect.offsetMin = Vector2.zero;
            pImgRect.offsetMax = Vector2.zero;

            // Turn / Idle / Walk row
            float btnY = -340f;
            CreateSmallBtn(leftPane.transform, "< TURN", 16f, btnY, 72f, 34f, sprites.SlateButton, () => RotatePreview(-1), out turnLeftBtnLabel);
            idleBtnImg = CreateSmallBtn(leftPane.transform, "IDLE", 96f, btnY, 72f, 34f, sprites.TealButton, () => SetPreviewWalk(false), out idleBtnLabel).GetComponent<Image>();
            walkBtnImg = CreateSmallBtn(leftPane.transform, "WALK", 176f, btnY, 72f, 34f, sprites.SlateButton, () => SetPreviewWalk(true), out walkBtnLabel).GetComponent<Image>();
            CreateSmallBtn(leftPane.transform, "TURN >", 256f, btnY, 76f, 34f, sprites.SlateButton, () => RotatePreview(1), out turnRightBtnLabel);

            // Randomize button
            var rndBtn = CoastalUiFactory.CreateButton("RandomizeBtn", leftPane.transform, sprites.SilverButton, font, "RANDOMIZE LOOK", 13, CoastalUiPixelArt.SelectIceWhite, HandleRandomize, out var rndRect, out randomizeBtnLabel);
            rndRect.anchorMin = new Vector2(0f, 1f);
            rndRect.anchorMax = new Vector2(1f, 1f);
            rndRect.pivot = new Vector2(0.5f, 1f);
            rndRect.anchoredPosition = new Vector2(0f, -386f);
            rndRect.sizeDelta = new Vector2(-32f, 38f);

            previewStatusText = CoastalUiFactory.CreateText("PrevStatus", leftPane.transform, font, "Facing: South (Front)\n32x48 Procedural Sprite", 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
            previewStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            previewStatusText.rectTransform.anchorMax = new Vector2(1f, 0f);
            previewStatusText.rectTransform.pivot = new Vector2(0.5f, 0f);
            previewStatusText.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            previewStatusText.rectTransform.sizeDelta = new Vector2(-20f, 44f);

            // RIGHT PANE: STARDEW CUSTOMIZATION CONTROLS
            var rightPane = CoastalUiFactory.CreatePanel("RightCustomizePane", creatorRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var rightRect);
            rightRect.anchorMin = new Vector2(0f, 0f);
            rightRect.anchorMax = new Vector2(1f, 1f);
            rightRect.offsetMin = new Vector2(382f, 18f);
            rightRect.offsetMax = new Vector2(-18f, -66f);

            // Row 1: Name + Body Type
            travelerNameFieldLabel = CreatePositionedLabel(rightPane.transform, "TRAVELER NAME", 18f, -12f, 220f);
            creatorNameInput = CoastalUiFactory.CreateInputField("CreatorNameInput", rightPane.transform, sprites.InputFieldBg, font, "Enter name (2-16 chars)...", "Aria", 13, 16, out var nRect);
            nRect.anchorMin = new Vector2(0f, 1f);
            nRect.anchorMax = new Vector2(0f, 1f);
            nRect.pivot = new Vector2(0f, 1f);
            nRect.anchoredPosition = new Vector2(18f, -32f);
            nRect.sizeDelta = new Vector2(340f, 34f);

            bodyTypeFieldLabel = CreatePositionedLabel(rightPane.transform, "BODY TYPE", 380f, -12f, 200f);
            bodyABtnImg = CreateSmallBtn(rightPane.transform, "Standard", 380f, -32f, 132f, 34f, sprites.TealButton, () => SetBodyType(0), out bodyABtnLabel).GetComponent<Image>();
            bodyBBtnImg = CreateSmallBtn(rightPane.transform, "Slim", 522f, -32f, 132f, 34f, sprites.SlateButton, () => SetBodyType(1), out bodyBBtnLabel).GetComponent<Image>();

            // Row 2: Skin Tone Swatches (10)
            skinToneFieldLabel = CreatePositionedLabel(rightPane.transform, "SKIN TONE", 18f, -78f, 100f);
            for (int i = 0; i < CharacterAppearanceData.SkinToneCount; i++)
            {
                int captured = i;
                float sx = 122f + i * 53f;
                var borderObj = CoastalUiFactory.CreatePanel($"SkinBorder_{i}", rightPane.transform, sprites.SolidWhite, Image.Type.Simple, false, out var bRect);
                skinBorders[i] = borderObj.GetComponent<Image>();
                bRect.anchorMin = new Vector2(0f, 1f);
                bRect.anchorMax = new Vector2(0f, 1f);
                bRect.pivot = new Vector2(0f, 1f);
                bRect.anchoredPosition = new Vector2(sx, -74f);
                bRect.sizeDelta = new Vector2(44f, 28f);

                var swBtn = CoastalUiFactory.CreateButton($"SkinBtn_{i}", borderObj.transform, sprites.SolidWhite, font, string.Empty, 10, Color.white, () => SetSkinTone(captured), out var swRect, out _);
                swBtn.GetComponent<Image>().color = CharacterAppearanceData.SkinBaseTones[i];
                CoastalUiFactory.Stretch(swRect, 3f, 3f, 3f, 3f);
            }

            // Rows 3..6: 2x4 Style Selectors
            hairValueText   = CreatePartSelector(rightPane.transform, "HAIR STYLE", 18f, -114f, () => StepPart(0, -1), () => StepPart(0, 1), out hairFieldLabel);
            eyeValueText    = CreatePartSelector(rightPane.transform, "EYE STYLE", 346f, -114f, () => StepPart(1, -1), () => StepPart(1, 1), out eyeFieldLabel);
            shirtValueText  = CreatePartSelector(rightPane.transform, "SHIRT", 18f, -166f, () => StepPart(2, -1), () => StepPart(2, 1), out shirtFieldLabel);
            pantsValueText  = CreatePartSelector(rightPane.transform, "PANTS", 346f, -166f, () => StepPart(3, -1), () => StepPart(3, 1), out pantsFieldLabel);
            bootsValueText  = CreatePartSelector(rightPane.transform, "BOOTS", 18f, -218f, () => StepPart(4, -1), () => StepPart(4, 1), out bootsFieldLabel);
            hatValueText    = CreatePartSelector(rightPane.transform, "HAT", 346f, -218f, () => StepPart(5, -1), () => StepPart(5, 1), out hatFieldLabel);
            accValueText    = CreatePartSelector(rightPane.transform, "ACCESSORY", 18f, -270f, () => StepPart(6, -1), () => StepPart(6, 1), out accFieldLabel);
            colorTargetText = CreatePartSelector(rightPane.transform, "COLOR PART", 346f, -270f, () => StepColorTarget(-1), () => StepColorTarget(1), out colorPartFieldLabel);

            // Row 7: Stardew Color Picker (Quick Presets + H/S/B Sliders)
            var colorBox = CoastalUiFactory.CreatePanel("ColorPickerBox", rightPane.transform, sprites.RecessedSlot, Image.Type.Sliced, false, out var cBoxRect);
            cBoxRect.anchorMin = new Vector2(0f, 1f);
            cBoxRect.anchorMax = new Vector2(1f, 1f);
            cBoxRect.pivot = new Vector2(0.5f, 1f);
            cBoxRect.anchoredPosition = new Vector2(0f, -326f);
            cBoxRect.sizeDelta = new Vector2(-36f, 146f);

            colorPickerHeader = CoastalUiFactory.CreateText("ColorHdr", colorBox.transform, font, "COLOR PICKER (SHIRT / TUNIC) - PRESETS & HSV SLIDERS", 11, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            colorPickerHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
            colorPickerHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
            colorPickerHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
            colorPickerHeader.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            colorPickerHeader.rectTransform.sizeDelta = new Vector2(-24f, 20f);

            // 10 Quick Preset Color Swatches
            for (int i = 0; i < CharacterAppearanceData.PresetColorSwatches.Length; i++)
            {
                Color32 swatchCol = CharacterAppearanceData.PresetColorSwatches[i];
                var sw = CoastalUiFactory.CreateButton($"Preset_{i}", colorBox.transform, sprites.SolidWhite, font, string.Empty, 10, Color.white, () => ApplyActiveColor(swatchCol, true), out var psRect, out _);
                sw.GetComponent<Image>().color = swatchCol;
                psRect.anchorMin = new Vector2(0f, 1f);
                psRect.anchorMax = new Vector2(0f, 1f);
                psRect.pivot = new Vector2(0f, 1f);
                psRect.anchoredPosition = new Vector2(12f + i * 61f, -30f);
                psRect.sizeDelta = new Vector2(52f, 22f);
            }

            sliderH = CreateHsvSlider(colorBox.transform, "H", -62f, out labelH);
            sliderS = CreateHsvSlider(colorBox.transform, "S", -88f, out labelS);
            sliderV = CreateHsvSlider(colorBox.transform, "B", -114f, out labelV);

            // Bottom feedback & Back / Create buttons
            creatorFeedback = CoastalUiFactory.CreateText("CreatorFeedback", rightPane.transform, font, string.Empty, 12, CoastalUiPixelArt.CoralLight, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            creatorFeedback.rectTransform.anchorMin = new Vector2(0f, 0f);
            creatorFeedback.rectTransform.anchorMax = new Vector2(1f, 0f);
            creatorFeedback.rectTransform.pivot = new Vector2(0.5f, 0f);
            creatorFeedback.rectTransform.anchoredPosition = new Vector2(0f, 52f);
            creatorFeedback.rectTransform.sizeDelta = new Vector2(-36f, 22f);

            CoastalUiFactory.CreateButton("BackBtn", rightPane.transform, sprites.SlateButton, font, "< BACK", 13, CoastalUiPixelArt.SelectIceWhite, HandleCreatorBack, out var backRect, out creatorBackBtnLabel);
            backRect.anchorMin = new Vector2(0f, 0f);
            backRect.anchorMax = new Vector2(0f, 0f);
            backRect.pivot = new Vector2(0f, 0f);
            backRect.anchoredPosition = new Vector2(18f, 12f);
            backRect.sizeDelta = new Vector2(160f, 38f);

            CoastalUiFactory.CreateButton("CreateSaveBtn", rightPane.transform, sprites.TealButton, font, "CREATE TRAVELER", 14, CoastalUiPixelArt.SelectIceWhite, HandleSaveCreatedCharacter, out var saveRect, out creatorSaveBtnLabel);
            saveRect.anchorMin = new Vector2(1f, 0f);
            saveRect.anchorMax = new Vector2(1f, 0f);
            saveRect.pivot = new Vector2(1f, 0f);
            saveRect.anchoredPosition = new Vector2(-18f, 12f);
            saveRect.sizeDelta = new Vector2(260f, 38f);
        }

        Slider CreateHsvSlider(Transform parent, string tag, float yOffset, out Text valueLabel)
        {
            var lbl = CoastalUiFactory.CreateText("Lbl_" + tag, parent, font, tag, 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(14f, yOffset);
            lbl.rectTransform.sizeDelta = new Vector2(22f, 20f);

            var sliderGo = new GameObject("Slider_" + tag);
            sliderGo.transform.SetParent(parent, false);
            var sRect = sliderGo.AddComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(1f, 1f);
            sRect.pivot = new Vector2(0.5f, 1f);
            sRect.anchoredPosition = new Vector2(-14f, yOffset - 2f);
            sRect.sizeDelta = new Vector2(-108f, 16f);

            var bg = CoastalUiFactory.CreatePanel("Bg", sliderGo.transform, sprites.SolidWhite, Image.Type.Simple, false, out var bgR);
            bg.GetComponent<Image>().color = CoastalUiPixelArt.SlateNavyDeep;
            CoastalUiFactory.Stretch(bgR, 0f, 0f, 0f, 0f);

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faR = fillArea.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(faR, 2f, 2f, 2f, 2f);

            var fill = CoastalUiFactory.CreatePanel("Fill", fillArea.transform, sprites.SolidWhite, Image.Type.Simple, false, out var fR);
            fill.GetComponent<Image>().color = tag == "H" ? CoastalUiPixelArt.MidTeal : (tag == "S" ? CoastalUiPixelArt.ManaBlue : CoastalUiPixelArt.SilverHighlight);
            CoastalUiFactory.Stretch(fR, 0f, 0f, 0f, 0f);

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            var haR = handleArea.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(haR, 6f, 0f, 6f, 0f);

            var handle = CoastalUiFactory.CreatePanel("Handle", handleArea.transform, sprites.SolidWhite, Image.Type.Simple, true, out var hR);
            handle.GetComponent<Image>().color = CoastalUiPixelArt.SelectIceWhite;
            hR.sizeDelta = new Vector2(12f, 20f);

            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fR;
            slider.handleRect = hR;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.onValueChanged.AddListener(_ => OnHsvSlidersChanged());

            valueLabel = CoastalUiFactory.CreateText("Val_" + tag, parent, font, "0%", 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleRight, FontStyle.Normal, false, true);
            valueLabel.rectTransform.anchorMin = new Vector2(1f, 1f);
            valueLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            valueLabel.rectTransform.pivot = new Vector2(1f, 1f);
            valueLabel.rectTransform.anchoredPosition = new Vector2(-12f, yOffset);
            valueLabel.rectTransform.sizeDelta = new Vector2(46f, 20f);

            return slider;
        }

        Text CreatePartSelector(Transform parent, string title, float x, float y, Action onPrev, Action onNext, out Text headerLabel)
        {
            headerLabel = CreatePositionedLabel(parent, title, x, y, 220f);
            CreateSmallBtn(parent, "<", x, y - 18f, 34f, 30f, sprites.SlateButton, onPrev, out _);

            var box = CoastalUiFactory.CreatePanel(title + "_Box", parent, sprites.RecessedSlot, Image.Type.Sliced, false, out var bRect);
            bRect.anchorMin = new Vector2(0f, 1f);
            bRect.anchorMax = new Vector2(0f, 1f);
            bRect.pivot = new Vector2(0f, 1f);
            bRect.anchoredPosition = new Vector2(x + 38f, y - 18f);
            bRect.sizeDelta = new Vector2(228f, 30f);

            var valTxt = CoastalUiFactory.CreateText(title + "_Val", box.transform, font, string.Empty, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(valTxt.rectTransform, 4f, 2f, 4f, 2f);

            CreateSmallBtn(parent, ">", x + 270f, y - 18f, 34f, 30f, sprites.SlateButton, onNext, out _);
            return valTxt;
        }

        Button CreateSmallBtn(Transform parent, string text, float x, float y, float w, float h, Sprite sprite, Action onClick, out Text labelText)
        {
            var btn = CoastalUiFactory.CreateButton("Btn_" + text, parent, sprite, font, text, 12, CoastalUiPixelArt.SelectIceWhite, onClick, out var r, out labelText);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return btn;
        }

        Text CreatePositionedLabel(Transform parent, string text, float x, float y, float w)
        {
            var lbl = CoastalUiFactory.CreateText("Lbl_" + text, parent, font, text, 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(x, y);
            lbl.rectTransform.sizeDelta = new Vector2(w, 16f);
            return lbl;
        }

        void AddTopClasp(Transform window)
        {
            var clasp = CoastalUiFactory.CreatePanel("TopDiamondClasp", window, sprites.DiamondClasp, Image.Type.Simple, false, out var r);
            clasp.GetComponent<Image>().preserveAspect = true;
            r.anchorMin = new Vector2(0.5f, 1f);
            r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0f, 6f);
            r.sizeDelta = new Vector2(26f, 26f);
        }

        GameObject AddHeader(Transform window, string titleText, bool showClose, Action onClose, out Text titleLabel)
        {
            var header = CoastalUiFactory.CreatePanel("Header", window, sprites.SilverHeader, Image.Type.Sliced, false, out var hRect);
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -12f);
            hRect.sizeDelta = new Vector2(-24f, 44f);

            titleLabel = CoastalUiFactory.CreateText("Title", header.transform, font, titleText, 19, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(titleLabel.rectTransform, 16f, 2f, 130f, 2f);

            if (showClose)
            {
                CoastalUiFactory.CreateButton("CloseBtn", header.transform, sprites.CloseBadge, font, null, 12, Color.white, onClose, out var cRect, out _);
                cRect.anchorMin = new Vector2(1f, 0.5f);
                cRect.anchorMax = new Vector2(1f, 0.5f);
                cRect.pivot = new Vector2(1f, 0.5f);
                cRect.anchoredPosition = new Vector2(-10f, 0f);
                cRect.sizeDelta = new Vector2(28f, 28f);
            }

            return header;
        }

        static void SetPlaceholder(InputField field, string text)
        {
            if (field != null && field.placeholder is Text ph)
            {
                ph.text = text;
            }
        }

        static string GetColorTargetName(int index)
        {
            string[] arr = GameLocalization.IsVietnamese ? ColorTargetNamesVi : ColorTargetNamesEn;
            return index >= 0 && index < arr.Length ? arr[index] : string.Empty;
        }

        static string GetFacingLabel(int index)
        {
            string[] arr = GameLocalization.IsVietnamese ? FacingLabelsVi : FacingLabelsEn;
            return index >= 0 && index < arr.Length ? arr[index] : string.Empty;
        }

        void RefreshLocalizedTexts()
        {
            string langText = GameLocalization.T("EN / VI", "VI / EN");
            if (selectLangToggleLabel != null) selectLangToggleLabel.text = langText;
            if (creatorLangToggleLabel != null) creatorLangToggleLabel.text = langText;

            // Select view
            if (selectTitleLabel != null) selectTitleLabel.text = GameLocalization.T("SELECT YOUR TRAVELER", "CHỌN NHÂN VẬT CỦA BẠN");
            if (changePasswordBtnLabel != null) changePasswordBtnLabel.text = GameLocalization.T("CHANGE PASSWORD", "ĐỔI MẬT KHẨU");
            if (signOutBtnLabel != null) signOutBtnLabel.text = GameLocalization.T("SIGN OUT", "ĐĂNG XUẤT");
            if (enterLobbyBtnLabel != null) enterLobbyBtnLabel.text = GameLocalization.T("CONTINUE TO LOBBY >", "VÀO SẢNH CHỜ >");

            // Change password modal
            if (changePwdTitleLabel != null) changePwdTitleLabel.text = GameLocalization.T("CHANGE PASSWORD", "ĐỔI MẬT KHẨU");
            if (changePwdCurrentLabel != null) changePwdCurrentLabel.text = GameLocalization.T("CURRENT PASSWORD", "MẬT KHẨU HIỆN TẠI");
            if (changePwdNewLabel != null) changePwdNewLabel.text = GameLocalization.T("NEW PASSWORD", "MẬT KHẨU MỚI");
            if (changePwdConfirmLabel != null) changePwdConfirmLabel.text = GameLocalization.T("CONFIRM NEW PASSWORD", "XÁC NHẬN MẬT KHẨU MỚI");
            SetPlaceholder(changePwdCurrentInput, GameLocalization.T("Enter current password...", "Nhập mật khẩu hiện tại..."));
            SetPlaceholder(changePwdNewInput, GameLocalization.T("Enter new password (min 4 chars)...", "Nhập mật khẩu mới (tối thiểu 4 ký tự)..."));
            SetPlaceholder(changePwdConfirmInput, GameLocalization.T("Re-enter new password...", "Nhập lại mật khẩu mới..."));
            if (changePwdCancelBtnLabel != null) changePwdCancelBtnLabel.text = GameLocalization.T("CANCEL", "HỦY");
            if (changePwdSaveBtnLabel != null) changePwdSaveBtnLabel.text = GameLocalization.T("UPDATE PASSWORD", "CẬP NHẬT MẬT KHẨU");

            // Creator view
            if (creatorTitleLabel != null) creatorTitleLabel.text = GameLocalization.T("CREATE TRAVELER", "TẠO NHÂN VẬT");
            if (prevHdrLabel != null) prevHdrLabel.text = GameLocalization.T("TRAVELER PREVIEW", "XEM TRƯỚC NHÂN VẬT");
            if (turnLeftBtnLabel != null) turnLeftBtnLabel.text = GameLocalization.T("< TURN", "< XOAY");
            if (idleBtnLabel != null) idleBtnLabel.text = GameLocalization.T("IDLE", "ĐỨNG");
            if (walkBtnLabel != null) walkBtnLabel.text = GameLocalization.T("WALK", "ĐI BỘ");
            if (turnRightBtnLabel != null) turnRightBtnLabel.text = GameLocalization.T("TURN >", "XOAY >");
            if (randomizeBtnLabel != null) randomizeBtnLabel.text = GameLocalization.T("RANDOMIZE LOOK", "NGẪU NHIÊN NGOẠI HÌNH");
            if (travelerNameFieldLabel != null) travelerNameFieldLabel.text = GameLocalization.T("TRAVELER NAME", "TÊN NHÂN VẬT");
            SetPlaceholder(creatorNameInput, GameLocalization.T("Enter name (2-16 chars)...", "Nhập tên (2-16 ký tự)..."));
            if (bodyTypeFieldLabel != null) bodyTypeFieldLabel.text = GameLocalization.T("BODY TYPE", "DÁNG NGƯỜI");
            if (bodyABtnLabel != null) bodyABtnLabel.text = GameLocalization.T("Standard", "Tiêu chuẩn");
            if (bodyBBtnLabel != null) bodyBBtnLabel.text = GameLocalization.T("Slim", "Thon gọn");
            if (skinToneFieldLabel != null) skinToneFieldLabel.text = GameLocalization.T("SKIN TONE", "MÀU DA");
            if (hairFieldLabel != null) hairFieldLabel.text = GameLocalization.T("HAIR STYLE", "KIỂU TÓC");
            if (eyeFieldLabel != null) eyeFieldLabel.text = GameLocalization.T("EYE STYLE", "KIỂU MẮT");
            if (shirtFieldLabel != null) shirtFieldLabel.text = GameLocalization.T("SHIRT", "ÁO");
            if (pantsFieldLabel != null) pantsFieldLabel.text = GameLocalization.T("PANTS", "QUẦN");
            if (bootsFieldLabel != null) bootsFieldLabel.text = GameLocalization.T("BOOTS", "GIÀY");
            if (hatFieldLabel != null) hatFieldLabel.text = GameLocalization.T("HAT", "MŨ");
            if (accFieldLabel != null) accFieldLabel.text = GameLocalization.T("ACCESSORY", "PHỤ KIỆN");
            if (colorPartFieldLabel != null) colorPartFieldLabel.text = GameLocalization.T("COLOR PART", "VÙNG TÔ MÀU");
            if (creatorBackBtnLabel != null) creatorBackBtnLabel.text = GameLocalization.T("< BACK", "< QUAY LẠI");
            if (creatorSaveBtnLabel != null) creatorSaveBtnLabel.text = GameLocalization.T("CREATE TRAVELER", "TẠO NHÂN VẬT");
        }

        void ShowSelectView()
        {
            if (selectRoot != null) selectRoot.SetActive(true);
            if (creatorRoot != null) creatorRoot.SetActive(false);
            ReloadCharacters();
        }

        void OpenCreatorForSlot(int slotIdx)
        {
            creatingSlotIndex = slotIdx;
            draftAppearance = CharacterAppearanceData.CreateDefaultTraveler();
            previewFacing = 0;
            previewWalking = false;
            colorTargetIndex = 0;
            if (creatorNameInput != null)
            {
                creatorNameInput.text = session.CurrentAccount != null && !session.CurrentAccount.IsGuest
                    ? session.CurrentAccount.Username
                    : "Traveler";
            }
            if (creatorFeedback != null) creatorFeedback.text = string.Empty;

            if (selectRoot != null) selectRoot.SetActive(false);
            if (creatorRoot != null) creatorRoot.SetActive(true);

            SyncSlidersFromActiveColor();
            RefreshCreatorUiAndPreview();
        }

        void HandleCreatorBack()
        {
            if (loadedCharacters.Count == 0)
            {
                HandleSignOut();
                return;
            }
            ShowSelectView();
        }

        void RotatePreview(int delta)
        {
            previewFacing = (previewFacing + delta + 4) % 4;
            RefreshPreviewFrameOnly();
        }

        void SetPreviewWalk(bool walking)
        {
            previewWalking = walking;
            if (idleBtnImg != null) idleBtnImg.sprite = walking ? sprites.SlateButton : sprites.TealButton;
            if (walkBtnImg != null) walkBtnImg.sprite = walking ? sprites.TealButton : sprites.SlateButton;
            RefreshPreviewFrameOnly();
        }

        void SetBodyType(byte bodyType)
        {
            draftAppearance.BodyType = bodyType;
            RefreshCreatorUiAndPreview();
        }

        void SetSkinTone(int idx)
        {
            draftAppearance.SkinToneIndex = (byte)Mathf.Clamp(idx, 0, CharacterAppearanceData.SkinToneCount - 1);
            RefreshCreatorUiAndPreview();
        }

        void StepPart(int partId, int delta)
        {
            switch (partId)
            {
                case 0: draftAppearance.HairStyle = Wrap(draftAppearance.HairStyle, delta, CharacterAppearanceData.HairStyleCount); break;
                case 1: draftAppearance.EyeStyle = Wrap(draftAppearance.EyeStyle, delta, CharacterAppearanceData.EyeStyleCount); break;
                case 2: draftAppearance.ShirtStyle = Wrap(draftAppearance.ShirtStyle, delta, CharacterAppearanceData.ShirtStyleCount); break;
                case 3: draftAppearance.PantsStyle = Wrap(draftAppearance.PantsStyle, delta, CharacterAppearanceData.PantsStyleCount); break;
                case 4: draftAppearance.BootsStyle = Wrap(draftAppearance.BootsStyle, delta, CharacterAppearanceData.BootsStyleCount); break;
                case 5: draftAppearance.HatStyle = Wrap(draftAppearance.HatStyle, delta, CharacterAppearanceData.HatStyleCount); break;
                case 6: draftAppearance.AccessoryStyle = Wrap(draftAppearance.AccessoryStyle, delta, CharacterAppearanceData.AccessoryStyleCount); break;
            }
            RefreshCreatorUiAndPreview();
        }

        static byte Wrap(byte val, int delta, int count) => (byte)((val + delta + count) % count);

        void StepColorTarget(int delta)
        {
            colorTargetIndex = (colorTargetIndex + delta + ColorTargetNamesEn.Length) % ColorTargetNamesEn.Length;
            SyncSlidersFromActiveColor();
            RefreshCreatorUiLabels();
        }

        Color32 GetActiveColor()
        {
            switch (colorTargetIndex)
            {
                case 0: return draftAppearance.ShirtColor;
                case 1: return draftAppearance.HairColor;
                case 2: return draftAppearance.PantsColor;
                case 3: return draftAppearance.BootsColor;
                case 4: return draftAppearance.HatColor;
                case 5: return draftAppearance.AccessoryColor;
                default: return draftAppearance.EyeColor;
            }
        }

        void ApplyActiveColor(Color32 c, bool updateSliders)
        {
            c.a = 255;
            switch (colorTargetIndex)
            {
                case 0: draftAppearance.ShirtColor = c; break;
                case 1: draftAppearance.HairColor = c; break;
                case 2: draftAppearance.PantsColor = c; break;
                case 3: draftAppearance.BootsColor = c; break;
                case 4: draftAppearance.HatColor = c; break;
                case 5: draftAppearance.AccessoryColor = c; break;
                default: draftAppearance.EyeColor = c; break;
            }

            if (updateSliders) SyncSlidersFromActiveColor();
            RefreshCreatorUiAndPreview();
        }

        void SyncSlidersFromActiveColor()
        {
            if (sliderH == null || sliderS == null || sliderV == null) return;
            suppressSliderCallbacks = true;
            Color.RGBToHSV(GetActiveColor(), out float h, out float s, out float v);
            sliderH.value = h;
            sliderS.value = s;
            sliderV.value = v;
            UpdateHsvValueLabels(h, s, v);
            suppressSliderCallbacks = false;
        }

        void OnHsvSlidersChanged()
        {
            if (suppressSliderCallbacks) return;
            float h = sliderH.value;
            float s = sliderS.value;
            float v = sliderV.value;
            UpdateHsvValueLabels(h, s, v);
            Color rgb = Color.HSVToRGB(h, s, v);
            var c32 = new Color32(
                (byte)Mathf.RoundToInt(rgb.r * 255f),
                (byte)Mathf.RoundToInt(rgb.g * 255f),
                (byte)Mathf.RoundToInt(rgb.b * 255f),
                255);
            ApplyActiveColor(c32, false);
        }

        void UpdateHsvValueLabels(float h, float s, float v)
        {
            if (labelH != null) labelH.text = $"{Mathf.RoundToInt(h * 360f)}";
            if (labelS != null) labelS.text = $"{Mathf.RoundToInt(s * 100f)}%";
            if (labelV != null) labelV.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        void HandleRandomize()
        {
            draftAppearance = CharacterAppearanceData.CreateRandom(Environment.TickCount ^ UnityEngine.Random.Range(1, 999999));
            SyncSlidersFromActiveColor();
            RefreshCreatorUiAndPreview();
        }

        void RefreshCreatorUiAndPreview()
        {
            liveDraftSprites?.Dispose();
            liveDraftSprites = TravelerSpriteComposer.BuildSpriteSet(draftAppearance);
            RefreshPreviewFrameOnly();
            RefreshCreatorUiLabels();
        }

        void RefreshPreviewFrameOnly()
        {
            if (liveDraftSprites != null && previewImage != null)
            {
                int idx = previewFacing * 3;
                if (idx >= 0 && idx < liveDraftSprites.WalkFrames.Length)
                {
                    previewImage.sprite = liveDraftSprites.WalkFrames[idx];
                }
            }
            if (previewStatusText != null)
            {
                previewStatusText.text = GameLocalization.TF("Facing: {0}\n32x48 Procedural Sprite", "Hướng: {0}\nSprite 32x48 Thủ Công", GetFacingLabel(previewFacing));
            }
        }

        void RefreshCreatorUiLabels()
        {
            if (bodyABtnImg != null) bodyABtnImg.sprite = draftAppearance.BodyType == 0 ? sprites.TealButton : sprites.SlateButton;
            if (bodyBBtnImg != null) bodyBBtnImg.sprite = draftAppearance.BodyType == 1 ? sprites.TealButton : sprites.SlateButton;

            for (int i = 0; i < skinBorders.Length; i++)
            {
                if (skinBorders[i] != null)
                {
                    skinBorders[i].color = i == draftAppearance.SkinToneIndex ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.InkOutline;
                }
            }

            if (hairValueText != null) hairValueText.text = $"{draftAppearance.HairStyle + 1:00}/{CharacterAppearanceData.HairStyleCount} {CharacterAppearanceData.HairStyleNames[draftAppearance.HairStyle]}";
            if (eyeValueText != null) eyeValueText.text = $"{draftAppearance.EyeStyle + 1:00}/{CharacterAppearanceData.EyeStyleCount} {CharacterAppearanceData.EyeStyleNames[draftAppearance.EyeStyle]}";
            if (shirtValueText != null) shirtValueText.text = $"{draftAppearance.ShirtStyle + 1:00}/{CharacterAppearanceData.ShirtStyleCount} {CharacterAppearanceData.ShirtStyleNames[draftAppearance.ShirtStyle]}";
            if (pantsValueText != null) pantsValueText.text = $"{draftAppearance.PantsStyle + 1:00}/{CharacterAppearanceData.PantsStyleCount} {CharacterAppearanceData.PantsStyleNames[draftAppearance.PantsStyle]}";
            if (bootsValueText != null) bootsValueText.text = $"{draftAppearance.BootsStyle + 1:00}/{CharacterAppearanceData.BootsStyleCount} {CharacterAppearanceData.BootsStyleNames[draftAppearance.BootsStyle]}";
            if (hatValueText != null) hatValueText.text = $"{draftAppearance.HatStyle + 1:00}/{CharacterAppearanceData.HatStyleCount} {CharacterAppearanceData.HatStyleNames[draftAppearance.HatStyle]}";
            if (accValueText != null) accValueText.text = $"{draftAppearance.AccessoryStyle + 1:00}/{CharacterAppearanceData.AccessoryStyleCount} {CharacterAppearanceData.AccessoryStyleNames[draftAppearance.AccessoryStyle]}";
            string targetName = GetColorTargetName(colorTargetIndex);
            if (colorTargetText != null) colorTargetText.text = targetName;
            if (colorPickerHeader != null)
            {
                colorPickerHeader.text = GameLocalization.TF(
                    "COLOR PICKER ({0}) - PRESETS & HSV SLIDERS",
                    "CHỌN MÀU ({0}) - MẪU NHANH & THANH HSV",
                    targetName.ToUpperInvariant());
            }
        }

        void HandleSaveCreatedCharacter()
        {
            string rawName = creatorNameInput != null ? creatorNameInput.text : string.Empty;
            if (!PasswordHasher.ValidateCharacterName(rawName, out string cleanName, out string err))
            {
                if (creatorFeedback != null) creatorFeedback.text = err;
                return;
            }

            var newChar = CharacterSlotData.CreateNew(creatingSlotIndex, cleanName, draftAppearance);
            if (!session.SaveService.SaveCharacter(session.CurrentAccount.AccountId, newChar))
            {
                if (creatorFeedback != null) creatorFeedback.text = GameLocalization.T("Could not save character slot.", "Không thể lưu ô nhân vật.");
                return;
            }

            selectedSlotIndex = creatingSlotIndex;
            session.SetActiveCharacter(newChar);
            session.Transitions.LoadSceneSimple(AppSceneNames.ServerLobby, GameLocalization.TF("Created {0}! Entering Server Lobby...", "Đã tạo {0}! Đang vào Sảnh Máy Chủ...", newChar.DisplayName));
        }
    }
}
