using QBLASTER.Effects;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Module 6 asset setup: Resources/EffectCatalog (sliced sprite sheets + damage-number font),
    /// the always-on-top TMP damage-number material and the Player prefab rebuilt with PlayerMuzzleFlash.
    /// </summary>
    public static class Module6Configurator
    {
        public const string ResourcesFolder = "Assets/_Project/Resources";
        public const string CatalogPath = ResourcesFolder + "/EffectCatalog.asset";
        public const string MaterialsFolder = "Assets/_Project/Art/Materials/Effects";
        public const string DamageNumberMaterialPath = MaterialsFolder + "/Mat_DamageNumber.mat";
        public const string SpritesFolder = "Assets/_Project/Art/Effects/Sprites";

        [MenuItem("QBLASTER/Setup/7. Build Module 6 (Effects, Pool, Audio)")]
        public static void BuildModule6()
        {
            ProjectConfigurator.EnsureFolder(ResourcesFolder);
            ProjectConfigurator.EnsureFolder(MaterialsFolder);

            BuildCatalog();
            Module3PrefabBuilder.BuildPlayerPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Module 6 assets built: Resources/EffectCatalog, Mat_DamageNumber, Player muzzle flash rig.");
        }

        public static EffectCatalog BuildCatalog()
        {
            ProjectConfigurator.EnsureFolder(ResourcesFolder);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/LilitaOne SDF.asset");
            if (font == null)
            {
                Debug.LogError("[Module6Configurator] LilitaOne SDF font asset is missing.");
            }

            Material damageMaterial = EnsureDamageNumberMaterial(font);

            EffectCatalog catalog = AssetDatabase.LoadAssetAtPath<EffectCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<EffectCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.muzzleFlashSheet = LoadSheet("fx_muzzle-flash_1.png");
            catalog.impactSparksSheet = LoadSheet("fx_impact-sparks_1.png");
            catalog.robotBlowSheet = LoadSheet("fx_robot-blow_2.png");
            catalog.damageNumberFont = font;
            catalog.damageNumberMaterial = damageMaterial;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static Texture2D LoadSheet(string file)
        {
            string path = SpritesFolder + "/" + file;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogError("[Module6Configurator] Effect sprite sheet missing: " + path);
            }

            return texture;
        }

        private static Material EnsureDamageNumberMaterial(TMP_FontAsset font)
        {
            Shader overlay = Shader.Find("TextMeshPro/Distance Field Overlay");
            if (overlay == null)
            {
                Debug.LogWarning("[Module6Configurator] TextMeshPro/Distance Field Overlay shader not found; using the font material shader.");
            }

            Shader targetShader = overlay != null ? overlay : (font != null && font.material != null ? font.material.shader : Shader.Find("UI/Default"));
            Material material = AssetDatabase.LoadAssetAtPath<Material>(DamageNumberMaterialPath);
            if (material == null)
            {
                material = new Material(targetShader) { name = "Mat_DamageNumber" };
                AssetDatabase.CreateAsset(material, DamageNumberMaterialPath);
            }

            if (font != null && font.material != null)
            {
                material.CopyPropertiesFromMaterial(font.material);
                Texture atlas = font.material.GetTexture("_MainTex");
                material.shader = targetShader;
                if (atlas != null)
                {
                    material.SetTexture("_MainTex", atlas);
                }
            }
            else
            {
                material.shader = targetShader;
            }

            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
