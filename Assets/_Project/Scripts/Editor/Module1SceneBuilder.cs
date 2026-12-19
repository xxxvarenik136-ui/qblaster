using System.Collections.Generic;
using QBLASTER.Core;
using QBLASTER.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>Builds the Module 1 scenes: Boot, Dev/FoundationProbe and Dev/AxisProbe.</summary>
    public static class Module1SceneBuilder
    {
        public const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        public const string ProbeScenePath = "Assets/_Project/Scenes/Dev/FoundationProbe.unity";
        public const string AxisProbeScenePath = "Assets/_Project/Scenes/Dev/AxisProbe.unity";
        private const string DevMaterialFolder = "Assets/_Project/Art/Materials/Dev";

        [MenuItem("QBLASTER/Setup/2. Build Module 1 Scenes")]
        public static void BuildModule1Scenes()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes/Dev");
            ProjectConfigurator.EnsureFolder(DevMaterialFolder);

            BuildBootScene();
            BuildFoundationProbeScene();
            BuildAxisProbeScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true),
                new EditorBuildSettingsScene(ProbeScenePath, true),
                new EditorBuildSettingsScene(AxisProbeScenePath, true),
            };

            // Template leftovers are no longer needed: Boot replaced SampleScene.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/SampleScene.unity") != null)
            {
                AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            }

            if (AssetDatabase.IsValidFolder("Assets/Scenes") && AssetDatabase.FindAssets("", new[] { "Assets/Scenes" }).Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Scenes");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[QBLASTER] Module 1 scenes built: Boot, FoundationProbe, AxisProbe.");
        }

        // ------------------------------------------------------------ Boot

        private static void BuildBootScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var boot = new GameObject("Boot");
            var bootstrapper = boot.AddComponent<Bootstrapper>();
            bootstrapper.TargetScene = "MainMenu";

            // Minimal camera so the boot scene is never "no cameras rendering".
            GameObject cameraObject = CreateCamera("BootCamera", new Vector3(0f, 1.8f, -6f), Quaternion.Euler(10f, 0f, 0f), 60f, 0.05f, 80f, new Color(0.025f, 0.035f, 0.055f, 1f), true, false);
            cameraObject.transform.SetParent(boot.transform, false);

            EditorSceneManager.SaveScene(scene, BootScenePath);
        }

        // ------------------------------------------------------------ Foundation probe

        private static void BuildFoundationProbeScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment();

            Material floorMaterial = MaterialFactory.CreateOrUpdateLit(DevMaterialFolder + "/Dev_Floor.mat", new Color(0.16f, 0.19f, 0.24f), 0.0f, 0.25f);
            Material wallMaterial = MaterialFactory.CreateOrUpdateLit(DevMaterialFolder + "/Dev_Wall.mat", new Color(0.30f, 0.36f, 0.44f), 0.0f, 0.2f);
            Material blockMaterial = MaterialFactory.CreateOrUpdateLit(DevMaterialFolder + "/Dev_Block.mat", new Color(0.20f, 0.55f, 0.75f), 0.1f, 0.45f);

            var root = new GameObject("FoundationProbe");
            root.AddComponent<FoundationProbe>();

            // Ground: 20x20 m arena floor, top at y = 0.
            GameObject ground = CreateCube("Ground", root.transform, new Vector3(0f, -0.25f, 0f), new Vector3(20f, 0.5f, 20f), floorMaterial, GameLayers.World);
            ground.isStatic = true;

            // A few walls and blocks to verify scale and player/camera collision layers.
            GameObject wallNorth = CreateCube("Wall_North", root.transform, new Vector3(0f, 2f, 10f), new Vector3(20f, 4f, 0.5f), wallMaterial, GameLayers.World);
            wallNorth.isStatic = true;
            GameObject wallEast = CreateCube("Wall_East", root.transform, new Vector3(10f, 2f, 0f), new Vector3(0.5f, 4f, 20f), wallMaterial, GameLayers.World);
            wallEast.isStatic = true;
            GameObject blockA = CreateCube("Block_A", root.transform, new Vector3(-3f, 1f, 3f), new Vector3(2f, 2f, 2f), blockMaterial, GameLayers.World);
            blockA.isStatic = true;
            GameObject blockB = CreateCube("Block_B", root.transform, new Vector3(3f, 0.75f, 5f), new Vector3(2f, 1.5f, 2f), blockMaterial, GameLayers.World);
            blockB.isStatic = true;

            // Camera pivot preview: the real third-person rig arrives in Module 3.
            GameObject cameraObject = CreateCamera("MainCamera", new Vector3(0f, 2.4f, -6.5f), Quaternion.Euler(8f, 0f, 0f), 60f, 0.05f, 80f, new Color(0.025f, 0.035f, 0.055f, 1f), true, true);
            cameraObject.transform.SetParent(root.transform, true);

            GameObject sun = CreateDirectionalLight(root.transform, new Vector3(48f, -35f, 0f), new Color(1f, 0.95f, 0.82f), 1.35f);
            sun.name = "Sun";

            EditorSceneManager.SaveScene(scene, ProbeScenePath);
        }

        // ------------------------------------------------------------ Axis probe

        private static void BuildAxisProbeScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment();

            Material groundMaterial = MaterialFactory.CreateOrUpdateLit(DevMaterialFolder + "/Axis_Ground.mat", new Color(0.12f, 0.14f, 0.18f), 0f, 0.2f);
            Material cubeMaterial = MaterialFactory.CreateOrUpdateLit(DevMaterialFolder + "/Axis_Cube.mat", new Color(0.62f, 0.64f, 0.68f), 0f, 0.35f);
            Material red = MaterialFactory.CreateOrUpdateUnlit(DevMaterialFolder + "/Axis_X_Red.mat", new Color(1f, 0.12f, 0.1f), new Color(1f, 0.12f, 0.1f), 1.6f);
            Material green = MaterialFactory.CreateOrUpdateUnlit(DevMaterialFolder + "/Axis_Y_Green.mat", new Color(0.15f, 0.95f, 0.25f), new Color(0.15f, 0.95f, 0.25f), 1.6f);
            Material blue = MaterialFactory.CreateOrUpdateUnlit(DevMaterialFolder + "/Axis_Z_Blue.mat", new Color(0.15f, 0.45f, 1f), new Color(0.15f, 0.45f, 1f), 1.6f);

            var root = new GameObject("AxisProbe");

            CreateCube("Ground", root.transform, new Vector3(0f, -0.05f, 0f), new Vector3(8f, 0.1f, 8f), groundMaterial, GameLayers.World);

            // 1 m reference cube standing on the ground, origin at its feet (0, 0, 0).
            CreateCube("Cube_1m", root.transform, new Vector3(0f, 0.5f, 0f), Vector3.one, cubeMaterial, GameLayers.World);

            // Arrows: +X red, +Y green, +Z blue (Unity convention).
            CreateCube("Arrow_X_Red", root.transform, new Vector3(1.75f, 0.06f, 0f), new Vector3(1.3f, 0.1f, 0.1f), red, 0);
            CreateCube("Arrow_X_Red_Tip", root.transform, new Vector3(2.45f, 0.06f, 0f), new Vector3(0.22f, 0.24f, 0.24f), red, 0);
            CreateCube("Arrow_Y_Green", root.transform, new Vector3(0f, 1.75f, 0f), new Vector3(0.1f, 1.3f, 0.1f), green, 0);
            CreateCube("Arrow_Y_Green_Tip", root.transform, new Vector3(0f, 2.45f, 0f), new Vector3(0.24f, 0.22f, 0.24f), green, 0);
            CreateCube("Arrow_Z_Blue", root.transform, new Vector3(0f, 0.06f, 1.75f), new Vector3(0.1f, 0.1f, 1.3f), blue, 0);
            CreateCube("Arrow_Z_Blue_Tip", root.transform, new Vector3(0f, 0.06f, 2.45f), new Vector3(0.24f, 0.24f, 0.22f), blue, 0);

            Vector3 cameraPosition = new Vector3(4.6f, 3.1f, -5.2f);
            Vector3 cameraTarget = new Vector3(0.35f, 1.05f, 0.35f);
            GameObject cameraObject = CreateCamera("AxisProbeCamera", cameraPosition, Quaternion.LookRotation(cameraTarget - cameraPosition), 46f, 0.05f, 60f, new Color(0.025f, 0.035f, 0.055f, 1f), true, true);
            cameraObject.transform.SetParent(root.transform, true);

            CreateDirectionalLight(root.transform, new Vector3(48f, -35f, 0f), new Color(1f, 0.95f, 0.82f), 1.35f);

            EditorSceneManager.SaveScene(scene, AxisProbeScenePath);
        }

        // ------------------------------------------------------------ helpers

        private static void ConfigureEnvironment()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            // Godot environment: ambient (0.55, 0.66, 0.82) * energy 0.9.
            Color ambient = new Color(0.55f, 0.66f, 0.82f) * 0.9f;
            ambient.a = 1f;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = false;
        }

        public static GameObject CreateCamera(
            string name,
            Vector3 position,
            Quaternion rotation,
            float fov,
            float near,
            float far,
            Color backgroundColor,
            bool addAudioListener,
            bool addQualityApplier)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.transform.rotation = rotation;
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = fov;
            camera.nearClipPlane = near;
            camera.farClipPlane = far;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = backgroundColor;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            go.tag = "MainCamera";
            if (addAudioListener)
            {
                go.AddComponent<AudioListener>();
            }

            if (addQualityApplier)
            {
                go.AddComponent<CameraQualityApplier>();
            }

            return go;
        }

        public static GameObject CreateDirectionalLight(Transform parent, Vector3 eulerAngles, Color color, float intensity)
        {
            var go = new GameObject("Directional Light");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(eulerAngles);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            return go;
        }

        public static GameObject CreateCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, int layer)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.layer = layer;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return go;
        }
    }
}
