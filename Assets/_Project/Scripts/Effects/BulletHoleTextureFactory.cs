using UnityEngine;

namespace QBLASTER.Effects
{
    /// <summary>
    /// Procedural 64x64 RGBA bullet-hole texture, ported pixel-for-pixel from Godot bullet_hole.gd
    /// (_build_hole_texture): dark through-hole, soot/scorch, lighter rim and seven radial cracks.
    /// </summary>
    public static class BulletHoleTextureFactory
    {
        public static Texture2D BuildTexture()
        {
            const int size = EffectTuning.BulletHoleTextureSize;
            Color[] pixels = BuildPixels(size);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "T_BulletHole_Procedural",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        public static Color[] BuildPixels(int size = EffectTuning.BulletHoleTextureSize)
        {
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.clear;
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = ((x + 0.5f) / size) * 2f - 1f;
                    float py = ((y + 0.5f) / size) * 2f - 1f;
                    float radius = Mathf.Sqrt(px * px + py * py);
                    if (radius >= 1f)
                    {
                        continue;
                    }

                    float angle = Mathf.Atan2(py, px);
                    float hole = 1f - SmoothStep(0.14f, 0.32f, radius);
                    float scorch = (1f - SmoothStep(0.32f, 0.95f, radius)) * 0.55f;
                    float rim = SmoothStep(0.24f, 0.31f, radius) * (1f - SmoothStep(0.36f, 0.48f, radius));
                    float crack = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * 7f + 0.7f)), 30f);
                    crack *= 1f - SmoothStep(0.12f, 0.92f, radius);

                    float alpha = Mathf.Max(hole * 0.96f, Mathf.Max(scorch, Mathf.Max(rim * 0.5f, crack * 0.6f)));
                    if (alpha <= 0.01f)
                    {
                        continue;
                    }

                    Color color = Color.Lerp(new Color(0.018f, 0.016f, 0.014f, 1f), new Color(0.12f, 0.1f, 0.08f, 1f), Mathf.Clamp01(radius * 1.2f));
                    color = Color.Lerp(color, new Color(0.55f, 0.5f, 0.42f, 1f), rim * 0.55f);
                    pixels[y * size + x] = new Color(color.r, color.g, color.b, alpha);
                }
            }

            return pixels;
        }

        /// <summary>Godot GLSL smoothstep(edge0, edge1, x): 0 below edge0, 1 above edge1.</summary>
        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
