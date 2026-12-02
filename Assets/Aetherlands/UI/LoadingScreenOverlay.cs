using Aetherlands.AppFlow;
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

            statusLabel = CoastalUiFactory.CreateText("Status", inner.transform, font, "Loading...", 15, CoastalUiPixelArt.SelectIceWhite, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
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
        }

        void OnDestroy()
        {
            if (boundManager != null)
            {
                boundManager.OnLoadingStateChanged -= HandleLoadingState;
            }
            sprites?.Dispose();
            if (Instance == this) Instance = null;
        }

        void HandleLoadingState(bool visible, string status, float progress)
        {
            if (rootPanel == null) return;
            rootPanel.SetActive(visible);
            if (!visible) return;

            if (statusLabel != null)
            {
                statusLabel.text = string.IsNullOrWhiteSpace(status) ? "Loading..." : status;
            }

            if (progressFill != null)
            {
                var rt = progressFill.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            }
        }
    }
}
