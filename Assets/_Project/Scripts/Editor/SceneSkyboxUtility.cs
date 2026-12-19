using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Assigns the daytime Fantasy Skybox FREE materials to scenes and switches scene cameras
    /// to CameraClearFlags.Skybox so the skybox is actually rendered.
    /// </summary>
    public static class SceneSkyboxUtility
    {
        public const string SkyboxFolder = "Assets/Fantasy Skybox FREE/Cubemaps/Classic";

        public static readonly string[] DaySkyboxFiles =
        {
            "FS000_Day_01.mat",
            "FS000_Day_02.mat",
            "FS000_Day_03.mat",
            "FS000_Day_04.mat",
            "FS000_Day_05.mat",
            "FS000_Day_06.mat",
        };

        public static Material LoadDaySkybox(int index)
        {
            int safe = Mathf.Abs(index) % DaySkyboxFiles.Length;
            return AssetDatabase.LoadAssetAtPath<Material>(SkyboxFolder + "/" + DaySkyboxFiles[safe]);
        }

        public static int SkyboxIndexForScene(string sceneName)
        {
            switch (sceneName)
            {
                case "Boot": return 0;
                case "MainMenu": return 1;
                case "Arsenal": return 2;
                case "Map_Small": return 3;
                case "Map_Medium": return 4;
                case "Map_Big": return 5;
                default:
                    return Mathf.Abs((sceneName ?? string.Empty).GetHashCode()) % DaySkyboxFiles.Length;
            }
        }

        public static void ApplyToCurrentScene(int skyboxIndex)
        {
            Material skybox = LoadDaySkybox(skyboxIndex);
            if (skybox == null)
            {
                Debug.LogWarning("[QBLASTER] Daytime skybox material missing from " + SkyboxFolder);
                return;
            }

            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = false;

            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                camera.clearFlags = CameraClearFlags.Skybox;
            }
        }

        [MenuItem("QBLASTER/Setup/Apply Daytime Skyboxes To All Scenes")]
        public static void ApplyToAllScenes()
        {
            string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Scenes" });
            var paths = new List<string>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path) && path.StartsWith("Assets/_Project/Scenes/") && path.EndsWith(".unity"))
                {
                    paths.Add(path);
                }
            }

            paths.Sort();
            foreach (string path in paths)
            {
                string sceneName = Path.GetFileNameWithoutExtension(path);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ApplyToCurrentScene(SkyboxIndexForScene(sceneName));
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[QBLASTER] Daytime skybox applied: " + path);
            }

            if (File.Exists(Module1SceneBuilder.BootScenePath))
            {
                EditorSceneManager.OpenScene(Module1SceneBuilder.BootScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>Shared access to the ProBuilder primitive material used by prototype maps.</summary>
    public static class PrototypeMaterialLibrary
    {
        public const string ProBuilderDefaultPath = "Packages/com.unity.probuilder/Content/Resources/Materials/ProBuilderDefault.mat";

        public static Material ProBuilderDefault =>
            AssetDatabase.LoadAssetAtPath<Material>(ProBuilderDefaultPath) ??
            AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Maps/Mat_ProBuilderDefault.mat");
    }
}
