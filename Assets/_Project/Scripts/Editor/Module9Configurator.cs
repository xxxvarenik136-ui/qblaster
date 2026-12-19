using UnityEditor;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>Module 9 asset setup: ArsenalHud prefab, Main and Arsenal scenes, Boot target, build list.</summary>
    public static class Module9Configurator
    {
        [MenuItem("QBLASTER/Setup/10. Build Module 9 (Main, Arsenal, Final Scenes)")]
        public static void BuildModule9()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Prefabs/UI");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Art/Materials/UI");

            Module9PrefabBuilder.BuildArsenalHudPrefab();
            Module9SceneBuilder.BuildAll();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Module 9 assets built: ArsenalHud prefab, Main and Arsenal scenes.");
        }
    }
}
