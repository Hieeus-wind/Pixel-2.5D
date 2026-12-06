using System;
using Aetherlands.Coast;
using Aetherlands.Economy;
using Aetherlands.Networking;
using Aetherlands.Vitals;
using UnityEngine;

namespace Aetherlands.UI
{
    /// <summary>
    /// Top-left Pixel-Art RPG Vitals HUD matching the silver-steel & slate-navy layout:
    /// Ornate crested 64x64 Portrait Frame with Traveler portrait + Lv.X badge,
    /// 3 staggered horizontal bars (Red HP, Blue Mana, Green XP) with crisp dark-outlined
    /// white counters, XP readout below the green bar, contextual [F] Potion badge,
    /// and non-overlapping Level-Up & Potion feedback banners. Zero per-frame GC.
    /// </summary>
    public sealed class CoastalVitalsPanel
    {
        const float RootWidth = 286f;
        const float RootHeight = 96f;
        const float LevelUpTotalDuration = 2.5f;
        const float LevelUpFadeDuration = 0.7f;
        const float FeedbackTotalDuration = 1.8f;
        const float FeedbackFadeDuration = 0.5f;

        readonly GameObject rootObj;
        readonly UnityEngine.UI.Image portraitImage;
        readonly UnityEngine.UI.Text levelText;
        readonly GameObject potionHintBadge;
        readonly UnityEngine.UI.Text potionHintText;

        readonly RectTransform hpFillRect;
        readonly UnityEngine.UI.Text hpText;
        readonly RectTransform manaFillRect;
        readonly UnityEngine.UI.Text manaText;
        readonly RectTransform xpFillRect;
        readonly UnityEngine.UI.Text xpText;

        readonly GameObject feedbackObj;
        readonly CanvasGroup feedbackGroup;
        readonly UnityEngine.UI.Text feedbackText;

        readonly GameObject levelUpObj;
        readonly CanvasGroup levelUpGroup;
        readonly UnityEngine.UI.Text levelUpText;

        int lastLevel = -1;
        int lastHp = -1;
        int lastMaxHp = -1;
        int lastMana = -1;
        int lastMaxMana = -1;
        int lastXp = -1;
        int lastXpToNext = -1;
        bool lastIsMaxLevel;
        string lastDisplayName;
        bool lastPotionSelected;
        int lastLevelUpLevel;
        VitalsSettings lastLevelUpSettings;
        bool hasLevelUpContext;

        float levelUpTimer;
        float feedbackTimer;

        public GameObject Root => rootObj;

        public void SetPortraitSprite(Sprite customPortrait)
        {
            if (portraitImage != null && customPortrait != null)
            {
                portraitImage.sprite = customPortrait;
            }
        }

