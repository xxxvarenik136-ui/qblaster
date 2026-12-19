using QBLASTER.UI;
using UnityEditor;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Module 7 asset setup: HUD prefab (HudRoot) + Dev/Module7Debug scene with TeamSelect/mobile controls.
    /// </summary>
    public static class Module7Configurator
    {
        [MenuItem("QBLASTER/Setup/8. Build Module 7 (HUD, Mobile Controls, Debug Scene)")]
        public static void BuildModule7()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Prefabs/UI");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes/Dev");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Art/Materials/UI");

            Module2ImportConfigurator.CreateVignetteMaterial();
            Module7PrefabBuilder.BuildHudPrefab();
            Module7SceneBuilder.BuildDebugScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Module 7 assets built: HudRoot prefab and Dev/Module7Debug scene.");
        }
    }
}
