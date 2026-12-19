using System.Collections.Generic;
using System.Linq;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Dev;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds the Module 7 debug range (Assets/_Project/Scenes/Dev/Module7Debug.unity): the Module 4-5
    /// debug arena with the real HudRoot prefab (HUD + DeathOverlay) and Module7DebugFlow (TeamSelect on
    /// start, mobile controls + crosshair + hotbar + health + vignette + performance overlay + death timer).
    /// </summary>
    public static class Module7SceneBuilder
    {
        public const string DebugScenePath = "Assets/_Project/Scenes/Dev/Module7Debug.unity";
        public const string HudObjectName = "HudRoot";
        public const string FlowObjectName = "Module7DebugFlow";
        public const string DeathCameraName = "DeathCamera";

        public static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -6f);
        public static readonly Vector3[] TargetPositions =
        {
            new Vector3(-14f, 2.4f, 11.5f), new Vector3(-10f, 2.4f, 11.5f), new Vector3(-6f, 2.4f, 11.5f), new Vector3(-2f, 2.4f, 11.5f),
            new Vector3(2f, 2.4f, 11.5f), new Vector3(6f, 2.4f, 11.5f), new Vector3(10f, 2.4f, 11.5f), new Vector3(14f, 2.4f, 11.5f),
        };
        public static readonly Vector3[] PedestalPositions =
        {
            new Vector3(-6f, 0f, 7.5f), new Vector3(0f, 0f, 7.5f), new Vector3(6f, 0f, 7.5f),
        };
        public static readonly Vector3 WallGunPosition = new Vector3(-15.5f, 1.35f, -2f);
        public static readonly Vector3 DeathCameraPosition = new Vector3(9f, 6.5f, -12.5f);
        public static readonly Vector3 DeathCameraTarget = new Vector3(0f, 1.2f, 3.5f);

        public static void BuildDebugScene()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes/Dev");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment();

            Material floorMaterial = Module2PrefabBuilder.Mat("Dev/Dev_Floor");
            Material wallMaterial = Module2PrefabBuilder.Mat("Dev/Dev_Wall");
            Material blockMaterial = Module2PrefabBuilder.Mat("Dev/Dev_Block");

            var root = new GameObject("Module7Debug");

            GameObject ground = Module1SceneBuilder.CreateCube("Ground", root.transform, new Vector3(0f, -0.25f, 1f), new Vector3(36f, 0.5f, 30f), floorMaterial, GameLayers.World);
            DisableShadows(ground);
            ground.isStatic = true;

            CreateWorldWall("Wall_North", root.transform, new Vector3(0f, 2f, 16f), new Vector3(36f, 4f, 0.5f), wallMaterial);
            CreateWorldWall("Wall_South", root.transform, new Vector3(0f, 2f, -14f), new Vector3(36f, 4f, 0.5f), wallMaterial);
            CreateWorldWall("Wall_East", root.transform, new Vector3(18f, 2f, 1f), new Vector3(0.5f, 4f, 30f), wallMaterial);
            CreateWorldWall("Wall_West", root.transform, new Vector3(-18f, 2f, 1f), new Vector3(0.5f, 4f, 30f), wallMaterial);
            CreateWorldWall("FreeWall_West", root.transform, new Vector3(-11f, 2f, 2f), new Vector3(0.4f, 4f, 6f), wallMaterial);
            CreateWorldWall("FreeWall_East", root.transform, new Vector3(11f, 2f, 2f), new Vector3(0.4f, 4f, 6f), wallMaterial);
            CreateWorldBox("Cover_West", root.transform, new Vector3(-7f, 0.75f, -2f), new Vector3(2f, 1.5f, 2f), blockMaterial);
            CreateWorldBox("Cover_East", root.transform, new Vector3(7f, 0.75f, -2f), new Vector3(2f, 1.5f, 2f), blockMaterial);

            var ceiling = new GameObject("CameraCeiling");
            ceiling.transform.SetParent(root.transform, false);
            ceiling.layer = GameLayers.CameraBlocker;
            var ceilingBox = ceiling.AddComponent<BoxCollider>();
            ceilingBox.center = new Vector3(0f, 3.9f, 0f);
            ceilingBox.size = new Vector3(50f, 0.2f, 50f);

            GameObject playerObject = Module2PrefabBuilder.InstantiatePrefab(
                Module3PrefabBuilder.PlayerPrefabPath,
                root.transform,
                PlayerSpawn,
                Vector3.zero);
            playerObject.name = "Player";
            PlayerController player = playerObject.GetComponent<PlayerController>();
            PlayerInput playerInput = playerObject.GetComponent<PlayerInput>();

            var managerObject = new GameObject("MannequinManager");
            managerObject.transform.SetParent(root.transform, false);
            managerObject.transform.position = Vector3.zero;
            var manager = managerObject.AddComponent<MannequinManager>();
            GameObject blueMannequin = AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Blue.prefab");
            GameObject redMannequin = AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Red.prefab");
            manager.Configure(blueMannequin, redMannequin);

            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WeaponPickup_A.prefab", root.transform, new Vector3(3.6f, 0f, -4f), Vector3.zero).name = "WeaponPickup_A";
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WeaponPickup_C.prefab", root.transform, new Vector3(-3.6f, 0f, -4f), Vector3.zero).name = "WeaponPickup_C";

            for (int i = 0; i < TargetPositions.Length; i++)
            {
                GameObject targetObject = Module2PrefabBuilder.InstantiatePrefab(
                    Module2PrefabBuilder.PropPrefabRoot + "/ArsenalTarget.prefab",
                    root.transform,
                    TargetPositions[i],
                    new Vector3(0f, 180f, 0f));
                targetObject.name = $"ArsenalTarget_{i + 1:00}";
                var target = targetObject.GetComponent<ArsenalTarget>();
                if (target != null)
                {
                    target.SetSlotNumber(i + 1);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                }
            }

            string[] pedestalPaths =
            {
                Module45PrefabBuilder.PedestalBPrefabPath,
                Module45PrefabBuilder.PedestalAPrefabPath,
                Module45PrefabBuilder.PedestalCPrefabPath,
            };
            string[] pedestalNames = { "Pedestal_B", "Pedestal_A", "Pedestal_C" };
            for (int i = 0; i < pedestalPaths.Length; i++)
            {
                GameObject pedestal = Module2PrefabBuilder.InstantiatePrefab(pedestalPaths[i], root.transform, PedestalPositions[i], Vector3.zero);
                pedestal.name = pedestalNames[i];
                pedestal.transform.localScale = Vector3.one * 1.3f;
            }

            GameObject emptyPedestal = Module2PrefabBuilder.InstantiatePrefab(
                Module45PrefabBuilder.PedestalEmptyPrefabPath,
                root.transform,
                new Vector3(12f, 0f, 7.5f),
                Vector3.zero);
            emptyPedestal.name = "Pedestal_Empty";
            emptyPedestal.transform.localScale = Vector3.one * 1.3f;

            GameObject wallGun = Module2PrefabBuilder.InstantiatePrefab(
                Module2PrefabBuilder.PropPrefabRoot + "/WallGun.prefab",
                root.transform,
                WallGunPosition,
                new Vector3(0f, 90f, 0f));
            wallGun.name = "WallGun";

            var sun = Module1SceneBuilder.CreateDirectionalLight(root.transform, new Vector3(48f, 35f, 0f), new Color(1f, 0.95f, 0.82f), 1.35f);
            sun.name = "Sun";
            Module2PrefabBuilder.AddPointLight("CyanLight", root.transform, new Vector3(-6f, 3.3f, 6f), new Color(0.3f, 0.75f, 1f), 1.1f, 8f);
            Module2PrefabBuilder.AddPointLight("WarmLight", root.transform, new Vector3(6f, 3.3f, 3f), new Color(1f, 0.55f, 0.25f), 1.0f, 8f);

            GameObject deathCameraObject = Module1SceneBuilder.CreateCamera(
                DeathCameraName,
                DeathCameraPosition,
                Quaternion.LookRotation((DeathCameraTarget - DeathCameraPosition).normalized, Vector3.up),
                60f,
                PlayerTuning.CameraNear,
                PlayerTuning.CameraFar,
                new Color(0.025f, 0.035f, 0.055f, 1f),
                false,
                false);
            deathCameraObject.transform.SetParent(root.transform, true);
            deathCameraObject.tag = "Untagged";
            var deathCamera = deathCameraObject.GetComponent<Camera>();
            var deathListener = deathCameraObject.AddComponent<AudioListener>();
            deathListener.enabled = false;
            deathCamera.enabled = false;
            deathCameraObject.AddComponent<CameraQualityApplier>();

            PlayerCamera cameraRig = playerObject.GetComponentInChildren<PlayerCamera>(true);
            if (cameraRig != null)
            {
                var serializedCamera = new SerializedObject(cameraRig);
                serializedCamera.FindProperty("deathCamera").objectReferenceValue = deathCamera;
                serializedCamera.FindProperty("deathListener").objectReferenceValue = deathListener;
                serializedCamera.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(cameraRig);
            }

            // Real HUD prefab instance, wired to the scene player.
            GameObject hudObject = Module2PrefabBuilder.InstantiatePrefab(Module7PrefabBuilder.HudPrefabPath, root.transform, Vector3.zero, Vector3.zero);
            hudObject.name = HudObjectName;
            var hudController = hudObject.GetComponent<HudController>();
            if (hudController != null)
            {
                hudController.SetPlayerReference(player);
                SerializedObject hudSerialized = new SerializedObject(hudController);
                hudSerialized.FindProperty("player").objectReferenceValue = player;
                hudSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(hudController);
            }

            var flowObject = new GameObject(FlowObjectName);
            flowObject.transform.SetParent(root.transform, false);
            var flow = flowObject.AddComponent<Module7DebugFlow>();
            flow.Configure(
                player,
                manager,
                hudController != null ? hudController.HealthBar : null,
                hudController != null ? hudController.MobileControls : null,
                hudController != null ? hudController.TeamSelect : null,
                hudController != null ? hudController.Hotbar : null,
                playerInput);

            EditorSceneManager.SaveScene(scene, DebugScenePath);

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Any(s => s.path == DebugScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(DebugScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Debug.Log("[QBLASTER] Module 7 debug scene built: " + DebugScenePath);
        }

        private static void ConfigureEnvironment()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color ambient = new Color(0.55f, 0.66f, 0.82f) * 0.9f;
            ambient.a = 1f;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = false;
        }

        private static void CreateWorldBox(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject box = Module1SceneBuilder.CreateCube(name, parent, position, size, material, GameLayers.World);
            box.isStatic = true;
        }

        private static void CreateWorldWall(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject wall = Module1SceneBuilder.CreateCube(name, parent, position, size, material, GameLayers.World);
            wall.AddComponent<BulletDecalSurface>();
            wall.isStatic = true;
        }

        private static void DisableShadows(GameObject go)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
