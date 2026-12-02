using System;
using Aetherlands.Economy;
using Aetherlands.Vitals;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Two-Pane Character & Inventory Modal (toggle I / Tab) matching the pixel-art RPG reference:
    /// Left Pane (~236px): Full-Body Traveler Preview, 2x4 Equipment Slots with silhouettes & live
    /// equipped gear icons, ATK/DEF stat boxes, 4 Charm/Accessory slots, and Heart/HP + Lightning/MP + $/Gold footer.
    /// Right Pane (~516px): Top diamond clasp, 4x9 = 36 recessed dark slate-navy slots (Row 0 = Hotbar 0..8,
    /// Rows 1..3 = Backpack 9..35) with click-to-swap/merge, compact tooltip strip + [Use] potion button,
    /// and bottom icon Tab Strip (Bag / Shop / Trade) for seamless modal switching.
    /// </summary>
    public sealed class CoastalInventoryPanel
    {
        const int TotalSlots = InventoryModel.TotalSlotCount;
        const int HotbarCount = InventoryModel.HotbarSlotCount;

        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly GameObject rootObj;

        // Left pane character & stats widgets
        readonly UnityEngine.UI.Image fullBodyImage;
        readonly UnityEngine.UI.Text previewLevelText;
        readonly UnityEngine.UI.Text atkValueText;
        readonly UnityEngine.UI.Text defValueText;
        readonly UnityEngine.UI.Text footerHpText;
        readonly UnityEngine.UI.Text footerManaText;
        readonly UnityEngine.UI.Text footerGoldText;
        readonly UnityEngine.UI.Text footerXpText;

        readonly UnityEngine.UI.Image rodEquipIcon;
        readonly UnityEngine.UI.Image rodEquipSilhouette;
        readonly UnityEngine.UI.Image charmEquipIcon;
        readonly UnityEngine.UI.Image charmEquipSilhouette;
        readonly UnityEngine.UI.Image ringCharmIcon;
        readonly UnityEngine.UI.Image ringCharmSilhouette;

        // Right pane 4x9 inventory slots
        readonly UnityEngine.UI.Image[] slotIcons = new UnityEngine.UI.Image[TotalSlots];
        readonly UnityEngine.UI.Text[] slotCounts = new UnityEngine.UI.Text[TotalSlots];
        readonly GameObject[] slotSelectFrames = new GameObject[TotalSlots];

        // Compact tooltip strip
        readonly UnityEngine.UI.Image detailIcon;
        readonly UnityEngine.UI.Text detailName;
        readonly UnityEngine.UI.Text detailMeta;
        readonly UnityEngine.UI.Text detailDescription;
        readonly UnityEngine.UI.Button useButton;
        readonly Action<int> onUseSlotClicked;

        PlayerInventory boundInventory;
        PlayerVitals boundVitals;
        int selectedSlotIndex = -1;

        public bool IsOpen => rootObj.activeSelf;

        public void SetFullBodySprite(Sprite customFullBody)
        {
            if (fullBodyImage != null && customFullBody != null)
            {
                fullBodyImage.sprite = customFullBody;
            }
        }

        public CoastalInventoryPanel(
            Transform canvasRoot,
            CoastalUiSpriteBank spriteBank,
            Font uiFont,
            Action onCloseClicked,
            Action<int> onUseSlot = null,
            Action onOpenShopTab = null,
            Action onOpenTradeTab = null)
        {
            sprites = spriteBank;
            font = uiFont;
            onUseSlotClicked = onUseSlot;

            // Dimmed full-screen modal backdrop.
            rootObj = CoastalUiFactory.CreatePanel("InventoryModalBackdrop", canvasRoot, sprites.SolidWhite, UnityEngine.UI.Image.Type.Simple, true, out var bgRect);
            rootObj.GetComponent<UnityEngine.UI.Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            // Centered two-pane composite container (760 x 420, shifted slightly down for top-center hotbar clearance).
            var composite = new GameObject("CharacterInventoryWindow");
            composite.transform.SetParent(rootObj.transform, false);
            var compRect = composite.AddComponent<RectTransform>();
            CoastalUiFactory.SetCenter(compRect, 760f, 420f);
            compRect.anchoredPosition = new Vector2(0f, -20f);

            // ==================================================================
            // LEFT PANE (~236px): Character Preview, Equipment, Stats & Footer
            // ==================================================================
            var leftPane = CoastalUiFactory.CreatePanel("CharacterLeftPane", composite.transform, sprites.SilverPanel, UnityEngine.UI.Image.Type.Sliced, true, out var leftRect);
            CoastalUiFactory.SetTopLeft(leftRect, 0f, 0f, 236f, 420f);

            // Full-Body Traveler Preview box (top-left of left pane).
            var previewBox = CoastalUiFactory.CreatePanel("TravelerPreviewBox", leftPane.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var previewRect);
            CoastalUiFactory.SetTopLeft(previewRect, 12f, -14f, 104f, 152f);

            var fullBodyGo = CoastalUiFactory.CreatePanel("TravelerFullBody", previewBox.transform, sprites.TravelerFullBody, UnityEngine.UI.Image.Type.Simple, false, out var bodyRect);
            fullBodyImage = fullBodyGo.GetComponent<UnityEngine.UI.Image>();
            fullBodyGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            CoastalUiFactory.Stretch(bodyRect, 10f, 8f, 10f, 28f);

            var previewLvPill = CoastalUiFactory.CreatePanel("PreviewLevelPill", previewBox.transform, sprites.LevelBadge, UnityEngine.UI.Image.Type.Sliced, false, out var lvPillRect);
            CoastalUiFactory.SetTopLeft(lvPillRect, 7f, -7f, 40f, 20f);

            previewLevelText = CoastalUiFactory.CreateText(
                "PreviewLevel",
                previewLvPill.transform,
                font,
                "Lv.1",
                11,
                CoastalUiPixelArt.LanternGlow,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(previewLevelText.rectTransform, 2f, 0f, 2f, 0f);

            // 2 columns x 4 rows of Equipment Slots (top-right of left pane).
            var equipGridGo = new GameObject("EquipmentGrid");
            equipGridGo.transform.SetParent(leftPane.transform, false);
            var equipGridRect = equipGridGo.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopLeft(equipGridRect, 122f, -14f, 102f, 204f);

            var equipGrid = equipGridGo.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            equipGrid.cellSize = new Vector2(49f, 48f);
            equipGrid.spacing = new Vector2(4f, 4f);
            equipGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            equipGrid.constraintCount = 2;

            CreateEquipSlot(equipGridGo.transform, "EquipHat", sprites.SilhouetteHat, out _, out _);
            CreateEquipSlot(equipGridGo.transform, "EquipTool", sprites.SilhouetteRod, out rodEquipSilhouette, out rodEquipIcon);
            CreateEquipSlot(equipGridGo.transform, "EquipTunic", sprites.SilhouetteTunic, out _, out _);
            CreateEquipSlot(equipGridGo.transform, "EquipCharm", sprites.SilhouetteRing, out charmEquipSilhouette, out charmEquipIcon);
            CreateEquipSlot(equipGridGo.transform, "EquipLegs", sprites.SilhouetteLegs, out _, out _);
            CreateEquipSlot(equipGridGo.transform, "EquipSpare1", sprites.SilhouetteTunic, out _, out _);
            CreateEquipSlot(equipGridGo.transform, "EquipBoots", sprites.SilhouetteBoots, out _, out _);
            CreateEquipSlot(equipGridGo.transform, "EquipSpare2", sprites.SilhouetteBoots, out _, out _);

            // Compact ATK & DEF stat boxes directly under the character preview.
            atkValueText = CreateMiniStatBox(leftPane.transform, "AtkBox", sprites.SwordIcon, 12f, -172f, 50f, 46f, "15");
            defValueText = CreateMiniStatBox(leftPane.transform, "DefBox", sprites.ShieldIcon, 66f, -172f, 50f, 46f, "12");

            // 4 Accessory / Ring / Charm slots row.
            var charmRowGo = new GameObject("AccessoryRow");
            charmRowGo.transform.SetParent(leftPane.transform, false);
            var charmRowRect = charmRowGo.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopLeft(charmRowRect, 12f, -226f, 212f, 48f);

            var charmLayout = charmRowGo.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            charmLayout.spacing = 4f;
            charmLayout.childControlWidth = false;
            charmLayout.childControlHeight = false;

            for (int i = 0; i < 4; i++)
            {
                var slotGo = CreateEquipSlot(charmRowGo.transform, "Accessory_" + i, sprites.SilhouetteRing, out var sil, out var ic);
                slotGo.GetComponent<RectTransform>().sizeDelta = new Vector2(50f, 48f);
                if (i == 0)
                {
                    ringCharmSilhouette = sil;
                    ringCharmIcon = ic;
                }
            }

            // Silver divider bar above the 3 footer stat boxes.
            var divider = CoastalUiFactory.CreatePanel("FooterDivider", leftPane.transform, sprites.SolidWhite, UnityEngine.UI.Image.Type.Simple, false, out var divRect);
            divider.GetComponent<UnityEngine.UI.Image>().color = CoastalUiPixelArt.SilverMid;
            CoastalUiFactory.SetTopLeft(divRect, 10f, -284f, 216f, 3f);

            // Bottom Footer: 3 recessed dark-navy stat boxes side-by-side (Red Heart + HP, Yellow Lightning + MP, Gold $ + Gold).
            footerHpText = CreateFooterStatBox(leftPane.transform, "FooterHp", sprites.HeartIcon, 12f, -294f, 68f, 66f, "100/100");
            footerManaText = CreateFooterStatBox(leftPane.transform, "FooterMana", sprites.LightningIcon, 84f, -294f, 68f, 66f, "60/60");
            footerGoldText = CreateFooterStatBox(leftPane.transform, "FooterGold", sprites.DollarCoinIcon, 156f, -294f, 68f, 66f, "0");

            // Compact Level/XP line beneath the footer boxes.
            var xpStrip = CoastalUiFactory.CreatePanel("FooterXpStrip", leftPane.transform, sprites.SilverHeader, UnityEngine.UI.Image.Type.Sliced, false, out var xpStripRect);
            CoastalUiFactory.SetTopLeft(xpStripRect, 12f, -366f, 212f, 24f);

            footerXpText = CoastalUiFactory.CreateText("FooterXpText", xpStrip.transform, font, "Lv.1  |  XP 0 / 100", 11, CoastalUiPixelArt.XpGreenLight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(footerXpText.rectTransform, 6f, 1f, 6f, 1f);

            // Bottom-center tiny silver diamond accent on Left Pane.
            var leftClasp = CoastalUiFactory.CreatePanel("LeftBottomClasp", leftPane.transform, sprites.DiamondClasp, UnityEngine.UI.Image.Type.Simple, false, out var lcRect);
            leftClasp.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            lcRect.anchorMin = new Vector2(0.5f, 0f);
            lcRect.anchorMax = new Vector2(0.5f, 0f);
            lcRect.pivot = new Vector2(0.5f, 0.5f);
            lcRect.anchoredPosition = new Vector2(0f, 1f);
            lcRect.sizeDelta = new Vector2(18f, 18f);

            // ==================================================================
            // RIGHT PANE (~518px): Top Diamond Clasp, 4x9 Grid, Tooltip, Bottom Tabs
            // ==================================================================
            var rightPane = CoastalUiFactory.CreatePanel("InventoryRightPane", composite.transform, sprites.SilverPanel, UnityEngine.UI.Image.Type.Sliced, true, out var rightRect);
            CoastalUiFactory.SetTopLeft(rightRect, 242f, 0f, 518f, 396f);

            // Crowning silver diamond clasp at top-center of Right Pane (matching reference!).
            var topClasp = CoastalUiFactory.CreatePanel("TopDiamondClasp", rightPane.transform, sprites.DiamondClasp, UnityEngine.UI.Image.Type.Simple, false, out var tcRect);
            topClasp.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            tcRect.anchorMin = new Vector2(0.5f, 1f);
            tcRect.anchorMax = new Vector2(0.5f, 1f);
            tcRect.pivot = new Vector2(0.5f, 0.5f);
            tcRect.anchoredPosition = new Vector2(0f, 9f);
            tcRect.sizeDelta = new Vector2(26f, 26f);

            // Close badge tucked cleanly at top-right corner of Right Pane.
            var closeBtn = CoastalUiFactory.CreateButton("CloseBtn", rightPane.transform, sprites.CloseBadge, font, null, 12, Color.white, onCloseClicked, out var closeRect, out _);
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(6f, 6f);
            closeRect.sizeDelta = new Vector2(24f, 24f);

            // 4 rows x 9 columns = 36 recessed dark-navy slots (Row 0 = Hotbar 0..8, Rows 1..3 = Backpack 9..35).
            var gridGo = new GameObject("InventoryGrid_4x9");
            gridGo.transform.SetParent(rightPane.transform, false);
            var gridRect = gridGo.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopLeft(gridRect, 18f, -16f, 482f, 212f);

            var invGrid = gridGo.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            invGrid.cellSize = new Vector2(50f, 50f);
            invGrid.spacing = new Vector2(4f, 4f);
            invGrid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            invGrid.constraintCount = 9;

            for (int i = 0; i < TotalSlots; i++)
            {
                string keyHint = i < HotbarCount ? (i + 1).ToString() : string.Empty;
                CreateSlotWidget(gridGo.transform, i, keyHint);
            }

            // Compact Item Tooltip Strip below the 4x9 grid with generous top/side padding.
            var tooltipBox = CoastalUiFactory.CreatePanel("TooltipStrip", rightPane.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var tipRect);
            CoastalUiFactory.SetTopLeft(tipRect, 18f, -236f, 482f, 68f);

            var tipIconFrame = CoastalUiFactory.CreatePanel("TipIconFrame", tooltipBox.transform, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out var tipIconFrameRect);
            tipIconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            tipIconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            tipIconFrameRect.pivot = new Vector2(0f, 0.5f);
            tipIconFrameRect.anchoredPosition = new Vector2(10f, 0f);
            tipIconFrameRect.sizeDelta = new Vector2(44f, 44f);

            var tipIconGo = CoastalUiFactory.CreatePanel("TipIcon", tipIconFrame.transform, null, UnityEngine.UI.Image.Type.Simple, false, out var tipIconRect);
            detailIcon = tipIconGo.GetComponent<UnityEngine.UI.Image>();
            detailIcon.preserveAspect = true;
            detailIcon.enabled = false;
            CoastalUiFactory.Stretch(tipIconRect, 5f, 5f, 5f, 5f);

            detailName = CoastalUiFactory.CreateText("DetailName", tooltipBox.transform, font, "Select an Item", 14, CoastalUiPixelArt.SelectIceWhite, TextAnchor.UpperLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.SetTopLeft(detailName.rectTransform, 62f, -9f, 230f, 20f);

            detailMeta = CoastalUiFactory.CreateText(
                "DetailMeta",
                tooltipBox.transform,
                font,
                "36-Slot Pack",
                12,
                CoastalUiPixelArt.LanternGlow,
                TextAnchor.UpperRight,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            detailMeta.rectTransform.anchorMin = new Vector2(1f, 1f);
            detailMeta.rectTransform.anchorMax = new Vector2(1f, 1f);
            detailMeta.rectTransform.pivot = new Vector2(1f, 1f);
            detailMeta.rectTransform.anchoredPosition = new Vector2(-12f, -9f);
            detailMeta.rectTransform.sizeDelta = new Vector2(170f, 20f);

            detailDescription = CoastalUiFactory.CreateText(
                "DetailDescription",
                tooltipBox.transform,
                font,
                "Click one slot then another to swap or merge stacks.",
                12,
                CoastalUiPixelArt.MutedText,
                TextAnchor.UpperLeft,
                FontStyle.Normal,
                true,
                false,
                HorizontalWrapMode.Wrap,
                VerticalWrapMode.Truncate);
            detailDescription.rectTransform.anchorMin = new Vector2(0f, 0f);
            detailDescription.rectTransform.anchorMax = new Vector2(1f, 1f);
            detailDescription.rectTransform.offsetMin = new Vector2(62f, 8f);
            detailDescription.rectTransform.offsetMax = new Vector2(-96f, -30f);

            useButton = CoastalUiFactory.CreateButton(
                "UseItemBtn",
                tooltipBox.transform,
                sprites.TealButton,
                font,
                "[Use]",
                12,
                CoastalUiPixelArt.SelectIceWhite,
                HandleUseClicked,
                out var useRect,
                out _);
            useRect.anchorMin = new Vector2(1f, 0f);
            useRect.anchorMax = new Vector2(1f, 0f);
            useRect.pivot = new Vector2(1f, 0f);
            useRect.anchoredPosition = new Vector2(-10f, 8f);
            useRect.sizeDelta = new Vector2(78f, 26f);
            useButton.gameObject.SetActive(false);

            // Bottom Tab Strip (Backpack = active, Anvil = Shop, Speech = Trade/Room) with crisp contrast.
            var tabTray = CoastalUiFactory.CreatePanel("BottomTabTray", rightPane.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var trayRect);
            CoastalUiFactory.SetTopLeft(trayRect, 14f, -312f, 490f, 68f);

            CreateIconTab(tabTray.transform, "BagTab", sprites.TabActiveButton, sprites.BackpackTabIcon, "Bag", 8f, true, null);
            CreateIconTab(tabTray.transform, "ShopTab", sprites.TabInactiveButton, sprites.AnvilTabIcon, "Shop", 78f, false, onOpenShopTab);
            CreateIconTab(tabTray.transform, "TradeTab", sprites.TabInactiveButton, sprites.SocialTabIcon, "Trade", 148f, false, onOpenTradeTab);

            var tabHint = CoastalUiFactory.CreateText("TabHint", tabTray.transform, font, "[1-9] Hotbar  |  [B] Shop  |  [T] Trade  |  [Esc] Close", 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleRight, FontStyle.Bold, true);
            tabHint.rectTransform.anchorMin = new Vector2(0f, 0f);
            tabHint.rectTransform.anchorMax = new Vector2(1f, 1f);
            tabHint.rectTransform.offsetMin = new Vector2(220f, 6f);
            tabHint.rectTransform.offsetMax = new Vector2(-12f, -6f);

            rootObj.SetActive(false);
        }

        GameObject CreateEquipSlot(
            Transform parent,
            string name,
            Sprite silhouetteSprite,
            out UnityEngine.UI.Image silhouetteImg,
            out UnityEngine.UI.Image itemIconImg)
        {
            var slotGo = CoastalUiFactory.CreatePanel(name, parent, sprites.EquipmentSlot, UnityEngine.UI.Image.Type.Sliced, false, out _);

            var silGo = CoastalUiFactory.CreatePanel("Silhouette", slotGo.transform, silhouetteSprite, UnityEngine.UI.Image.Type.Simple, false, out var silRect);
            silhouetteImg = silGo.GetComponent<UnityEngine.UI.Image>();
            silhouetteImg.preserveAspect = true;
            CoastalUiFactory.Stretch(silRect, 8f, 8f, 8f, 8f);

            var iconGo = CoastalUiFactory.CreatePanel("EquippedIcon", slotGo.transform, null, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            itemIconImg = iconGo.GetComponent<UnityEngine.UI.Image>();
            itemIconImg.preserveAspect = true;
            itemIconImg.enabled = false;
            CoastalUiFactory.Stretch(iconRect, 6f, 6f, 6f, 6f);

            return slotGo;
        }

        UnityEngine.UI.Text CreateMiniStatBox(Transform parent, string name, Sprite icon, float x, float y, float w, float h, string initialValue)
        {
            var box = CoastalUiFactory.CreatePanel(name, parent, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var rect);
            CoastalUiFactory.SetTopLeft(rect, x, y, w, h);

            var iconGo = CoastalUiFactory.CreatePanel("Icon", box.transform, icon, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            iconGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            CoastalUiFactory.SetTopCenter(iconRect, -5f, 18f, 18f);

            var val = CoastalUiFactory.CreateText("Val", box.transform, font, initialValue, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.LowerCenter, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(val.rectTransform, 2f, 4f, 2f, 22f);
            return val;
        }

        UnityEngine.UI.Text CreateFooterStatBox(Transform parent, string name, Sprite icon, float x, float y, float w, float h, string initialValue)
        {
            var box = CoastalUiFactory.CreatePanel(name, parent, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var rect);
            CoastalUiFactory.SetTopLeft(rect, x, y, w, h);

            var iconGo = CoastalUiFactory.CreatePanel("Icon", box.transform, icon, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            iconGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            CoastalUiFactory.SetTopCenter(iconRect, -8f, 24f, 24f);

            var val = CoastalUiFactory.CreateText("Val", box.transform, font, initialValue, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.LowerCenter, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(val.rectTransform, 2f, 7f, 2f, 34f);
            return val;
        }

        void CreateIconTab(Transform parent, string name, Sprite bgSprite, Sprite iconSprite, string label, float xOffset, bool isActive, Action onClick)
        {
            var btn = CoastalUiFactory.CreateButton(name, parent, bgSprite, font, null, 11, CoastalUiPixelArt.InkOutline, onClick, out var rect, out _);
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(xOffset, 0f);
            rect.sizeDelta = new Vector2(64f, 52f);

            var iconGo = CoastalUiFactory.CreatePanel("TabIcon", btn.transform, iconSprite, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            iconGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            CoastalUiFactory.SetTopCenter(iconRect, -5f, 24f, 24f);

            Color labelColor = isActive ? (Color)CoastalUiPixelArt.InkOutline : (Color)CoastalUiPixelArt.SelectIceWhite;
            var cap = CoastalUiFactory.CreateText(
                "TabCap",
                btn.transform,
                font,
                label,
                11,
                labelColor,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                !isActive,
                false,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(cap.rectTransform, 4f, 5f, 4f, 30f);
        }

        void CreateSlotWidget(Transform parent, int slotIndex, string badgeLabel)
        {
            var btn = CoastalUiFactory.CreateButton(
                "InvSlot_" + slotIndex,
                parent,
                sprites.RecessedSlot,
                font,
                null,
                12,
                Color.white,
                () => HandleSlotClicked(slotIndex),
                out _,
                out _);

            var iconGo = CoastalUiFactory.CreatePanel("Icon", btn.transform, null, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            var iconImg = iconGo.GetComponent<UnityEngine.UI.Image>();
            iconImg.preserveAspect = true;
            iconImg.enabled = false;
            CoastalUiFactory.Stretch(iconRect, 7f, 7f, 7f, 7f);
            slotIcons[slotIndex] = iconImg;

            if (!string.IsNullOrEmpty(badgeLabel))
            {
                var badge = CoastalUiFactory.CreateText("Key", btn.transform, font, badgeLabel, 10, CoastalUiPixelArt.MutedText, TextAnchor.UpperLeft, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
                CoastalUiFactory.Stretch(badge.rectTransform, 5f, 4f, 4f, 3f);
            }

            var countText = CoastalUiFactory.CreateText("Count", btn.transform, font, string.Empty, 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.LowerRight, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(countText.rectTransform, 4f, 3f, 5f, 4f);
            slotCounts[slotIndex] = countText;

            var selectGo = CoastalUiFactory.CreatePanel("SelectedFrame", btn.transform, sprites.ActiveSlotFrame, UnityEngine.UI.Image.Type.Sliced, false, out var selRect);
            CoastalUiFactory.Stretch(selRect, -2f, -2f, -2f, -2f);
            selectGo.SetActive(false);
            slotSelectFrames[slotIndex] = selectGo;
        }

        public void SetOpen(bool open, PlayerInventory inventory, PlayerVitals vitals = null)
        {
            boundInventory = inventory;
            if (vitals != null) boundVitals = vitals;
            if (!open)
            {
                selectedSlotIndex = -1;
            }
            if (rootObj.activeSelf != open)
            {
                rootObj.SetActive(open);
            }
            if (open)
            {
                Refresh(inventory, boundVitals);
            }
        }

        public void Refresh(PlayerInventory inventory, PlayerVitals vitals = null)
        {
            boundInventory = inventory;
            if (vitals != null) boundVitals = vitals;
            if (inventory == null || !rootObj.activeSelf) return;

            inventory.EnsureInitialized();
            InventoryModel model = inventory.Model;

            // Update Left Pane Character Stats & Footer.
            footerGoldText.text = model.Gold.ToString("N0");
            RefreshCharacterStats();
            RefreshEquipmentDisplay(model);

            // Update Right Pane 4x9 Inventory Grid.
            for (int i = 0; i < TotalSlots; i++)
            {
                InventorySlot slot = model.GetSlot(i);
                if (!slot.IsEmpty)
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

                bool highlight = i == selectedSlotIndex;
                if (slotSelectFrames[i].activeSelf != highlight)
                {
                    slotSelectFrames[i].SetActive(highlight);
                }
            }

            RefreshDetails();
        }

        void RefreshCharacterStats()
        {
            if (boundVitals != null)
            {
                boundVitals.EnsureInitialized();
                PlayerVitalsModel vm = boundVitals.Model;
                previewLevelText.text = string.Concat("Lv.", vm.Level.ToString());
                atkValueText.text = (10 + vm.Level * 5).ToString();
                defValueText.text = (8 + vm.Level * 4).ToString();
                footerHpText.text = string.Concat(vm.CurrentHp.ToString(), "/", vm.MaxHp.ToString());
                footerManaText.text = string.Concat(vm.CurrentMana.ToString(), "/", vm.MaxMana.ToString());
                footerXpText.text = vm.IsMaxLevel
                    ? string.Concat("Lv.", vm.Level.ToString(), "  |  XP MAX")
                    : string.Concat("Lv.", vm.Level.ToString(), "  |  XP ", vm.CurrentXp.ToString(), " / ", vm.XpToNextLevel.ToString());
            }
            else
            {
                previewLevelText.text = "Lv.1";
                atkValueText.text = "15";
                defValueText.text = "12";
                footerHpText.text = "100/100";
                footerManaText.text = "60/60";
                footerXpText.text = "Lv.1  |  XP 0 / 100";
            }
        }

        void RefreshEquipmentDisplay(InventoryModel model)
        {
            bool hasRod = model.GetCount(ItemIds.FishingRod) > 0;
            rodEquipIcon.sprite = hasRod ? sprites.GetItemIcon(ItemIds.FishingRod) : null;
            rodEquipIcon.enabled = hasRod;
            rodEquipSilhouette.enabled = !hasRod;

            bool hasCharm = model.GetCount(ItemIds.LanternCharm) > 0;
            Sprite charmSprite = hasCharm ? sprites.GetItemIcon(ItemIds.LanternCharm) : null;
            charmEquipIcon.sprite = charmSprite;
            charmEquipIcon.enabled = hasCharm;
            charmEquipSilhouette.enabled = !hasCharm;

            ringCharmIcon.sprite = charmSprite;
            ringCharmIcon.enabled = hasCharm;
            ringCharmSilhouette.enabled = !hasCharm;
        }

        void HandleSlotClicked(int clickedIndex)
        {
            if (boundInventory == null) return;
            boundInventory.EnsureInitialized();
            InventoryModel model = boundInventory.Model;

            if (selectedSlotIndex < 0)
            {
                InventorySlot clicked = model.GetSlot(clickedIndex);
                if (!clicked.IsEmpty)
                {
                    selectedSlotIndex = clickedIndex;
                }
                Refresh(boundInventory, boundVitals);
                return;
            }

            if (selectedSlotIndex == clickedIndex)
            {
                selectedSlotIndex = -1;
                Refresh(boundInventory, boundVitals);
                return;
            }

            InventorySlot source = model.GetSlot(selectedSlotIndex);
            int maxStack = 99;
            if (!source.IsEmpty && boundInventory.Catalog != null && boundInventory.Catalog.TryGetSpec(source.ItemId, out ItemSpec spec))
            {
                maxStack = spec.MaxStack;
            }

            model.SwapOrMergeSlots(selectedSlotIndex, clickedIndex, maxStack);
            selectedSlotIndex = -1;
            Refresh(boundInventory, boundVitals);
        }

        void HandleUseClicked()
        {
            if (selectedSlotIndex < 0 || boundInventory == null) return;
            onUseSlotClicked?.Invoke(selectedSlotIndex);
            Refresh(boundInventory, boundVitals);
        }

        void RefreshDetails()
        {
            if (boundInventory == null || selectedSlotIndex < 0)
            {
                detailIcon.enabled = false;
                detailName.text = "Select an Item";
                detailMeta.text = "36-Slot Pack";
                detailDescription.text = "Click an item slot to inspect, then click another slot to swap or merge.";
                if (useButton.gameObject.activeSelf)
                {
                    useButton.gameObject.SetActive(false);
                }
                return;
            }

            InventorySlot slot = boundInventory.Model.GetSlot(selectedSlotIndex);
            if (slot.IsEmpty)
            {
                selectedSlotIndex = -1;
                RefreshDetails();
                return;
            }

            detailIcon.sprite = sprites.GetItemIcon(slot.ItemId);
            detailIcon.enabled = detailIcon.sprite != null;

            bool canUse = false;
            if (boundInventory.Catalog != null && boundInventory.Catalog.TryGetSpec(slot.ItemId, out ItemSpec spec))
            {
                detailName.text = string.Concat(spec.DisplayName, slot.Count > 1 ? string.Concat(" x", slot.Count.ToString()) : string.Empty);
                detailMeta.text = spec.IsSellable
                    ? string.Concat("Sell: ", spec.SellPrice.ToString(), "g")
                    : "Starter Gear";
                detailDescription.text = spec.Description;
                canUse = onUseSlotClicked != null
                    && spec.Category == ItemCategory.Consumable
                    && string.Equals(slot.ItemId, ItemIds.CoastalPotion, StringComparison.Ordinal);
            }
            else
            {
                detailName.text = slot.ItemId;
                detailMeta.text = string.Concat("x", slot.Count.ToString());
                detailDescription.text = string.Empty;
                canUse = onUseSlotClicked != null
                    && string.Equals(slot.ItemId, ItemIds.CoastalPotion, StringComparison.Ordinal);
            }

            if (useButton.gameObject.activeSelf != canUse)
            {
                useButton.gameObject.SetActive(canUse);
            }
        }
    }
}
