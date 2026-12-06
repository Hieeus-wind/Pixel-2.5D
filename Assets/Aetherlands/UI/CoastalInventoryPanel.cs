using System;
using System.Text;
using Aetherlands.Audio;
using Aetherlands.Coast;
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

        readonly UnityEngine.UI.Image weaponEquipIcon;
        readonly UnityEngine.UI.Image weaponEquipSilhouette;
        readonly UnityEngine.UI.Image armorEquipIcon;
        readonly UnityEngine.UI.Image armorEquipSilhouette;
        readonly UnityEngine.UI.Image accessoryEquipIcon;
        readonly UnityEngine.UI.Image accessoryEquipSilhouette;
        readonly UnityEngine.UI.Image ringCharmIcon;
        readonly UnityEngine.UI.Image ringCharmSilhouette;

        // Right pane Bag vs Craft view containers & tabs
        readonly GameObject bagContentRoot;
        readonly GameObject craftContentRoot;
        readonly UnityEngine.UI.Image bagTabBg;
        readonly UnityEngine.UI.Text bagTabLabel;
        readonly UnityEngine.UI.Image craftTabBg;
        readonly UnityEngine.UI.Text craftTabLabel;
        readonly UnityEngine.UI.Text shopTabLabel;
        readonly UnityEngine.UI.Text tradeTabLabel;
        readonly UnityEngine.UI.Text tabHintLabel;
        readonly UnityEngine.UI.Text craftStatusText;
        readonly CraftRowWidgets[] craftRows;

        struct CraftRowWidgets
        {
            public CraftingRecipeDefinition Recipe;
            public UnityEngine.UI.Text NameText;
            public UnityEngine.UI.Text IngredientText;
            public UnityEngine.UI.Button CraftButton;
            public UnityEngine.UI.Text CraftButtonLabel;
            public UnityEngine.UI.Image CraftButtonImage;
        }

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
        readonly UnityEngine.UI.Text useButtonLabel;
        readonly Action<int> onUseSlotClicked;
        readonly StringBuilder ingredientSb = new StringBuilder(96);

        PlayerInventory boundInventory;
        PlayerVitals boundVitals;
        int selectedSlotIndex = -1;
        bool isCraftTabActive;
        bool selectedItemIsEquippable;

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
            CoastalUiFactory.SetTopLeft(lvPillRect, 7f, -7f, 46f, 20f);

            previewLevelText = CoastalUiFactory.CreateText(
                "PreviewLevel",
                previewLvPill.transform,
                font,
                GameLocalization.TF("Lv.{0}", "Cấp {0}", 1),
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
            CreateEquipSlot(equipGridGo.transform, "EquipWeapon", sprites.SilhouetteRod, out weaponEquipSilhouette, out weaponEquipIcon, () => HandleUnequipSlot(EquipmentSlotType.Weapon));
            CreateEquipSlot(equipGridGo.transform, "EquipArmor", sprites.SilhouetteTunic, out armorEquipSilhouette, out armorEquipIcon, () => HandleUnequipSlot(EquipmentSlotType.Armor));
            CreateEquipSlot(equipGridGo.transform, "EquipAccessory", sprites.SilhouetteRing, out accessoryEquipSilhouette, out accessoryEquipIcon, () => HandleUnequipSlot(EquipmentSlotType.Accessory));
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
                Action unequipClick = i == 0 ? (Action)(() => HandleUnequipSlot(EquipmentSlotType.Accessory)) : null;
                var slotGo = CreateEquipSlot(charmRowGo.transform, "Accessory_" + i, sprites.SilhouetteRing, out var sil, out var ic, unequipClick);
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

            footerXpText = CoastalUiFactory.CreateText("FooterXpText", xpStrip.transform, font, GameLocalization.TF("Lv.{0}  |  XP 0 / 100", "Cấp {0}  |  XP 0 / 100", 1), 11, CoastalUiPixelArt.XpGreenLight, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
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

            // Bag content container (4x9 Grid + Tooltip Strip).
            bagContentRoot = new GameObject("BagContentRoot", typeof(RectTransform));
            bagContentRoot.transform.SetParent(rightPane.transform, false);
            CoastalUiFactory.Stretch(bagContentRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            // 4 rows x 9 columns = 36 recessed dark-navy slots (Row 0 = Hotbar 0..8, Rows 1..3 = Backpack 9..35).
            var gridGo = new GameObject("InventoryGrid_4x9");
            gridGo.transform.SetParent(bagContentRoot.transform, false);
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
            var tooltipBox = CoastalUiFactory.CreatePanel("TooltipStrip", bagContentRoot.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var tipRect);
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

            detailName = CoastalUiFactory.CreateText("DetailName", tooltipBox.transform, font, GameLocalization.T("Select an Item", "Chọn vật phẩm"), 14, CoastalUiPixelArt.SelectIceWhite, TextAnchor.UpperLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.SetTopLeft(detailName.rectTransform, 62f, -9f, 230f, 20f);

            detailMeta = CoastalUiFactory.CreateText(
                "DetailMeta",
                tooltipBox.transform,
                font,
                GameLocalization.T("36-Slot Pack", "Túi 36 Ô"),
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
                HandleUseOrEquipClicked,
                out var useRect,
                out useButtonLabel);
            useRect.anchorMin = new Vector2(1f, 0f);
            useRect.anchorMax = new Vector2(1f, 0f);
            useRect.pivot = new Vector2(1f, 0f);
            useRect.anchoredPosition = new Vector2(-10f, 8f);
            useRect.sizeDelta = new Vector2(82f, 26f);
            useButton.gameObject.SetActive(false);

            // Craft content container (hidden until Craft tab is selected).
            craftContentRoot = new GameObject("CraftContentRoot", typeof(RectTransform));
            craftContentRoot.transform.SetParent(rightPane.transform, false);
            CoastalUiFactory.Stretch(craftContentRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            CraftingRecipeDefinition[] recipes = CraftingCatalog.DefaultRecipes;
            craftRows = new CraftRowWidgets[recipes.Length];
            for (int i = 0; i < recipes.Length; i++)
            {
                CraftingRecipeDefinition recipe = recipes[i];
                float rowY = -16f - i * 43f;
                var rowBg = CoastalUiFactory.CreatePanel("CraftRow_" + recipe.RecipeId, craftContentRoot.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var rowRect);
                CoastalUiFactory.SetTopLeft(rowRect, 18f, rowY, 482f, 40f);

                var iconFrame = CoastalUiFactory.CreatePanel("IconFrame", rowBg.transform, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out var ifr);
                CoastalUiFactory.SetTopLeft(ifr, 6f, -4f, 32f, 32f);
                var iconGo = CoastalUiFactory.CreatePanel("Icon", iconFrame.transform, sprites.GetItemIcon(recipe.OutputItemId), UnityEngine.UI.Image.Type.Simple, false, out var ir);
                iconGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
                CoastalUiFactory.Stretch(ir, 3f, 3f, 3f, 3f);

                var nameTxt = CoastalUiFactory.CreateText("Name", rowBg.transform, font, GameLocalization.GetItemName(recipe.OutputItemId, recipe.DisplayName), 12, CoastalUiPixelArt.SelectIceWhite, TextAnchor.UpperLeft, FontStyle.Bold, false, true);
                CoastalUiFactory.SetTopLeft(nameTxt.rectTransform, 44f, -4f, 210f, 16f);

                var ingTxt = CoastalUiFactory.CreateText("Ingredients", rowBg.transform, font, string.Empty, 10, CoastalUiPixelArt.MutedText, TextAnchor.LowerLeft, FontStyle.Normal, false, true);
                CoastalUiFactory.SetTopLeft(ingTxt.rectTransform, 44f, -20f, 352f, 16f);

                string capturedRecipeId = recipe.RecipeId;
                var craftBtn = CoastalUiFactory.CreateButton(
                    "CraftBtn_" + recipe.RecipeId,
                    rowBg.transform,
                    sprites.TealButton,
                    font,
                    GameLocalization.T("[Craft]", "[Chế tạo]"),
                    11,
                    CoastalUiPixelArt.SelectIceWhite,
                    () => HandleCraftRecipeClicked(capturedRecipeId),
                    out var cbRect,
                    out var cbLabel);
                cbRect.anchorMin = new Vector2(1f, 0.5f);
                cbRect.anchorMax = new Vector2(1f, 0.5f);
                cbRect.pivot = new Vector2(1f, 0.5f);
                cbRect.anchoredPosition = new Vector2(-8f, 0f);
                cbRect.sizeDelta = new Vector2(78f, 26f);

                craftRows[i] = new CraftRowWidgets
                {
                    Recipe = recipe,
                    NameText = nameTxt,
                    IngredientText = ingTxt,
                    CraftButton = craftBtn,
                    CraftButtonLabel = cbLabel,
                    CraftButtonImage = craftBtn.GetComponent<UnityEngine.UI.Image>()
                };
            }

            var craftStatusBox = CoastalUiFactory.CreatePanel("CraftStatusStrip", craftContentRoot.transform, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out var csRect);
            CoastalUiFactory.SetTopLeft(csRect, 18f, -276f, 482f, 28f);
            craftStatusText = CoastalUiFactory.CreateText("CraftStatusText", craftStatusBox.transform, font, GameLocalization.T("Gather forest materials to forge gear & tonics.", "Thu thập nguyên liệu rừng để chế tạo trang bị & thuốc."), 11, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(craftStatusText.rectTransform, 10f, 2f, 10f, 2f);
            craftContentRoot.SetActive(false);

            // Bottom Tab Strip (Bag, Craft, Shop, Trade) with crisp contrast.
            var tabTray = CoastalUiFactory.CreatePanel("BottomTabTray", rightPane.transform, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var trayRect);
            CoastalUiFactory.SetTopLeft(trayRect, 14f, -312f, 490f, 68f);

            CreateIconTab(tabTray.transform, "BagTab", sprites.TabActiveButton, sprites.BackpackTabIcon, GameLocalization.T("Bag", "Túi"), 8f, true, () => SetCraftTabActive(false), out bagTabBg, out bagTabLabel);
            CreateIconTab(tabTray.transform, "CraftTab", sprites.TabInactiveButton, sprites.AnvilTabIcon, GameLocalization.T("Craft", "Chế tạo"), 70f, false, () => SetCraftTabActive(true), out craftTabBg, out craftTabLabel);
            CreateIconTab(tabTray.transform, "ShopTab", sprites.TabInactiveButton, sprites.DollarCoinIcon, GameLocalization.T("Shop", "Chợ"), 132f, false, onOpenShopTab, out _, out shopTabLabel);
            CreateIconTab(tabTray.transform, "TradeTab", sprites.TabInactiveButton, sprites.SocialTabIcon, GameLocalization.T("Trade", "Giao dịch"), 194f, false, onOpenTradeTab, out _, out tradeTabLabel);

            tabHintLabel = CoastalUiFactory.CreateText("TabHint", tabTray.transform, font, GameLocalization.T("[1-9] Hotbar | [B] Shop | [Esc] Close", "[1-9] Phím tắt | [B] Chợ | [Esc] Đóng"), 11, CoastalUiPixelArt.MutedText, TextAnchor.MiddleRight, FontStyle.Bold, true);
            tabHintLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            tabHintLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            tabHintLabel.rectTransform.offsetMin = new Vector2(256f, 6f);
            tabHintLabel.rectTransform.offsetMax = new Vector2(-10f, -6f);

            rootObj.SetActive(false);
        }

        GameObject CreateEquipSlot(
            Transform parent,
            string name,
            Sprite silhouetteSprite,
            out UnityEngine.UI.Image silhouetteImg,
            out UnityEngine.UI.Image itemIconImg,
            Action onClicked = null)
        {
            GameObject slotGo;
            if (onClicked != null)
            {
                var btn = CoastalUiFactory.CreateButton(name, parent, sprites.EquipmentSlot, font, null, 11, Color.white, onClicked, out _, out _);
                slotGo = btn.gameObject;
            }
            else
            {
                slotGo = CoastalUiFactory.CreatePanel(name, parent, sprites.EquipmentSlot, UnityEngine.UI.Image.Type.Sliced, false, out _);
            }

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

        void CreateIconTab(
            Transform parent,
            string name,
            Sprite bgSprite,
            Sprite iconSprite,
            string label,
            float xOffset,
            bool isActive,
            Action onClick,
            out UnityEngine.UI.Image bgImage,
            out UnityEngine.UI.Text capLabel)
        {
            var btn = CoastalUiFactory.CreateButton(name, parent, bgSprite, font, null, 11, CoastalUiPixelArt.InkOutline, onClick, out var rect, out _);
            bgImage = btn.GetComponent<UnityEngine.UI.Image>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(xOffset, 0f);
            rect.sizeDelta = new Vector2(58f, 52f);

            var iconGo = CoastalUiFactory.CreatePanel("TabIcon", btn.transform, iconSprite, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
            iconGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            CoastalUiFactory.SetTopCenter(iconRect, -5f, 24f, 24f);

            Color labelColor = isActive ? (Color)CoastalUiPixelArt.InkOutline : (Color)CoastalUiPixelArt.SelectIceWhite;
            capLabel = CoastalUiFactory.CreateText(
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
            CoastalUiFactory.Stretch(capLabel.rectTransform, 4f, 5f, 4f, 30f);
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

        public void RefreshLocalization(PlayerInventory inventory, PlayerVitals vitals = null)
        {
            if (bagTabLabel != null) bagTabLabel.text = GameLocalization.T("Bag", "Túi");
            if (craftTabLabel != null) craftTabLabel.text = GameLocalization.T("Craft", "Chế tạo");
            if (shopTabLabel != null) shopTabLabel.text = GameLocalization.T("Shop", "Chợ");
            if (tradeTabLabel != null) tradeTabLabel.text = GameLocalization.T("Trade", "Giao dịch");
            if (tabHintLabel != null) tabHintLabel.text = GameLocalization.T("[1-9] Hotbar | [B] Shop | [Esc] Close", "[1-9] Phím tắt | [B] Chợ | [Esc] Đóng");

            if (craftRows != null)
            {
                for (int i = 0; i < craftRows.Length; i++)
                {
                    if (craftRows[i].NameText != null)
                    {
                        craftRows[i].NameText.text = GameLocalization.GetItemName(craftRows[i].Recipe.OutputItemId, craftRows[i].Recipe.DisplayName);
                    }
                    if (craftRows[i].CraftButtonLabel != null)
                    {
                        craftRows[i].CraftButtonLabel.text = GameLocalization.T("[Craft]", "[Chế tạo]");
                    }
                }
            }

            if (craftStatusText != null)
            {
                craftStatusText.text = GameLocalization.T("Gather forest materials to forge gear & tonics.", "Thu thập nguyên liệu rừng để chế tạo trang bị & thuốc.");
                craftStatusText.color = CoastalUiPixelArt.MintFoam;
            }

            Refresh(inventory, vitals);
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
            RefreshEquipmentDisplay(inventory);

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
            if (isCraftTabActive)
            {
                RefreshCraftRows();
            }
        }

        void RefreshCharacterStats()
        {
            GearStats gear = boundInventory != null ? boundInventory.GetTotalEquipmentStats() : GearStats.Zero;

            if (boundVitals != null)
            {
                boundVitals.EnsureInitialized();
                PlayerVitalsModel vm = boundVitals.Model;
                previewLevelText.text = GameLocalization.TF("Lv.{0}", "Cấp {0}", vm.Level);
                atkValueText.text = (10 + vm.Level * 5 + gear.AtkBonus).ToString();
                defValueText.text = (8 + vm.Level * 4 + gear.DefBonus).ToString();
                footerHpText.text = string.Concat(vm.CurrentHp.ToString(), "/", (vm.MaxHp + gear.MaxHpBonus).ToString());
                footerManaText.text = string.Concat(vm.CurrentMana.ToString(), "/", (vm.MaxMana + gear.MaxManaBonus).ToString());
                footerXpText.text = vm.IsMaxLevel
                    ? GameLocalization.TF("Lv.{0}  |  XP MAX", "Cấp {0}  |  XP TỐI ĐA", vm.Level)
                    : GameLocalization.TF("Lv.{0}  |  XP {1} / {2}", "Cấp {0}  |  XP {1} / {2}", vm.Level, vm.CurrentXp, vm.XpToNextLevel);
            }
            else
            {
                previewLevelText.text = GameLocalization.TF("Lv.{0}", "Cấp {0}", 1);
                atkValueText.text = (15 + gear.AtkBonus).ToString();
                defValueText.text = (12 + gear.DefBonus).ToString();
                footerHpText.text = string.Concat("100/", (100 + gear.MaxHpBonus).ToString());
                footerManaText.text = string.Concat("60/", (60 + gear.MaxManaBonus).ToString());
                footerXpText.text = GameLocalization.TF("Lv.{0}  |  XP 0 / 100", "Cấp {0}  |  XP 0 / 100", 1);
            }
        }

        void RefreshEquipmentDisplay(PlayerInventory inventory)
        {
            EquipmentModel equip = inventory.Equipment;

            string weaponId = equip.EquippedWeaponId;
            bool hasWeapon = !string.IsNullOrEmpty(weaponId);
            weaponEquipIcon.sprite = hasWeapon ? sprites.GetItemIcon(weaponId) : null;
            weaponEquipIcon.enabled = hasWeapon;
            weaponEquipSilhouette.enabled = !hasWeapon;

            string armorId = equip.EquippedArmorId;
            bool hasArmor = !string.IsNullOrEmpty(armorId);
            armorEquipIcon.sprite = hasArmor ? sprites.GetItemIcon(armorId) : null;
            armorEquipIcon.enabled = hasArmor;
            armorEquipSilhouette.enabled = !hasArmor;

            string accessoryId = equip.EquippedAccessoryId;
            bool hasAccessory = !string.IsNullOrEmpty(accessoryId);
            Sprite accSprite = hasAccessory ? sprites.GetItemIcon(accessoryId) : null;
            accessoryEquipIcon.sprite = accSprite;
            accessoryEquipIcon.enabled = hasAccessory;
            accessoryEquipSilhouette.enabled = !hasAccessory;

            ringCharmIcon.sprite = accSprite;
            ringCharmIcon.enabled = hasAccessory;
            ringCharmSilhouette.enabled = !hasAccessory;
        }

        void SetCraftTabActive(bool craftActive)
        {
            isCraftTabActive = craftActive;
            if (bagContentRoot != null) bagContentRoot.SetActive(!craftActive);
            if (craftContentRoot != null) craftContentRoot.SetActive(craftActive);

            if (bagTabBg != null) bagTabBg.sprite = craftActive ? sprites.TabInactiveButton : sprites.TabActiveButton;
            if (bagTabLabel != null) bagTabLabel.color = craftActive ? (Color)CoastalUiPixelArt.SelectIceWhite : (Color)CoastalUiPixelArt.InkOutline;
            if (craftTabBg != null) craftTabBg.sprite = craftActive ? sprites.TabActiveButton : sprites.TabInactiveButton;
            if (craftTabLabel != null) craftTabLabel.color = craftActive ? (Color)CoastalUiPixelArt.InkOutline : (Color)CoastalUiPixelArt.SelectIceWhite;

            CoastalAudioManager.Instance?.PlaySfx(SfxKind.UiClick);
            if (craftActive)
            {
                RefreshCraftRows();
            }
        }

        void RefreshCraftRows()
        {
            if (boundInventory == null || craftRows == null) return;
            InventoryModel model = boundInventory.Model;
            ItemCatalog catalog = boundInventory.Catalog;

            for (int i = 0; i < craftRows.Length; i++)
            {
                CraftRowWidgets row = craftRows[i];
                bool canCraft = CraftingRules.CanCraft(model, row.Recipe, out _, catalog);

                if (row.NameText != null)
                {
                    row.NameText.text = GameLocalization.GetItemName(row.Recipe.OutputItemId, row.Recipe.DisplayName);
                }
                if (row.CraftButtonLabel != null)
                {
                    row.CraftButtonLabel.text = GameLocalization.T("[Craft]", "[Chế tạo]");
                }

                ingredientSb.Length = 0;
                for (int k = 0; k < row.Recipe.Ingredients.Length; k++)
                {
                    if (k > 0) ingredientSb.Append(", ");
                    CraftingIngredient ing = row.Recipe.Ingredients[k];
                    int have = model.GetCount(ing.ItemId);
                    string shortName = ing.ItemId;
                    if (catalog != null && catalog.TryGetSpec(ing.ItemId, out ItemSpec ingSpec))
                    {
                        shortName = ingSpec.DisplayName;
                    }
                    shortName = GameLocalization.GetItemName(ing.ItemId, shortName);
                    ingredientSb.Append(shortName).Append(' ').Append(have).Append('/').Append(ing.Quantity);
                }

                if (row.Recipe.GoldCost > 0)
                {
                    ingredientSb.Append(" | ").Append(row.Recipe.GoldCost).Append('g');
                }

                row.IngredientText.text = ingredientSb.ToString();
                row.IngredientText.color = canCraft ? (Color)CoastalUiPixelArt.MintFoam : (Color)CoastalUiPixelArt.MutedText;
                row.CraftButton.interactable = canCraft;
                if (row.CraftButtonImage != null)
                {
                    row.CraftButtonImage.sprite = canCraft ? sprites.TealButton : sprites.SlateButton;
                }
            }
        }

        void HandleCraftRecipeClicked(string recipeId)
        {
            if (boundInventory == null) return;
            string craftedDisplay = recipeId;
            if (craftRows != null)
            {
                for (int i = 0; i < craftRows.Length; i++)
                {
                    if (string.Equals(craftRows[i].Recipe.RecipeId, recipeId, StringComparison.Ordinal))
                    {
                        craftedDisplay = GameLocalization.GetItemName(craftRows[i].Recipe.OutputItemId, craftRows[i].Recipe.DisplayName);
                        break;
                    }
                }
            }

            if (boundInventory.TryCraftById(recipeId, out string reason))
            {
                CoastalAudioManager.Instance?.PlaySfx(SfxKind.CraftAnvil);
                if (craftStatusText != null)
                {
                    craftStatusText.text = GameLocalization.TF("Crafted {0}!", "Đã chế tạo {0}!", craftedDisplay);
                    craftStatusText.color = CoastalUiPixelArt.MintFoam;
                }
            }
            else
            {
                CoastalAudioManager.Instance?.PlaySfx(SfxKind.UiClick);
                if (craftStatusText != null)
                {
                    craftStatusText.text = GameLocalization.IsVietnamese
                        ? "Không thể chế tạo: thiếu nguyên liệu, vàng hoặc túi đã đầy."
                        : reason;
                    craftStatusText.color = CoastalUiPixelArt.CoralLight;
                }
            }

            Refresh(boundInventory, boundVitals);
        }

        void HandleUnequipSlot(EquipmentSlotType slot)
        {
            if (boundInventory == null) return;
            if (boundInventory.TryUnequip(slot, out _))
            {
                CoastalAudioManager.Instance?.PlaySfx(SfxKind.UiClick);
                Refresh(boundInventory, boundVitals);
            }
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

        void HandleUseOrEquipClicked()
        {
            if (selectedSlotIndex < 0 || boundInventory == null) return;
            if (selectedItemIsEquippable)
            {
                if (boundInventory.TryEquipFromSlot(selectedSlotIndex, out _))
                {
                    CoastalAudioManager.Instance?.PlaySfx(SfxKind.UiClick);
                    selectedSlotIndex = -1;
                }
            }
            else
            {
                onUseSlotClicked?.Invoke(selectedSlotIndex);
            }

            Refresh(boundInventory, boundVitals);
        }

        static bool IsUsableConsumable(string itemId)
        {
            return string.Equals(itemId, ItemIds.CoastalPotion, StringComparison.Ordinal)
                || string.Equals(itemId, ItemIds.ManaElixir, StringComparison.Ordinal)
                || string.Equals(itemId, ItemIds.HerbalTonic, StringComparison.Ordinal);
        }

        void RefreshDetails()
        {
            if (boundInventory == null || selectedSlotIndex < 0)
            {
                detailIcon.enabled = false;
                detailName.text = GameLocalization.T("Select an Item", "Chọn vật phẩm");
                detailMeta.text = GameLocalization.T("36-Slot Pack", "Túi 36 Ô");
                detailDescription.text = GameLocalization.T(
                    "Click an item slot to inspect, equip gear, or swap stacks.",
                    "Nhấn vào ô vật phẩm để xem, mặc trang bị hoặc hoán đổi.");
                selectedItemIsEquippable = false;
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

            bool isEquippable = EquipmentModel.GetSlotTypeForItem(slot.ItemId) != EquipmentSlotType.None;
            bool canUse = onUseSlotClicked != null && IsUsableConsumable(slot.ItemId);
            selectedItemIsEquippable = isEquippable;

            if (boundInventory.Catalog != null && boundInventory.Catalog.TryGetSpec(slot.ItemId, out ItemSpec spec))
            {
                string itemName = GameLocalization.GetItemName(slot.ItemId, spec.DisplayName);
                detailName.text = string.Concat(itemName, slot.Count > 1 ? string.Concat(" x", slot.Count.ToString()) : string.Empty);
                if (isEquippable)
                {
                    GearStats st = EquipmentModel.GetGearStatsForItem(slot.ItemId);
                    detailMeta.text = FormatGearStats(st);
                }
                else
                {
                    detailMeta.text = spec.IsSellable
                        ? GameLocalization.TF("Sell: {0}g", "Bán: {0}g", spec.SellPrice)
                        : GameLocalization.T("Starter Gear", "Đồ khởi đầu");
                }
                detailDescription.text = spec.Description;
            }
            else
            {
                detailName.text = GameLocalization.GetItemName(slot.ItemId, slot.ItemId);
                detailMeta.text = string.Concat("x", slot.Count.ToString());
                detailDescription.text = string.Empty;
            }

            bool showAction = isEquippable || canUse;
            if (useButtonLabel != null && showAction)
            {
                useButtonLabel.text = isEquippable
                    ? GameLocalization.T("[Equip]", "[Mặc]")
                    : GameLocalization.T("[Use]", "[Dùng]");
            }

            if (useButton.gameObject.activeSelf != showAction)
            {
                useButton.gameObject.SetActive(showAction);
            }
        }

        string FormatGearStats(GearStats st)
        {
            ingredientSb.Length = 0;
            if (st.AtkBonus != 0) ingredientSb.Append('+').Append(st.AtkBonus).Append(' ').Append(GameLocalization.T("ATK", "Công")).Append(' ');
            if (st.DefBonus != 0) ingredientSb.Append('+').Append(st.DefBonus).Append(' ').Append(GameLocalization.T("DEF", "Thủ")).Append(' ');
            if (st.MaxHpBonus != 0) ingredientSb.Append('+').Append(st.MaxHpBonus).Append(" HP ");
            if (st.MaxManaBonus != 0) ingredientSb.Append('+').Append(st.MaxManaBonus).Append(" MP");
            return ingredientSb.Length > 0 ? ingredientSb.ToString().TrimEnd() : GameLocalization.T("Equip", "Trang bị");
        }
    }
}
