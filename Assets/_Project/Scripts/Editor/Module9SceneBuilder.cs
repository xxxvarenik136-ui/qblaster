using System.Collections.Generic;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Module 9 scene assembly: Main (arena_bits + player + mannequins + wall gun + DeathCamera + HUD),
    /// Arsenal (32x20 gallery floor/walls/pillars/ceiling, 8 displays B/A/C + D-H empty, wall gun,
    /// DeathCamera, HUD without TeamSelect + ArsenalHud), Boot switch to MainMenu and the final build
    /// scene list (dev scenes remain on disk but are excluded from the player build).
    /// </summary>
    public static class Module9SceneBuilder
    {
        public const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        public const string ArsenalScenePath = "Assets/_Project/Scenes/Arsenal.unity";

        public static readonly Vector3 MainPlayerSpawn = new Vector3(0f, 0f, -4.5f);
        public static readonly Vector3 MainWallGunPosition = new Vector3(-9.55f, 1.35f, 3f);
        public static readonly Vector3 MainDeathCameraPosition = new Vector3(-8.8f, 6.2f, -8.8f);
        public static readonly Vector3 MainDeathCameraTarget = new Vector3(0f, 0.3f, 0.5f);

        public static readonly Vector3 ArsenalPlayerSpawn = new Vector3(0f, 0f, -4.5f);
        public static readonly Vector3 ArsenalWallGunPosition = new Vector3(15.706f, 1.428f, -5.999f);
        public static readonly Vector3 ArsenalDeathCameraPosition = new Vector3(0f, 7.5f, -13f);
        public static readonly Vector3 ArsenalDeathCameraTarget = new Vector3(0f, 1.4f, 6f);
        public static readonly float[] ArsenalDisplayX = { -14f, -10f, -6f, -2f, 2f, 6f, 10f, 14f };

        private static readonly string[] DisplayLetters = { "B", "A", "C", "D", "E", "F", "G", "H" };

        private const string EnvWall = Module2PrefabBuilder.EnvPrefabRoot + "/Env_Wall_4x4.prefab";

        public static void BuildAll()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes");
            BuildMainScene();
            BuildArsenalScene();
            UpdateBootTarget();
            ApplyFinalBuildSceneList();
            AssetDatabase.SaveAssets();
            Debug.Log("[QBLASTER] Module 9 scenes built: Main, Arsenal, Boot target MainMenu, final build scene list.");
        }

        // ------------------------------------------------------------ Main

        public static void BuildMainScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment(0.9f);
            var root = new GameObject("Main");

            GameObject arena = Module2PrefabBuilder.InstantiatePrefab(Module2ArenaBuilder.ArenaPrefabPath, root.transform, Vector3.zero, Vector3.zero);
            arena.name = "Arena";
            Transform spawnPoint = arena.transform.Find("Spawn");
            if (spawnPoint == null)
            {
                var spawnObject = new GameObject("Spawn");
                spawnObject.transform.SetParent(arena.transform, false);
                spawnObject.transform.localPosition = MainPlayerSpawn;
                spawnPoint = spawnObject.transform;
            }
            else
            {
                spawnPoint.localPosition = MainPlayerSpawn;
                PrefabUtility.RecordPrefabInstancePropertyModifications(spawnPoint);
            }

            GameObject playerObject = Module2PrefabBuilder.InstantiatePrefab(Module3PrefabBuilder.PlayerPrefabPath, root.transform, MainPlayerSpawn, Vector3.zero);
            playerObject.name = "Player";
            PlayerController player = playerObject.GetComponent<PlayerController>();
            PlayerInput playerInput = playerObject.GetComponent<PlayerInput>();

            var managerObject = new GameObject("MannequinManager");
            managerObject.transform.SetParent(root.transform, false);
            var manager = managerObject.AddComponent<MannequinManager>();
            manager.Configure(
                AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Blue.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Red.prefab"));

            GameObject wallGunObject = Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WallGun.prefab", root.transform, MainWallGunPosition, new Vector3(0f, 90f, 0f));
            wallGunObject.name = "WallGun";
            WallGun wallGun = wallGunObject.GetComponent<WallGun>();

            Camera deathCamera = CreateDeathCamera("DeathCamera", root.transform, MainDeathCameraPosition, MainDeathCameraTarget, 68f, 0.05f, 80f);
            AudioListener deathListener = deathCamera.GetComponent<AudioListener>();
            WireDeathCamera(player, deathCamera, deathListener);

            GameObject hudObject = Module2PrefabBuilder.InstantiatePrefab(Module7PrefabBuilder.HudPrefabPath, root.transform, Vector3.zero, Vector3.zero);
            hudObject.name = "HudRoot";
            HudController hud = hudObject.GetComponent<HudController>();
            if (hud != null)
            {
                hud.SetPlayerReference(player);
                var hudSerialized = new SerializedObject(hud);
                SerializedProperty playerProp = hudSerialized.FindProperty("player");
                if (playerProp != null)
                {
                    playerProp.objectReferenceValue = player;
                }

                hudSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(hud);
            }

            var flowObject = new GameObject("MainSceneFlow");
            flowObject.transform.SetParent(root.transform, false);
            var flow = flowObject.AddComponent<MainSceneFlow>();
            flow.Configure(
                player,
                spawnPoint,
                manager,
                wallGun,
                hud,
                hud != null ? hud.TeamSelect : null,
                hud != null ? hud.HealthBar : null,
                hud != null ? hud.MobileControls : null,
                hud != null ? hud.Hotbar : null,
                playerInput,
                deathCamera);

            EditorSceneManager.SaveScene(scene, MainScenePath);
            Debug.Log("[QBLASTER] Module 9 Main scene built: " + MainScenePath);
        }

        // ------------------------------------------------------------ Arsenal

        public static void BuildArsenalScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureEnvironment(1.12f, new Color(0.6f, 0.7f, 0.86f));
            var root = new GameObject("Arsenal");

            Material bits = Module2PrefabBuilder.Mat("Environment/Mat_PrototypeBits");

            // Floor: 32 x 20 collision (center y=-0.25) + 8x5 floor tiles.
            var floor = new GameObject("Floor");
            floor.transform.SetParent(root.transform, false);
            floor.layer = GameLayers.World;
            var floorBox = floor.AddComponent<BoxCollider>();
            floorBox.center = new Vector3(0f, -0.25f, 0f);
            floorBox.size = new Vector3(32f, 0.5f, 20f);

            var floorVisual = new GameObject("Visual");
            floorVisual.transform.SetParent(floor.transform, false);
            for (int ix = 0; ix < 8; ix++)
            {
                for (int iz = 0; iz < 5; iz++)
                {
                    float x = -14f + 4f * ix;
                    float z = -8f + 4f * iz;
                    GameObject tile = Module2PrefabBuilder.AddModel(
                        Module2PrefabBuilder.BitsModelRoot + "/Floor.fbx",
                        floorVisual.transform,
                        $"Floor_{ix}_{iz}",
                        new[] { bits },
                        new Vector3(x, -0.5f, z),
                        Vector3.zero,
                        Vector3.one);
                    foreach (Renderer renderer in tile.GetComponentsInChildren<Renderer>())
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    Module2PrefabBuilder.SetStaticRecursive(tile);
                }
            }

            // Walls: N/S 8 segments (32 m), E/W 5 segments (20 m); all plain Env_Wall_4x4.
            BuildWallRow(root.transform, "WallsNorth", new Vector3(0f, 0f, 10f), 180f, true, 8);
            BuildWallRow(root.transform, "WallsSouth", new Vector3(0f, 0f, -10f), 0f, true, 8);
            BuildWallRow(root.transform, "WallsEast", new Vector3(16f, 0f, 0f), -90f, false, 5);
            BuildWallRow(root.transform, "WallsWest", new Vector3(-16f, 0f, 0f), 90f, false, 5);

            // Ceiling mesh (no collider) and six glowing light panels.
            Material ceilingMaterial = MaterialFactory.CreateOrUpdateLit("Assets/_Project/Art/Materials/UI/Mat_ArsenalCeiling.mat", new Color(0.035f, 0.045f, 0.06f), 0f, 0.1f);
            CreateVisualBox("Ceiling", root.transform, new Vector3(0f, 5.7f, 0f), new Vector3(36f, 0.2f, 24f), ceilingMaterial, false);

            Material panelMaterial = MaterialFactory.CreateOrUpdateLit(
                "Assets/_Project/Art/Materials/UI/Mat_ArsenalCeilingPanel.mat",
                new Color(0.2f, 0.3f, 0.38f),
                0f,
                0.5f,
                null,
                new Color(0.34f, 0.56f, 0.72f),
                1.25f);
            float[] panelX = { -9f, 0f, 9f };
            float[] panelZ = { -3.5f, 3.5f };
            int panelIndex = 0;
            for (int ix = 0; ix < panelX.Length; ix++)
            {
                for (int iz = 0; iz < panelZ.Length; iz++)
                {
                    string panelName = $"CeilingPanel_{ix}_{iz}";
                    CreateVisualBox(panelName, root.transform, new Vector3(panelX[ix], 5.56f, panelZ[iz]), new Vector3(2.4f, 0.06f, 0.6f), panelMaterial, false);
                    panelIndex++;
                }
            }

            _ = panelIndex;

            // Camera ceiling: 80 x 0.2 x 80 at y=3.9 on the CameraBlocker layer (decision 9.2 B).
            var cameraCeiling = new GameObject("CameraCeiling");
            cameraCeiling.transform.SetParent(root.transform, false);
            cameraCeiling.layer = GameLayers.CameraBlocker;
            var ceilingBox = cameraCeiling.AddComponent<BoxCollider>();
            ceilingBox.center = new Vector3(0f, 3.9f, 0f);
            ceilingBox.size = new Vector3(80f, 0.2f, 80f);

            // Lighting.
            GameObject sun = Module1SceneBuilder.CreateDirectionalLight(root.transform, new Vector3(48f, 35f, 0f), new Color(1f, 0.95f, 0.82f), 1.3f);
            sun.name = "Sun";
            Module2PrefabBuilder.AddPointLight("CyanLight", root.transform, new Vector3(-11f, 4.2f, -5f), new Color(0.3f, 0.75f, 1f), 1.25f, 18f);
            Module2PrefabBuilder.AddPointLight("WarmLight", root.transform, new Vector3(11f, 4.2f, -5f), new Color(1f, 0.55f, 0.25f), 1f, 18f);
            Module2PrefabBuilder.AddPointLight("TargetLightWest", root.transform, new Vector3(-8f, 3.6f, 6f), new Color(0.86f, 0.92f, 1f), 1.35f, 14f);
            Module2PrefabBuilder.AddPointLight("TargetLightEast", root.transform, new Vector3(8f, 3.6f, 6f), new Color(0.86f, 0.92f, 1f), 1.35f, 14f);
            Module2PrefabBuilder.AddPointLight("CenterFill", root.transform, new Vector3(0f, 3.4f, -2.5f), new Color(1f, 0.94f, 0.84f), 1.15f, 20f);

            // Props: columns, cubes, pallets.
            InstantiateEnv("Env_PillarB.prefab", root.transform, "PillarSW", new Vector3(-15f, 0f, -8.5f), 0f);
            InstantiateEnv("Env_PillarB.prefab", root.transform, "PillarSE", new Vector3(15f, 0f, -8.5f), 0f);
            InstantiateEnv("Env_Cube2.prefab", root.transform, "CubeSW", new Vector3(-14f, 0f, -4f), 0f);
            InstantiateEnv("Env_Cube2.prefab", root.transform, "CubeSE", new Vector3(14f, 0f, -4f), 0f);
            InstantiateEnv("Env_Pallet.prefab", root.transform, "PalletSW", new Vector3(-9f, 0f, -8.3f), 0f);
            InstantiateEnv("Env_Pallet.prefab", root.transform, "PalletSE", new Vector3(9f, 0f, -8.3f), 0f);

            // Spawn marker.
            var spawnObject = new GameObject("Spawn");
            spawnObject.transform.SetParent(root.transform, false);
            spawnObject.transform.localPosition = ArsenalPlayerSpawn;

            // Eight displays: targets 1..8, pedestals B/A/C with pickups, D-H empty.
            string[] pedestalPaths =
            {
                Module45PrefabBuilder.PedestalBPrefabPath,
                Module45PrefabBuilder.PedestalAPrefabPath,
                Module45PrefabBuilder.PedestalCPrefabPath,
            };

            var displays = new GameObject("Displays");
            displays.transform.SetParent(root.transform, false);
            for (int i = 0; i < ArsenalDisplayX.Length; i++)
            {
                var display = new GameObject($"Display{i + 1:00}");
                display.transform.SetParent(displays.transform, false);
                display.transform.localPosition = new Vector3(ArsenalDisplayX[i], 0f, 0f);

                GameObject targetObject = Module2PrefabBuilder.InstantiatePrefab(
                    Module2PrefabBuilder.PropPrefabRoot + "/ArsenalTarget.prefab",
                    display.transform,
                    new Vector3(0f, 2.4f, 9.72f),
                    new Vector3(0f, 180f, 0f));
                targetObject.name = "Target";
                var target = targetObject.GetComponent<ArsenalTarget>();
                if (target != null)
                {
                    target.SetSlotNumber(i + 1);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                }

                string prefabPath = i < pedestalPaths.Length ? pedestalPaths[i] : Module45PrefabBuilder.PedestalEmptyPrefabPath;
                GameObject pedestal = Module2PrefabBuilder.InstantiatePrefab(prefabPath, display.transform, new Vector3(0f, 0f, 7f), Vector3.zero);
                pedestal.name = "Pedestal";
                pedestal.transform.localScale = Vector3.one * 1.3f;
                Transform slotTransform = pedestal.transform.Find("SlotNumber");
                TextMeshPro slotLabel = slotTransform != null ? slotTransform.GetComponent<TextMeshPro>() : null;
                if (slotLabel != null)
                {
                    slotLabel.text = (i + 1).ToString("00");
                    EditorUtility.SetDirty(slotLabel);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(slotLabel);
                }

                _ = DisplayLetters[i];
            }

            // Player at (0,0,-6), active blue immediately (flow handles the pose/settings).
            GameObject playerObject = Module2PrefabBuilder.InstantiatePrefab(Module3PrefabBuilder.PlayerPrefabPath, root.transform, ArsenalPlayerSpawn, Vector3.zero);
            playerObject.name = "Player";
            PlayerController player = playerObject.GetComponent<PlayerController>();
            PlayerInput playerInput = playerObject.GetComponent<PlayerInput>();

            // Wall gun near the south-east corner firing across the room (-X).
            GameObject wallGunObject = Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WallGun.prefab", root.transform, ArsenalWallGunPosition, new Vector3(0f, -90f, 0f));
            wallGunObject.name = "WallGun";
            WallGun wallGun = wallGunObject.GetComponent<WallGun>();

            // Death camera: (0,7.5,-13) looking at (0,1.4,6), fov 68, far 100.
            Camera deathCamera = CreateDeathCamera("DeathCamera", root.transform, ArsenalDeathCameraPosition, ArsenalDeathCameraTarget, 68f, 0.05f, 100f);
            AudioListener deathListener = deathCamera.GetComponent<AudioListener>();
            WireDeathCamera(player, deathCamera, deathListener);

            // Shared HUD prefab, wired to the player. TeamSelect is hidden in Arsenal.
            GameObject hudObject = Module2PrefabBuilder.InstantiatePrefab(Module7PrefabBuilder.HudPrefabPath, root.transform, Vector3.zero, Vector3.zero);
            hudObject.name = "HudRoot";
            HudController hud = hudObject.GetComponent<HudController>();
            if (hud != null)
            {
                hud.SetPlayerReference(player);
                var hudSerialized = new SerializedObject(hud);
                SerializedProperty playerProp = hudSerialized.FindProperty("player");
                if (playerProp != null)
                {
                    playerProp.objectReferenceValue = player;
                }

                hudSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(hud);

                if (hud.TeamSelect != null)
                {
                    hud.TeamSelect.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(hud.TeamSelect.gameObject);
                }
            }

            // Arsenal overlay (title, subtitle, back button, hint).
            GameObject arsenalUi = Module2PrefabBuilder.InstantiatePrefab(Module9PrefabBuilder.ArsenalHudPrefabPath, root.transform, Vector3.zero, Vector3.zero);
            arsenalUi.name = "ArsenalHud";
            Button backButton = MenuUiRuntime.FindButton(arsenalUi.transform, "BackButton");
            RectTransform backButtonRect = backButton != null ? (RectTransform)backButton.transform : null;

            var flowObject = new GameObject("ArsenalSceneFlow");
            flowObject.transform.SetParent(root.transform, false);
            var flow = flowObject.AddComponent<ArsenalSceneFlow>();
            flow.Configure(
                player,
                spawnObject.transform,
                wallGun,
                hud,
                hud != null ? hud.TeamSelect : null,
                hud != null ? hud.HealthBar : null,
                hud != null ? hud.MobileControls : null,
                hud != null ? hud.Hotbar : null,
                playerInput,
                deathCamera,
                backButton,
                backButtonRect);

            MenuUiBuilder.EnsureEventSystem(root.transform);

            EditorSceneManager.SaveScene(scene, ArsenalScenePath);
            Debug.Log("[QBLASTER] Module 9 Arsenal scene built: " + ArsenalScenePath);
        }

        // ------------------------------------------------------------ helpers

        private static void ConfigureEnvironment(float ambientEnergy, Color? ambientColor = null)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color color = ambientColor ?? new Color(0.55f, 0.66f, 0.82f);
            Color ambient = color * ambientEnergy;
            ambient.a = 1f;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = false;
        }

        private static GameObject CreateVisualBox(string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material, bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            go.isStatic = true;
            return go;
        }

        private static void BuildWallRow(Transform parent, string name, Vector3 rowCenter, float yaw, bool alongX, int count)
        {
            var row = new GameObject(name);
            row.transform.SetParent(parent, false);
            row.transform.localPosition = rowCenter;
            row.layer = GameLayers.World;
            float half = (count - 1) * 2f;
            for (int i = 0; i < count; i++)
            {
                float offset = -half + 4f * i;
                Vector3 local = alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
                GameObject wall = Module2PrefabBuilder.InstantiatePrefab(EnvWall, row.transform, local, new Vector3(0f, yaw, 0f));
                if (wall != null)
                {
                    wall.name = "Wall_" + i;
                    wall.transform.localPosition = local;
                }
            }
        }

        private static void InstantiateEnv(string prefabFile, Transform parent, string name, Vector3 position, float yaw)
        {
            GameObject instance = Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.EnvPrefabRoot + "/" + prefabFile, parent, position, new Vector3(0f, yaw, 0f));
            if (instance != null)
            {
                instance.name = name;
            }
        }

        private static Camera CreateDeathCamera(string name, Transform parent, Vector3 position, Vector3 target, float fov, float near, float far)
        {
            Quaternion rotation = Quaternion.LookRotation((target - position).normalized, Vector3.up);
            GameObject go = Module1SceneBuilder.CreateCamera(name, position, rotation, fov, near, far, new Color(0.025f, 0.035f, 0.055f, 1f), false, false);
            go.transform.SetParent(parent, true);
            go.tag = "Untagged";
            Camera camera = go.GetComponent<Camera>();
            camera.enabled = false;
            AudioListener listener = go.AddComponent<AudioListener>();
            listener.enabled = false;
            go.AddComponent<CameraQualityApplier>();
            return camera;
        }

        private static void WireDeathCamera(PlayerController player, Camera deathCamera, AudioListener deathListener)
        {
            if (player == null)
            {
                return;
            }

            PlayerCamera cameraRig = player.GetComponentInChildren<PlayerCamera>(true);
            if (cameraRig == null)
            {
                return;
            }

            cameraRig.SetDeathCamera(deathCamera, deathListener);
            var serialized = new SerializedObject(cameraRig);
            SerializedProperty deathCameraProperty = serialized.FindProperty("deathCamera");
            if (deathCameraProperty != null)
            {
                deathCameraProperty.objectReferenceValue = deathCamera;
            }

            SerializedProperty deathListenerProperty = serialized.FindProperty("deathListener");
            if (deathListenerProperty != null)
            {
                deathListenerProperty.objectReferenceValue = deathListener;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(cameraRig);
        }

        // ------------------------------------------------------------ Boot + build settings

        public static void UpdateBootTarget()
        {
            if (!System.IO.File.Exists(Module1SceneBuilder.BootScenePath))
            {
                Debug.LogWarning("[QBLASTER] Boot scene missing; skipping target update.");
                return;
            }

            Scene bootScene = EditorSceneManager.OpenScene(Module1SceneBuilder.BootScenePath, OpenSceneMode.Single);
            Bootstrapper bootstrapper = Object.FindAnyObjectByType<Bootstrapper>();
            if (bootstrapper != null)
            {
                bootstrapper.TargetScene = "MainMenu";
                EditorUtility.SetDirty(bootstrapper);
            }

            EditorSceneManager.SaveScene(bootScene, Module1SceneBuilder.BootScenePath);
        }

        public static void ApplyFinalBuildSceneList()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Module1SceneBuilder.BootScenePath, true),
                new EditorBuildSettingsScene(Module8SceneBuilder.MainMenuScenePath, true),
                new EditorBuildSettingsScene(MainScenePath, true),
                new EditorBuildSettingsScene(ArsenalScenePath, true),
            };
        }
    }
}
