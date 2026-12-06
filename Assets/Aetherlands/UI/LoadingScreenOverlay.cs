using System;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Persistent Silver-Steel loading overlay attached to AppSessionRoot.
    /// Listens to SceneTransitionManager.OnLoadingStateChanged.
    /// </summary>
    public sealed class LoadingScreenOverlay : MonoBehaviour
    {
        static LoadingScreenOverlay Instance;

        CoastalUiSpriteBank sprites;
        GameObject rootPanel;
        Text statusLabel;
        Image progressFill;
        SceneTransitionManager boundManager;
        string lastRawStatus = string.Empty;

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

            rootPanel = CoastalUiFactory.CreatePanel("LoadingBackdrop", transform, sprites.SolidWhite, Image.Type.Simple, true, out var bgRect);
            rootPanel.GetComponent<Image>().color = new Color32(12, 16, 26, 235);
            CoastalUiFactory.Stretch(bgRect, 0f, 0f, 0f, 0f);

            var card = CoastalUiFactory.CreatePanel("LoadingCard", rootPanel.transform, sprites.SilverPanel, Image.Type.Sliced, false, out var cardRect);
            CoastalUiFactory.SetCenter(cardRect, 480f, 138f);

            var inner = CoastalUiFactory.CreatePanel("Inner", card.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var innerRect);
            CoastalUiFactory.Stretch(innerRect, 14f, 14f, 14f, 14f);

            statusLabel = CoastalUiFactory.CreateText("Status", inner.transform, font, GameLocalization.T("Loading...", "Đang tải..."), 15, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            statusLabel.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            statusLabel.rectTransform.anchorMax = new Vector2(1f, 0.92f);
            statusLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            statusLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            var barFrame = CoastalUiFactory.CreatePanel("BarFrame", inner.transform, sprites.VitalsBarFrame, Image.Type.Sliced, false, out var barRect);
            barRect.anchorMin = new Vector2(0.08f, 0.18f);
            barRect.anchorMax = new Vector2(0.92f, 0.42f);
            barRect.offsetMin = Vector2.zero;
            barRect.offsetMax = Vector2.zero;

            var fillObj = CoastalUiFactory.CreatePanel("Fill", barFrame.transform, sprites.SolidWhite, Image.Type.Simple, false, out var fillRect);
            progressFill = fillObj.GetComponent<Image>();
            progressFill.color = CoastalUiPixelArt.MidTeal;
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = new Vector2(4f, 4f);
            fillRect.offsetMax = new Vector2(-4f, -4f);

            rootPanel.SetActive(false);

            if (boundManager != null)
            {
                boundManager.OnLoadingStateChanged += HandleLoadingState;
            }
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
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
            rootPanel.SetActive(visible);
            if (!visible) return;

            lastRawStatus = status ?? string.Empty;
            if (statusLabel != null)
            {
                statusLabel.text = LocalizeStatus(lastRawStatus);
            }

            if (progressFill != null)
            {
                var rt = progressFill.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            }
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

            string result = status;
            if (result.StartsWith("Traveling to ", StringComparison.OrdinalIgnoreCase))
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
