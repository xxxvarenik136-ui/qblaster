using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>Runtime helpers shared by the menu views and editor builders.</summary>
    public static class MenuUiRuntime
    {
        public static Transform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public static T FindDeep<T>(Transform root, string name) where T : Component
        {
            Transform found = FindDeep(root, name);
            return found != null ? found.GetComponent<T>() : null;
        }

        public static T FindFirst<T>(Transform root) where T : Component
        {
            if (root == null)
            {
                return null;
            }

            T own = root.GetComponent<T>();
            if (own != null)
            {
                return own;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                T found = FindFirst<T>(root.GetChild(i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public static Button FindButton(Transform root, string name)
        {
            return FindDeep<Button>(root, name);
        }

        public static TMP_Text LabelOf(Button button)
        {
            return button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        }

        public static UiRectGraphic BorderOf(Button button)
        {
            if (button == null)
            {
                return null;
            }

            Transform border = button.transform.Find("Border");
            return border != null ? border.GetComponent<UiRectGraphic>() : null;
        }

        public static void SetLabel(Button button, string text)
        {
            TMP_Text label = LabelOf(button);
            if (label != null)
            {
                label.text = text;
            }
        }

        public static void SetPalette(
            Button button,
            Color normalBackground,
            Color hoverBackground,
            Color pressedBackground,
            Color borderColor,
            Color textColor,
            Color? disabledBackground = null,
            Color? disabledBorder = null)
        {
            if (button == null)
            {
                return;
            }

            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = normalBackground;
            colors.highlightedColor = hoverBackground;
            colors.pressedColor = pressedBackground;
            colors.selectedColor = normalBackground;
            colors.disabledColor = disabledBackground ?? MenuTheme.DisabledBackground;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Graphic target = button.targetGraphic;
            if (target != null)
            {
                target.color = Color.white;
                target.CrossFadeColor(button.IsInteractable() ? normalBackground : colors.disabledColor, 0f, true, true);
            }

            UiRectGraphic border = BorderOf(button);
            if (border != null)
            {
                border.BorderColor = button.IsInteractable() ? borderColor : (disabledBorder ?? MenuTheme.DisabledBorder);
            }

            TMP_Text label = LabelOf(button);
            if (label != null)
            {
                label.color = button.IsInteractable() ? textColor : MenuTheme.Muted;
            }
        }

        /// <summary>Applies the standard MenuStyle.make_button palette (accent used for hover/pressed).</summary>
        public static void ApplyButtonStyle(Button button, Color accent, bool primary, int borderWidth = -1)
        {
            if (button == null)
            {
                return;
            }

            Color normalBg = primary ? MenuTheme.PrimaryBackground(accent) : MenuTheme.ButtonBackground;
            Color normalBorder = primary ? accent : MenuTheme.ButtonBorder;
            SetPalette(
                button,
                normalBg,
                MenuTheme.HoverBackground(accent),
                MenuTheme.PressedBackground(accent),
                normalBorder,
                MenuTheme.Text,
                MenuTheme.DisabledBackground,
                MenuTheme.DisabledBorder);

            if (borderWidth > 0)
            {
                UiRectGraphic border = BorderOf(button);
                if (border != null)
                {
                    border.BorderWidth = borderWidth;
                }
            }
        }

        /// <summary>Selected state for tabs, choice buttons and active toggles.</summary>
        public static void ApplyChoiceStyle(Button button, bool selected, Color accent, string textOverride = null)
        {
            if (button == null)
            {
                return;
            }

            if (selected)
            {
                SetPalette(
                    button,
                    MenuTheme.SelectedBackground(accent),
                    MenuTheme.SelectedBackground(accent) * 1.12f,
                    MenuTheme.PressedBackground(accent),
                    accent,
                    Color.white);
            }
            else
            {
                ApplyButtonStyle(button, accent, false);
            }

            if (textOverride != null)
            {
                SetLabel(button, textOverride);
            }
        }

        public static void ApplyToggleStyle(Button button, bool on, Color accent)
        {
            ApplyChoiceStyle(button, on, accent, on ? "ВКЛ" : "ВЫКЛ");
        }

        public static void SetInteractable(Button button, bool interactable)
        {
            if (button == null)
            {
                return;
            }

            button.interactable = interactable;
            ColorBlock colors = button.colors;
            Graphic target = button.targetGraphic;
            if (target != null)
            {
                target.CrossFadeColor(interactable ? colors.normalColor : colors.disabledColor, 0f, true, true);
            }

            UiRectGraphic border = BorderOf(button);
            if (border != null)
            {
                border.BorderColor = interactable ? MenuTheme.ButtonBorder : MenuTheme.DisabledBorder;
            }

            TMP_Text label = LabelOf(button);
            if (label != null)
            {
                label.color = interactable ? MenuTheme.Text : MenuTheme.Muted;
            }
        }
    }
}
