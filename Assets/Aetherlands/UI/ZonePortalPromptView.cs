using System;
using Aetherlands.AppFlow;
using Aetherlands.Coast;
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
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
        }

        public void Dispose()
        {
            ZonePortalTrigger.OnActivePromptChanged -= HandlePortalPrompt;
            WorldInteractableTrigger.OnInteractPromptChanged -= HandleInteractPrompt;
            ForestResourceNode.OnResourcePromptChanged -= HandleResourcePrompt;
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        void HandleLanguageChanged(GameLanguage _)
        {
            Refresh();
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
                label.text = LocalizePrompt(active);
            }
        }

        static string LocalizePrompt(string raw)
        {
            if (!GameLocalization.IsVietnamese || string.IsNullOrEmpty(raw))
            {
                return raw ?? string.Empty;
            }

            if (string.Equals(raw, "[E] Open Market Shop", StringComparison.OrdinalIgnoreCase))
            {
                return "[E] Mở Cửa Hàng Chợ";
            }

            if (raw.IndexOf("Noticeboard", StringComparison.OrdinalIgnoreCase) >= 0 && raw.StartsWith("[E]", StringComparison.Ordinal))
            {
                return "[E] Đọc Bảng Thông Báo Làng";
            }

            if (raw.StartsWith("Welcome to Coastal Village!", StringComparison.OrdinalIgnoreCase))
            {
                return "Chào mừng đến Làng Ven Biển! Giao dịch ở quảng trường, mua sắm phía tây hoặc câu cá ở cầu tàu phía đông.";
            }

            string result = raw;
            if (result.StartsWith("[E] Go to ", StringComparison.OrdinalIgnoreCase))
            {
                result = "[E] Đi tới " + result.Substring("[E] Go to ".Length);
            }
            else if (result.StartsWith("[E] Return to ", StringComparison.OrdinalIgnoreCase))
            {
                result = "[E] Quay lại " + result.Substring("[E] Return to ".Length);
            }
            else if (result.StartsWith("[E] Enter ", StringComparison.OrdinalIgnoreCase))
            {
                result = "[E] Vào " + result.Substring("[E] Enter ".Length);
            }
            else if (result.StartsWith("[E] Travel to ", StringComparison.OrdinalIgnoreCase))
            {
                result = "[E] Di chuyển tới " + result.Substring("[E] Travel to ".Length);
            }
            else if (result.StartsWith("[E] Harvest ", StringComparison.OrdinalIgnoreCase))
            {
                result = "[E] Thu hoạch " + result.Substring("[E] Harvest ".Length);
            }

            result = result
                .Replace("Coastal Crossing", GameLocalization.GetZoneName("coastal_crossing", "Coastal Crossing"))
                .Replace("Coastal Village", GameLocalization.GetZoneName("coastal_village", "Coastal Village"))
                .Replace("Whispering Forest", GameLocalization.GetZoneName("whispering_forest", "Whispering Forest"))
                .Replace("Sunken Reef Boss Arena", GameLocalization.GetZoneName("sunken_reef_arena", "Sunken Reef Arena"))
                .Replace("Sunken Reef Arena", GameLocalization.GetZoneName("sunken_reef_arena", "Sunken Reef Arena"))
                .Replace("Ancient Oak", GameLocalization.GetItemName("ancient_oak_wood", "Ancient Oak"))
                .Replace("Forest Herb", GameLocalization.GetItemName("forest_herb", "Forest Herb"))
                .Replace("Blue Crystal", GameLocalization.GetItemName("blue_crystal", "Blue Crystal"))
                .Replace("(Depleted)", "(Đã cạn)");

            return result;
        }
    }
}
