using System;
using System.Collections.Generic;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Quests;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Silver-Steel Village Noticeboard Co-op Bounties modal (hotkey [J] or Noticeboard [E]).
    /// Displays the active day's 3 bounties with progress bars, reward previews, idempotent
    /// [Claim] buttons, [Claimed] badges, live localization updates, and [Close] / [Esc] support.
    /// </summary>
    public sealed class CoastalQuestBoardPanel : IDisposable
    {
        sealed class BountyRowView
        {
            public readonly GameObject Root;
            public readonly UnityEngine.UI.Image Icon;
            public readonly UnityEngine.UI.Text TitleText;
            public readonly UnityEngine.UI.Text DescriptionText;
            public readonly UnityEngine.UI.Text RewardText;
            public readonly RectTransform ProgressFillRect;
            public readonly UnityEngine.UI.Image ProgressFillImage;
            public readonly UnityEngine.UI.Text ProgressText;
            public readonly UnityEngine.UI.Button ActionBtn;
            public readonly UnityEngine.UI.Image ActionBtnImage;
            public readonly UnityEngine.UI.Text ActionBtnLabel;
            public string BountyId;

            public BountyRowView(
                Transform parent,
                CoastalUiSpriteBank sprites,
                Font font,
                Action<string> onClaimClicked)
            {
                Root = CoastalUiFactory.CreatePanel(
                    "BountyRow",
                    parent,
                    sprites.SlateInnerBox,
                    UnityEngine.UI.Image.Type.Sliced,
                    false,
                    out _);
                var le = Root.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 104f;
                le.minHeight = 104f;

                var iconFrame = CoastalUiFactory.CreatePanel(
                    "IconFrame",
                    Root.transform,
                    sprites.RecessedSlot,
                    UnityEngine.UI.Image.Type.Sliced,
                    false,
                    out var frameRect);
                frameRect.anchorMin = new Vector2(0f, 0.5f);
                frameRect.anchorMax = new Vector2(0f, 0.5f);
                frameRect.pivot = new Vector2(0f, 0.5f);
                frameRect.anchoredPosition = new Vector2(12f, 0f);
                frameRect.sizeDelta = new Vector2(54f, 54f);

                var iconGo = CoastalUiFactory.CreatePanel(
                    "Icon",
                    iconFrame.transform,
                    null,
                    UnityEngine.UI.Image.Type.Simple,
                    false,
                    out var iconRect);
                Icon = iconGo.GetComponent<UnityEngine.UI.Image>();
                Icon.preserveAspect = true;
                CoastalUiFactory.Stretch(iconRect, 6f, 6f, 6f, 6f);

                TitleText = CoastalUiFactory.CreateText(
                    "Title",
                    Root.transform,
                    font,
                    string.Empty,
                    15,
                    CoastalUiPixelArt.SelectIceWhite,
                    TextAnchor.UpperLeft,
                    FontStyle.Bold,
                    false,
                    true,
                    HorizontalWrapMode.Wrap,
                    VerticalWrapMode.Truncate);
                TitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
                TitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
                TitleText.rectTransform.pivot = new Vector2(0f, 1f);
                TitleText.rectTransform.anchoredPosition = new Vector2(78f, -10f);
                TitleText.rectTransform.sizeDelta = new Vector2(-224f, 22f);

                DescriptionText = CoastalUiFactory.CreateText(
                    "Description",
                    Root.transform,
                    font,
                    string.Empty,
                    12,
                    CoastalUiPixelArt.Parchment,
                    TextAnchor.UpperLeft,
                    FontStyle.Normal,
                    true,
                    false,
                    HorizontalWrapMode.Wrap,
                    VerticalWrapMode.Truncate);
                DescriptionText.rectTransform.anchorMin = new Vector2(0f, 1f);
                DescriptionText.rectTransform.anchorMax = new Vector2(1f, 1f);
                DescriptionText.rectTransform.pivot = new Vector2(0f, 1f);
                DescriptionText.rectTransform.anchoredPosition = new Vector2(78f, -33f);
                DescriptionText.rectTransform.sizeDelta = new Vector2(-224f, 20f);

                // Progress bar track + fill + numeric counter ("2 / 3")
                var barBg = CoastalUiFactory.CreatePanel(
                    "ProgressTrack",
                    Root.transform,
                    sprites.VitalsBarFrame,
                    UnityEngine.UI.Image.Type.Sliced,
                    false,
                    out var barBgRect);
                barBgRect.anchorMin = new Vector2(0f, 0f);
                barBgRect.anchorMax = new Vector2(0f, 0f);
                barBgRect.pivot = new Vector2(0f, 0f);
                barBgRect.anchoredPosition = new Vector2(78f, 32f);
                barBgRect.sizeDelta = new Vector2(220f, 16f);

                var fillGo = CoastalUiFactory.CreatePanel(
                    "ProgressFill",
                    barBg.transform,
                    sprites.XpBarFill,
                    UnityEngine.UI.Image.Type.Sliced,
                    false,
                    out ProgressFillRect);
                ProgressFillImage = fillGo.GetComponent<UnityEngine.UI.Image>();
                ProgressFillRect.anchorMin = new Vector2(0f, 0f);
                ProgressFillRect.anchorMax = new Vector2(0f, 1f);
                ProgressFillRect.offsetMin = new Vector2(2f, 2f);
                ProgressFillRect.offsetMax = new Vector2(-2f, -2f);

                ProgressText = CoastalUiFactory.CreateText(
                    "ProgressLabel",
                    barBg.transform,
                    font,
                    "0 / 1",
                    11,
                    CoastalUiPixelArt.SelectIceWhite,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold,
                    false,
                    true,
                    HorizontalWrapMode.Overflow,
                    VerticalWrapMode.Overflow);
                CoastalUiFactory.Stretch(ProgressText.rectTransform, 2f, 0f, 2f, 0f);

                RewardText = CoastalUiFactory.CreateText(
                    "Reward",
                    Root.transform,
                    font,
                    string.Empty,
                    12,
                    CoastalUiPixelArt.LanternGlow,
                    TextAnchor.LowerLeft,
                    FontStyle.Bold,
                    true,
                    false,
                    HorizontalWrapMode.Wrap,
                    VerticalWrapMode.Truncate);
                RewardText.rectTransform.anchorMin = new Vector2(0f, 0f);
                RewardText.rectTransform.anchorMax = new Vector2(1f, 0f);
                RewardText.rectTransform.pivot = new Vector2(0f, 0f);
                RewardText.rectTransform.anchoredPosition = new Vector2(78f, 8f);
                RewardText.rectTransform.sizeDelta = new Vector2(-224f, 20f);

                ActionBtn = CoastalUiFactory.CreateButton(
                    "ClaimBtn",
                    Root.transform,
                    sprites.GoldButton,
                    font,
                    "Claim",
                    13,
                    CoastalUiPixelArt.InkOutline,
                    () =>
                    {
                        if (!string.IsNullOrEmpty(BountyId))
                        {
                            onClaimClicked?.Invoke(BountyId);
                        }
                    },
                    out var btnRect,
                    out ActionBtnLabel);
                ActionBtnImage = ActionBtn.GetComponent<UnityEngine.UI.Image>();
                btnRect.anchorMin = new Vector2(1f, 0.5f);
                btnRect.anchorMax = new Vector2(1f, 0.5f);
                btnRect.pivot = new Vector2(1f, 0.5f);
                btnRect.anchoredPosition = new Vector2(-14f, 0f);
                btnRect.sizeDelta = new Vector2(118f, 38f);
            }
        }

        readonly CoastalUiSpriteBank sprites;
        readonly Font font;
        readonly Action<string> onClaimRequested;
        readonly GameObject rootObj;
        readonly UnityEngine.UI.Text titleText;
        readonly UnityEngine.UI.Text dayBadgeText;
        readonly UnityEngine.UI.Text subtitleText;
        readonly RectTransform listContent;
        readonly UnityEngine.UI.Text toastText;
        readonly UnityEngine.UI.Text closeFooterLabel;
        readonly List<BountyRowView> rowPool = new List<BountyRowView>(4);

        BountyTrackerModel boundTracker;
        PlayerInventory boundInventory;
        bool disposed;

        public bool IsOpen => rootObj != null && rootObj.activeSelf;

        public CoastalQuestBoardPanel(
            Transform canvasRoot,
            CoastalUiSpriteBank spriteBank,
            Font uiFont,
            Action onCloseClicked,
            Action<string> onClaimClicked)
        {
            sprites = spriteBank;
            font = uiFont != null ? uiFont : CoastalUiFontProvider.GetGameFont();
            onClaimRequested = onClaimClicked;

            rootObj = CoastalUiFactory.CreatePanel(
                "QuestBoardBackdrop",
                canvasRoot,
                sprites.SolidWhite,
                UnityEngine.UI.Image.Type.Simple,
                true,
                out var bgRect);
            rootObj.GetComponent<UnityEngine.UI.Image>().color = CoastalUiPixelArt.DimBackdrop;
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var window = CoastalUiFactory.CreatePanel(
                "QuestBoardWindow",
                rootObj.transform,
                sprites.SilverPanel,
                UnityEngine.UI.Image.Type.Sliced,
                true,
                out var winRect);
            CoastalUiFactory.SetCenter(winRect, 760f, 512f);
            winRect.anchoredPosition = new Vector2(0f, -16f);

            var topClasp = CoastalUiFactory.CreatePanel(
                "TopDiamondClasp",
                window.transform,
                sprites.DiamondClasp,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var claspRect);
            topClasp.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            claspRect.anchorMin = new Vector2(0.5f, 1f);
            claspRect.anchorMax = new Vector2(0.5f, 1f);
            claspRect.pivot = new Vector2(0.5f, 0.5f);
            claspRect.anchoredPosition = new Vector2(0f, 8f);
            claspRect.sizeDelta = new Vector2(26f, 26f);

            // Header bar
            var header = CoastalUiFactory.CreatePanel(
                "Header",
                window.transform,
                sprites.SilverHeader,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var headerRect);
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -10f);
            headerRect.sizeDelta = new Vector2(-20f, 44f);

            titleText = CoastalUiFactory.CreateText(
                "Title",
                header.transform,
                font,
                GameLocalization.T("VILLAGE NOTICEBOARD", "BẢNG NHIỆM VỤ LÀNG"),
                20,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.MiddleLeft,
                FontStyle.Bold,
                false,
                true);
            CoastalUiFactory.Stretch(titleText.rectTransform, 16f, 4f, 200f, 4f);

            dayBadgeText = CoastalUiFactory.CreateText(
                "DayBadge",
                header.transform,
                font,
                "Day 1",
                14,
                CoastalUiPixelArt.LanternGlow,
                TextAnchor.MiddleRight,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            dayBadgeText.rectTransform.anchorMin = new Vector2(1f, 0f);
            dayBadgeText.rectTransform.anchorMax = new Vector2(1f, 1f);
            dayBadgeText.rectTransform.pivot = new Vector2(1f, 0.5f);
            dayBadgeText.rectTransform.anchoredPosition = new Vector2(-50f, 0f);
            dayBadgeText.rectTransform.sizeDelta = new Vector2(120f, 0f);

            CoastalUiFactory.CreateButton(
                "CloseBtn",
                header.transform,
                sprites.CloseBadge,
                font,
                null,
                12,
                Color.white,
                onCloseClicked,
                out var closeRect,
                out _);
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);
            closeRect.sizeDelta = new Vector2(28f, 28f);

            // Subtitle hint strip
            subtitleText = CoastalUiFactory.CreateText(
                "Subtitle",
                window.transform,
                font,
                string.Empty,
                12,
                CoastalUiPixelArt.MutedText,
                TextAnchor.MiddleLeft,
                FontStyle.Normal,
                true,
                false);
            subtitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            subtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            subtitleText.rectTransform.anchoredPosition = new Vector2(0f, -60f);
            subtitleText.rectTransform.sizeDelta = new Vector2(-40f, 22f);

            // Scrollable bounty card list
            CoastalUiFactory.CreateScrollView("BountyScroll", window.transform, sprites.RecessedSlot, out var scrollRect, out listContent);
            scrollRect.anchorMin = new Vector2(0f, 0f);
            scrollRect.anchorMax = new Vector2(1f, 1f);
            scrollRect.offsetMin = new Vector2(18f, 56f);
            scrollRect.offsetMax = new Vector2(-18f, -86f);

            // Bottom toast strip + Close button
            var toastBg = CoastalUiFactory.CreatePanel(
                "ToastBar",
                window.transform,
                sprites.NavyHeader,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var toastRect);
            toastRect.anchorMin = new Vector2(0f, 0f);
            toastRect.anchorMax = new Vector2(1f, 0f);
            toastRect.pivot = new Vector2(0f, 0f);
            toastRect.anchoredPosition = new Vector2(18f, 12f);
            toastRect.sizeDelta = new Vector2(-156f, 34f);

            toastText = CoastalUiFactory.CreateText(
                "ToastText",
                toastBg.transform,
                font,
                string.Empty,
                13,
                CoastalUiPixelArt.MintFoam,
                TextAnchor.MiddleLeft,
                FontStyle.Normal,
                true);
            CoastalUiFactory.Stretch(toastText.rectTransform, 14f, 4f, 14f, 4f);

            CoastalUiFactory.CreateButton(
                "CloseFooterBtn",
                window.transform,
                sprites.SilverButton,
                font,
                "Close [Esc]",
                13,
                CoastalUiPixelArt.InkOutline,
                onCloseClicked,
                out var footerCloseRect,
                out closeFooterLabel);
            footerCloseRect.anchorMin = new Vector2(1f, 0f);
            footerCloseRect.anchorMax = new Vector2(1f, 0f);
            footerCloseRect.pivot = new Vector2(1f, 0f);
            footerCloseRect.anchoredPosition = new Vector2(-18f, 12f);
            footerCloseRect.sizeDelta = new Vector2(114f, 34f);

            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            RefreshStaticLocalization();
            SetToast(GameLocalization.T(
                "Complete daily bounties to earn Gold, XP, and bonus gear!",
                "Hoàn thành nhiệm vụ hằng ngày để nhận Vàng, XP và vật phẩm thưởng!"), true);

            rootObj.SetActive(false);
        }

        public void BindTracker(BountyTrackerModel tracker, PlayerInventory inventory)
        {
            if (boundTracker != tracker)
            {
                if (boundTracker != null)
                {
                    boundTracker.OnBountiesChanged -= HandleBountiesChanged;
                }

                boundTracker = tracker;
                if (boundTracker != null)
                {
                    boundTracker.OnBountiesChanged += HandleBountiesChanged;
                }
            }

            boundInventory = inventory;
            Refresh();
        }

        public void SetOpen(bool open, BountyTrackerModel tracker, PlayerInventory inventory)
        {
            BindTracker(tracker, inventory);
            if (rootObj != null && rootObj.activeSelf != open)
            {
                rootObj.SetActive(open);
            }

            if (open)
            {
                Refresh();
            }
        }

        public void ShowToast(string message, bool positive)
        {
            SetToast(message, positive);
        }

        public void RefreshLocalization()
        {
            RefreshStaticLocalization();
            Refresh();
        }

        public void Refresh()
        {
            if (disposed || rootObj == null) return;

            int dayNumber = boundTracker != null ? (boundTracker.CurrentDayIndex + 1) : 1;
            dayBadgeText.text = GameLocalization.TF("Day {0}", "Ngày {0}", dayNumber);

            IReadOnlyList<ActiveBountyState> bounties = boundTracker != null ? boundTracker.ActiveBounties : null;
            int count = bounties != null ? bounties.Count : 0;

            while (rowPool.Count < count)
            {
                rowPool.Add(new BountyRowView(listContent, sprites, font, onClaimRequested));
            }

            for (int i = 0; i < rowPool.Count; i++)
            {
                bool active = i < count;
                if (rowPool[i].Root.activeSelf != active)
                {
                    rowPool[i].Root.SetActive(active);
                }

                if (!active) continue;

                ActiveBountyState state = bounties[i];
                BountyDefinition def = state.Definition;
                BountyRowView row = rowPool[i];
                row.BountyId = def.Id;

                Sprite icon = !string.IsNullOrEmpty(def.BonusItemId) ? sprites.GetItemIcon(def.BonusItemId) : null;
                if (icon == null)
                {
                    icon = def.IsCoopBounty ? sprites.SwordIcon : sprites.GoldCoinIcon;
                }
                row.Icon.sprite = icon;
                row.Icon.color = icon != null ? Color.white : new Color(1f, 1f, 1f, 0f);

                string localizedTitle = GameLocalization.T(def.TitleEn, def.TitleVi);
                if (def.IsCoopBounty)
                {
                    string coopTag = GameLocalization.T("[CO-OP] ", "[HỢP TÁC] ");
                    row.TitleText.text = string.Concat(coopTag, localizedTitle);
                    row.TitleText.color = CoastalUiPixelArt.LanternGlow;
                }
                else
                {
                    row.TitleText.text = localizedTitle;
                    row.TitleText.color = CoastalUiPixelArt.SelectIceWhite;
                }

                row.DescriptionText.text = GameLocalization.T(def.DescriptionEn, def.DescriptionVi);

                // Progress bar fill
                float ratio = Mathf.Clamp01(state.CompletionRatio);
                row.ProgressFillRect.anchorMax = new Vector2(ratio, 1f);
                row.ProgressFillImage.sprite = state.IsCompleted ? sprites.XpBarFill : sprites.ManaBarFill;
                row.ProgressText.text = string.Concat(state.Progress.ToString(), " / ", def.TargetCount.ToString());

                // Reward preview
                string bonusItemName = ResolveItemDisplayName(def.BonusItemId);
                string rewardSummary = def.BonusItemCount > 0 && !string.IsNullOrEmpty(bonusItemName)
                    ? GameLocalization.TF(
                        "Reward: +{0}g  +{1} XP  +{2}x {3}",
                        "Thưởng: +{0}g  +{1} XP  +{2}x {3}",
                        def.GoldReward,
                        def.XpReward,
                        def.BonusItemCount,
                        bonusItemName)
                    : GameLocalization.TF(
                        "Reward: +{0}g  +{1} XP",
                        "Thưởng: +{0}g  +{1} XP",
                        def.GoldReward,
                        def.XpReward);
                row.RewardText.text = rewardSummary;

                // Action button state
                if (state.IsClaimed)
                {
                    row.ActionBtn.interactable = false;
                    row.ActionBtnImage.sprite = sprites.SlateButton;
                    row.ActionBtnLabel.text = GameLocalization.T("[Claimed]", "[Đã Nhận]");
                    row.ActionBtnLabel.color = CoastalUiPixelArt.MintFoam;
                }
                else if (state.CanClaim)
                {
                    row.ActionBtn.interactable = true;
                    row.ActionBtnImage.sprite = sprites.GoldButton;
                    row.ActionBtnLabel.text = GameLocalization.T("Claim", "Nhận");
                    row.ActionBtnLabel.color = CoastalUiPixelArt.InkOutline;
                }
                else
                {
                    row.ActionBtn.interactable = false;
                    row.ActionBtnImage.sprite = sprites.SlateButton;
                    row.ActionBtnLabel.text = GameLocalization.T("In Progress", "Đang Làm");
                    row.ActionBtnLabel.color = CoastalUiPixelArt.MutedText;
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
            if (boundTracker != null)
            {
                boundTracker.OnBountiesChanged -= HandleBountiesChanged;
                boundTracker = null;
            }
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            RefreshLocalization();
        }

        void HandleBountiesChanged()
        {
            if (IsOpen)
            {
                Refresh();
            }
        }

        void RefreshStaticLocalization()
        {
            if (titleText != null)
            {
                titleText.text = GameLocalization.T("VILLAGE NOTICEBOARD", "BẢNG NHIỆM VỤ LÀNG");
            }

            if (subtitleText != null)
            {
                subtitleText.text = GameLocalization.T(
                    "Daily Village & Co-op Bounties — Refreshes each new dawn. Press [J] anytime.",
                    "Nhiệm Vụ Làng & Hợp Tác Hằng Ngày — Làm mới mỗi bình minh. Nhấn [J] bất cứ lúc nào.");
            }

            if (closeFooterLabel != null)
            {
                closeFooterLabel.text = GameLocalization.T("Close [Esc]", "Đóng [Esc]");
            }
        }

        void SetToast(string message, bool positive)
        {
            if (toastText == null) return;
            toastText.text = message ?? string.Empty;
            toastText.color = positive ? CoastalUiPixelArt.MintFoam : CoastalUiPixelArt.CoralLight;
        }

        string ResolveItemDisplayName(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return string.Empty;
            string englishFallback = itemId;
            if (boundInventory != null && boundInventory.Catalog != null && boundInventory.Catalog.TryGetSpec(itemId, out ItemSpec spec))
            {
                englishFallback = spec.DisplayName;
            }
            return GameLocalization.GetItemName(itemId, englishFallback);
        }
    }
}
