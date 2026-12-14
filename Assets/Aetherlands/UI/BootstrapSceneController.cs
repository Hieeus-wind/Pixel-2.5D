using System.Collections;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Entry controller for 00_Bootstrap: initializes AppSessionRoot and LoadingScreenOverlay,
    /// displays the scenic Aetherlands game logo splash screen with a subtle rotating spinner,
    /// restores a remembered account if present, and routes to 01_Auth or 02_Character.
    /// </summary>
    public sealed class BootstrapSceneController : MonoBehaviour
    {
        const float SplashDurationSeconds = 1.6f;
        const float FadeInSeconds = 0.45f;
        const float SpinnerDegreesPerSecond = -190f;

        CoastalUiSpriteBank sprites;
        CanvasGroup logoGroup;
        RectTransform logoRect;
        RectTransform scenicBgRect;
        RectTransform spinnerRect;
        float spinnerAngle;
        bool routed;

        void Start()
        {
            var session = AppSessionRoot.EnsureInitialized();
            LoadingScreenOverlay.EnsureCreated(session);

            if (IsAutomatedTestEnvironment())
            {
                RouteNext(session);
                return;
            }

            BuildSplashUi();
            StartCoroutine(PlaySplashAndRoute(session));
        }

        void OnDestroy()
        {
            sprites?.Dispose();
        }

        void BuildSplashUi()
        {
            sprites = new CoastalUiSpriteBank();
            Font font = CoastalUiFactory.ResolveFont();

            var canvasGo = new GameObject("BootstrapSplashCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Scenic twilight coastal background behind midnight-navy translucent veil.
            Sprite scenicBg = GameLogoLoader.LoadTransitionBackgroundSprite();
            if (scenicBg != null)
            {
                var scenicObj = new GameObject("SplashScenicBg");
                scenicObj.transform.SetParent(canvasGo.transform, false);
                var scenicImg = scenicObj.AddComponent<Image>();
                scenicImg.sprite = scenicBg;
                scenicImg.preserveAspect = false;
                scenicImg.raycastTarget = false;
                scenicImg.color = Color.white;
                scenicBgRect = scenicImg.rectTransform;
                CoastalUiFactory.Stretch(scenicBgRect, 0f, 0f, 0f, 0f);
            }

            // Midnight-navy translucent veil (opaque fallback if scenic background is not yet baked).
            var bg = CoastalUiFactory.CreatePanel("SplashBackdrop", canvasGo.transform, sprites.SolidWhite, Image.Type.Simple, false, out var bgRect);
            bg.GetComponent<Image>().color = scenicBg != null
                ? new Color32(10, 14, 24, 145)
                : new Color32(10, 14, 24, 255);
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            // Centered logo container with fade + subtle scale pop.
            var logoHolder = new GameObject("SplashLogoHolder");
            logoHolder.transform.SetParent(canvasGo.transform, false);
            logoRect = logoHolder.AddComponent<RectTransform>();
            CoastalUiFactory.SetCenter(logoRect, 580f, 290f);
            logoRect.anchoredPosition = new Vector2(0f, 28f);
            logoGroup = logoHolder.AddComponent<CanvasGroup>();
            logoGroup.alpha = 0f;

            Sprite logoSprite = GameLogoLoader.LoadLogoSprite();
            if (logoSprite != null)
            {
                var logoObj = new GameObject("GameLogo");
                logoObj.transform.SetParent(logoHolder.transform, false);
                var img = logoObj.AddComponent<Image>();
                img.sprite = logoSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
                var imgRect = img.rectTransform;
                CoastalUiFactory.Stretch(imgRect, 0f, 0f, 0f, 0f);
            }
            else
            {
                var fallback = CoastalUiFactory.CreateText(
                    "FallbackTitle", logoHolder.transform, font,
                    "AETHERLANDS", 48, CoastalUiPixelArt.SelectIceWhite,
                    TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
                CoastalUiFactory.Stretch(fallback.rectTransform, 0f, 0f, 0f, 0f);
            }

            // Centered status row: subtle rotating Aether spinner + localized subtitle.
            var statusRow = new GameObject("SplashStatusRow", typeof(RectTransform));
            statusRow.transform.SetParent(canvasGo.transform, false);
            var rowRect = statusRow.GetComponent<RectTransform>();
            CoastalUiFactory.SetCenter(rowRect, 480f, 32f);
            rowRect.anchoredPosition = new Vector2(0f, -150f);

            var layout = statusRow.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 10f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            Sprite spinnerSprite = GameLogoLoader.LoadSpinnerSprite();
            if (spinnerSprite != null)
            {
                var spinObj = new GameObject("SplashSpinner");
                spinObj.transform.SetParent(statusRow.transform, false);
                var spinImg = spinObj.AddComponent<Image>();
                spinImg.sprite = spinnerSprite;
                spinImg.preserveAspect = true;
                spinImg.raycastTarget = false;
                spinImg.color = new Color32(220, 250, 255, 225);
                spinnerRect = spinImg.rectTransform;
                spinnerRect.sizeDelta = new Vector2(24f, 24f);
            }

            var subtitle = CoastalUiFactory.CreateText(
                "SplashSubtitle", statusRow.transform, font,
                GameLocalization.T("Preparing Aetherlands...", "Đang khởi động Aetherlands..."),
                15, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleLeft, FontStyle.Bold, false, true);
            var subFitter = subtitle.gameObject.AddComponent<ContentSizeFitter>();
            subFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            subFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var subOutline = subtitle.gameObject.AddComponent<Outline>();
            subOutline.effectColor = new Color32(8, 12, 22, 230);
            subOutline.effectDistance = new Vector2(1.2f, -1.2f);
        }

        IEnumerator PlaySplashAndRoute(AppSessionRoot session)
        {
            float elapsed = 0f;
            while (elapsed < SplashDurationSeconds)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / FadeInSeconds);
                float eased = 1f - ((1f - t) * (1f - t));
                if (logoGroup != null)
                {
                    logoGroup.alpha = eased;
                }
                if (logoRect != null)
                {
                    float scale = Mathf.Lerp(0.94f, 1f, eased);
                    logoRect.localScale = new Vector3(scale, scale, 1f);
                }
                if (scenicBgRect != null)
                {
                    float zoom = Mathf.Lerp(1.0f, 1.02f, Mathf.Clamp01(elapsed / SplashDurationSeconds));
                    scenicBgRect.localScale = new Vector3(zoom, zoom, 1f);
                }
                if (spinnerRect != null)
                {
                    spinnerAngle = (spinnerAngle + SpinnerDegreesPerSecond * dt) % 360f;
                    spinnerRect.localEulerAngles = new Vector3(0f, 0f, spinnerAngle);
                }

                if (elapsed >= 0.35f && HasSkipInput())
                {
                    break;
                }

                yield return null;
            }

            RouteNext(session);
        }

        void RouteNext(AppSessionRoot session)
        {
            if (routed || session == null) return;
            routed = true;

            if (session.AuthService != null && session.AuthService.TryRestoreRememberedAccount(out _))
            {
                session.Transitions.LoadSceneSimple(AppSceneNames.Character, "Loading your travelers...");
            }
            else
            {
                session.Transitions.LoadSceneSimple(AppSceneNames.Auth, "Preparing Aetherlands...");
            }
        }

        static bool HasSkipInput()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
            {
                return true;
            }

            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        static bool IsAutomatedTestEnvironment()
        {
            return GameObject.Find("Code-based tests runner") != null;
        }
    }
}
