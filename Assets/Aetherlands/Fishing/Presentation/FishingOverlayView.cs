using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.Fishing
{
    /// <summary>
    /// Code-generated pixel-art UGUI overlay for the Aetherlands fishing system:
    /// cast power gauge, Stardew-style vertical reel minigame bar, caught/escaped toast,
    /// and subtle water-ready prompt in the unified Silver-Steel & Deep Slate-Navy RPG style.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class FishingOverlayView : MonoBehaviour
    {
        // Unified Silver-Steel & Deep Slate-Navy RPG Palette (matching CoastalUiPixelArt)
        static readonly Color32 InkOutline = new Color32(24, 20, 37, 255);
        static readonly Color32 SilverBright = new Color32(226, 234, 244, 255);
        static readonly Color32 SilverHighlight = new Color32(200, 212, 227, 255);
        static readonly Color32 SilverMid = new Color32(139, 155, 180, 255);
        static readonly Color32 SilverShadow = new Color32(90, 105, 136, 255);
        static readonly Color32 SilverDark = new Color32(62, 74, 99, 255);
        static readonly Color32 SlateNavyDeep = new Color32(31, 42, 62, 255);
        static readonly Color32 SlateNavy = new Color32(38, 51, 74, 255);
        static readonly Color32 SlotInnerShadow = new Color32(22, 30, 46, 255);
        static readonly Color32 SlotBevelLight = new Color32(70, 90, 120, 255);
        static readonly Color32 SelectIceWhite = new Color32(244, 247, 252, 255);
        static readonly Color32 MutedSilver = new Color32(176, 192, 214, 255);
        static readonly Color32 GoldAccent = new Color32(245, 196, 69, 255);
        static readonly Color32 GoldGlow = new Color32(255, 232, 133, 255);

        static readonly Color32 ProgressLow = new Color32(217, 56, 72, 255);
        static readonly Color32 ProgressMid = new Color32(245, 196, 69, 255);
        static readonly Color32 ProgressHigh = new Color32(59, 196, 75, 255);
        static readonly Color32 PromptWarningColor = new Color32(252, 148, 122, 255);

        static readonly string[] GameFontPriority =
        {
            "Bahnschrift",
            "Trebuchet MS",
            "Consolas",
            "Verdana",
            "Segoe UI"
        };

        static Font cachedRpgFont;

        public const string DefaultCastPrompt = "Hold [Space / E / Click] to Cast";
        public const string EquipRodPrompt = "Equip Fishing Rod [1] to fish";
        public const string LowManaPrompt = "Not enough Mana!";

        // Vertical offsets above the bottom edge (1280x720 reference resolution).
        // With the 9-slot Hotbar anchored at Top-Center and Vitals at Top-Left,
        // fishing prompts, cast power gauge, and catch/escape toast sit cleanly at Bottom-Center
        // with zero overlap against top HUD elements or each other.
        public const float PromptBottomY = 32f;
        public const float CastGaugeBottomY = 42f;
        public const float ToastBottomY = 96f;

        readonly List<UnityEngine.Object> ownedResources = new List<UnityEngine.Object>(32);
        readonly Dictionary<string, Sprite> fishSpriteCache = new Dictionary<string, Sprite>(8);

        Canvas rootCanvas;
        Font uiFont;
        Sprite defaultFishSprite;

        // Cast power gauge.
        GameObject castPanel;
        Image castFillImage;

        // Vertical reel minigame panel.
        GameObject minigamePanel;
        RectTransform waterTrackRect;
        RectTransform catchBarRect;
        Image catchBarImage;
        RectTransform fishIconRect;
        Image fishIconImage;
        RectTransform progressTrackRect;
        RectTransform progressFillRect;
        Image progressFillImage;
        GameObject perfectTagObj;

        // Caught / escaped toast.
        GameObject toastPanel;
        Image toastFishIcon;
        Text toastTitleText;
        Text toastDetailsText;
        Text toastCountText;

        // Idle cast prompt.
        GameObject promptPanel;
        Text promptLabel;
        string lastPromptText;
        Color lastPromptColor;

        bool initialized;
        string activeFishSpriteId;

        public void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            uiFont = ResolveRpgFont();

            Sprite silverPanelSprite = CreateSilverFrameSprite(ownedResources);
            Sprite slatePillSprite = CreateSlatePillSprite(ownedResources);
            Sprite waterColumnSprite = FishingPixelArt.CreateWaterColumnSprite(ownedResources);
            Sprite catchBarSprite = FishingPixelArt.CreateCatchBarSprite(ownedResources);
            Sprite solidWhite = FishingPixelArt.CreateSolidSprite(Color.white, ownedResources);
            defaultFishSprite = FishingPixelArt.CreateFishIconSprite(null, ownedResources);

            // Root Canvas.
            var canvasGo = new GameObject("FishingOverlayCanvas");
            canvasGo.transform.SetParent(transform, false);
            rootCanvas = canvasGo.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 40;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            BuildPrompt(canvasGo.transform, slatePillSprite);
            BuildCastGauge(canvasGo.transform, silverPanelSprite, solidWhite);
            BuildMinigamePanel(canvasGo.transform, silverPanelSprite, slatePillSprite, waterColumnSprite, catchBarSprite, solidWhite);
            BuildToastPanel(canvasGo.transform, silverPanelSprite, slatePillSprite);

            HideAll();
        }

        void BuildPrompt(Transform parent, Sprite frameSprite)
        {
            promptPanel = CreateImageObject("CastPrompt", parent, frameSprite, Image.Type.Sliced, out var rect);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, PromptBottomY);
            rect.sizeDelta = new Vector2(320f, 36f);

            promptLabel = CreateText("PromptLabel", promptPanel.transform, DefaultCastPrompt, 14, SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            Stretch(promptLabel.rectTransform, 12f, 4f, 12f, 4f);
            lastPromptText = DefaultCastPrompt;
            lastPromptColor = SelectIceWhite;
        }

        void BuildCastGauge(Transform parent, Sprite frameSprite, Sprite solidWhite)
        {
            castPanel = CreateImageObject("CastPowerPanel", parent, frameSprite, Image.Type.Sliced, out var rect);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, CastGaugeBottomY);
            rect.sizeDelta = new Vector2(268f, 52f);

            var label = CreateText("CastTitle", castPanel.transform, "CAST POWER", 12, GoldGlow, TextAnchor.UpperCenter, FontStyle.Bold, true);
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            label.rectTransform.sizeDelta = new Vector2(0f, 18f);

            var trackGo = CreateImageObject("CastTrack", castPanel.transform, solidWhite, Image.Type.Simple, out var trackRect);
            trackGo.GetComponent<Image>().color = InkOutline;
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0.5f, 0f);
            trackRect.anchoredPosition = new Vector2(0f, 10f);
            trackRect.sizeDelta = new Vector2(-24f, 14f);

            var fillGo = CreateImageObject("CastFill", trackGo.transform, solidWhite, Image.Type.Filled, out var fillRect);
            castFillImage = fillGo.GetComponent<Image>();
            castFillImage.fillMethod = Image.FillMethod.Horizontal;
            castFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            castFillImage.color = ProgressHigh;
            Stretch(fillRect, 2f, 2f, 2f, 2f);
        }

        void BuildMinigamePanel(Transform parent, Sprite frameSprite, Sprite badgeSprite, Sprite waterSprite, Sprite catchBarSprite, Sprite solidWhite)
        {
            minigamePanel = CreateImageObject("FishingMinigamePanel", parent, frameSprite, Image.Type.Sliced, out var rect);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(175f, 10f);
            rect.sizeDelta = new Vector2(98f, 344f);

            // Water column track on the left.
            var waterGo = CreateImageObject("WaterTrack", minigamePanel.transform, waterSprite, Image.Type.Simple, out waterTrackRect);
            waterTrackRect.anchorMin = new Vector2(0f, 0f);
            waterTrackRect.anchorMax = new Vector2(0f, 1f);
            waterTrackRect.pivot = new Vector2(0f, 0.5f);
            waterTrackRect.anchoredPosition = new Vector2(12f, 0f);
            waterTrackRect.sizeDelta = new Vector2(46f, -24f);

            // Green catch bar inside water track (scaled PPU multiplier so 4-texel border stays crisp).
            var barGo = CreateImageObject("CatchBar", waterGo.transform, catchBarSprite, Image.Type.Sliced, out catchBarRect);
            catchBarImage = barGo.GetComponent<Image>();
            catchBarImage.pixelsPerUnitMultiplier = 3f;
            catchBarRect.anchorMin = new Vector2(0.5f, 0f);
            catchBarRect.anchorMax = new Vector2(0.5f, 0f);
            catchBarRect.pivot = new Vector2(0.5f, 0f);
            catchBarRect.sizeDelta = new Vector2(42f, 76f);

            // Fish sprite inside water track.
            var fishGo = CreateImageObject("FishIcon", waterGo.transform, defaultFishSprite, Image.Type.Simple, out fishIconRect);
            fishIconImage = fishGo.GetComponent<Image>();
            fishIconImage.preserveAspect = true;
            fishIconRect.anchorMin = new Vector2(0.5f, 0f);
            fishIconRect.anchorMax = new Vector2(0.5f, 0f);
            fishIconRect.pivot = new Vector2(0.5f, 0.5f);
            fishIconRect.sizeDelta = new Vector2(42f, 28f);

            // Right-side vertical progress bar background.
            var progBgGo = CreateImageObject("ProgressTrack", minigamePanel.transform, solidWhite, Image.Type.Simple, out progressTrackRect);
            progBgGo.GetComponent<Image>().color = InkOutline;
            progressTrackRect.anchorMin = new Vector2(1f, 0f);
            progressTrackRect.anchorMax = new Vector2(1f, 1f);
            progressTrackRect.pivot = new Vector2(1f, 0.5f);
            progressTrackRect.anchoredPosition = new Vector2(-12f, 0f);
            progressTrackRect.sizeDelta = new Vector2(16f, -24f);

            var progFillGo = CreateImageObject("ProgressFill", progBgGo.transform, solidWhite, Image.Type.Simple, out progressFillRect);
            progressFillImage = progFillGo.GetComponent<Image>();
            progressFillImage.color = ProgressMid;
            progressFillRect.anchorMin = new Vector2(0f, 0f);
            progressFillRect.anchorMax = new Vector2(1f, 0f);
            progressFillRect.pivot = new Vector2(0.5f, 0f);
            progressFillRect.anchoredPosition = new Vector2(0f, 2f);
            progressFillRect.sizeDelta = new Vector2(-4f, 60f);

            // Small "PERFECT" badge above the bar.
            perfectTagObj = CreateImageObject("PerfectBadge", minigamePanel.transform, badgeSprite, Image.Type.Sliced, out var perfRect);
            perfRect.anchorMin = new Vector2(0.5f, 1f);
            perfRect.anchorMax = new Vector2(0.5f, 1f);
            perfRect.pivot = new Vector2(0.5f, 0f);
            perfRect.anchoredPosition = new Vector2(0f, 6f);
            perfRect.sizeDelta = new Vector2(96f, 24f);
            var perfText = CreateText("PerfectLabel", perfectTagObj.transform, "PERFECT", 11, GoldGlow, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            Stretch(perfText.rectTransform, 4f, 2f, 4f, 2f);
        }

        void BuildToastPanel(Transform parent, Sprite frameSprite, Sprite iconSlotSprite)
        {
            toastPanel = CreateImageObject("CatchToastPanel", parent, frameSprite, Image.Type.Sliced, out var rect);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, ToastBottomY);
            rect.sizeDelta = new Vector2(352f, 88f);

            var iconSlot = CreateImageObject("ToastIconFrame", toastPanel.transform, iconSlotSprite, Image.Type.Sliced, out var slotRect);
            slotRect.anchorMin = new Vector2(0f, 0.5f);
            slotRect.anchorMax = new Vector2(0f, 0.5f);
            slotRect.pivot = new Vector2(0f, 0.5f);
            slotRect.anchoredPosition = new Vector2(14f, 0f);
            slotRect.sizeDelta = new Vector2(64f, 56f);

            var iconGo = CreateImageObject("ToastFishIcon", iconSlot.transform, defaultFishSprite, Image.Type.Simple, out var iconRect);
            toastFishIcon = iconGo.GetComponent<Image>();
            toastFishIcon.preserveAspect = true;
            Stretch(iconRect, 6f, 6f, 6f, 6f);

            toastTitleText = CreateText("ToastTitle", toastPanel.transform, "Caught Anchovy!", 17, SelectIceWhite, TextAnchor.UpperLeft, FontStyle.Bold, true);
            toastTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            toastTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            toastTitleText.rectTransform.pivot = new Vector2(0f, 1f);
            toastTitleText.rectTransform.anchoredPosition = new Vector2(90f, -12f);
            toastTitleText.rectTransform.sizeDelta = new Vector2(-104f, 24f);

            toastDetailsText = CreateText("ToastDetails", toastPanel.transform, "18.5 cm  |  Common", 13, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Normal, false, true);
            toastDetailsText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            toastDetailsText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            toastDetailsText.rectTransform.pivot = new Vector2(0f, 0.5f);
            toastDetailsText.rectTransform.anchoredPosition = new Vector2(90f, -2f);
            toastDetailsText.rectTransform.sizeDelta = new Vector2(-104f, 22f);

            toastCountText = CreateText("ToastCount", toastPanel.transform, "Total Caught: 1", 12, MutedSilver, TextAnchor.LowerLeft, FontStyle.Normal, false, true);
            toastCountText.rectTransform.anchorMin = new Vector2(0f, 0f);
            toastCountText.rectTransform.anchorMax = new Vector2(1f, 0f);
            toastCountText.rectTransform.pivot = new Vector2(0f, 0f);
            toastCountText.rectTransform.anchoredPosition = new Vector2(90f, 12f);
            toastCountText.rectTransform.sizeDelta = new Vector2(-104f, 20f);
        }

        public void HideAll()
        {
            if (!initialized) return;
            promptPanel.SetActive(false);
            castPanel.SetActive(false);
            minigamePanel.SetActive(false);
            toastPanel.SetActive(false);
        }

        public void UpdatePrompt(bool showCastPrompt)
        {
            UpdatePrompt(showCastPrompt, DefaultCastPrompt, SelectIceWhite);
        }

        public void UpdatePrompt(bool showPrompt, string message, bool isWarning = false)
        {
            Color color = isWarning ? (Color)PromptWarningColor : (Color)SelectIceWhite;
            UpdatePrompt(showPrompt, message, color);
        }

        public void UpdatePrompt(bool showPrompt, string message, Color textColor)
        {
            EnsureInitialized();
            if (promptPanel.activeSelf != showPrompt)
            {
                promptPanel.SetActive(showPrompt);
            }

            if (!showPrompt || promptLabel == null) return;

            string resolved = string.IsNullOrEmpty(message) ? DefaultCastPrompt : message;
            if (!string.Equals(lastPromptText, resolved, System.StringComparison.Ordinal))
            {
                lastPromptText = resolved;
                promptLabel.text = resolved;
            }

            if (lastPromptColor != textColor)
            {
                lastPromptColor = textColor;
                promptLabel.color = textColor;
            }
        }

        public void UpdateCastGauge(bool visible, float normalizedPower)
        {
            EnsureInitialized();
            if (castPanel.activeSelf != visible)
            {
                castPanel.SetActive(visible);
            }

            if (!visible) return;
            float p = Mathf.Clamp01(normalizedPower);
            castFillImage.fillAmount = p;
            castFillImage.color = p < 0.5f
                ? Color.Lerp(FishingPixelArt.MintFoam, FishingPixelArt.Gold, p * 2f)
                : Color.Lerp(FishingPixelArt.Gold, FishingPixelArt.Coral, (p - 0.5f) * 2f);
        }

        public void UpdateMinigame(FishingMinigameSession session, FishSpeciesDefinition speciesDef)
        {
            EnsureInitialized();
            bool active = session != null;
            if (minigamePanel.activeSelf != active)
            {
                minigamePanel.SetActive(active);
            }

            if (!active) return;

            string speciesId = speciesDef != null ? speciesDef.id : session.Fish.Id;
            if (activeFishSpriteId != speciesId)
            {
                activeFishSpriteId = speciesId;
                fishIconImage.sprite = GetOrCreateFishSprite(speciesDef);
            }

            float trackHeight = waterTrackRect.rect.height;
            if (trackHeight <= 1f) trackHeight = 316f;

            // Green catch bar position and height.
            float barHeight = Mathf.Max(20f, session.BarSize * trackHeight);
            catchBarRect.sizeDelta = new Vector2(catchBarRect.sizeDelta.x, barHeight);
            catchBarRect.anchoredPosition = new Vector2(0f, session.BarBottom * trackHeight);
            catchBarImage.color = session.IsOverlapping ? Color.white : new Color(0.72f, 0.80f, 0.72f, 0.82f);

            // Fish sprite position.
            fishIconRect.anchoredPosition = new Vector2(0f, session.FishPosition * trackHeight);

            // Vertical progress bar fill and color ramp.
            float progTrackHeight = progressTrackRect.rect.height - 4f;
            if (progTrackHeight <= 1f) progTrackHeight = 312f;
            float progress = Mathf.Clamp01(session.CatchProgress);
            progressFillRect.sizeDelta = new Vector2(progressFillRect.sizeDelta.x, Mathf.Max(2f, progress * progTrackHeight));
            progressFillImage.color = progress < 0.5f
                ? Color.Lerp(ProgressLow, ProgressMid, progress * 2f)
                : Color.Lerp(ProgressMid, ProgressHigh, (progress - 0.5f) * 2f);

            if (perfectTagObj.activeSelf != session.IsPerfect)
            {
                perfectTagObj.SetActive(session.IsPerfect);
            }
        }

        public void ShowCaughtToast(CaughtFishResult result, FishSpeciesDefinition speciesDef, int totalCatchCount)
        {
            EnsureInitialized();
            toastPanel.SetActive(true);
            toastFishIcon.enabled = true;
            toastFishIcon.sprite = GetOrCreateFishSprite(speciesDef);

            toastTitleText.text = result.IsPerfect
                ? string.Concat("PERFECT! ", result.Species.DisplayName)
                : string.Concat("Caught ", result.Species.DisplayName, "!");
            toastDetailsText.text = string.Format("{0:0.0} cm  |  {1}", result.SizeCm, result.Species.Rarity);
            toastCountText.text = string.Format("Total Caught: {0}", totalCatchCount);
        }

        public void ShowEscapedToast(FishSpec species, int totalCatchCount)
        {
            EnsureInitialized();
            toastPanel.SetActive(true);
            toastFishIcon.enabled = false;
            toastTitleText.text = "The fish got away!";
            toastDetailsText.text = string.Concat(species.DisplayName, " slipped the hook.");
            toastCountText.text = string.Format("Total Caught: {0}", totalCatchCount);
        }

        public void HideToast()
        {
            if (!initialized) return;
            if (toastPanel.activeSelf)
            {
                toastPanel.SetActive(false);
            }
        }

        Sprite GetOrCreateFishSprite(FishSpeciesDefinition speciesDef)
        {
            if (speciesDef == null) return defaultFishSprite;

            string key = string.IsNullOrEmpty(speciesDef.id) ? speciesDef.name : speciesDef.id;
            if (fishSpriteCache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite created = FishingPixelArt.CreateFishIconSprite(speciesDef, ownedResources);
            fishSpriteCache[key] = created;
            return created;
        }

        static GameObject CreateImageObject(string name, Transform parent, Sprite sprite, Image.Type imageType, out RectTransform rect)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            rect = go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = imageType;
            img.raycastTarget = false;
            return go;
        }

        Text CreateText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment,
            FontStyle style = FontStyle.Normal,
            bool outline = false,
            bool shadow = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var text = go.AddComponent<Text>();
            text.font = uiFont;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            if (outline)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = InkOutline;
                ol.effectDistance = new Vector2(1f, -1f);
            }
            else if (shadow)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color32(16, 14, 26, 210);
                sh.effectDistance = new Vector2(1f, -1f);
            }

            return text;
        }

        static Font ResolveRpgFont()
        {
            if (cachedRpgFont != null) return cachedRpgFont;

            string[] installed = Font.GetOSInstalledFontNames();
            if (installed != null && installed.Length > 0)
            {
                for (int p = 0; p < GameFontPriority.Length; p++)
                {
                    string target = GameFontPriority[p];
                    for (int i = 0; i < installed.Length; i++)
                    {
                        if (string.Equals(installed[i], target, StringComparison.OrdinalIgnoreCase))
                        {
                            Font created = Font.CreateDynamicFontFromOSFont(installed[i], 16);
                            if (created != null)
                            {
                                cachedRpgFont = created;
                                return cachedRpgFont;
                            }
                        }
                    }
                }
            }

            cachedRpgFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (cachedRpgFont == null)
            {
                cachedRpgFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return cachedRpgFont;
        }

        static Sprite CreateSilverFrameSprite(List<UnityEngine.Object> owned)
        {
            const int s = 20;
            var pixels = new Color32[s * s];
            FillRect(pixels, s, 0, 0, s, s, InkOutline);
            Color32 clear = new Color32(0, 0, 0, 0);
            pixels[0] = clear;
            pixels[s - 1] = clear;
            pixels[(s - 1) * s] = clear;
            pixels[(s - 1) * s + (s - 1)] = clear;

            FillRect(pixels, s, 1, 1, s - 2, s - 2, SilverMid);
            FillRect(pixels, s, 2, s - 2, s - 4, 1, SilverBright);
            FillRect(pixels, s, 1, 2, 1, s - 4, SilverHighlight);
            FillRect(pixels, s, 2, 1, s - 4, 1, SilverShadow);
            FillRect(pixels, s, s - 2, 2, 1, s - 4, SilverShadow);
            pixels[(s - 2) * s + 1] = SilverBright;
            pixels[(s - 2) * s + (s - 2)] = SilverHighlight;
            pixels[1 * s + 1] = SilverDark;
            pixels[1 * s + (s - 2)] = SilverDark;

            FillRect(pixels, s, 2, 2, s - 4, s - 4, InkOutline);
            FillRect(pixels, s, 3, 3, s - 6, s - 6, SlateNavyDeep);
            return BuildSlicedUiSprite(pixels, s, 50f, new Vector4(3f, 3f, 3f, 3f), owned);
        }

        static Sprite CreateSlatePillSprite(List<UnityEngine.Object> owned)
        {
            const int s = 16;
            var pixels = new Color32[s * s];
            FillRect(pixels, s, 0, 0, s, s, InkOutline);
            FillRect(pixels, s, 1, 1, s - 2, s - 2, SlateNavy);
            FillRect(pixels, s, 1, s - 2, s - 2, 1, SlotBevelLight);
            FillRect(pixels, s, 1, 1, s - 2, 1, SlotInnerShadow);
            return BuildSlicedUiSprite(pixels, s, 50f, new Vector4(2f, 2f, 2f, 2f), owned);
        }

        static void FillRect(Color32[] pixels, int size, int x, int y, int w, int h, Color32 color)
        {
            for (int j = y; j < y + h; j++)
            {
                for (int i = x; i < x + w; i++)
                {
                    pixels[j * size + i] = color;
                }
            }
        }

        static Sprite BuildSlicedUiSprite(Color32[] pixels, int size, float ppu, Vector4 border, List<UnityEngine.Object> owned)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            if (owned != null)
            {
                owned.Add(tex);
                owned.Add(sprite);
            }
            return sprite;
        }

        static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        void OnDestroy()
        {
            fishSpriteCache.Clear();
            for (int i = 0; i < ownedResources.Count; i++)
            {
                if (ownedResources[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(ownedResources[i]);
                    }
                    else
                    {
                        DestroyImmediate(ownedResources[i]);
                    }
                }
            }

            ownedResources.Clear();
        }
    }
}
