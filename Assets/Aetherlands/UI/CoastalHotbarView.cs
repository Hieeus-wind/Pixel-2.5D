using System;
using Aetherlands.Coast;
using Aetherlands.Economy;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Top-center ornamental 9-slot pixel-art RPG hotbar matching the silver-steel & slate-navy layout:
    /// silver-beveled frame with left/right winged metallic brackets, hanging bottom-center diamond clasp,
    /// 9 dark slate-navy recessed slots with bright ice-white selection frame and outlined stack counts,
    /// fading active item name pill below the hotbar, and compact silver quick-buttons + gold pill at Top-Right.
    /// </summary>
    public sealed class CoastalHotbarView
    {
        const int SlotCount = InventoryModel.HotbarSlotCount;
        const float LabelHoldSeconds = 1.6f;
        const float LabelFadeSeconds = 0.7f;

        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly GameObject rootObj;
        readonly GameObject quickBarObj;
        readonly UnityEngine.UI.Text bagBtnLabel;
        readonly UnityEngine.UI.Text shopBtnLabel;
        readonly UnityEngine.UI.Text tradeBtnLabel;
        readonly UnityEngine.UI.Text roomBtnLabel;
        readonly UnityEngine.UI.Text goldText;
        readonly UnityEngine.UI.Text activeItemLabel;
        readonly CanvasGroup activeItemGroup;
        readonly UnityEngine.UI.Image[] slotIcons = new UnityEngine.UI.Image[SlotCount];
        readonly UnityEngine.UI.Text[] slotCounts = new UnityEngine.UI.Text[SlotCount];
        readonly GameObject[] activeFrames = new GameObject[SlotCount];

        float labelTimer;
        int lastSelectedIndex = -1;
        string lastSelectedItemId;
        int lastGold = -1;

        public GameObject Root => rootObj;

        public CoastalHotbarView(
            Transform canvasRoot,
            CoastalUiSpriteBank spriteBank,
            Font uiFont,
            Action<int> onSlotClicked,
            Action onBagClicked,
            Action onShopClicked,
            Action onTradeClicked,
            Action onRoomClicked)
        {
            sprites = spriteBank;
            font = uiFont;

            // 1. Top-Center Ornamental 9-Slot Hotbar container.
            rootObj = new GameObject("CoastalHotbarRoot");
            rootObj.transform.SetParent(canvasRoot, false);
            var rootRect = rootObj.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopCenter(rootRect, -10f, 588f, 118f);

            // Silver-steel main bar frame (9 slots x 50px + 8 gaps x 3px + 16px padding = 490px).
            const float barW = 494f;
            const float barH = 66f;
            var barGo = CoastalUiFactory.CreatePanel(
                "HotbarFrame",
                rootObj.transform,
                sprites.SilverPanel,
                UnityEngine.UI.Image.Type.Sliced,
                true,
                out var barRect);
            CoastalUiFactory.SetTopCenter(barRect, 0f, barW, barH);

            // Left & Right ornate winged metallic brackets flanking the frame.
            var leftWing = CoastalUiFactory.CreatePanel(
                "LeftWing",
                barGo.transform,
                sprites.HotbarWingLeft,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var lwRect);
            leftWing.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            lwRect.anchorMin = new Vector2(0f, 0.5f);
            lwRect.anchorMax = new Vector2(0f, 0.5f);
            lwRect.pivot = new Vector2(1f, 0.5f);
            lwRect.anchoredPosition = new Vector2(4f, 2f);
            lwRect.sizeDelta = new Vector2(44f, 68f);

            var rightWing = CoastalUiFactory.CreatePanel(
                "RightWing",
                barGo.transform,
                sprites.HotbarWingRight,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var rwRect);
            rightWing.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            rwRect.anchorMin = new Vector2(1f, 0.5f);
            rwRect.anchorMax = new Vector2(1f, 0.5f);
            rwRect.pivot = new Vector2(0f, 0.5f);
            rwRect.anchoredPosition = new Vector2(-4f, 2f);
            rwRect.sizeDelta = new Vector2(44f, 68f);

            // Hanging silver diamond clasp at bottom-center of the hotbar.
            var claspGo = CoastalUiFactory.CreatePanel(
                "BottomDiamondClasp",
                barGo.transform,
                sprites.DiamondClasp,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var claspRect);
            claspGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 0f);
            claspRect.anchorMax = new Vector2(0.5f, 0f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, -10f);
            claspRect.sizeDelta = new Vector2(26f, 26f);

            // Nine recessed dark slate-navy slots inside the silver frame.
            var slotsRow = new GameObject("SlotsRow");
            slotsRow.transform.SetParent(barGo.transform, false);
            var slotsRowRect = slotsRow.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(slotsRowRect, 10f, 8f, 10f, 8f);

            var slotsLayout = slotsRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            slotsLayout.spacing = 3f;
            slotsLayout.childAlignment = TextAnchor.MiddleCenter;
            slotsLayout.childControlWidth = false;
            slotsLayout.childControlHeight = false;
            slotsLayout.childForceExpandWidth = false;
            slotsLayout.childForceExpandHeight = false;

            for (int i = 0; i < SlotCount; i++)
            {
                int slotIndex = i;
                var btn = CoastalUiFactory.CreateButton(
                    "HotbarSlot_" + (i + 1),
                    slotsRow.transform,
                    sprites.RecessedSlot,
                    font,
                    null,
                    12,
                    Color.white,
                    () => onSlotClicked?.Invoke(slotIndex),
                    out var slotRect,
                    out _);
                slotRect.sizeDelta = new Vector2(50f, 50f);

                // Item icon.
                var iconGo = CoastalUiFactory.CreatePanel("Icon", btn.transform, null, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
                var iconImg = iconGo.GetComponent<UnityEngine.UI.Image>();
                iconImg.preserveAspect = true;
                iconImg.enabled = false;
                CoastalUiFactory.Stretch(iconRect, 7f, 7f, 7f, 7f);
                slotIcons[i] = iconImg;

                // Subtle key number badge (top-left).
                var keyText = CoastalUiFactory.CreateText("KeyBadge", btn.transform, font, (i + 1).ToString(), 10, CoastalUiPixelArt.MutedText, TextAnchor.UpperLeft, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
                CoastalUiFactory.Stretch(keyText.rectTransform, 5f, 4f, 4f, 3f);

                // Crisp outlined stack count (bottom-right).
                var countText = CoastalUiFactory.CreateText("Count", btn.transform, font, string.Empty, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.LowerRight, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
                CoastalUiFactory.Stretch(countText.rectTransform, 4f, 3f, 5f, 4f);
                slotCounts[i] = countText;

                // Bright ice-white active selection border overlay with corner ticks.
                var activeGo = CoastalUiFactory.CreatePanel("ActiveFrame", btn.transform, sprites.ActiveSlotFrame, UnityEngine.UI.Image.Type.Sliced, false, out var activeRect);
                CoastalUiFactory.Stretch(activeRect, -2f, -2f, -2f, -2f);
                activeGo.SetActive(false);
                activeFrames[i] = activeGo;
            }

            // Compact fading active item name pill cleanly below the hotbar & diamond clasp.
            var labelBg = CoastalUiFactory.CreatePanel("ActiveItemBadge", rootObj.transform, sprites.SilverHeader, UnityEngine.UI.Image.Type.Sliced, false, out var labelBgRect);
            CoastalUiFactory.SetTopCenter(labelBgRect, -86f, 224f, 24f);
            activeItemGroup = labelBg.AddComponent<CanvasGroup>();
            activeItemGroup.alpha = 0f;
            activeItemGroup.blocksRaycasts = false;
            activeItemGroup.interactable = false;

            activeItemLabel = CoastalUiFactory.CreateText("ActiveItemLabel", labelBg.transform, font, string.Empty, 13, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(activeItemLabel.rectTransform, 8f, 1f, 8f, 1f);

            // 2. Top-Right compact silver quick-buttons ([I] Bag, [B] Shop, [T] Trade, [M] Room) + Gold readout.
            quickBarObj = new GameObject("CoastalTopRightQuickBar");
            quickBarObj.transform.SetParent(canvasRoot, false);
            var quickRect = quickBarObj.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopRight(quickRect, -12f, -10f, 166f, 82f);

            var gridGo = new GameObject("QuickButtonsGrid");
            gridGo.transform.SetParent(quickBarObj.transform, false);
            var gridRect = gridGo.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopRight(gridRect, 0f, 0f, 166f, 52f);

            var grid = gridGo.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = new Vector2(81f, 24f);
            grid.spacing = new Vector2(4f, 4f);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            CoastalUiFactory.CreateButton("BagBtn", gridGo.transform, sprites.SilverButton, font, "[I] Bag", 11, CoastalUiPixelArt.InkOutline, onBagClicked, out _, out bagBtnLabel);
            CoastalUiFactory.CreateButton("ShopBtn", gridGo.transform, sprites.SilverButton, font, "[B] Shop", 11, CoastalUiPixelArt.InkOutline, onShopClicked, out _, out shopBtnLabel);
            CoastalUiFactory.CreateButton("TradeBtn", gridGo.transform, sprites.SilverButton, font, "[T] Trade", 11, CoastalUiPixelArt.InkOutline, onTradeClicked, out _, out tradeBtnLabel);
            CoastalUiFactory.CreateButton("RoomBtn", gridGo.transform, sprites.SilverButton, font, "[M] Room", 11, CoastalUiPixelArt.InkOutline, onRoomClicked, out _, out roomBtnLabel);
            RefreshLocalization(null);

            // Compact dark slate-navy gold pill beneath the quick buttons.
            var goldCard = CoastalUiFactory.CreatePanel("GoldPill", quickBarObj.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var goldRect);
            CoastalUiFactory.SetTopRight(goldRect, 0f, -56f, 108f, 24f);

            var coinGo = CoastalUiFactory.CreatePanel("CoinIcon", goldCard.transform, sprites.DollarCoinIcon, UnityEngine.UI.Image.Type.Simple, false, out var coinRect);
            coinGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            coinRect.anchorMin = new Vector2(0f, 0.5f);
            coinRect.anchorMax = new Vector2(0f, 0.5f);
            coinRect.pivot = new Vector2(0f, 0.5f);
            coinRect.anchoredPosition = new Vector2(6f, 0f);
            coinRect.sizeDelta = new Vector2(16f, 16f);

            goldText = CoastalUiFactory.CreateText("GoldValue", goldCard.transform, font, "0", 12, CoastalUiPixelArt.LanternGlow, TextAnchor.MiddleRight, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            goldText.rectTransform.anchorMin = new Vector2(0f, 0f);
            goldText.rectTransform.anchorMax = new Vector2(1f, 1f);
            goldText.rectTransform.offsetMin = new Vector2(24f, 1f);
            goldText.rectTransform.offsetMax = new Vector2(-8f, -1f);
        }

        public void SetVisible(bool visible)
        {
            if (rootObj.activeSelf != visible)
            {
                rootObj.SetActive(visible);
            }
            if (quickBarObj.activeSelf != visible)
            {
                quickBarObj.SetActive(visible);
            }
        }

        public void RefreshLocalization(PlayerInventory inventory)
        {
            if (bagBtnLabel != null) bagBtnLabel.text = GameLocalization.T("[I] Bag", "[I] Túi");
            if (shopBtnLabel != null) shopBtnLabel.text = GameLocalization.T("[B] Shop", "[B] Chợ");
            if (tradeBtnLabel != null) tradeBtnLabel.text = GameLocalization.T("[T] Trade", "[T] Giao dịch");
            if (roomBtnLabel != null) roomBtnLabel.text = GameLocalization.T("[M] Room", "[M] Phòng");

            if (labelTimer > 0f && inventory != null)
            {
                inventory.EnsureInitialized();
                InventorySlot selectedSlot = inventory.Model.SelectedHotbarSlot;
                if (!selectedSlot.IsEmpty && inventory.Catalog != null && inventory.Catalog.TryGetSpec(selectedSlot.ItemId, out ItemSpec spec))
                {
                    activeItemLabel.text = GameLocalization.GetItemName(spec.Id, spec.DisplayName);
                }
            }
        }

        public void Refresh(PlayerInventory inventory, bool triggerLabelPopup = false)
        {
            if (inventory == null) return;
            inventory.EnsureInitialized();
            InventoryModel model = inventory.Model;
            ItemCatalog catalog = inventory.Catalog;

            if (model.Gold != lastGold)
            {
                lastGold = model.Gold;
                goldText.text = lastGold.ToString("N0");
            }

            int selected = model.SelectedHotbarIndex;
            for (int i = 0; i < SlotCount; i++)
            {
                InventorySlot slot = model.GetSlot(i);
                bool hasItem = !slot.IsEmpty;
                if (hasItem)
                {
                    slotIcons[i].sprite = sprites.GetItemIcon(slot.ItemId);
                    slotIcons[i].enabled = slotIcons[i].sprite != null;
                    slotCounts[i].text = slot.Count > 1 ? slot.Count.ToString() : string.Empty;
                }
                else
                {
                    slotIcons[i].enabled = false;
                    slotCounts[i].text = string.Empty;
                }

                bool isSelected = i == selected;
                if (activeFrames[i].activeSelf != isSelected)
                {
                    activeFrames[i].SetActive(isSelected);
                }
            }

            InventorySlot selectedSlot = model.SelectedHotbarSlot;
            string currentId = selectedSlot.IsEmpty ? string.Empty : selectedSlot.ItemId;
            if (triggerLabelPopup || selected != lastSelectedIndex || currentId != lastSelectedItemId)
            {
                lastSelectedIndex = selected;
                lastSelectedItemId = currentId;

                if (!selectedSlot.IsEmpty && catalog != null && catalog.TryGetSpec(selectedSlot.ItemId, out ItemSpec spec))
                {
                    ShowActiveItemLabel(GameLocalization.GetItemName(spec.Id, spec.DisplayName));
                }
                else
                {
                    labelTimer = 0f;
                    activeItemGroup.alpha = 0f;
                }
            }
        }

        public void ShowActiveItemLabel(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                labelTimer = 0f;
                activeItemGroup.alpha = 0f;
                return;
            }

            activeItemLabel.text = text;
            labelTimer = LabelHoldSeconds + LabelFadeSeconds;
            activeItemGroup.alpha = 1f;
        }

        public void TickFade(float deltaTime)
        {
            if (labelTimer <= 0f) return;
            labelTimer -= deltaTime;
            if (labelTimer <= 0f)
            {
                labelTimer = 0f;
                activeItemGroup.alpha = 0f;
            }
            else if (labelTimer < LabelFadeSeconds)
            {
                activeItemGroup.alpha = Mathf.Clamp01(labelTimer / LabelFadeSeconds);
            }
            else if (activeItemGroup.alpha < 1f)
            {
                activeItemGroup.alpha = 1f;
            }
        }
    }
}
