using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Aetherlands.UI
{
    /// <summary>
    /// Shared UGUI builder helpers for Aetherlands coastal panels.
    /// Enforces consistent typography, raycast discipline, button states,
    /// and InputSystemUIInputModule EventSystem readiness.
    /// </summary>
    public static class CoastalUiFactory
    {
        public static event Action OnButtonClickSound;

        public static Font ResolveFont()
        {
            return CoastalUiFontProvider.GetGameFont();
        }

        /// <summary>
        /// Guarantees a single EventSystem with InputSystemUIInputModule and assigned default
        /// InputActionAsset exists in the scene, removing any legacy StandaloneInputModule so
        /// all UGUI Buttons, InputFields, and ScrollRects work with Input System 1.18.0.
        /// </summary>
        public static void EnsureEventSystem()
        {
            EventSystem existing = EventSystem.current;
            if (existing == null)
            {
                existing = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            }

            if (existing == null)
            {
                var go = new GameObject("CoastalEventSystem");
                existing = go.AddComponent<EventSystem>();
            }
            else
            {
                if (!existing.gameObject.activeSelf)
                {
                    existing.gameObject.SetActive(true);
                }

                if (!existing.enabled)
                {
                    existing.enabled = true;
                }
            }

            // Remove any legacy StandaloneInputModule (incompatible with activeInputHandler = 1).
            var standaloneModules = existing.GetComponents<StandaloneInputModule>();
            for (int i = 0; i < standaloneModules.Length; i++)
            {
                StandaloneInputModule legacy = standaloneModules[i];
                if (legacy == null) continue;
                legacy.enabled = false;
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(legacy);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(legacy);
                }
            }

            var uiModule = existing.GetComponent<InputSystemUIInputModule>();
            if (uiModule == null)
            {
                uiModule = existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            if (!uiModule.enabled)
            {
                uiModule.enabled = true;
            }

            if (uiModule.actionsAsset == null || uiModule.point == null || uiModule.leftClick == null)
            {
                uiModule.AssignDefaultActions();
            }
        }

        public static GameObject CreatePanel(
            string name,
            Transform parent,
            Sprite sprite,
            UnityEngine.UI.Image.Type imageType,
            bool raycastTarget,
            out RectTransform rect)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            rect = go.AddComponent<RectTransform>();
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = imageType;
            img.raycastTarget = raycastTarget;
            return go;
        }

        public static UnityEngine.UI.Text CreateText(
            string name,
            Transform parent,
            Font font,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment,
            FontStyle style = FontStyle.Normal,
            bool shadow = false,
            bool outline = false,
            HorizontalWrapMode horizontalOverflow = HorizontalWrapMode.Wrap,
            VerticalWrapMode verticalOverflow = VerticalWrapMode.Overflow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var text = go.AddComponent<UnityEngine.UI.Text>();
            text.font = font != null ? font : CoastalUiFontProvider.GetGameFont();
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = horizontalOverflow;
            text.verticalOverflow = verticalOverflow;

            if (outline)
            {
                var ol = go.AddComponent<UnityEngine.UI.Outline>();
                ol.effectColor = new Color32(24, 20, 37, 255);
                ol.effectDistance = new Vector2(1f, -1f);
            }
            else if (shadow)
            {
                var sh = go.AddComponent<UnityEngine.UI.Shadow>();
                sh.effectColor = new Color32(16, 14, 26, 210);
                sh.effectDistance = new Vector2(1f, -1f);
            }

            return text;
        }

        public static UnityEngine.UI.Button CreateButton(
            string name,
            Transform parent,
            Sprite sprite,
            Font font,
            string label,
            int fontSize,
            Color labelColor,
            Action onClick,
            out RectTransform rect,
            out UnityEngine.UI.Text labelText)
        {
            var go = CreatePanel(name, parent, sprite, UnityEngine.UI.Image.Type.Sliced, true, out rect);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.06f, 1.0f, 1f);
            colors.pressedColor = new Color(0.84f, 0.80f, 0.76f, 1f);
            colors.selectedColor = new Color(1.04f, 1.02f, 0.96f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.58f, 0.78f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            if (!string.IsNullOrEmpty(label))
            {
                bool useLightLabelShadow = (labelColor.r + labelColor.g + labelColor.b) > 1.6f;
                labelText = CreateText(
                    "Label",
                    go.transform,
                    font,
                    label,
                    fontSize,
                    labelColor,
                    TextAnchor.MiddleCenter,
                    FontStyle.Bold,
                    useLightLabelShadow,
                    false,
                    HorizontalWrapMode.Overflow,
                    VerticalWrapMode.Overflow);
                Stretch(labelText.rectTransform, 8f, 4f, 8f, 4f);
            }
            else
            {
                labelText = null;
            }

            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    OnButtonClickSound?.Invoke();
                    onClick();
                });
            }

            return btn;
        }

        public static UnityEngine.UI.InputField CreateInputField(
            string name,
            Transform parent,
            Sprite bgSprite,
            Font font,
            string placeholder,
            string initialValue,
            int fontSize,
            int characterLimit,
            out RectTransform rect)
        {
            var go = CreatePanel(name, parent, bgSprite, UnityEngine.UI.Image.Type.Sliced, true, out rect);
            var input = go.AddComponent<UnityEngine.UI.InputField>();
            input.targetGraphic = go.GetComponent<UnityEngine.UI.Image>();
            input.lineType = UnityEngine.UI.InputField.LineType.SingleLine;
            input.characterLimit = characterLimit;

            var placeholderText = CreateText(
                "Placeholder",
                go.transform,
                font,
                placeholder,
                fontSize,
                new Color32(138, 154, 178, 210),
                TextAnchor.MiddleLeft,
                FontStyle.Italic,
                false,
                false,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            Stretch(placeholderText.rectTransform, 12f, 6f, 12f, 6f);

            var valueText = CreateText(
                "Text",
                go.transform,
                font,
                initialValue ?? string.Empty,
                fontSize,
                CoastalUiPixelArt.SelectIceWhite,
                TextAnchor.MiddleLeft,
                FontStyle.Normal,
                false,
                false,
                HorizontalWrapMode.Overflow,
                VerticalWrapMode.Overflow);
            Stretch(valueText.rectTransform, 12f, 6f, 12f, 6f);
            valueText.supportRichText = false;

            input.textComponent = valueText;
            input.placeholder = placeholderText;
            input.text = initialValue ?? string.Empty;
            input.caretColor = CoastalUiPixelArt.SelectIceWhite;
            input.selectionColor = new Color32(72, 134, 214, 120);

            return input;
        }

        public static UnityEngine.UI.ScrollRect CreateScrollView(
            string name,
            Transform parent,
            Sprite bgSprite,
            out RectTransform rootRect,
            out RectTransform contentRect)
        {
            var rootGo = CreatePanel(name, parent, bgSprite, UnityEngine.UI.Image.Type.Sliced, true, out rootRect);
            var scroll = rootGo.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            var viewportGo = new GameObject("Viewport");
            viewportGo.transform.SetParent(rootGo.transform, false);
            var viewportRect = viewportGo.AddComponent<RectTransform>();
            Stretch(viewportRect, 6f, 6f, 6f, 6f);
            var viewportImg = viewportGo.AddComponent<UnityEngine.UI.Image>();
            viewportImg.color = new Color(1f, 1f, 1f, 0.01f);
            viewportImg.raycastTarget = true;
            var mask = viewportGo.AddComponent<UnityEngine.UI.RectMask2D>();
            mask.padding = Vector4.zero;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(viewportGo.transform, false);
            contentRect = contentGo.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            var vlg = contentGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportRect;
            scroll.content = contentRect;
            return scroll;
        }

        public static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        public static void SetTopLeft(RectTransform rect, float xOffset, float yOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(xOffset, yOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void SetTopRight(RectTransform rect, float xOffset, float yOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(xOffset, yOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void SetTopCenter(RectTransform rect, float yOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, yOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void SetBottomCenter(RectTransform rect, float yOffset, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, yOffset);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void SetCenter(RectTransform rect, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
