using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>One hotbar slot widget (background graphics, baked icon texture and ammo label).</summary>
    public sealed class HotbarSlotWidget : MonoBehaviour
    {
        [SerializeField] private UiRectGraphic background;
        [SerializeField] private RawImage icon;
        [SerializeField] private TMP_Text ammoText;

        private RectTransform _slotRect;
        private RectTransform _iconRect;
        private RectTransform _ammoRect;

        public UiRectGraphic Background => background;
        public RawImage Icon => icon;
        public TMP_Text AmmoLabel => ammoText;
        public string AmmoText => ammoText != null ? ammoText.text : string.Empty;
        public Color IconTint => icon != null ? icon.color : Color.clear;
        public Color BackgroundFill => background != null ? background.FillColor : Color.clear;
        public Color BorderColor => background != null ? background.BorderColor : Color.clear;
        public Texture2D IconTexture => icon != null ? icon.texture as Texture2D : null;

        public void Configure(UiRectGraphic backgroundGraphic, RawImage iconImage, TMP_Text ammoLabel)
        {
            background = backgroundGraphic;
            icon = iconImage;
            ammoText = ammoLabel;
        }

        private void Awake()
        {
            ResolveReferences();
        }

        public void ResolveReferences()
        {
            _slotRect = (RectTransform)transform;
            if (background == null)
            {
                Transform t = transform.Find("Background");
                background = t != null ? t.GetComponent<UiRectGraphic>() : null;
            }

            if (icon == null)
            {
                Transform t = transform.Find("Icon");
                icon = t != null ? t.GetComponent<RawImage>() : null;
            }

            if (ammoText == null)
            {
                Transform t = transform.Find("Ammo");
                ammoText = t != null ? t.GetComponent<TMP_Text>() : null;
            }

            _iconRect = icon != null ? icon.rectTransform : null;
            _ammoRect = ammoText != null ? ammoText.rectTransform : null;
        }

        public void ApplyLayout(HotbarLayout layout, int index)
        {
            ResolveReferences();
            _slotRect.anchorMin = new Vector2(0f, 1f);
            _slotRect.anchorMax = new Vector2(0f, 1f);
            _slotRect.pivot = new Vector2(0f, 1f);
            _slotRect.anchoredPosition = new Vector2(index * layout.Stride, 0f);
            _slotRect.sizeDelta = new Vector2(layout.IconSize, layout.RowHeight);

            if (_iconRect != null)
            {
                SetTopLeft(_iconRect, new Vector2(2f, 2f), new Vector2(Mathf.Max(0f, layout.IconSize - 4f), Mathf.Max(0f, layout.IconSize - 4f)));
            }

            if (_ammoRect != null)
            {
                SetTopLeft(_ammoRect, new Vector2(0f, layout.IconSize), new Vector2(layout.IconSize, layout.AmmoHeight));
            }

            if (ammoText != null)
            {
                ammoText.fontSize = Mathf.RoundToInt(layout.AmmoFontSize);
            }
        }

        public void ApplyState(bool owned, bool active, bool infinite, int ammo, Texture2D texture)
        {
            ResolveReferences();
            Color fill = owned
                ? (active ? new Color(0.05f, 0.17f, 0.21f, 0.5f) : new Color(0.02f, 0.03f, 0.045f, 0.38f))
                : new Color(0.012f, 0.016f, 0.025f, 0.24f);
            if (background != null)
            {
                background.Configure(
                    fill,
                    active ? new Color(0.4f, 0.95f, 1f, 0.9f) : Color.clear,
                    active ? 2f : 0f,
                    1f);
            }

            if (icon != null)
            {
                Color tint;
                if (!owned)
                {
                    tint = new Color(0.13f, 0.15f, 0.19f, 1f);
                }
                else if (!active)
                {
                    tint = new Color(0.36f, 0.4f, 0.48f, 1f);
                }
                else
                {
                    tint = Color.white;
                }

                icon.color = tint;
                icon.texture = texture;
                icon.enabled = texture != null;
            }

            if (ammoText != null)
            {
                string text;
                Color color;
                if (owned)
                {
                    text = infinite ? "∞" : ammo.ToString(CultureInfo.InvariantCulture);
                    color = active ? new Color(0.55f, 0.92f, 1f, 0.95f) : new Color(0.7f, 0.76f, 0.82f, 0.82f);
                }
                else
                {
                    text = "—";
                    color = new Color(0.3f, 0.34f, 0.38f, 0.7f);
                }

                ammoText.text = text;
                ammoText.color = color;
            }
        }

        private static void SetTopLeft(RectTransform target, Vector2 topLeft, Vector2 size)
        {
            target.anchorMin = new Vector2(0f, 1f);
            target.anchorMax = new Vector2(0f, 1f);
            target.pivot = new Vector2(0f, 1f);
            target.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            target.sizeDelta = size;
        }
    }
}
