using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Aetherlands.Economy;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Coastal Market Shop Modal (toggle B):
    /// Buy tab (all buyable catalog items with Buy x1),
    /// Sell tab (all sellable items in inventory with Sell x1),
    /// prominent [Sell All Fish] button, live Gold balance, and feedback toast.
    /// Reuses pooled row widgets to avoid per-refresh GC churn.
    /// </summary>
    public sealed class CoastalShopPanel
    {
        sealed class ShopRowView
        {
            public readonly GameObject Root;
            public readonly UnityEngine.UI.Image Icon;
            public readonly UnityEngine.UI.Text NameText;
            public readonly UnityEngine.UI.Text SubText;
            public readonly UnityEngine.UI.Text PriceText;
            public readonly UnityEngine.UI.Button ActionBtn;
            public readonly UnityEngine.UI.Text ActionBtnLabel;
            public string ItemId;
            public bool IsBuyMode;

            public ShopRowView(
                Transform parent,
                CoastalUiSpriteBank sprites,
                Font font,
                Action<ShopRowView> onActionClicked)
            {
                Root = CoastalUiFactory.CreatePanel("ShopRow", parent, sprites.SlateInnerBox, UnityEngine.UI.Image.Type.Sliced, false, out var rowRect);
                var le = Root.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 62f;
                le.minHeight = 62f;

                var iconFrame = CoastalUiFactory.CreatePanel("IconFrame", Root.transform, sprites.RecessedSlot, UnityEngine.UI.Image.Type.Sliced, false, out var frameRect);
                frameRect.anchorMin = new Vector2(0f, 0.5f);
                frameRect.anchorMax = new Vector2(0f, 0.5f);
                frameRect.pivot = new Vector2(0f, 0.5f);
                frameRect.anchoredPosition = new Vector2(10f, 0f);
                frameRect.sizeDelta = new Vector2(46f, 46f);

                var iconGo = CoastalUiFactory.CreatePanel("Icon", iconFrame.transform, null, UnityEngine.UI.Image.Type.Simple, false, out var iconRect);
                Icon = iconGo.GetComponent<UnityEngine.UI.Image>();
                Icon.preserveAspect = true;
                CoastalUiFactory.Stretch(iconRect, 6f, 6f, 6f, 6f);

                NameText = CoastalUiFactory.CreateText("Name", Root.transform, font, string.Empty, 15, CoastalUiPixelArt.SelectIceWhite, TextAnchor.UpperLeft, FontStyle.Bold, false, true);
                NameText.rectTransform.anchorMin = new Vector2(0f, 1f);
                NameText.rectTransform.anchorMax = new Vector2(1f, 1f);
                NameText.rectTransform.pivot = new Vector2(0f, 1f);
                NameText.rectTransform.anchoredPosition = new Vector2(68f, -9f);
                NameText.rectTransform.sizeDelta = new Vector2(-252f, 22f);

                SubText = CoastalUiFactory.CreateText(
                    "Sub",
                    Root.transform,
                    font,
                    string.Empty,
                    12,
                    CoastalUiPixelArt.MutedText,
                    TextAnchor.LowerLeft,
                    FontStyle.Normal,
                    true,
                    false,
                    HorizontalWrapMode.Wrap,
                    VerticalWrapMode.Truncate);
                SubText.rectTransform.anchorMin = new Vector2(0f, 0f);
                SubText.rectTransform.anchorMax = new Vector2(1f, 0f);
                SubText.rectTransform.pivot = new Vector2(0f, 0f);
                SubText.rectTransform.anchoredPosition = new Vector2(68f, 9f);
                SubText.rectTransform.sizeDelta = new Vector2(-252f, 22f);

                PriceText = CoastalUiFactory.CreateText(
                    "Price",
                    Root.transform,
                    font,
                    string.Empty,
                    15,
                    CoastalUiPixelArt.LanternGlow,
                    TextAnchor.MiddleRight,
                    FontStyle.Bold,
                    false,
                    true,
                    HorizontalWrapMode.Overflow,
                    VerticalWrapMode.Overflow);
                PriceText.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                PriceText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                PriceText.rectTransform.pivot = new Vector2(1f, 0.5f);
                PriceText.rectTransform.anchoredPosition = new Vector2(-126f, 0f);
                PriceText.rectTransform.sizeDelta = new Vector2(86f, 28f);

                ActionBtn = CoastalUiFactory.CreateButton(
                    "ActionBtn",
                    Root.transform,
                    sprites.TealButton,
                    font,
                    "Buy x1",
                    13,
                    CoastalUiPixelArt.SelectIceWhite,
                    () => onActionClicked?.Invoke(this),
                    out var btnRect,
                    out ActionBtnLabel);
                btnRect.anchorMin = new Vector2(1f, 0.5f);
                btnRect.anchorMax = new Vector2(1f, 0.5f);
                btnRect.pivot = new Vector2(1f, 0.5f);
                btnRect.anchoredPosition = new Vector2(-12f, 0f);
                btnRect.sizeDelta = new Vector2(104f, 36f);
            }
        }

        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly GameObject rootObj;
        readonly UnityEngine.UI.Text titleText;
        readonly UnityEngine.UI.Text goldText;
        readonly UnityEngine.UI.Image buyTabImage;
        readonly UnityEngine.UI.Text buyTabLabel;
        readonly UnityEngine.UI.Image sellTabImage;
        readonly UnityEngine.UI.Text sellTabLabel;
        readonly UnityEngine.UI.Button sellAllFishBtn;
        readonly UnityEngine.UI.Text sellAllFishLabel;
        readonly RectTransform listContent;
        readonly UnityEngine.UI.Text emptyStateText;
        readonly UnityEngine.UI.Text toastText;
        readonly List<ShopRowView> rowPool = new List<ShopRowView>(16);
        readonly HashSet<string> seenSellIds = new HashSet<string>();

        PlayerInventory boundInventory;
        bool isBuyTab = true;

        public bool IsOpen => rootObj.activeSelf;

        public CoastalShopPanel(
            Transform canvasRoot,
            CoastalUiSpriteBank spriteBank,
            Font uiFont,
            Action onCloseClicked)
        {
            sprites = spriteBank;
            font = uiFont;

            rootObj = CoastalUiFactory.CreatePanel("ShopModalBackdrop", canvasRoot, sprites.SolidWhite, UnityEngine.UI.Image.Type.Simple, true, out var bgRect);
            rootObj.GetComponent<UnityEngine.UI.Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var window = CoastalUiFactory.CreatePanel("ShopWindow", rootObj.transform, sprites.SilverPanel, UnityEngine.UI.Image.Type.Sliced, true, out var winRect);
            CoastalUiFactory.SetCenter(winRect, 760f, 516f);
            winRect.anchoredPosition = new Vector2(0f, -20f);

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

            titleText = CoastalUiFactory.CreateText("Title", header.transform, font, GameLocalization.T("COASTAL MARKET", "CHỢ VEN BIỂN"), 20, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(titleText.rectTransform, 16f, 4f, 220f, 4f);

            var coinGo = CoastalUiFactory.CreatePanel("Coin", header.transform, sprites.DollarCoinIcon, UnityEngine.UI.Image.Type.Simple, false, out var coinRect);
            coinGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            coinRect.anchorMin = new Vector2(1f, 0.5f);
            coinRect.anchorMax = new Vector2(1f, 0.5f);
            coinRect.pivot = new Vector2(1f, 0.5f);
            coinRect.anchoredPosition = new Vector2(-130f, 0f);
            coinRect.sizeDelta = new Vector2(22f, 22f);

            goldText = CoastalUiFactory.CreateText("Gold", header.transform, font, "0g", 16, CoastalUiPixelArt.LanternGlow, TextAnchor.MiddleRight, FontStyle.Bold, false, true, HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow);
            goldText.rectTransform.anchorMin = new Vector2(1f, 0f);
            goldText.rectTransform.anchorMax = new Vector2(1f, 1f);
            goldText.rectTransform.pivot = new Vector2(1f, 0.5f);
            goldText.rectTransform.anchoredPosition = new Vector2(-50f, 0f);
            goldText.rectTransform.sizeDelta = new Vector2(78f, 0f);

            var closeBtn = CoastalUiFactory.CreateButton("CloseBtn", header.transform, sprites.CloseBadge, font, null, 12, Color.white, onCloseClicked, out var closeRect, out _);
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);
            closeRect.sizeDelta = new Vector2(28f, 28f);

            // Tabs + prominent Sell All Fish button.
            var buyBtn = CoastalUiFactory.CreateButton("BuyTab", window.transform, sprites.TabActiveButton, font, GameLocalization.T("BUY SUPPLIES", "MUA VẬT PHẨM"), 13, CoastalUiPixelArt.InkOutline, () => SwitchTab(true), out var buyRect, out buyTabLabel);
            buyTabImage = buyBtn.GetComponent<UnityEngine.UI.Image>();
            buyRect.anchorMin = new Vector2(0f, 1f);
            buyRect.anchorMax = new Vector2(0f, 1f);
            buyRect.pivot = new Vector2(0f, 1f);
            buyRect.anchoredPosition = new Vector2(18f, -62f);
            buyRect.sizeDelta = new Vector2(150f, 34f);

            var sellBtn = CoastalUiFactory.CreateButton("SellTab", window.transform, sprites.TabInactiveButton, font, GameLocalization.T("SELL GOODS", "BÁN ĐỒ"), 13, CoastalUiPixelArt.SelectIceWhite, () => SwitchTab(false), out var sellRect, out sellTabLabel);
            sellTabImage = sellBtn.GetComponent<UnityEngine.UI.Image>();
            sellRect.anchorMin = new Vector2(0f, 1f);
            sellRect.anchorMax = new Vector2(0f, 1f);
            sellRect.pivot = new Vector2(0f, 1f);
            sellRect.anchoredPosition = new Vector2(176f, -62f);
            sellRect.sizeDelta = new Vector2(150f, 34f);

            sellAllFishBtn = CoastalUiFactory.CreateButton("SellAllFishBtn", window.transform, sprites.GoldButton, font, GameLocalization.T("SELL ALL FISH", "BÁN HẾT CÁ"), 13, CoastalUiPixelArt.InkOutline, HandleSellAllFish, out var sellAllRect, out sellAllFishLabel);
            sellAllRect.anchorMin = new Vector2(1f, 1f);
            sellAllRect.anchorMax = new Vector2(1f, 1f);
            sellAllRect.pivot = new Vector2(1f, 1f);
            sellAllRect.anchoredPosition = new Vector2(-18f, -62f);
            sellAllRect.sizeDelta = new Vector2(184f, 34f);

            // Scrollable item list (sized so all 5 buyable rows fit cleanly without clipping).
            CoastalUiFactory.CreateScrollView("ShopScroll", window.transform, sprites.RecessedSlot, out var scrollRect, out listContent);
            scrollRect.anchorMin = new Vector2(0f, 0f);
            scrollRect.anchorMax = new Vector2(1f, 1f);
            scrollRect.offsetMin = new Vector2(18f, 52f);
            scrollRect.offsetMax = new Vector2(-18f, -104f);

            emptyStateText = CoastalUiFactory.CreateText("EmptyState", scrollRect.transform, font, GameLocalization.T("No sellable items in your pack.\nCast a line near the coast to catch fish!", "Không có vật phẩm nào để bán trong túi.\nHãy thả câu ven biển để bắt cá!"), 15, CoastalUiPixelArt.Parchment, TextAnchor.MiddleCenter, FontStyle.Italic, true);
            CoastalUiFactory.Stretch(emptyStateText.rectTransform, 20f, 20f, 20f, 20f);
            emptyStateText.gameObject.SetActive(false);

            // Bottom feedback toast strip with generous inner padding.
            var toastBg = CoastalUiFactory.CreatePanel("ToastBar", window.transform, sprites.NavyHeader, UnityEngine.UI.Image.Type.Sliced, false, out var toastRect);
            toastRect.anchorMin = new Vector2(0f, 0f);
            toastRect.anchorMax = new Vector2(1f, 0f);
            toastRect.pivot = new Vector2(0.5f, 0f);
            toastRect.anchoredPosition = new Vector2(0f, 12f);
            toastRect.sizeDelta = new Vector2(-36f, 32f);

            toastText = CoastalUiFactory.CreateText("ToastText", toastBg.transform, font, GameLocalization.T("Welcome to the Aetherlands Coastal Market.", "Chào mừng đến Chợ Ven Biển Aetherlands."), 13, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            CoastalUiFactory.Stretch(toastText.rectTransform, 14f, 4f, 14f, 4f);

            rootObj.SetActive(false);
        }

        public void SetOpen(bool open, PlayerInventory inventory)
        {
            boundInventory = inventory;
            if (rootObj.activeSelf != open)
            {
                rootObj.SetActive(open);
            }
            if (open)
            {
                toastText.text = GameLocalization.T("All prices are set by the Coastal Harbor Charter.", "Mọi mức giá theo niêm yết của Chợ Ven Biển.");
                toastText.color = CoastalUiPixelArt.MintFoam;
                Refresh(inventory);
            }
        }

        public void RefreshLocalization(PlayerInventory inventory)
        {
            if (titleText != null) titleText.text = GameLocalization.T("COASTAL MARKET", "CHỢ VEN BIỂN");
            if (buyTabLabel != null) buyTabLabel.text = GameLocalization.T("BUY SUPPLIES", "MUA VẬT PHẨM");
            if (sellTabLabel != null) sellTabLabel.text = GameLocalization.T("SELL GOODS", "BÁN ĐỒ");
            if (sellAllFishLabel != null) sellAllFishLabel.text = GameLocalization.T("SELL ALL FISH", "BÁN HẾT CÁ");
            if (emptyStateText != null) emptyStateText.text = GameLocalization.T("No sellable items in your pack.\nCast a line near the coast to catch fish!", "Không có vật phẩm nào để bán trong túi.\nHãy thả câu ven biển để bắt cá!");
            if (toastText != null)
            {
                toastText.text = GameLocalization.T("All prices are set by the Coastal Harbor Charter.", "Mọi mức giá theo niêm yết của Chợ Ven Biển.");
                toastText.color = CoastalUiPixelArt.MintFoam;
            }
            Refresh(inventory);
        }

        void SwitchTab(bool buy)
        {
            if (isBuyTab == buy) return;
            isBuyTab = buy;
            Refresh(boundInventory);
        }

        public void Refresh(PlayerInventory inventory)
        {
            boundInventory = inventory;
            if (inventory == null || !rootObj.activeSelf) return;

            inventory.EnsureInitialized();
            InventoryModel model = inventory.Model;
            ItemCatalog catalog = inventory.Catalog;

            goldText.text = string.Concat(model.Gold.ToString(), "g");

            // Update tab visuals (bright silver active tab with dark ink text, dark slate-navy inactive tab with bright ice-white text).
            buyTabImage.sprite = isBuyTab ? sprites.TabActiveButton : sprites.TabInactiveButton;
            buyTabLabel.color = isBuyTab ? CoastalUiPixelArt.InkOutline : CoastalUiPixelArt.SelectIceWhite;
            sellTabImage.sprite = isBuyTab ? sprites.TabInactiveButton : sprites.TabActiveButton;
            sellTabLabel.color = isBuyTab ? CoastalUiPixelArt.SelectIceWhite : CoastalUiPixelArt.InkOutline;

            // Enable Sell All Fish if player has any fish.
            bool hasFish = false;
            for (int i = 0; i < model.SlotCount; i++)
            {
                InventorySlot s = model.GetSlot(i);
                if (!s.IsEmpty && catalog != null && catalog.TryGetSpec(s.ItemId, out ItemSpec sp) && sp.Category == ItemCategory.Fish && sp.IsSellable)
                {
                    hasFish = true;
                    break;
                }
            }
            sellAllFishBtn.interactable = hasFish;

            int activeRows = 0;

            if (isBuyTab)
            {
                IReadOnlyList<ItemSpec> buyable = catalog != null ? catalog.ShopBuyableItems : null;
                if (buyable != null)
                {
                    for (int i = 0; i < buyable.Count; i++)
                    {
                        ItemSpec spec = buyable[i];
                        if (!spec.IsValid || !spec.IsBuyable) continue;

                        int owned = model.GetCount(spec.Id);
                        ShopRowView row = GetOrCreateRow(activeRows++);
                        row.ItemId = spec.Id;
                        row.IsBuyMode = true;
                        row.Icon.sprite = sprites.GetItemIcon(spec.Id);
                        row.NameText.text = GameLocalization.GetItemName(spec.Id, spec.DisplayName);
                        row.SubText.text = GameLocalization.TF("{0}  (Owned: {1})", "{0}  (Đang có: {1})", spec.Description, owned);
                        row.PriceText.text = string.Concat(spec.BuyPrice.ToString(), "g");
                        row.ActionBtn.GetComponent<UnityEngine.UI.Image>().sprite = sprites.TealButton;
                        row.ActionBtnLabel.text = GameLocalization.T("Buy x1", "Mua x1");
                        row.ActionBtnLabel.color = CoastalUiPixelArt.Cream;
                        row.ActionBtn.interactable = model.Gold >= spec.BuyPrice && model.CanAddItem(spec.Id, 1, spec.MaxStack);
                    }
                }
            }
            else
            {
                seenSellIds.Clear();
                for (int i = 0; i < model.SlotCount; i++)
                {
                    InventorySlot slot = model.GetSlot(i);
                    if (slot.IsEmpty || !seenSellIds.Add(slot.ItemId)) continue;
                    if (catalog == null || !catalog.TryGetSpec(slot.ItemId, out ItemSpec spec) || !spec.IsSellable) continue;

                    int owned = model.GetCount(spec.Id);
                    if (owned <= 0) continue;

                    ShopRowView row = GetOrCreateRow(activeRows++);
                    row.ItemId = spec.Id;
                    row.IsBuyMode = false;
                    row.Icon.sprite = sprites.GetItemIcon(spec.Id);
                    row.NameText.text = string.Concat(GameLocalization.GetItemName(spec.Id, spec.DisplayName), " (x", owned.ToString(), ")");
                    row.SubText.text = string.Concat(spec.Category.ToString(), "  |  ", spec.Description);
                    row.PriceText.text = string.Concat("+", spec.SellPrice.ToString(), "g");
                    row.ActionBtn.GetComponent<UnityEngine.UI.Image>().sprite = sprites.GoldButton;
                    row.ActionBtnLabel.text = GameLocalization.T("Sell x1", "Bán x1");
                    row.ActionBtnLabel.color = CoastalUiPixelArt.InkDeep;
                    row.ActionBtn.interactable = owned > 0;
                }
            }

            for (int i = activeRows; i < rowPool.Count; i++)
            {
                if (rowPool[i].Root.activeSelf)
                {
                    rowPool[i].Root.SetActive(false);
                }
            }

            emptyStateText.gameObject.SetActive(activeRows == 0);
        }

        ShopRowView GetOrCreateRow(int index)
        {
            while (rowPool.Count <= index)
            {
                rowPool.Add(new ShopRowView(listContent, sprites, font, HandleRowAction));
            }
            ShopRowView row = rowPool[index];
            if (!row.Root.activeSelf)
            {
                row.Root.SetActive(true);
            }
            return row;
        }

        void HandleRowAction(ShopRowView row)
        {
            if (boundInventory == null || string.IsNullOrEmpty(row.ItemId)) return;

            if (row.IsBuyMode)
            {
                if (boundInventory.TryBuy(row.ItemId, 1, out int cost))
                {
                    string display = boundInventory.Catalog.TryGetSpec(row.ItemId, out ItemSpec spec)
                        ? GameLocalization.GetItemName(row.ItemId, spec.DisplayName)
                        : GameLocalization.GetItemName(row.ItemId, row.ItemId);
                    toastText.text = GameLocalization.TF("Bought 1x {0} (-{1}g).", "Đã mua 1x {0} (-{1}g).", display, cost);
                    toastText.color = CoastalUiPixelArt.LanternGlow;
                }
                else
                {
                    toastText.text = GameLocalization.T("Purchase failed: insufficient Gold or full pack.", "Mua thất bại: không đủ Vàng hoặc túi đã đầy.");
                    toastText.color = CoastalUiPixelArt.CoralLight;
                }
            }
            else
            {
                if (boundInventory.TrySell(row.ItemId, 1, out int earned))
                {
                    string display = boundInventory.Catalog.TryGetSpec(row.ItemId, out ItemSpec spec)
                        ? GameLocalization.GetItemName(row.ItemId, spec.DisplayName)
                        : GameLocalization.GetItemName(row.ItemId, row.ItemId);
                    toastText.text = GameLocalization.TF("Sold 1x {0} (+{1}g).", "Đã bán 1x {0} (+{1}g).", display, earned);
                    toastText.color = CoastalUiPixelArt.CatchGreenLight;
                }
                else
                {
                    toastText.text = GameLocalization.T("Could not sell item.", "Không thể bán vật phẩm.");
                    toastText.color = CoastalUiPixelArt.CoralLight;
                }
            }

            Refresh(boundInventory);
        }

        void HandleSellAllFish()
        {
            if (boundInventory == null) return;
            if (boundInventory.SellAllFish(out int sold, out int earned))
            {
                toastText.text = GameLocalization.TF("Sold {0} fish for +{1}g!", "Đã bán {0} con cá, nhận +{1}g!", sold, earned);
                toastText.color = CoastalUiPixelArt.LanternGlow;
            }
            else
            {
                toastText.text = GameLocalization.T("No fish in your pack to sell.", "Không có cá trong túi để bán.");
                toastText.color = CoastalUiPixelArt.Parchment;
            }
            Refresh(boundInventory);
        }
    }
}
