using Aetherlands.AppFlow;
using UnityEngine;
using UnityEngine.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Bottom-center Silver-Steel interaction prompt pill listening to ZonePortalTrigger
    /// and WorldInteractableTrigger in gameplay scenes.
    /// </summary>
    public sealed class ZonePortalPromptView
    {
        readonly GameObject rootObj;
        readonly Text label;
        string portalText = string.Empty;
        string interactText = string.Empty;
        string resourceText = string.Empty;

        public ZonePortalPromptView(Transform canvasRoot, CoastalUiSpriteBank sprites, Font font)
        {
            rootObj = CoastalUiFactory.CreatePanel("ZonePortalPrompt", canvasRoot, sprites.SilverPanel, Image.Type.Sliced, false, out var rect);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 18f);
            rect.sizeDelta = new Vector2(420f, 44f);

            var inner = CoastalUiFactory.CreatePanel("Inner", rootObj.transform, sprites.SlateInnerBox, Image.Type.Sliced, false, out var inRect);
            CoastalUiFactory.Stretch(inRect, 6f, 6f, 6f, 6f);

            label = CoastalUiFactory.CreateText("PromptText", inner.transform, font, string.Empty, 13, CoastalUiPixelArt.MintFoam, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            CoastalUiFactory.Stretch(label.rectTransform, 10f, 2f, 10f, 2f);

            rootObj.SetActive(false);

            ZonePortalTrigger.OnActivePromptChanged += HandlePortalPrompt;
            WorldInteractableTrigger.OnInteractPromptChanged += HandleInteractPrompt;
            ForestResourceNode.OnResourcePromptChanged += HandleResourcePrompt;
        }

        public void Dispose()
        {
            ZonePortalTrigger.OnActivePromptChanged -= HandlePortalPrompt;
            WorldInteractableTrigger.OnInteractPromptChanged -= HandleInteractPrompt;
            ForestResourceNode.OnResourcePromptChanged -= HandleResourcePrompt;
        }

        void HandlePortalPrompt(string text)
        {
            portalText = text ?? string.Empty;
            Refresh();
        }

        void HandleInteractPrompt(string text)
        {
            interactText = text ?? string.Empty;
            Refresh();
        }

        void HandleResourcePrompt(string text)
        {
            resourceText = text ?? string.Empty;
            Refresh();
        }

        void Refresh()
        {
            if (rootObj == null || label == null) return;
            string active = !string.IsNullOrEmpty(portalText)
                ? portalText
                : (!string.IsNullOrEmpty(interactText) ? interactText : resourceText);
            bool show = !string.IsNullOrEmpty(active);
            rootObj.SetActive(show);
            if (show)
            {
                label.text = active;
            }
        }
    }
}
