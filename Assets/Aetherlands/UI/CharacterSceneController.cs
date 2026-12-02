using System;
using System.Collections.Generic;
using Aetherlands.AppFlow;
using Aetherlands.Character;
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
        static readonly string[] ColorTargetNames =
        {
            "Shirt / Tunic", "Hair Color", "Pants", "Boots", "Hat", "Accessory", "Eyes"
        };

        static readonly string[] FacingLabels = { "South (Front)", "North (Back)", "East (Right)", "West (Left)" };

        CoastalUiSpriteBank sprites;
        AppSessionRoot session;
        Font font;

        GameObject selectRoot;
        GameObject creatorRoot;

        // Character Select state
        readonly List<CharacterSlotData> loadedCharacters = new List<CharacterSlotData>();
        Transform selectGridParent;
        Text selectAccountHeader;
        Text selectFeedback;
        int selectedSlotIndex = -1;

        // Stardew Creator state
        int creatingSlotIndex;
        CharacterAppearanceData draftAppearance = CharacterAppearanceData.CreateDefaultTraveler();
        TravelerSpriteComposer.ComposedSpriteSet liveDraftSprites;
        int previewFacing;
        bool previewWalking;
        float previewWalkTimer;
        int colorTargetIndex;
        bool suppressSliderCallbacks;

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
            ReloadCharacters();

            if (loadedCharacters.Count == 0)
            {
                OpenCreatorForSlot(0);
            }
            else
            {
                ShowSelectView();
            }
        }

        void OnDestroy()
        {
            liveDraftSprites?.Dispose();
            sprites?.Dispose();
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
        }

        // =====================================================================
        // CHARACTER SELECT VIEW (4 SLOTS)
        // =====================================================================
        void BuildSelectView(Transform parent)
        {
            selectRoot = CoastalUiFactory.CreatePanel("SelectWindow", parent, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 1020f, 560f);

            AddTopClasp(selectRoot.transform);
            var header = AddHeader(selectRoot.transform, "SELECT YOUR TRAVELER", false, null);
            selectAccountHeader = CoastalUiFactory.CreateText("AccountTag", header.transform, font, string.Empty, 12, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleRight, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(selectAccountHeader.rectTransform, 16f, 2f, 18f, 2f);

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

            CoastalUiFactory.CreateButton("SignOutBtn", selectRoot.transform, sprites.SlateButton, font, "SIGN OUT", 13, CoastalUiPixelArt.SelectIceWhite, HandleSignOut, out var soRect, out _);
            soRect.anchorMin = new Vector2(1f, 0f);
            soRect.anchorMax = new Vector2(1f, 0f);
            soRect.pivot = new Vector2(1f, 0f);
            soRect.anchoredPosition = new Vector2(-264f, 18f);
            soRect.sizeDelta = new Vector2(140f, 42f);

            CoastalUiFactory.CreateButton("EnterLobbyBtn", selectRoot.transform, sprites.TealButton, font, "CONTINUE TO LOBBY >", 13, CoastalUiPixelArt.SelectIceWhite, HandleEnterSelectedCharacter, out var goRect, out _);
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

                if (selectAccountHeader != null)
                {
                    selectAccountHeader.text = $"Account: {session.CurrentAccount.Username}";
                }
            }

            if (loadedCharacters.Count > 0 && (selectedSlotIndex < 0 || FindCharacterAtSlot(selectedSlotIndex) == null))
            {
                selectedSlotIndex = loadedCharacters[0].SlotIndex;
            }

            RebuildSelectCards();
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
                    var emptyLbl = CoastalUiFactory.CreateText("EmptyLbl", card.transform, font, $"SLOT {slot + 1}\n\n+ CREATE NEW\nTRAVELER", 14, CoastalUiPixelArt.MutedText, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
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

                    var zoneLbl = CoastalUiFactory.CreateText("Zone", card.transform, font, ZoneRegistry.ResolveDisplayName(data.LastZoneId), 11, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleCenter, FontStyle.Normal, false, true);
                    zoneLbl.rectTransform.anchorMin = new Vector2(0f, 0.10f);
                    zoneLbl.rectTransform.anchorMax = new Vector2(1f, 0.17f);
                    zoneLbl.rectTransform.offsetMin = Vector2.zero;
                    zoneLbl.rectTransform.offsetMax = Vector2.zero;

                    CoastalUiFactory.CreateButton("DeleteBtn", card.transform, sprites.CoralButton, font, "DELETE", 10, CoastalUiPixelArt.SelectIceWhite, () => DeleteCharacter(data), out var delRect, out _);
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
            if (selectFeedback != null) selectFeedback.text = $"Deleted '{data.DisplayName}'.";
        }

        void HandleEnterSelectedCharacter()
        {
            var chosen = FindCharacterAtSlot(selectedSlotIndex);
            if (chosen == null)
            {
                if (selectFeedback != null) selectFeedback.text = "Please select or create a traveler first.";
                return;
            }

            session.SetActiveCharacter(chosen);
            session.Transitions.LoadSceneSimple(AppSceneNames.ServerLobby, $"Entering Server Lobby as {chosen.DisplayName}...");
        }

        void HandleSignOut()
        {
            session.AuthService?.Logout();
            session.SetActiveCharacter(null);
            session.Transitions.LoadSceneSimple(AppSceneNames.Auth, "Signing out...");
        }

        // =====================================================================
        // STARDEW VALLEY CHARACTER CREATOR VIEW
        // =====================================================================
        void BuildCreatorView(Transform parent)
        {
            creatorRoot = CoastalUiFactory.CreatePanel("CreatorWindow", parent, sprites.SilverPanel, Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 1080f, 624f);

            AddTopClasp(creatorRoot.transform);
            AddHeader(creatorRoot.transform, "CREATE TRAVELER", true, HandleCreatorBack);

            // LEFT PANE: LIVE PREVIEW STAGE
            var leftPane = CoastalUiFactory.CreatePanel("LeftPreviewPane", creatorRoot.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var leftRect);
            leftRect.anchorMin = new Vector2(0f, 0f);
            leftRect.anchorMax = new Vector2(0f, 1f);
            leftRect.offsetMin = new Vector2(18f, 18f);
            leftRect.offsetMax = new Vector2(368f, -66f);

            var prevHdr = CoastalUiFactory.CreateText("PrevHdr", leftPane.transform, font, "TRAVELER PREVIEW", 13, CoastalUiPixelArt.SilverHighlight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            prevHdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            prevHdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            prevHdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            prevHdr.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            prevHdr.rectTransform.sizeDelta = new Vector2(-16f, 24f);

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
            CreateSmallBtn(leftPane.transform, "< TURN", 16f, btnY, 72f, 34f, sprites.SlateButton, () => RotatePreview(-1));
            idleBtnImg = CreateSmallBtn(leftPane.transform, "IDLE", 96f, btnY, 72f, 34f, sprites.TealButton, () => SetPreviewWalk(false)).GetComponent<Image>();
            walkBtnImg = CreateSmallBtn(leftPane.transform, "WALK", 176f, btnY, 72f, 34f, sprites.SlateButton, () => SetPreviewWalk(true)).GetComponent<Image>();
            CreateSmallBtn(leftPane.transform, "TURN >", 256f, btnY, 76f, 34f, sprites.SlateButton, () => RotatePreview(1));

            // Randomize button
            var rndBtn = CoastalUiFactory.CreateButton("RandomizeBtn", leftPane.transform, sprites.SilverButton, font, "RANDOMIZE LOOK", 13, CoastalUiPixelArt.SelectIceWhite, HandleRandomize, out var rndRect, out _);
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
            CreatePositionedLabel(rightPane.transform, "TRAVELER NAME", 18f, -12f, 220f);
            creatorNameInput = CoastalUiFactory.CreateInputField("CreatorNameInput", rightPane.transform, sprites.InputFieldBg, font, "Enter name (2-16 chars)...", "Aria", 13, 16, out var nRect);
            nRect.anchorMin = new Vector2(0f, 1f);
            nRect.anchorMax = new Vector2(0f, 1f);
            nRect.pivot = new Vector2(0f, 1f);
            nRect.anchoredPosition = new Vector2(18f, -32f);
            nRect.sizeDelta = new Vector2(340f, 34f);

            CreatePositionedLabel(rightPane.transform, "BODY TYPE", 380f, -12f, 200f);
            bodyABtnImg = CreateSmallBtn(rightPane.transform, "Standard", 380f, -32f, 132f, 34f, sprites.TealButton, () => SetBodyType(0)).GetComponent<Image>();
            bodyBBtnImg = CreateSmallBtn(rightPane.transform, "Slim", 522f, -32f, 132f, 34f, sprites.SlateButton, () => SetBodyType(1)).GetComponent<Image>();

            // Row 2: Skin Tone Swatches (10)
            CreatePositionedLabel(rightPane.transform, "SKIN TONE", 18f, -78f, 100f);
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
            hairValueText  = CreatePartSelector(rightPane.transform, "HAIR STYLE", 18f, -114f, () => StepPart(0, -1), () => StepPart(0, 1));
            eyeValueText   = CreatePartSelector(rightPane.transform, "EYE STYLE", 346f, -114f, () => StepPart(1, -1), () => StepPart(1, 1));
            shirtValueText = CreatePartSelector(rightPane.transform, "SHIRT", 18f, -166f, () => StepPart(2, -1), () => StepPart(2, 1));
            pantsValueText = CreatePartSelector(rightPane.transform, "PANTS", 346f, -166f, () => StepPart(3, -1), () => StepPart(3, 1));
            bootsValueText = CreatePartSelector(rightPane.transform, "BOOTS", 18f, -218f, () => StepPart(4, -1), () => StepPart(4, 1));
            hatValueText   = CreatePartSelector(rightPane.transform, "HAT", 346f, -218f, () => StepPart(5, -1), () => StepPart(5, 1));
            accValueText   = CreatePartSelector(rightPane.transform, "ACCESSORY", 18f, -270f, () => StepPart(6, -1), () => StepPart(6, 1));
            colorTargetText = CreatePartSelector(rightPane.transform, "COLOR PART", 346f, -270f, () => StepColorTarget(-1), () => StepColorTarget(1));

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

            CoastalUiFactory.CreateButton("BackBtn", rightPane.transform, sprites.SlateButton, font, "< BACK", 13, CoastalUiPixelArt.SelectIceWhite, HandleCreatorBack, out var backRect, out _);
            backRect.anchorMin = new Vector2(0f, 0f);
            backRect.anchorMax = new Vector2(0f, 0f);
            backRect.pivot = new Vector2(0f, 0f);
            backRect.anchoredPosition = new Vector2(18f, 12f);
            backRect.sizeDelta = new Vector2(160f, 38f);

            CoastalUiFactory.CreateButton("CreateSaveBtn", rightPane.transform, sprites.TealButton, font, "CREATE TRAVELER", 14, CoastalUiPixelArt.SelectIceWhite, HandleSaveCreatedCharacter, out var saveRect, out _);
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

        Text CreatePartSelector(Transform parent, string title, float x, float y, Action onPrev, Action onNext)
        {
            CreatePositionedLabel(parent, title, x, y, 220f);
            CreateSmallBtn(parent, "<", x, y - 18f, 34f, 30f, sprites.SlateButton, onPrev);

            var box = CoastalUiFactory.CreatePanel(title + "_Box", parent, sprites.RecessedSlot, Image.Type.Sliced, false, out var bRect);
            bRect.anchorMin = new Vector2(0f, 1f);
            bRect.anchorMax = new Vector2(0f, 1f);
            bRect.pivot = new Vector2(0f, 1f);
            bRect.anchoredPosition = new Vector2(x + 38f, y - 18f);
            bRect.sizeDelta = new Vector2(228f, 30f);

            var valTxt = CoastalUiFactory.CreateText(title + "_Val", box.transform, font, string.Empty, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(valTxt.rectTransform, 4f, 2f, 4f, 2f);

            CreateSmallBtn(parent, ">", x + 270f, y - 18f, 34f, 30f, sprites.SlateButton, onNext);
            return valTxt;
        }

        Button CreateSmallBtn(Transform parent, string text, float x, float y, float w, float h, Sprite sprite, Action onClick)
        {
            var btn = CoastalUiFactory.CreateButton("Btn_" + text, parent, sprite, font, text, 12, CoastalUiPixelArt.SelectIceWhite, onClick, out var r, out _);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return btn;
        }

        void CreatePositionedLabel(Transform parent, string text, float x, float y, float w)
        {
            var lbl = CoastalUiFactory.CreateText("Lbl_" + text, parent, font, text, 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            lbl.rectTransform.anchorMax = new Vector2(0f, 1f);
            lbl.rectTransform.pivot = new Vector2(0f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(x, y);
            lbl.rectTransform.sizeDelta = new Vector2(w, 16f);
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

        GameObject AddHeader(Transform window, string titleText, bool showClose, Action onClose)
        {
            var header = CoastalUiFactory.CreatePanel("Header", window, sprites.SilverHeader, Image.Type.Sliced, false, out var hRect);
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -12f);
            hRect.sizeDelta = new Vector2(-24f, 44f);

            var title = CoastalUiFactory.CreateText("Title", header.transform, font, titleText, 19, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(title.rectTransform, 16f, 2f, 48f, 2f);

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
            colorTargetIndex = (colorTargetIndex + delta + ColorTargetNames.Length) % ColorTargetNames.Length;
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
                previewStatusText.text = $"Facing: {FacingLabels[previewFacing]}\n32x48 Procedural Sprite";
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
            if (colorTargetText != null) colorTargetText.text = ColorTargetNames[colorTargetIndex];
            if (colorPickerHeader != null) colorPickerHeader.text = $"COLOR PICKER ({ColorTargetNames[colorTargetIndex].ToUpperInvariant()}) - PRESETS & HSV SLIDERS";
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
                if (creatorFeedback != null) creatorFeedback.text = "Could not save character slot.";
                return;
            }

            selectedSlotIndex = creatingSlotIndex;
            session.SetActiveCharacter(newChar);
            session.Transitions.LoadSceneSimple(AppSceneNames.ServerLobby, $"Created {newChar.DisplayName}! Entering Server Lobby...");
        }
    }
}
