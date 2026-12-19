using System;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace QBLASTER.EditorTools
{
    /// <summary>Shared helpers for building the menu/arsenal uGUI hierarchies as prefab assets.</summary>
    public static class MenuUiBuilder
    {
        public static readonly Vector2 ReferenceSize = new Vector2(1280f, 720f);

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
            return rect;
        }

        public static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
        }

        /// <summary>Top-left anchored rect in parent pixels (matches the Godot manual layout).</summary>
        public static void TopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Top-left anchored rect with right and bottom stretched (fixed top/left/right offsets).</summary>
        public static void TopLeftStretch(RectTransform rect, float x, float y, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(x, -y - height);
            rect.offsetMax = new Vector2(-right, -y);
            rect.localScale = Vector3.one;
        }

        /// <summary>Centered rect with fixed width/height and pixel offset from the parent centre.</summary>
        public static void Centered(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Godot-style fractional rect: left/top/right/bottom in 0..1 from the top-left.</summary>
        public static void Fraction(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = new Vector2(left, 1f - bottom);
            rect.anchorMax = new Vector2(right, 1f - top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
        }

        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder, out RectTransform canvasRect)
        {
            canvasRect = NewRect(name, parent);
            Stretch(canvasRect);
            Canvas canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;
            canvasRect.gameObject.AddComponent<CanvasScaler>();
            CanvasScaler scaler = canvasRect.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect.gameObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static TMP_Text CreateLabel(
            Transform parent,
            string name,
            string text,
            int fontSize,
            Color color,
            TMP_FontAsset font,
            TextAlignmentOptions alignment,
            bool wrap = false)
        {
            RectTransform rect = NewRect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                label.font = font;
            }

            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.richText = false;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.margin = Vector4.zero;
            return label;
        }

        /// <summary>
        /// Assigns a saved TMP material variant with an outline. TMP's outline setters otherwise create
        /// transient material instances that are not serialized into prefabs.
        /// </summary>
        public static void AddOutline(TMP_Text label, Color color, float width)
        {
            if (label == null || label.font == null)
            {
                return;
            }

            const string folder = "Assets/_Project/Art/Materials/UI";
            ProjectConfigurator.EnsureFolder(folder);
            string fontKey = label.font.name.Replace(" ", string.Empty);
            string path = $"{folder}/Mat_TMPOutline_{fontKey}_{Mathf.RoundToInt(width * 100f)}.mat";
            Material source = label.font.material;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }

            material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            material.SetColor(ShaderUtilities.ID_OutlineColor, color);
            material.EnableKeyword("OUTLINE_ON");
            EditorUtility.SetDirty(material);
            label.fontSharedMaterial = material;
        }

        public static void AddShadow(TMP_Text label, Vector2 distance, Color color)
        {
            if (label == null)
            {
                return;
            }

            var shadow = label.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = new Vector2(distance.x, -distance.y);
            shadow.useGraphicAlpha = true;
        }

        public static UiRectGraphic CreateRect(Transform parent, string name, Color fill, Color border, float borderWidth, bool raycast = false)
        {
            RectTransform rect = NewRect(name, parent);
            var graphic = rect.gameObject.AddComponent<UiRectGraphic>();
            graphic.Configure(fill, border, borderWidth);
            graphic.raycastTarget = raycast;
            return graphic;
        }

        public static Image CreateImage(Transform parent, string name, Color color, bool raycast = false)
        {
            RectTransform rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string text,
            Color accent,
            bool primary,
            int fontSize,
            TMP_FontAsset font,
            TextAlignmentOptions alignment,
            out Image background,
            out UiRectGraphic border,
            out TMP_Text label,
            float borderWidth = -1f)
        {
            RectTransform rect = NewRect(name, parent);
            background = rect.gameObject.AddComponent<Image>();
            background.color = Color.white;
            background.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            border = CreateRect(rect, "Border", Color.clear, MenuTheme.ButtonBorder, primary ? 2f : 1f, false);
            Stretch((RectTransform)border.transform);

            label = CreateLabel(rect, "Label", text, fontSize, MenuTheme.Text, font, alignment, false);
            Stretch(label.rectTransform, alignment == TextAlignmentOptions.MidlineLeft ? 14f : 8f, 2f, alignment == TextAlignmentOptions.MidlineRight ? 12f : 8f, 2f);

            MenuUiRuntime.ApplyButtonStyle(button, accent, primary, borderWidth > 0f ? Mathf.RoundToInt(borderWidth) : -1);
            return button;
        }

        public static Button CreateNavButton(
            Transform parent,
            string name,
            string text,
            int fontSize,
            TMP_FontAsset font,
            out Image background,
            out UiRectGraphic border,
            out TMP_Text label)
        {
            RectTransform rect = NewRect(name, parent);
            background = rect.gameObject.AddComponent<Image>();
            background.color = Color.white;
            background.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            border = CreateRect(rect, "Border", Color.clear, new Color(0.22f, 0.48f, 0.62f, 0.95f), 1f, false);
            Stretch((RectTransform)border.transform);

            label = CreateLabel(rect, "Label", text, fontSize, MenuTheme.Text, font, TextAlignmentOptions.MidlineLeft, false);
            Stretch(label.rectTransform, 12f, 4f, 10f, 4f);

            MenuUiRuntime.SetPalette(
                button,
                new Color(0.018f, 0.065f, 0.115f, 0.94f),
                new Color(0.035f, 0.13f, 0.20f, 0.98f),
                new Color(0.025f, 0.09f, 0.15f, 1f),
                new Color(0.22f, 0.48f, 0.62f, 0.95f),
                MenuTheme.Text);
            return button;
        }

        public static Slider CreateSlider(
            Transform parent,
            string name,
            float min,
            float max,
            float initial,
            bool wholeNumbers,
            out RectTransform sliderRect,
            Color? fillColor = null)
        {
            Color fill = fillColor ?? MenuTheme.Cyan;
            sliderRect = NewRect(name, parent);
            var slider = sliderRect.gameObject.AddComponent<Slider>();

            Image background = CreateImage(sliderRect, "Background", new Color(0.015f, 0.04f, 0.075f, 1f), true);
            RectTransform backgroundRect = (RectTransform)background.transform;
            backgroundRect.anchorMin = new Vector2(0f, 0.32f);
            backgroundRect.anchorMax = new Vector2(1f, 0.68f);
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;

            RectTransform fillArea = NewRect("FillArea", sliderRect);
            fillArea.anchorMin = new Vector2(0f, 0.34f);
            fillArea.anchorMax = new Vector2(1f, 0.66f);
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;
            Image fillImage = CreateImage(fillArea, "Fill", fill, false);
            RectTransform fillRect = (RectTransform)fillImage.transform;

            RectTransform handleArea = NewRect("HandleSlideArea", sliderRect);
            handleArea.anchorMin = new Vector2(0f, 0.16f);
            handleArea.anchorMax = new Vector2(1f, 0.84f);
            handleArea.offsetMin = Vector2.zero;
            handleArea.offsetMax = Vector2.zero;
            Image handleImage = CreateImage(handleArea, "Handle", fill, true);
            RectTransform handleRect = (RectTransform)handleImage.transform;
            handleRect.pivot = new Vector2(0.5f, 0.5f);
            handleRect.sizeDelta = new Vector2(14f, 0f);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = Mathf.Clamp(initial, min, max);
            return slider;
        }

        public static void LayoutSliderRow(RectTransform sliderRect, float rowHeight)
        {
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(1f, 1f);
            sliderRect.pivot = new Vector2(0.5f, 0.5f);
            float verticalInset = Mathf.Max((rowHeight - 32f) * 0.5f, 0f);
            sliderRect.offsetMin = new Vector2(261f, verticalInset);
            sliderRect.offsetMax = new Vector2(-98f, -verticalInset);
        }

        public static EventSystem EnsureEventSystem(Transform parent)
        {
            var go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            var eventSystem = go.AddComponent<EventSystem>();
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            return eventSystem;
        }

        public static void SetRectField(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
        {
            if (target == null)
            {
                return;
            }

            var serialized = new SerializedObject(target);
            SerializedProperty prop = serialized.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
