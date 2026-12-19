using UnityEngine;

namespace QBLASTER.UI
{
    /// <summary>Shared colours for the live-scene main menu and its dialogs (Godot menu_style.gd).</summary>
    public static class MenuTheme
    {
        public static readonly Color Cyan = new Color(0.28f, 0.88f, 1.0f, 1f);
        public static readonly Color Text = new Color(0.90f, 0.97f, 1.0f, 1f);
        public static readonly Color Muted = new Color(0.48f, 0.65f, 0.74f, 1f);
        public static readonly Color Danger = new Color(1.0f, 0.34f, 0.27f, 1f);
        public static readonly Color Gold = new Color(1.0f, 0.67f, 0.08f, 1f);
        public static readonly Color PaleGold = new Color(1.0f, 0.91f, 0.64f, 1f);
        public static readonly Color Navy = new Color(0.018f, 0.055f, 0.105f, 1f);
        public static readonly Color LowFpsAccent = new Color(1.0f, 0.82f, 0.35f, 1f);

        public static readonly Color ButtonBackground = new Color(0.018f, 0.038f, 0.062f, 0.94f);
        public static readonly Color ButtonBorder = new Color(0.17f, 0.32f, 0.40f, 0.88f);
        public static readonly Color PanelBackground = new Color(0.012f, 0.025f, 0.043f, 0.98f);
        public static readonly Color PanelBorder = new Color(0.18f, 0.43f, 0.54f, 0.95f);
        public static readonly Color PageBackground = new Color(0.006f, 0.016f, 0.028f, 0.72f);
        public static readonly Color PageBorder = new Color(0.08f, 0.19f, 0.26f, 0.85f);
        public static readonly Color DimOverlay = new Color(0.003f, 0.009f, 0.017f, 0.78f);
        public static readonly Color LayoutEditorDim = new Color(0.005f, 0.012f, 0.022f, 0.94f);

        public static readonly Color PlayNormal = new Color(0.96f, 0.43f, 0.055f, 1f);
        public static readonly Color PlayHover = new Color(1.0f, 0.55f, 0.09f, 1f);
        public static readonly Color PlayPressed = new Color(0.82f, 0.31f, 0.035f, 0.98f);
        public static readonly Color PlayBorder = new Color(1.0f, 0.82f, 0.30f, 1f);
        public static readonly Color PlayText = new Color(1.0f, 0.96f, 0.80f, 1f);

        public static Color AccentTint(Color accent, float factor, float alpha)
        {
            return new Color(accent.r * factor, accent.g * factor, accent.b * factor, alpha);
        }

        public static Color HoverBackground(Color accent)
        {
            return AccentTint(accent, 0.26f, 0.98f);
        }

        public static Color PressedBackground(Color accent)
        {
            return AccentTint(accent, 0.38f, 1.0f);
        }

        public static Color SelectedBackground(Color accent)
        {
            return AccentTint(accent, 0.38f, 1.0f);
        }

        public static Color PrimaryBackground(Color accent)
        {
            return AccentTint(accent, 0.18f, 0.96f);
        }

        public static Color DisabledBackground => new Color(0.02f, 0.025f, 0.035f, 0.8f);
        public static Color DisabledBorder => new Color(0.12f, 0.15f, 0.18f, 1f);
    }
}
