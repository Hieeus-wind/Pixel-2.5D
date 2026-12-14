using System;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Persistent scenic scene transition &amp; loading overlay attached to AppSessionRoot.
    /// Renders a full-screen twilight coastal panorama with subtle Ken Burns zoom,
    /// floating Aetherlands logo, cardless rotating Aether spinner, localized EN/VI status,
    /// and a minimalist glowing hairline progress bar with a leading diamond spark.
    /// </summary>
    public sealed class LoadingScreenOverlay : MonoBehaviour
    {
        const float FadeInDuration = 0.22f;
        const float FadeOutDuration = 0.30f;
        const float LogoBaseY = 56f;
        const float SpinnerDegreesPerSecond = -190f;
        const float KenBurnsMaxZoom = 1.035f;
        const float KenBurnsDuration = 6.0f;

        static LoadingScreenOverlay Instance;

        CoastalUiSpriteBank sprites;
        GameObject rootPanel;
        CanvasGroup rootGroup;
        RectTransform bgImageRect;
        RectTransform logoRect;
        RectTransform spinnerRect;
        Image spinnerImage;
        Text statusLabel;
        Image progressFill;
        RectTransform sparkHeadRect;
        SceneTransitionManager boundManager;
        string lastRawStatus = string.Empty;

        bool targetVisible;
        float currentAlpha;
        float targetProgress;
        float displayProgress;
        float visibleElapsed;
        float spinnerAngle;

        public static LoadingScreenOverlay EnsureCreated(AppSessionRoot session)
        {
            if (Instance != null) return Instance;
            if (session == null) return null;

            var go = new GameObject("LoadingScreenOverlay");
            go.transform.SetParent(session.transform, false);
            var overlay = go.AddComponent<LoadingScreenOverlay>();
            overlay.Build(session.Transitions);
            Instance = overlay;
            return overlay;
        }

        void Build(SceneTransitionManager manager)
        {
            boundManager = manager;
            sprites = new CoastalUiSpriteBank();
            Font font = CoastalUiFactory.ResolveFont();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            // Root full-screen curtain (deep twilight navy fallback underneath scenic art).
            rootPanel = CoastalUiFactory.CreatePanel("LoadingBackdrop", transform, sprites.SolidWhite, Image.Type.Simple, true, out var bgRect);
            rootPanel.GetComponent<Image>().color = new Color32(8, 12, 22, 255);
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            rootGroup = rootPanel.AddComponent<CanvasGroup>();
            rootGroup.alpha = 0f;
            rootGroup.blocksRaycasts = false;
            rootGroup.interactable = false;

            // Full-screen scenic twilight coastal panorama with subtle Ken Burns zoom.
            Sprite scenicBg = GameLogoLoader.LoadTransitionBackgroundSprite();
            if (scenicBg != null)
            {
                var scenicObj = new GameObject("TransitionScenicBg");
                scenicObj.transform.SetParent(rootPanel.transform, false);
                var scenicImg = scenicObj.AddComponent<Image>();
                scenicImg.sprite = scenicBg;
                scenicImg.preserveAspect = false;
                scenicImg.raycastTarget = false;
                scenicImg.color = Color.white;
                bgImageRect = scenicImg.rectTransform;
                CoastalUiFactory.Stretch(bgImageRect, 0f, 0f, 0f, 0f);
            }

            // Soft dark translucent tint veil so floating foreground elements pop cleanly.
            var veil = CoastalUiFactory.CreatePanel("TransitionVeil", rootPanel.transform, sprites.SolidWhite, Image.Type.Simple, false, out var veilRect);
            veil.GetComponent<Image>().color = new Color32(8, 12, 22, 108);
            CoastalUiFactory.Stretch(veilRect, 0f, 0f, 0f, 0f);

            // Subtle lower atmospheric shade band for high-contrast cardless text & progress bar.
            var bottomShade = CoastalUiFactory.CreatePanel("TransitionBottomShade", rootPanel.transform, sprites.SolidWhite, Image.Type.Simple, false, out var shadeRect);
            bottomShade.GetComponent<Image>().color = new Color32(6, 10, 20, 96);
            shadeRect.anchorMin = new Vector2(0f, 0f);
            shadeRect.anchorMax = new Vector2(1f, 0.34f);
            shadeRect.offsetMin = Vector2.zero;
            shadeRect.offsetMax = Vector2.zero;

            // Centered floating AETHERLANDS logo (no card!).
            Sprite logoSprite = GameLogoLoader.LoadLogoSprite();
            if (logoSprite != null)
            {
                var logoObj = new GameObject("LoadingGameLogo");
                logoObj.transform.SetParent(rootPanel.transform, false);
                var logoImg = logoObj.AddComponent<Image>();
                logoImg.sprite = logoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
                logoRect = logoImg.rectTransform;
                CoastalUiFactory.SetCenter(logoRect, 360f, 180f);
                logoRect.anchoredPosition = new Vector2(0f, LogoBaseY);
            }

            // Sleek rotating Aether Spinner (cardless, centered below logo).
            Sprite spinnerSprite = GameLogoLoader.LoadSpinnerSprite();
            if (spinnerSprite != null)
            {
                var spinObj = new GameObject("AetherSpinner");
                spinObj.transform.SetParent(rootPanel.transform, false);
                spinnerImage = spinObj.AddComponent<Image>();
                spinnerImage.sprite = spinnerSprite;
                spinnerImage.preserveAspect = true;
                spinnerImage.raycastTarget = false;
                spinnerImage.color = Color.white;
                spinnerRect = spinnerImage.rectTransform;
                CoastalUiFactory.SetCenter(spinnerRect, 42f, 42f);
                spinnerRect.anchoredPosition = new Vector2(0f, -94f);
            }

            // Cardless localized EN/VI status text with crisp outline & drop shadow.
            statusLabel = CoastalUiFactory.CreateText(
                "Status",
                rootPanel.transform,
                font,
                GameLocalization.T("Loading...", "Đang tải..."),
                16,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.MiddleCenter,
                FontStyle.Bold,
                false,
                true);
            CoastalUiFactory.SetCenter(statusLabel.rectTransform, 640f, 28f);
            statusLabel.rectTransform.anchoredPosition = new Vector2(0f, -140f);

            var statusOutline = statusLabel.gameObject.AddComponent<Outline>();
            statusOutline.effectColor = new Color32(8, 12, 22, 235);
            statusOutline.effectDistance = new Vector2(1.25f, -1.25f);

            var statusShadow = statusLabel.gameObject.AddComponent<Shadow>();
            statusShadow.effectColor = new Color32(4, 6, 14, 210);
            statusShadow.effectDistance = new Vector2(0f, -2f);

            // Minimalist sleek glowing progress bar (460x6px, cardless).
            var trackObj = CoastalUiFactory.CreatePanel("ProgressTrack", rootPanel.transform, sprites.SolidWhite, Image.Type.Simple, false, out var trackRect);
            trackObj.GetComponent<Image>().color = new Color32(10, 16, 28, 185);
            CoastalUiFactory.SetCenter(trackRect, 460f, 6f);
            trackRect.anchoredPosition = new Vector2(0f, -178f);

            var fillObj = CoastalUiFactory.CreatePanel("ProgressFill", trackObj.transform, sprites.SolidWhite, Image.Type.Simple, false, out var fillRect);
            progressFill = fillObj.GetComponent<Image>();
            progressFill.color = new Color32(79, 227, 232, 255); // Luminous cyan-teal #4FE3E8
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            // Bright glowing diamond spark gliding at the exact leading edge of displayProgress.
            var sparkContainer = new GameObject("ProgressSparkHead");
            sparkContainer.transform.SetParent(trackObj.transform, false);
            sparkHeadRect = sparkContainer.AddComponent<RectTransform>();
            sparkHeadRect.anchorMin = new Vector2(0f, 0.5f);
            sparkHeadRect.anchorMax = new Vector2(0f, 0.5f);
            sparkHeadRect.pivot = new Vector2(0.5f, 0.5f);
            sparkHeadRect.anchoredPosition = Vector2.zero;
            sparkHeadRect.sizeDelta = new Vector2(14f, 14f);

            var sparkGlow = CoastalUiFactory.CreatePanel("SparkGlow", sparkContainer.transform, sprites.SolidWhite, Image.Type.Simple, false, out var glowRect);
            sparkGlow.GetComponent<Image>().color = new Color32(79, 227, 232, 110);
            CoastalUiFactory.SetCenter(glowRect, 18f, 18f);
            glowRect.localEulerAngles = new Vector3(0f, 0f, 45f);

            var sparkCore = CoastalUiFactory.CreatePanel("SparkCore", sparkContainer.transform, sprites.SolidWhite, Image.Type.Simple, false, out var coreRect);
            sparkCore.GetComponent<Image>().color = new Color32(232, 254, 255, 255);
            CoastalUiFactory.SetCenter(coreRect, 10f, 10f);
            coreRect.localEulerAngles = new Vector3(0f, 0f, 45f);

            rootPanel.SetActive(false);

            if (boundManager != null)
            {
                boundManager.OnLoadingStateChanged += HandleLoadingState;
            }
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
        }

        void Update()
        {
            if (rootPanel == null || !rootPanel.activeSelf || rootGroup == null) return;

            float dt = Time.unscaledDeltaTime;
            visibleElapsed += dt;

            float targetAlpha = targetVisible ? 1f : 0f;
            float speed = targetVisible ? (1f / FadeInDuration) : (1f / FadeOutDuration);
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, dt * speed);
            rootGroup.alpha = currentAlpha;

            // Subtle Ken Burns zoom on the scenic background.
            if (bgImageRect != null)
            {
                float kbT = Mathf.Clamp01(visibleElapsed / KenBurnsDuration);
                float zoom = Mathf.Lerp(1.0f, KenBurnsMaxZoom, kbT);
                bgImageRect.localScale = new Vector3(zoom, zoom, 1f);
            }

            // Floating logo smooth scale-in + gentle vertical bob.
            if (logoRect != null)
            {
                float eased = 1f - ((1f - currentAlpha) * (1f - currentAlpha));
                float scale = Mathf.Lerp(0.95f, 1f, eased);
                logoRect.localScale = new Vector3(scale, scale, 1f);
                float bob = Mathf.Sin(visibleElapsed * 1.8f) * 4f;
                logoRect.anchoredPosition = new Vector2(0f, LogoBaseY + bob);
            }

            // Sleek rotating Aether Spinner with subtle pulsing glow.
            if (spinnerRect != null)
            {
                spinnerAngle = (spinnerAngle + SpinnerDegreesPerSecond * dt) % 360f;
                spinnerRect.localEulerAngles = new Vector3(0f, 0f, spinnerAngle);
                if (spinnerImage != null)
                {
                    float pulse = 0.80f + 0.20f * Mathf.Sin(visibleElapsed * 4.2f);
                    spinnerImage.color = new Color(1f, 1f, 1f, pulse);
                }
            }

            // Smooth hairline progress bar & leading diamond spark.
            if (progressFill != null)
            {
                displayProgress = Mathf.MoveTowards(displayProgress, targetProgress, dt * 2.8f);
                ApplyProgressVisual(displayProgress);
            }

            if (!targetVisible && currentAlpha <= 0.001f)
            {
                currentAlpha = 0f;
                rootGroup.alpha = 0f;
                rootPanel.SetActive(false);
            }
        }

        void ApplyProgressVisual(float progress)
        {
            float clamped = Mathf.Clamp01(progress);
            if (progressFill != null)
            {
                progressFill.rectTransform.anchorMax = new Vector2(clamped, 1f);
            }

            if (sparkHeadRect != null)
            {
                var anchor = new Vector2(clamped, 0.5f);
                sparkHeadRect.anchorMin = anchor;
                sparkHeadRect.anchorMax = anchor;
                sparkHeadRect.anchoredPosition = Vector2.zero;
                bool showSpark = clamped > 0.01f;
                if (sparkHeadRect.gameObject.activeSelf != showSpark)
                {
                    sparkHeadRect.gameObject.SetActive(showSpark);
                }
            }
        }

        void OnDestroy()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
            if (boundManager != null)
            {
                boundManager.OnLoadingStateChanged -= HandleLoadingState;
            }
            sprites?.Dispose();
            if (Instance == this) Instance = null;
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            if (rootPanel != null && rootPanel.activeSelf && statusLabel != null)
            {
                statusLabel.text = LocalizeStatus(lastRawStatus);
            }
        }

        void HandleLoadingState(bool visible, string status, float progress)
        {
            if (rootPanel == null) return;

            bool instant = IsAutomatedTestEnvironment();
            bool wasHidden = !rootPanel.activeSelf || (!targetVisible && visible);
            targetVisible = visible;

            if (visible)
            {
                if (!rootPanel.activeSelf)
                {
                    rootPanel.SetActive(true);
                    currentAlpha = instant ? 1f : 0f;
                }

                if (wasHidden)
                {
                    displayProgress = Mathf.Clamp01(progress);
                    visibleElapsed = 0f;
                    if (bgImageRect != null)
                    {
                        bgImageRect.localScale = Vector3.one;
                    }
                    ApplyProgressVisual(displayProgress);
                }

                targetProgress = Mathf.Clamp01(progress);
                lastRawStatus = status ?? string.Empty;
                if (statusLabel != null)
                {
                    statusLabel.text = LocalizeStatus(lastRawStatus);
                }

                if (rootGroup != null)
                {
                    rootGroup.blocksRaycasts = true;
                    if (instant)
                    {
                        currentAlpha = 1f;
                        rootGroup.alpha = 1f;
                    }
                }

                if (instant)
                {
                    displayProgress = targetProgress;
                    ApplyProgressVisual(displayProgress);
                }
            }
            else
            {
                targetProgress = 1f;
                if (rootGroup != null)
                {
                    // Allow interaction immediately while the curtain fades out.
                    rootGroup.blocksRaycasts = false;
                }

                if (instant)
                {
                    currentAlpha = 0f;
                    if (rootGroup != null) rootGroup.alpha = 0f;
                    rootPanel.SetActive(false);
                }
            }
        }

        static bool IsAutomatedTestEnvironment()
        {
            return GameObject.Find("Code-based tests runner") != null;
        }

        static string LocalizeStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return GameLocalization.T("Loading...", "Đang tải...");
            }

            if (!GameLocalization.IsVietnamese)
            {
                return status;
            }

            if (string.Equals(status, "Loading...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang tải...";
            }
            if (string.Equals(status, "Signing out...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang đăng xuất...";
            }
            if (string.Equals(status, "Preparing Aetherlands...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang khởi động Aetherlands...";
            }
            if (string.Equals(status, "Loading your travelers...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang tải danh sách nhân vật...";
            }
            if (string.Equals(status, "Saving character...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang lưu nhân vật...";
            }
            if (string.Equals(status, "Saving character and returning to Server Lobby...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang lưu nhân vật và quay về Sảnh Máy Chủ...";
            }
            if (string.Equals(status, "Disconnecting from shared room...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang ngắt kết nối phòng chơi...";
            }
            if (string.Equals(status, "Switching shared zone room...", StringComparison.OrdinalIgnoreCase))
            {
                return "Đang chuyển phòng khu vực...";
            }

            string result = status;
            if (result.StartsWith("Saving character before entering ", StringComparison.OrdinalIgnoreCase))
            {
                result = "Đang lưu nhân vật trước khi vào " + result.Substring("Saving character before entering ".Length);
            }
            else if (result.StartsWith("Joining ", StringComparison.OrdinalIgnoreCase))
            {
                result = "Đang vào phòng " + result.Substring("Joining ".Length);
            }
            else if (result.StartsWith("Traveling to ", StringComparison.OrdinalIgnoreCase))
            {
                result = "Đang di chuyển tới " + result.Substring("Traveling to ".Length);
            }
            else if (result.StartsWith("Entering ", StringComparison.OrdinalIgnoreCase))
            {
                result = "Đang vào " + result.Substring("Entering ".Length);
            }
            else if (result.StartsWith("Loading ", StringComparison.OrdinalIgnoreCase))
            {
                result = "Đang tải " + result.Substring("Loading ".Length);
            }
            else if (result.StartsWith("Connecting", StringComparison.OrdinalIgnoreCase))
            {
                result = "Đang kết nối...";
            }

            result = result
                .Replace("Coastal Crossing", GameLocalization.GetZoneName("coastal_crossing", "Coastal Crossing"))
                .Replace("Coastal Village", GameLocalization.GetZoneName("coastal_village", "Coastal Village"))
                .Replace("Whispering Forest", GameLocalization.GetZoneName("whispering_forest", "Whispering Forest"))
                .Replace("Sunken Reef Arena", GameLocalization.GetZoneName("sunken_reef_arena", "Sunken Reef Arena"));

            return result;
        }
    }
}
