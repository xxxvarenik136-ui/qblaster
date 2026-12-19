using UnityEditor;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>Module 8 asset setup: MainMenuHud prefab, MainMenu scene, Boot target switch.</summary>
    public static class Module8Configurator
    {
        [MenuItem("QBLASTER/Setup/9. Build Module 8 (Main Menu, Settings, Benchmark)")]
        public static void BuildModule8()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Prefabs/UI");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Art/Materials/UI");

            Module8PrefabBuilder.BuildMainMenuHudPrefab();
            Module8SceneBuilder.BuildMainMenuScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Module 8 assets built: MainMenuHud prefab and MainMenu scene.");
        }
    }
}
