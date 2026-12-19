using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>Small mesh helpers for the code-drawn HUD graphics (no textures, vertex-color only).</summary>
    internal static class UiDraw
    {
        public static Vector2 MapPoint(Rect localHost, Vector2 topLeft)
        {
            return new Vector2(localHost.xMin + topLeft.x, localHost.yMax - topLeft.y);
        }

        /// <summary>Maps a rect expressed in top-left/y-down coordinates into the Graphic's local space.</summary>
        public static Rect MapRect(Rect localHost, Rect topLeftRect)
        {
            return Rect.MinMaxRect(
                localHost.xMin + topLeftRect.xMin,
                localHost.yMax - topLeftRect.yMax,
                localHost.xMin + topLeftRect.xMax,
                localHost.yMax - topLeftRect.yMin);
        }

        public static void AddVert(VertexHelper vh, Vector2 position, Color color)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = new Vector3(position.x, position.y, 0f);
            vertex.color = color;
            vertex.uv0 = Vector4.zero;
            vh.AddVert(vertex);
        }

        public static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int baseIndex = vh.currentVertCount;
            AddVert(vh, a, color);
            AddVert(vh, b, color);
            AddVert(vh, c, color);
            AddVert(vh, d, color);
            vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
            vh.AddTriangle(baseIndex, baseIndex + 2, baseIndex + 3);
        }

        public static void AddRect(VertexHelper vh, Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f || color.a <= 0f)
            {
                return;
            }

            AddQuad(vh,
                new Vector2(rect.xMin, rect.yMin),
                new Vector2(rect.xMax, rect.yMin),
                new Vector2(rect.xMax, rect.yMax),
                new Vector2(rect.xMin, rect.yMax),
                color);
        }

        public static void AddRectOutline(VertexHelper vh, Rect rect, Color color, float thickness)
        {
            if (rect.width <= 0f || rect.height <= 0f || color.a <= 0f || thickness <= 0f)
            {
                return;
            }

            float t = Mathf.Min(thickness, Mathf.Min(rect.width, rect.height) * 0.5f);
            AddRect(vh, Rect.MinMaxRect(rect.xMin, rect.yMax - t, rect.xMax, rect.yMax), color);
            AddRect(vh, Rect.MinMaxRect(rect.xMin, rect.yMin, rect.xMax, rect.yMin + t), color);
            AddRect(vh, Rect.MinMaxRect(rect.xMin, rect.yMin + t, rect.xMin + t, rect.yMax - t), color);
            AddRect(vh, Rect.MinMaxRect(rect.xMax - t, rect.yMin + t, rect.xMax, rect.yMax - t), color);
        }

        public static void AddTriangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            int baseIndex = vh.currentVertCount;
            AddVert(vh, a, color);
            AddVert(vh, b, color);
            AddVert(vh, c, color);
            vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
        }

        public static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 delta = b - a;
            if (delta.sqrMagnitude <= 1e-8f || thickness <= 0f || color.a <= 0f)
            {
                return;
            }

            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (thickness * 0.5f);
            AddQuad(vh, a + normal, b + normal, b - normal, a - normal, color);
        }

        public static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color color, int segments = 32)
        {
            if (radius <= 0f || color.a <= 0f)
            {
                return;
            }

            segments = Mathf.Max(3, segments);
            int baseIndex = vh.currentVertCount;
            AddVert(vh, center, color);
            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                AddVert(vh, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color);
            }

            for (int i = 0; i < segments; i++)
            {
                vh.AddTriangle(baseIndex, baseIndex + 1 + i, baseIndex + 2 + i);
            }
        }

        public static void AddRing(VertexHelper vh, Vector2 center, float radius, float thickness, Color color, int segments = 48)
        {
            AddArc(vh, center, radius, 0f, Mathf.PI * 2f, thickness, color, segments);
        }

        public static void AddArc(VertexHelper vh, Vector2 center, float radius, float startAngle, float endAngle, float thickness, Color color, int segments = 48)
        {
            if (radius <= 0f || thickness <= 0f || color.a <= 0f || Mathf.Approximately(startAngle, endAngle))
            {
                return;
            }

            segments = Mathf.Max(1, segments);
            float innerRadius = Mathf.Max(radius - thickness * 0.5f, 0f);
            float outerRadius = radius + thickness * 0.5f;
            int baseIndex = vh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float angle = Mathf.Lerp(startAngle, endAngle, t);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                AddVert(vh, center + dir * innerRadius, color);
                AddVert(vh, center + dir * outerRadius, color);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = baseIndex + i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                vh.AddTriangle(a, b, c);
                vh.AddTriangle(b, d, c);
            }
        }
    }

}
