using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>Simple vertex-colored solid rect with optional inset border (hotbar slot background).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiRectGraphic : MaskableGraphic
    {
        [SerializeField] private Color fillColor = Color.white;
        [SerializeField] private Color borderColor = Color.clear;
        [SerializeField] private float borderWidth = 0f;
        [SerializeField] private float borderInset = 0f;

        public Color FillColor
        {
            get => fillColor;
            set
            {
                if (fillColor == value)
                {
                    return;
                }

                fillColor = value;
                SetVerticesDirty();
            }
        }

        public Color BorderColor
        {
            get => borderColor;
            set
            {
                if (borderColor == value)
                {
                    return;
                }

                borderColor = value;
                SetVerticesDirty();
            }
        }

        public float BorderWidth
        {
            get => borderWidth;
            set
            {
                borderWidth = Mathf.Max(0f, value);
                SetVerticesDirty();
            }
        }

        public float BorderInset
        {
            get => borderInset;
            set
            {
                borderInset = Mathf.Max(0f, value);
                SetVerticesDirty();
            }
        }

        public void Configure(Color fill, Color border, float width, float inset = 0f)
        {
            fillColor = fill;
            borderColor = border;
            borderWidth = Mathf.Max(0f, width);
            borderInset = Mathf.Max(0f, inset);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            UiDraw.AddRect(vh, rect, fillColor);
            if (borderWidth > 0f && borderColor.a > 0f)
            {
                Rect inner = new Rect(rect.xMin + borderInset, rect.yMin + borderInset, rect.width - borderInset * 2f, rect.height - borderInset * 2f);
                UiDraw.AddRectOutline(vh, inner, borderColor, borderWidth);
            }
        }
    }
}
