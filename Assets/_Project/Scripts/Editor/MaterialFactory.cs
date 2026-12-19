using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.EditorTools
{
    /// <summary>Helpers for creating URP materials/assets from editor scripts.</summary>
    public static class MaterialFactory
    {
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string UnlitShaderName = "Universal Render Pipeline/Unlit";

        public static Shader LitShader => Shader.Find(LitShaderName);
        public static Shader UnlitShader => Shader.Find(UnlitShaderName);

        /// <summary>
        /// Creates or updates an opaque URP Lit material. Godot roughness is converted to smoothness = 1 - roughness.
        /// Emission mirrors Godot: emission color (sRGB -> linear) multiplied by energy.
        /// </summary>
        public static Material CreateOrUpdateLit(
            string assetPath,
            Color baseColor,
            float metallic = 0f,
            float smoothness = 0.5f,
            Texture texture = null,
            Color? emission = null,
            float emissionIntensity = 0f,
            bool doubleSided = false)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                EnsureAssetFolder(assetPath);
                material = new Material(LitShader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.shader = LitShader;
            }

            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            material.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            material.SetTexture("_BaseMap", texture);
            if (texture != null)
            {
                material.SetTextureScale("_BaseMap", Vector2.one);
                material.SetTextureOffset("_BaseMap", Vector2.zero);
            }

            material.SetFloat("_Surface", 0f);
            material.SetFloat("_Cull", doubleSided ? 0f : 2f);

            if (emission.HasValue && emissionIntensity > 0f)
            {
                Color linear = emission.Value.linear;
                material.SetColor("_EmissionColor", new Color(linear.r * emissionIntensity, linear.g * emissionIntensity, linear.b * emissionIntensity, 1f));
                material.EnableKeyword("_EMISSION");
                // Without this flag Unity treats emission as black on import/postprocess and strips _EMISSION.
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Creates or updates an unlit material (used for glow cores, tracers and dev gizmos).</summary>
        public static Material CreateOrUpdateUnlit(
            string assetPath,
            Color color,
            Color? emission = null,
            float emissionIntensity = 4f)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                EnsureAssetFolder(assetPath);
                material = new Material(UnlitShader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.shader = UnlitShader;
            }

            material.SetColor("_BaseColor", color);
            if (emission.HasValue && emissionIntensity > 0f)
            {
                Color linear = emission.Value.linear;
                material.SetColor("_EmissionColor", new Color(linear.r * emissionIntensity, linear.g * emissionIntensity, linear.b * emissionIntensity, 1f));
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>URP Unlit transparent material (used for the hit-flash overlays).</summary>
        public static Material CreateOrUpdateUnlitTransparent(string assetPath, Color color, bool additive = false)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                EnsureAssetFolder(assetPath);
                material = new Material(UnlitShader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.shader = UnlitShader;
            }

            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        public static Material CreateOrUpdateFromShader(string assetPath, Shader shader)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                EnsureAssetFolder(assetPath);
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else
            {
                material.shader = shader;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        public static void EnsureAssetFolder(string assetPath)
        {
            string folder = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            ProjectConfigurator.EnsureFolder(folder);
        }
    }
}