        public CoastalVitalsPanel(Transform canvasRoot, CoastalUiSpriteBank sprites, Font font)
        {
            // Top-left transparent container (no heavy card backdrop — crisp floating portrait + bars).
            rootObj = new GameObject("CoastalVitalsHud");
            rootObj.transform.SetParent(canvasRoot, false);
            var rootRect = rootObj.AddComponent<RectTransform>();
            CoastalUiFactory.SetTopLeft(rootRect, 14f, -8f, RootWidth, RootHeight);

            // 1. Ornate square Portrait Frame (64x70 including top silver crest).
            var portraitFrame = CoastalUiFactory.CreatePanel(
                "PortraitFrame",
                rootObj.transform,
                sprites.PortraitFrame,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var frameRect);
            portraitFrame.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            CoastalUiFactory.SetTopLeft(frameRect, 0f, 0f, 68f, 76f);

            // Procedural Traveler Portrait centered in the square portrait well.
            var portraitGo = CoastalUiFactory.CreatePanel(
                "TravelerPortrait",
                portraitFrame.transform,
                sprites.TravelerPortrait,
                UnityEngine.UI.Image.Type.Simple,
                false,
                out var portraitRect);
            portraitImage = portraitGo.GetComponent<UnityEngine.UI.Image>();
            portraitImage.preserveAspect = true;
            portraitRect.anchorMin = new Vector2(0.5f, 0f);
            portraitRect.anchorMax = new Vector2(0.5f, 0f);
            portraitRect.pivot = new Vector2(0.5f, 0f);
            portraitRect.anchoredPosition = new Vector2(0f, 9f);
            portraitRect.sizeDelta = new Vector2(48f, 48f);

            // Crisp Lv.X badge tucked at bottom-right corner of the portrait frame.
            var lvBadge = CoastalUiFactory.CreatePanel(
                "LevelBadge",
                portraitFrame.transform,
                sprites.LevelBadge,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var lvBadgeRect);
            lvBadgeRect.anchorMin = new Vector2(1f, 0f);
            lvBadgeRect.anchorMax = new Vector2(1f, 0f);
            lvBadgeRect.pivot = new Vector2(1f, 0f);
            lvBadgeRect.anchoredPosition = new Vector2(2f, -2f);
            lvBadgeRect.sizeDelta = new Vector2(46f, 19f);

            levelText = CoastalUiFactory.CreateText(
                "LevelLabel",
                lvBadge.transform,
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
            CoastalUiFactory.Stretch(levelText.rectTransform, 2f, 0f, 2f, 0f);

            // 2. Three sleek staggered horizontal bars to the right of the portrait.
            const float barsX = 72f;

            // Bar 1: Red HP bar (longest, 188px).
            CreateStaggeredBar(
                "HpBar",
                rootObj.transform,
                sprites.VitalsBarFrame,
                sprites.HpBarFill,
                font,
                barsX,
                -13f,
                188f,
                18f,
                "100/100",
                12,
                out hpFillRect,
                out hpText);

            // Bar 2: Blue Mana bar (medium, 168px).
            CreateStaggeredBar(
                "ManaBar",
                rootObj.transform,
                sprites.VitalsBarFrame,
                sprites.ManaBarFill,
                font,
                barsX,
                -35f,
                168f,
                18f,
                "60/60",
                12,
                out manaFillRect,
                out manaText);

            // Bar 3: Green XP bar (shorter, 146px) with XP text cleanly below it.
            var xpFrame = CoastalUiFactory.CreatePanel(
                "XpBarFrame",
                rootObj.transform,
                sprites.VitalsBarFrame,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var xpFrameRect);
            CoastalUiFactory.SetTopLeft(xpFrameRect, barsX, -57f, 146f, 13f);

            var xpClip = new GameObject("XpFillArea");
            xpClip.transform.SetParent(xpFrame.transform, false);
            var xpClipRect = xpClip.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(xpClipRect, 3f, 3f, 3f, 3f);

            CoastalUiFactory.CreatePanel(
                "XpFill",
                xpClip.transform,
                sprites.XpBarFill,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out xpFillRect);
            xpFillRect.anchorMin = new Vector2(0f, 0f);
            xpFillRect.anchorMax = new Vector2(0f, 1f);
            xpFillRect.offsetMin = Vector2.zero;
            xpFillRect.offsetMax = Vector2.zero;

            xpText = CoastalUiFactory.CreateText(
                "XpLabel",
                rootObj.transform,
                font,
                "0 / 100",
                12,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.UpperLeft,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            CoastalUiFactory.SetTopLeft(xpText.rectTransform, barsX + 4f, -73f, 124f, 18f);

            // Contextual [F] Use Potion pill tucked neatly next to XP readout when potion is selected.
            potionHintBadge = CoastalUiFactory.CreatePanel(
                "PotionHintBadge",
                rootObj.transform,
                sprites.TealButton,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var potionRect);
            CoastalUiFactory.SetTopLeft(potionRect, barsX + 110f, -73f, 96f, 20f);

            potionHintText = CoastalUiFactory.CreateText(
                "PotionHintLabel",
                potionHintBadge.transform,
                font,
                GameLocalization.T("[F] Potion", "[F] Hồi máu"),
                10,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(potionHintText.rectTransform, 2f, 0f, 2f, 0f);
            potionHintBadge.SetActive(false);

            // 3. Potion / Vitals feedback pill directly beneath the top-left HUD.
            feedbackObj = CoastalUiFactory.CreatePanel(
                "VitalsFeedbackPill",
                canvasRoot,
                sprites.SilverHeader,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var fbRect);
            CoastalUiFactory.SetTopLeft(fbRect, 14f, -104f, 252f, 26f);
            feedbackGroup = feedbackObj.AddComponent<CanvasGroup>();
            feedbackGroup.alpha = 0f;
            feedbackGroup.blocksRaycasts = false;
            feedbackGroup.interactable = false;

            feedbackText = CoastalUiFactory.CreateText(
                "FeedbackText",
                feedbackObj.transform,
                font,
                string.Empty,
                12,
                CoastalUiPixelArt.MintFoam,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                false,
                true);
            CoastalUiFactory.Stretch(feedbackText.rectTransform, 8f, 2f, 8f, 2f);
            feedbackObj.SetActive(false);

            // 4. Floating Golden Level-Up Celebration Toast cleanly below the top-center hotbar (y = -112px).
            levelUpObj = CoastalUiFactory.CreatePanel(
                "LevelUpCelebrationToast",
                canvasRoot,
                sprites.LevelUpBanner,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var lvlRect);
            CoastalUiFactory.SetTopCenter(lvlRect, -112f, 380f, 44f);
            levelUpGroup = levelUpObj.AddComponent<CanvasGroup>();
            levelUpGroup.alpha = 0f;
            levelUpGroup.blocksRaycasts = false;
            levelUpGroup.interactable = false;

            var leftStar = CoastalUiFactory.CreatePanel("LeftStar", levelUpObj.transform, sprites.LevelCrestIcon, UnityEngine.UI.Image.Type.Simple, false, out var lsRect);
            leftStar.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            lsRect.anchorMin = new Vector2(0f, 0.5f);
            lsRect.anchorMax = new Vector2(0f, 0.5f);
            lsRect.pivot = new Vector2(0f, 0.5f);
            lsRect.anchoredPosition = new Vector2(14f, 0f);
            lsRect.sizeDelta = new Vector2(20f, 20f);

            var rightStar = CoastalUiFactory.CreatePanel("RightStar", levelUpObj.transform, sprites.LevelCrestIcon, UnityEngine.UI.Image.Type.Simple, false, out var rsRect);
            rightStar.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;
            rsRect.anchorMin = new Vector2(1f, 0.5f);
            rsRect.anchorMax = new Vector2(1f, 0.5f);
            rsRect.pivot = new Vector2(1f, 0.5f);
            rsRect.anchoredPosition = new Vector2(-14f, 0f);
            rsRect.sizeDelta = new Vector2(20f, 20f);

            levelUpText = CoastalUiFactory.CreateText(
                "LevelUpLabel",
                levelUpObj.transform,
                font,
                string.Empty,
                15,
                CoastalUiPixelArt.LanternGlow,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                false,
                true);
            CoastalUiFactory.Stretch(levelUpText.rectTransform, 40f, 4f, 40f, 4f);
            levelUpObj.SetActive(false);

            lastDisplayName = CoastalPlayerProfile.LocalDisplayName;
        }

        static void CreateStaggeredBar(
            string name,
            Transform parent,
            Sprite frameSprite,
            Sprite fillSprite,
            Font font,
            float xOffset,
            float yOffset,
            float width,
            float height,
            string initialLabel,
            int fontSize,
            out RectTransform fillRect,
            out UnityEngine.UI.Text valueLabel)
        {
            var barFrame = CoastalUiFactory.CreatePanel(
                name,
                parent,
                frameSprite,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out var frameRect);
            CoastalUiFactory.SetTopLeft(frameRect, xOffset, yOffset, width, height);

            var fillClip = new GameObject("FillArea");
            fillClip.transform.SetParent(barFrame.transform, false);
            var clipRect = fillClip.AddComponent<RectTransform>();
            CoastalUiFactory.Stretch(clipRect, 3f, 3f, 3f, 3f);

            CoastalUiFactory.CreatePanel(
                "Fill",
                fillClip.transform,
                fillSprite,
                UnityEngine.UI.Image.Type.Sliced,
                false,
                out fillRect);
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            valueLabel = CoastalUiFactory.CreateText(
                "Value",
                barFrame.transform,
                font,
                initialLabel,
                fontSize,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.MiddleLeft,
                FontStyle.Bold,
                false,
                true,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            CoastalUiFactory.Stretch(valueLabel.rectTransform, 7f, 0f, 6f, 0f);
        }

        public void SetVisible(bool visible)
        {
            if (rootObj.activeSelf != visible)
            {
                rootObj.SetActive(visible);
            }

            if (!visible)
            {
                if (feedbackObj.activeSelf)
                {
                    feedbackObj.SetActive(false);
                }
            }
            else if (feedbackTimer > 0f && !feedbackObj.activeSelf)
            {
                feedbackObj.SetActive(true);
            }
        }

        public void RefreshDisplayName(string displayName)
        {
            string resolved = string.IsNullOrEmpty(displayName) ? CoastalPlayerProfile.LocalDisplayName : displayName;
            lastDisplayName = resolved;
        }

        public void RefreshPotionHint(PlayerInventory inventory)
        {
            bool potionSelected = false;
            if (inventory != null)
            {
                inventory.EnsureInitialized();
                InventorySlot selected = inventory.Model.SelectedHotbarSlot;
                potionSelected = !selected.IsEmpty &&
                    string.Equals(selected.ItemId, ItemIds.CoastalPotion, StringComparison.Ordinal);
            }

            if (potionSelected != lastPotionSelected)
            {
                lastPotionSelected = potionSelected;
                potionHintBadge.SetActive(potionSelected);
            }
        }

        public void RefreshLocalization(PlayerVitals vitals)
        {
            if (potionHintText != null)
            {
                potionHintText.text = GameLocalization.T("[F] Potion", "[F] Hồi máu");
            }

            lastLevel = -1;
            lastXp = -1;
            if (vitals != null)
            {
                RefreshVitals(vitals);
            }
            else if (levelText != null)
            {
                levelText.text = GameLocalization.TF("Lv.{0}", "Cấp {0}", 1);
            }

            if (levelUpTimer > 0f && hasLevelUpContext && levelUpText != null)
            {
                levelUpText.text = FormatLevelUpText(lastLevelUpLevel, lastLevelUpSettings);
            }
        }

        public void RefreshVitals(PlayerVitals vitals)
        {
            if (vitals == null) return;
            vitals.EnsureInitialized();
            PlayerVitalsModel model = vitals.Model;

            if (model.Level != lastLevel)
            {
                lastLevel = model.Level;
                levelText.text = GameLocalization.TF("Lv.{0}", "Cấp {0}", lastLevel);
            }

            if (model.CurrentHp != lastHp || model.MaxHp != lastMaxHp)
            {
                lastHp = model.CurrentHp;
                lastMaxHp = model.MaxHp;
                SetBarFill(hpFillRect, model.HpRatio);
                hpText.text = string.Concat(lastHp.ToString(), "/", lastMaxHp.ToString());
            }

            if (model.CurrentMana != lastMana || model.MaxMana != lastMaxMana)
            {
                lastMana = model.CurrentMana;
                lastMaxMana = model.MaxMana;
                SetBarFill(manaFillRect, model.ManaRatio);
                manaText.text = string.Concat(lastMana.ToString(), "/", lastMaxMana.ToString());
            }

            if (model.CurrentXp != lastXp || model.XpToNextLevel != lastXpToNext || model.IsMaxLevel != lastIsMaxLevel)
            {
                lastXp = model.CurrentXp;
                lastXpToNext = model.XpToNextLevel;
                lastIsMaxLevel = model.IsMaxLevel;
                SetBarFill(xpFillRect, model.XpRatio);
                xpText.text = lastIsMaxLevel
                    ? GameLocalization.T("MAX", "TỐI ĐA")
                    : string.Concat(lastXp.ToString(), " / ", lastXpToNext.ToString());
            }
        }

        static string FormatLevelUpText(int newLevel, VitalsSettings settings)
        {
            return GameLocalization.TF(
                "LEVEL UP!  Lv.{0}   +{1} HP   +{2} MP",
                "LÊN CẤP!  Cấp {0}   +{1} HP   +{2} MP",
                newLevel,
                settings.HpPerLevel,
                settings.ManaPerLevel);
        }

        public void ShowLevelUp(int newLevel, VitalsSettings settings)
        {
            lastLevelUpLevel = newLevel;
            lastLevelUpSettings = settings;
            hasLevelUpContext = true;
            levelUpText.text = FormatLevelUpText(newLevel, settings);
            levelUpTimer = LevelUpTotalDuration;
            levelUpGroup.alpha = 1f;
            if (!levelUpObj.activeSelf)
            {
                levelUpObj.SetActive(true);
            }
        }

        public void ShowFeedback(string message, bool isPositive = true)
        {
            if (string.IsNullOrEmpty(message)) return;
            feedbackText.text = message;
            feedbackText.color = isPositive ? CoastalUiPixelArt.MintFoam : CoastalUiPixelArt.LanternGlow;
            feedbackTimer = FeedbackTotalDuration;
            feedbackGroup.alpha = 1f;
            if (rootObj.activeSelf && !feedbackObj.activeSelf)
            {
                feedbackObj.SetActive(true);
            }
        }

        public void TickFade(float deltaTime)
        {
            if (levelUpTimer > 0f)
            {
                levelUpTimer -= deltaTime;
                if (levelUpTimer <= 0f)
                {
                    levelUpTimer = 0f;
                    levelUpGroup.alpha = 0f;
                    if (levelUpObj.activeSelf)
                    {
                        levelUpObj.SetActive(false);
                    }
                }
                else if (levelUpTimer < LevelUpFadeDuration)
                {
                    levelUpGroup.alpha = Mathf.Clamp01(levelUpTimer / LevelUpFadeDuration);
                }
                else if (levelUpGroup.alpha < 1f)
                {
                    levelUpGroup.alpha = 1f;
                }
            }

            if (feedbackTimer > 0f)
            {
                feedbackTimer -= deltaTime;
                if (feedbackTimer <= 0f)
                {
                    feedbackTimer = 0f;
                    feedbackGroup.alpha = 0f;
                    if (feedbackObj.activeSelf)
                    {
                        feedbackObj.SetActive(false);
                    }
                }
                else if (feedbackTimer < FeedbackFadeDuration)
                {
                    feedbackGroup.alpha = Mathf.Clamp01(feedbackTimer / FeedbackFadeDuration);
                }
                else if (feedbackGroup.alpha < 1f)
                {
                    feedbackGroup.alpha = 1f;
                }
            }
        }

        static void SetBarFill(RectTransform fillRect, float ratio)
        {
            float clamped = Mathf.Clamp01(ratio);
            fillRect.anchorMax = new Vector2(clamped, 1f);
            fillRect.gameObject.SetActive(clamped > 0.001f);
        }
    }
}
