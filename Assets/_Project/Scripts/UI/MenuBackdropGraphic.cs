using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Four-stop horizontal menu gradient from Godot main_menu.gd (navy on the left, transparent right).
    /// Drawn with vertex colours so it needs no texture.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuBackdropGraphic : MaskableGraphic
    {
        public static readonly float[] StopOffsets = { 0f, 0.32f, 0.64f, 1f };
        public static readonly Color[] StopColors =
        {
            new Color(0.008f, 0.022f, 0.045f, 0.68f),
            new Color(0.008f, 0.022f, 0.045f, 0.34f),
            new Color(0.008f, 0.022f, 0.045f, 0.06f),
            new Color(0.008f, 0.022f, 0.045f, 0.0f),
        };

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }

            for (int i = 0; i < StopOffsets.Length - 1; i++)
            {
                float x0 = Mathf.Lerp(rect.xMin, rect.xMax, StopOffsets[i]);
                float x1 = Mathf.Lerp(rect.xMin, rect.xMax, StopOffsets[i + 1]);
                AddGradientQuad(vh, x0, x1, rect.yMin, rect.yMax, StopColors[i], StopColors[i + 1]);
            }
        }

        private static void AddGradientQuad(VertexHelper vh, float x0, float x1, float yMin, float yMax, Color left, Color right)
        {
            int baseIndex = vh.currentVertCount;
            AddVert(vh, new Vector2(x0, yMin), left);
            AddVert(vh, new Vector2(x1, yMin), right);
            AddVert(vh, new Vector2(x1, yMax), right);
            AddVert(vh, new Vector2(x0, yMax), left);
            vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
            vh.AddTriangle(baseIndex, baseIndex + 2, baseIndex + 3);
        }

        private static void AddVert(VertexHelper vh, Vector2 position, Color color)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = new Vector3(position.x, position.y, 0f);
            vertex.color = color;
            vertex.uv0 = Vector4.zero;
            vh.AddVert(vertex);
        }
    }
}
