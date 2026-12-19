using System.Collections.Generic;
using System.Linq;
using QBLASTER.Core;
using QBLASTER.Dev;
using QBLASTER.Player;
using QBLASTER.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds the Module 3 debug scene (Assets/_Project/Scenes/Dev/Module3Debug.unity):
    /// flat floor, perimeter + corridor walls to test camera collision, CameraCeiling on CameraBlocker,
    /// the Player prefab, a temporary DeathCamera prototype and the Module 3 debug HUD.
    /// </summary>
    public static class Module3SceneBuilder
    {
        public const string DebugScenePath = "Assets/_Project/Scenes/Dev/Module3Debug.unity";
        public const string DeathCameraName = "DeathCamera";
        public const string DebugHudName = "DebugHud";
        public const string SpawnName = "Spawn";
        public const string CameraCeilingName = "CameraCeiling";

        public static readonly Vector3 SpawnPosition = new Vector3(0f, 0f, -4f);
        // High corner overview above the south wall so the death screen shows the whole debug area.
        public static readonly Vector3 DeathCameraPosition = new Vector3(6.0f, 6.5f, -12.5f);
        public static readonly Vector3 DeathCameraTarget = new Vector3(0f, 0.8f, -2.0f);

        public static void BuildModule3Scene()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes/Dev");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment();

            Material floorMaterial = Module2PrefabBuilder.Mat("Dev/Dev_Floor");
            Material wallMaterial = Module2PrefabBuilder.Mat("Dev/Dev_Wall");
            Material blockMaterial = Module2PrefabBuilder.Mat("Dev/Dev_Block");

            var root = new GameObject("Module3Debug");

            // Floor 30 x 30 m, top at y = 0.
            GameObject ground = Module1SceneBuilder.CreateCube("Ground", root.transform, new Vector3(0f, -0.25f, 0f), new Vector3(30f, 0.5f, 30f), floorMaterial, GameLayers.World);
            DisableShadows(ground);
            MarkStatic(ground);

            // Perimeter walls.
            CreateWorldBox("Wall_North", root.transform, new Vector3(0f, 2f, 15f), new Vector3(30f, 4f, 0.5f), wallMaterial);
            CreateWorldBox("Wall_South", root.transform, new Vector3(0f, 2f, -15f), new Vector3(30f, 4f, 0.5f), wallMaterial);
            CreateWorldBox("Wall_East", root.transform, new Vector3(15f, 2f, 0f), new Vector3(0.5f, 4f, 30f), wallMaterial);
            CreateWorldBox("Wall_West", root.transform, new Vector3(-15f, 2f, 0f), new Vector3(0.5f, 4f, 30f), wallMaterial);

            // Wall behind the spawn point, just past the full camera distance (spawn z = -4, desired camera
            // z = -7.3). At spawn the camera is unobstructed; backing up half a metre pushes it into the
            // SphereCast + backstop occlusion and hides the model below 1.5 m.
            CreateWorldBox("CameraTestWall_Back", root.transform, new Vector3(0f, 2f, -8f), new Vector3(10f, 4f, 0.4f), wallMaterial);

            // Corridor ahead of the spawn (x = +-3.2, z = -3 .. 6) and two pillars for shoulder/occlusion checks.
            CreateWorldBox("CorridorWall_Left", root.transform, new Vector3(-3.2f, 2f, 1.5f), new Vector3(0.4f, 4f, 9f), wallMaterial);
            CreateWorldBox("CorridorWall_Right", root.transform, new Vector3(3.2f, 2f, 1.5f), new Vector3(0.4f, 4f, 9f), wallMaterial);
            CreateWorldBox("CorridorPillar_Left", root.transform, new Vector3(-2.2f, 2f, 4.5f), new Vector3(0.8f, 4f, 0.8f), blockMaterial);
            CreateWorldBox("CorridorPillar_Right", root.transform, new Vector3(2.2f, 2f, 4.5f), new Vector3(0.8f, 4f, 0.8f), blockMaterial);

            // Low step (0.3 m = CharacterController.stepOffset) and cover blocks outside the corridor.
            CreateWorldBox("Step_0.3m", root.transform, new Vector3(1.7f, 0.15f, -1.2f), new Vector3(1.2f, 0.3f, 1.2f), blockMaterial);
            CreateWorldBox("FreeWall_East", root.transform, new Vector3(7.5f, 2f, 2f), new Vector3(0.4f, 4f, 6f), wallMaterial);
            CreateWorldBox("Cover_West", root.transform, new Vector3(-7f, 0.75f, 2f), new Vector3(2f, 1.5f, 2f), blockMaterial);
            CreateWorldBox("Cover_East", root.transform, new Vector3(7f, 0.75f, -2.5f), new Vector3(2f, 1.5f, 2f), blockMaterial);

            // Camera ceiling on the CameraBlocker layer (decision 9.2 B: CameraBlockMask = World | CameraBlocker).
            var ceiling = new GameObject(CameraCeilingName);
            ceiling.transform.SetParent(root.transform, false);
            ceiling.layer = GameLayers.CameraBlocker;
            var ceilingBox = ceiling.AddComponent<BoxCollider>();
            ceilingBox.center = new Vector3(0f, 3.9f, 0f);
            ceilingBox.size = new Vector3(40f, 0.2f, 40f);

            // Spawn marker + player instance.
            var spawn = new GameObject(SpawnName);
            spawn.transform.SetParent(root.transform, false);
            spawn.transform.position = SpawnPosition;

            GameObject player = Module2PrefabBuilder.InstantiatePrefab(
                Module3PrefabBuilder.PlayerPrefabPath,
                root.transform,
                SpawnPosition,
                Vector3.zero);
            player.name = "Player";

            // Lighting (same setup as the arena showcase).
            var sun = Module1SceneBuilder.CreateDirectionalLight(root.transform, new Vector3(48f, 35f, 0f), new Color(1f, 0.95f, 0.82f), 1.35f);
            sun.name = "Sun";
            Module2PrefabBuilder.AddPointLight("CyanLight", root.transform, new Vector3(-6f, 3.3f, 6f), new Color(0.3f, 0.75f, 1f), 1.1f, 8f);
            Module2PrefabBuilder.AddPointLight("WarmLight", root.transform, new Vector3(6f, 3.3f, -5.5f), new Color(1f, 0.55f, 0.25f), 1.0f, 8f);

            // Death camera prototype (the real Main scene DeathCamera is set up in Module 9).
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
            // The death camera is not the MainCamera; the gameplay camera keeps that tag.
            deathCameraObject.tag = "Untagged";
            var deathCamera = deathCameraObject.GetComponent<Camera>();
            var deathListener = deathCameraObject.AddComponent<AudioListener>();
            deathListener.enabled = false;
            deathCamera.enabled = false;
            deathCameraObject.AddComponent<CameraQualityApplier>();

            // Wire the death camera into the player prefab instance and record it as a prefab override.
            PlayerCamera cameraRig = player.GetComponentInChildren<PlayerCamera>(true);
            if (cameraRig != null)
            {
                var serializedCamera = new SerializedObject(cameraRig);
                serializedCamera.FindProperty("deathCamera").objectReferenceValue = deathCamera;
                serializedCamera.FindProperty("deathListener").objectReferenceValue = deathListener;
                serializedCamera.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(cameraRig);
            }
            else
            {
                Debug.LogError("[QBLASTER] PlayerCamera not found on Player.prefab instance.");
            }

            // Temporary Module 3 debug HUD.
            var hudObject = new GameObject(DebugHudName);
            hudObject.transform.SetParent(root.transform, false);
            var hud = hudObject.AddComponent<Module3DebugHud>();
            hud.Configure(player.GetComponent<PlayerController>());

            EditorSceneManager.SaveScene(scene, DebugScenePath);

            // Add the dev scene to Build Settings (dev scenes are removed from the final list in Modules 9-10).
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Any(s => s.path == DebugScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(DebugScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Debug.Log("[QBLASTER] Module 3 debug scene built: " + DebugScenePath);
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
            MarkStatic(box);
        }

        private static void MarkStatic(GameObject go)
        {
            go.isStatic = true;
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
