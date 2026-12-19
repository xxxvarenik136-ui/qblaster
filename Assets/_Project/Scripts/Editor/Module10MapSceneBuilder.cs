using System.Collections.Generic;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds the three prototype map scenes (Map_Small, Map_Medium, Map_Big) from editor-code
    /// primitives using ProBuilder's default material for the structural geometry. Each map is a
    /// roofless arena with a full gameplay rig (Player, MannequinManager, WallGun, DeathCamera, HUD,
    /// MainSceneFlow) and the daytime Fantasy Skybox assigned in RenderSettings.
    /// </summary>
    public static class Module10MapSceneBuilder
    {
        private const string MaterialsRoot = "Assets/_Project/Art/Materials/Maps";

        private static Material _pb;
        private static Material _blue;
        private static Material _red;
        private static Material _amber;

        [MenuItem("QBLASTER/Setup/10. Build Prototype Map Scenes")]
        public static void BuildAll()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes");
            ProjectConfigurator.EnsureFolder(MaterialsRoot);
            LoadMaterials();

            BuildSmallScene();
            BuildMediumScene();
            BuildBigScene();
            Module9SceneBuilder.ApplyFinalBuildSceneList();
            AssetDatabase.SaveAssets();
            Debug.Log("[QBLASTER] Prototype maps built: Map_Small, Map_Medium, Map_Big.");
        }

        private static void LoadMaterials()
        {
            _pb = PrototypeMaterialLibrary.ProBuilderDefault;
            if (_pb == null)
            {
                _pb = MaterialFactory.CreateOrUpdateLit(MaterialsRoot + "/Mat_ProBuilderDefault.mat", new Color(0.55f, 0.58f, 0.62f), 0.05f, 0.45f);
            }

            _blue = MaterialFactory.CreateOrUpdateUnlit(MaterialsRoot + "/Mat_MapBlue.mat", new Color(0.16f, 0.62f, 1f), new Color(0.16f, 0.62f, 1f), 2.2f);
            _red = MaterialFactory.CreateOrUpdateUnlit(MaterialsRoot + "/Mat_MapRed.mat", new Color(1f, 0.25f, 0.2f), new Color(1f, 0.25f, 0.2f), 2.2f);
            _amber = MaterialFactory.CreateOrUpdateUnlit(MaterialsRoot + "/Mat_MapAmber.mat", new Color(1f, 0.66f, 0.2f), new Color(1f, 0.66f, 0.2f), 2.4f);
        }

        // ------------------------------------------------------------ Small

        private static void BuildSmallScene()
        {
            const string sceneName = MapCatalog.SmallSceneName;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneSkyboxUtility.ApplyToCurrentScene(SceneSkyboxUtility.SkyboxIndexForScene(sceneName));
            var root = new GameObject(sceneName);

            var geometry = new GameObject("Geometry");
            geometry.transform.SetParent(root.transform, false);

            const float radius = 9.5f;
            AddFloor(geometry.transform, radius);
            AddOctagonWalls(geometry.transform, radius - 0.35f, 2.8f, 0.5f, "OuterWall");
            AddPillars(geometry.transform, radius - 0.5f, 4, 3.05f, 0.9f);

            // Central cover block and skirmish covers.
            AddBox(geometry.transform, "CenterBlock", new Vector3(0f, 0.65f, 0f), new Vector3(2.2f, 1.3f, 2.2f), _pb);
            AddBox(geometry.transform, "Cover_W1", new Vector3(-4.6f, 0.6f, -1.9f), new Vector3(1.2f, 1.2f, 2.3f), _pb);
            AddBox(geometry.transform, "Cover_E1", new Vector3(4.6f, 0.6f, -1.9f), new Vector3(1.2f, 1.2f, 2.3f), _pb);
            AddBox(geometry.transform, "Cover_W2", new Vector3(-4.2f, 0.55f, 2.4f), new Vector3(2.0f, 1.1f, 1.0f), _pb);
            AddBox(geometry.transform, "Cover_E2", new Vector3(4.2f, 0.55f, 2.4f), new Vector3(2.0f, 1.1f, 1.0f), _pb);
            AddBox(geometry.transform, "Crate_N", new Vector3(0f, 0.5f, 5.6f), new Vector3(1.5f, 1.0f, 1.5f), _pb);
            AddBox(geometry.transform, "Crate_NW", new Vector3(-2.6f, 0.45f, 4.8f), new Vector3(1.3f, 0.9f, 1.3f), _pb);
            AddBox(geometry.transform, "Crate_NE", new Vector3(2.6f, 0.45f, 4.8f), new Vector3(1.3f, 0.9f, 1.3f), _pb);

            AddTeamBase(geometry.transform, "BlueBase", -6.8f, 0f, _blue, new Color(0.16f, 0.62f, 1f));
            AddTeamBase(geometry.transform, "RedBase", 6.8f, 0f, _red, new Color(1f, 0.25f, 0.2f));
            AddPointLight(geometry.transform, "CenterLight", new Vector3(0f, 3.2f, 0f), new Color(1f, 0.82f, 0.55f), 1.5f, 12f);

            FinishGameplay(
                scene,
                MapCatalog.SmallScenePath,
                root,
                new Vector3(0f, 0f, -3.5f),
                new Vector3(-8.1f, 1.35f, 3.8f),
                90f,
                new Vector3(10.5f, 7.5f, -10.5f),
                new Vector3(0f, 0.6f, 0f),
                66f,
                80f,
                new[] { new Vector3(-2.2f, 0f, 1.7f), new Vector3(0f, 0f, 2.4f), new Vector3(2.2f, 0f, 1.7f) },
                new[] { new Vector3(3.4f, 0f, 3.5f), new Vector3(-3.4f, 0f, 3.5f) });
        }

        // ------------------------------------------------------------ Medium

        private static void BuildMediumScene()
        {
            const string sceneName = MapCatalog.MediumSceneName;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneSkyboxUtility.ApplyToCurrentScene(SceneSkyboxUtility.SkyboxIndexForScene(sceneName));
            var root = new GameObject(sceneName);

            var geometry = new GameObject("Geometry");
            geometry.transform.SetParent(root.transform, false);

            const float radius = 14.5f;
            AddFloor(geometry.transform, radius);
            AddOctagonWalls(geometry.transform, radius - 0.35f, 3.4f, 0.55f, "OuterWall");
            AddPillars(geometry.transform, radius - 0.55f, 8, 3.75f, 1.0f);

            // Central diamond platform and glowing objective.
            AddBox(geometry.transform, "CenterPlatform", new Vector3(0f, 0.4f, 0f), new Vector3(4.8f, 0.8f, 4.8f), _pb, 45f);
            AddBox(geometry.transform, "CenterPedestal", new Vector3(0f, 1.05f, 0f), new Vector3(1.8f, 0.5f, 1.8f), _pb, 45f);
            AddPrimitive("CenterCore", geometry.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.85f, 0f), new Vector3(0.75f, 0.55f, 0.75f), Vector3.zero, _amber, false, false, false);
            AddPointLight(geometry.transform, "CoreLight", new Vector3(0f, 3.2f, 0f), new Color(1f, 0.72f, 0.32f), 2.4f, 16f);

            // Four ramps up to the central platform.
            AddRamp(geometry.transform, "Ramp_S", new Vector3(0f, 0.06f, -6.6f), new Vector3(0f, 0.8f, -3.1f), 1.7f);
            AddRamp(geometry.transform, "Ramp_N", new Vector3(0f, 0.06f, 6.6f), new Vector3(0f, 0.8f, 3.1f), 1.7f);
            AddRamp(geometry.transform, "Ramp_W", new Vector3(-6.6f, 0.06f, 0f), new Vector3(-3.1f, 0.8f, 0f), 1.7f);
            AddRamp(geometry.transform, "Ramp_E", new Vector3(6.6f, 0.06f, 0f), new Vector3(3.1f, 0.8f, 0f), 1.7f);

            // Outer raised bastions and inner cover lanes.
            AddRaisedBastion(geometry.transform, "Bastion_NW", new Vector3(-8.8f, 0f, 8.0f), 3.2f, 1.0f);
            AddRaisedBastion(geometry.transform, "Bastion_NE", new Vector3(8.8f, 0f, 8.0f), 3.2f, 1.0f);
            AddRaisedBastion(geometry.transform, "Bastion_SW", new Vector3(-8.8f, 0f, -8.0f), 3.2f, 1.0f);
            AddRaisedBastion(geometry.transform, "Bastion_SE", new Vector3(8.8f, 0f, -8.0f), 3.2f, 1.0f);
            AddBox(geometry.transform, "Cover_N1", new Vector3(-5.2f, 0.55f, 6.2f), new Vector3(2.6f, 1.1f, 0.7f), _pb);
            AddBox(geometry.transform, "Cover_N2", new Vector3(5.2f, 0.55f, 6.2f), new Vector3(2.6f, 1.1f, 0.7f), _pb);
            AddBox(geometry.transform, "Cover_S1", new Vector3(-5.2f, 0.55f, -6.2f), new Vector3(2.6f, 1.1f, 0.7f), _pb);
            AddBox(geometry.transform, "Cover_S2", new Vector3(5.2f, 0.55f, -6.2f), new Vector3(2.6f, 1.1f, 0.7f), _pb);
            AddBox(geometry.transform, "Cover_W", new Vector3(-8.0f, 1.0f, 0f), new Vector3(0.7f, 2.0f, 3.8f), _pb);
            AddBox(geometry.transform, "Cover_E", new Vector3(8.0f, 1.0f, 0f), new Vector3(0.7f, 2.0f, 3.8f), _pb);

            AddTeamBase(geometry.transform, "BlueBase", -11.8f, 0f, _blue, new Color(0.16f, 0.62f, 1f));
            AddTeamBase(geometry.transform, "RedBase", 11.8f, 0f, _red, new Color(1f, 0.25f, 0.2f));
            AddPointLight(geometry.transform, "BlueFill", new Vector3(-9.5f, 2.6f, 0f), new Color(0.2f, 0.55f, 1f), 1.2f, 10f);
            AddPointLight(geometry.transform, "RedFill", new Vector3(9.5f, 2.6f, 0f), new Color(1f, 0.32f, 0.24f), 1.2f, 10f);

            FinishGameplay(
                scene,
                MapCatalog.MediumScenePath,
                root,
                new Vector3(0f, 0f, -7.0f),
                new Vector3(-12.8f, 1.35f, 4.5f),
                90f,
                new Vector3(15f, 10f, -15f),
                new Vector3(0f, 1.0f, 0f),
                68f,
                100f,
                new[] { new Vector3(-4f, 0f, -4.2f), new Vector3(0f, 0f, -4.8f), new Vector3(4f, 0f, -4.2f) },
                new[] { new Vector3(5.6f, 0f, 5.8f), new Vector3(-5.6f, 0f, 5.8f) });
        }

        // ------------------------------------------------------------ Big

        private static void BuildBigScene()
        {
            const string sceneName = MapCatalog.BigSceneName;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneSkyboxUtility.ApplyToCurrentScene(SceneSkyboxUtility.SkyboxIndexForScene(sceneName));
            var root = new GameObject(sceneName);

            var geometry = new GameObject("Geometry");
            geometry.transform.SetParent(root.transform, false);

            const float radius = 21f;
            AddFloor(geometry.transform, radius);
            AddOctagonWalls(geometry.transform, radius - 0.4f, 4.0f, 0.65f, "OuterWall");
            AddPillars(geometry.transform, radius - 0.65f, 8, 4.9f, 1.35f);

            // Central citadel: two tiers, glowing core and ramps.
            AddDisc(geometry.transform, "CitadelTier1", new Vector3(0f, 0.4f, 0f), 12.4f, 0.8f, _pb, true);
            AddDisc(geometry.transform, "CitadelTier2", new Vector3(0f, 1.2f, 0f), 7.6f, 0.8f, _pb, true);
            AddPrimitive("CitadelCore", geometry.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.7f, 0f), new Vector3(1.15f, 1.0f, 1.15f), Vector3.zero, _amber, false, false, false);
            AddPointLight(geometry.transform, "CitadelLight", new Vector3(0f, 4.4f, 0f), new Color(1f, 0.7f, 0.32f), 3.2f, 22f);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                AddRamp(geometry.transform, "CitadelRamp_" + i, dir * 10.6f + Vector3.up * 0.06f, dir * 6.4f + Vector3.up * 0.8f, 2.0f);
                AddRamp(geometry.transform, "CitadelUpperRamp_" + i, dir * 5.6f + Vector3.up * 0.8f, dir * 4.0f + Vector3.up * 1.6f, 1.6f);
            }

            // Inner ring walls with diagonal passages.
            AddBox(geometry.transform, "InnerWall_N", new Vector3(0f, 1.2f, 10.8f), new Vector3(6.2f, 2.4f, 0.7f), _pb);
            AddBox(geometry.transform, "InnerWall_S", new Vector3(0f, 1.2f, -10.8f), new Vector3(6.2f, 2.4f, 0.7f), _pb);
            AddBox(geometry.transform, "InnerWall_E", new Vector3(10.8f, 1.2f, 0f), new Vector3(0.7f, 2.4f, 6.2f), _pb);
            AddBox(geometry.transform, "InnerWall_W", new Vector3(-10.8f, 1.2f, 0f), new Vector3(0.7f, 2.4f, 6.2f), _pb);

            // Outer bastions and battleground covers.
            AddRaisedBastion(geometry.transform, "Bastion_NW", new Vector3(-14f, 0f, 13f), 4.2f, 1.2f);
            AddRaisedBastion(geometry.transform, "Bastion_NE", new Vector3(14f, 0f, 13f), 4.2f, 1.2f);
            AddRaisedBastion(geometry.transform, "Bastion_SW", new Vector3(-14f, 0f, -13f), 4.2f, 1.2f);
            AddRaisedBastion(geometry.transform, "Bastion_SE", new Vector3(14f, 0f, -13f), 4.2f, 1.2f);
            AddBox(geometry.transform, "Cover_1", new Vector3(-6.6f, 0.65f, 5.2f), new Vector3(2.4f, 1.3f, 2.4f), _pb, 25f);
            AddBox(geometry.transform, "Cover_2", new Vector3(6.6f, 0.65f, 5.2f), new Vector3(2.4f, 1.3f, 2.4f), _pb, -25f);
            AddBox(geometry.transform, "Cover_3", new Vector3(-6.6f, 0.65f, -5.2f), new Vector3(2.4f, 1.3f, 2.4f), _pb, -25f);
            AddBox(geometry.transform, "Cover_4", new Vector3(6.6f, 0.65f, -5.2f), new Vector3(2.4f, 1.3f, 2.4f), _pb, 25f);
            AddBox(geometry.transform, "Cover_5", new Vector3(-3.8f, 0.6f, 15.2f), new Vector3(3.2f, 1.2f, 0.8f), _pb);
            AddBox(geometry.transform, "Cover_6", new Vector3(3.8f, 0.6f, -15.2f), new Vector3(3.2f, 1.2f, 0.8f), _pb);
            AddBox(geometry.transform, "Cover_7", new Vector3(-15.2f, 0.6f, 3.8f), new Vector3(0.8f, 1.2f, 3.2f), _pb);
            AddBox(geometry.transform, "Cover_8", new Vector3(15.2f, 0.6f, -3.8f), new Vector3(0.8f, 1.2f, 3.2f), _pb);

            AddTeamBase(geometry.transform, "BlueBase", -17.0f, 0f, _blue, new Color(0.16f, 0.62f, 1f));
            AddTeamBase(geometry.transform, "RedBase", 17.0f, 0f, _red, new Color(1f, 0.25f, 0.2f));
            AddPointLight(geometry.transform, "BlueFill", new Vector3(-14f, 3.0f, 0f), new Color(0.2f, 0.55f, 1f), 1.5f, 13f);
            AddPointLight(geometry.transform, "RedFill", new Vector3(14f, 3.0f, 0f), new Color(1f, 0.32f, 0.24f), 1.5f, 13f);

            FinishGameplay(
                scene,
                MapCatalog.BigScenePath,
                root,
                new Vector3(0f, 0f, -10.5f),
                new Vector3(-19.0f, 1.35f, 5.5f),
                90f,
                new Vector3(22f, 13f, -22f),
                new Vector3(0f, 1.4f, 0f),
                70f,
                120f,
                new[] { new Vector3(-4f, 0f, -8f), new Vector3(0f, 0f, -8.5f), new Vector3(4f, 0f, -8f) },
                new[] { new Vector3(8f, 0f, 8f), new Vector3(-8f, 0f, 8f) });
        }

        // ------------------------------------------------------------ shared scene gameplay rig

        private static void FinishGameplay(
            Scene scene,
            string scenePath,
            GameObject root,
            Vector3 spawnPosition,
            Vector3 wallGunPosition,
            float wallGunYaw,
            Vector3 deathCameraPosition,
            Vector3 deathCameraTarget,
            float deathFov,
            float deathFar,
            Vector3[] mannequinSpawns,
            Vector3[] pickupPositions)
        {
            Module1SceneBuilder.CreateDirectionalLight(root.transform, new Vector3(48f, 35f, 0f), new Color(1f, 0.95f, 0.82f), 1.35f).name = "Sun";

            var spawn = new GameObject("Spawn");
            spawn.transform.SetParent(root.transform, false);
            spawn.transform.localPosition = spawnPosition;

            GameObject playerObject = Module2PrefabBuilder.InstantiatePrefab(Module3PrefabBuilder.PlayerPrefabPath, root.transform, spawnPosition, Vector3.zero);
            playerObject.name = "Player";
            PlayerController player = playerObject.GetComponent<PlayerController>();
            PlayerInput playerInput = playerObject.GetComponent<PlayerInput>();

            var managerObject = new GameObject("MannequinManager");
            managerObject.transform.SetParent(root.transform, false);
            var manager = managerObject.AddComponent<MannequinManager>();
            manager.Configure(
                AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Blue.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Red.prefab"),
                mannequinSpawns);

            GameObject wallGunObject = Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WallGun.prefab", root.transform, wallGunPosition, new Vector3(0f, wallGunYaw, 0f));
            wallGunObject.name = "WallGun";
            WallGun wallGun = wallGunObject.GetComponent<WallGun>();

            if (pickupPositions != null && pickupPositions.Length >= 2)
            {
                GameObject pickupA = Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WeaponPickup_A.prefab", root.transform, pickupPositions[0], Vector3.zero);
                pickupA.name = "WeaponPickupA";
                GameObject pickupC = Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WeaponPickup_C.prefab", root.transform, pickupPositions[1], Vector3.zero);
                pickupC.name = "WeaponPickupC";
            }

            Camera deathCamera = Module9SceneBuilder.CreateDeathCamera("DeathCamera", root.transform, deathCameraPosition, deathCameraTarget, deathFov, 0.05f, deathFar);
            AudioListener deathListener = deathCamera.GetComponent<AudioListener>();
            Module9SceneBuilder.WireDeathCamera(player, deathCamera, deathListener);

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
                spawn.transform,
                manager,
                wallGun,
                hud,
                hud != null ? hud.TeamSelect : null,
                hud != null ? hud.HealthBar : null,
                hud != null ? hud.MobileControls : null,
                hud != null ? hud.Hotbar : null,
                playerInput,
                deathCamera);

            MenuUiBuilder.EnsureEventSystem(root.transform);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log("[QBLASTER] Prototype map built: " + scenePath);
        }

        // ------------------------------------------------------------ geometry helpers

        private static void AddFloor(Transform parent, float radius)
        {
            AddDisc(parent, "Floor", new Vector3(0f, -0.15f, 0f), radius * 2f, 0.3f, _pb, true, false);
        }

        private static void AddDisc(Transform parent, string name, Vector3 center, float diameter, float height, Material material, bool collider, bool castShadows = true)
        {
            AddPrimitive(name, parent, PrimitiveType.Cylinder, center, new Vector3(diameter, height * 0.5f, diameter), Vector3.zero, material, collider, collider, castShadows);
        }

        private static void AddOctagonWalls(Transform parent, float radius, float height, float thickness, string prefix)
        {
            float side = 2f * radius * Mathf.Tan(Mathf.PI / 8f) + 0.35f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                float rad = angle * Mathf.Deg2Rad;
                Vector3 position = new Vector3(Mathf.Cos(rad) * radius, height * 0.5f, Mathf.Sin(rad) * radius);
                GameObject wall = AddPrimitive(prefix + "_" + i, parent, PrimitiveType.Cube, position, new Vector3(side, height, thickness), new Vector3(0f, angle + 90f, 0f), _pb, true, false, true);
                wall.AddComponent<BulletDecalSurface>();
            }
        }

        private static void AddPillars(Transform parent, float radius, int count, float height, float width)
        {
            float heightScale = height;
            float widthScale = width;
            for (int i = 0; i < count; i++)
            {
                float angle = i * (360f / count) + (180f / count);
                float rad = angle * Mathf.Deg2Rad;
                Vector3 position = new Vector3(Mathf.Cos(rad) * radius, heightScale * 0.5f, Mathf.Sin(rad) * radius);
                AddPrimitive("Pillar_" + i, parent, PrimitiveType.Cube, position, new Vector3(widthScale, heightScale, widthScale), new Vector3(0f, angle, 0f), _pb, true, false, true);
            }
        }

        private static void AddRaisedBastion(Transform parent, string name, Vector3 basePosition, float size, float height)
        {
            AddBox(parent, name, new Vector3(basePosition.x, height * 0.5f, basePosition.z), new Vector3(size, height, size), _pb);
            AddBox(parent, name + "_Cap", new Vector3(basePosition.x, height + 0.08f, basePosition.z), new Vector3(size * 0.55f, 0.16f, size * 0.55f), _pb);
        }

        private static void AddRamp(Transform parent, string name, Vector3 low, Vector3 high, float width)
        {
            Vector3 delta = high - low;
            float length = delta.magnitude + 0.25f;
            Vector3 midpoint = (low + high) * 0.5f;
            GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = name;
            ramp.transform.SetParent(parent, false);
            ramp.transform.localPosition = midpoint;
            ramp.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            ramp.transform.localScale = new Vector3(width, 0.18f, length);
            ramp.layer = GameLayers.World;
            MeshRenderer renderer = ramp.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = _pb;
            }

            ramp.isStatic = true;
        }

        private static GameObject AddBox(Transform parent, string name, Vector3 position, Vector3 size, Material material, float yaw = 0f)
        {
            return AddPrimitive(name, parent, PrimitiveType.Cube, position, size, new Vector3(0f, yaw, 0f), material, true, false, true);
        }

        private static void AddTeamBase(Transform parent, string name, float x, float z, Material accent, Color lightColor)
        {
            AddDisc(parent, name + "_Rim", new Vector3(x, 0.025f, z), 3.2f, 0.05f, _pb, false, false);
            AddDisc(parent, name + "_Pad", new Vector3(x, 0.055f, z), 2.4f, 0.05f, accent, false, false);
            AddBox(parent, name + "_PostA", new Vector3(x, 1.1f, z - 1.55f), new Vector3(0.35f, 2.2f, 0.35f), _pb);
            AddBox(parent, name + "_PostB", new Vector3(x, 1.1f, z + 1.55f), new Vector3(0.35f, 2.2f, 0.35f), _pb);
            float laneLength = Mathf.Max(2f, Mathf.Abs(x) - 2.2f);
            float laneX = x > 0f ? x - 1.5f - laneLength * 0.5f : x + 1.5f + laneLength * 0.5f;
            AddPrimitive(name + "_Lane", parent, PrimitiveType.Cube, new Vector3(laneX, 0.015f, z), new Vector3(laneLength, 0.03f, 0.18f), Vector3.zero, accent, false, false, false);
            AddPointLight(parent, name + "_Light", new Vector3(x, 2.4f, z), lightColor, 1.6f, 9f);
        }

        private static GameObject AddPrimitive(
            string name,
            Transform parent,
            PrimitiveType type,
            Vector3 position,
            Vector3 scale,
            Vector3 euler,
            Material material,
            bool collider,
            bool useMeshCollider,
            bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.layer = collider ? GameLayers.World : 0;

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            if (!collider)
            {
                Collider old = go.GetComponent<Collider>();
                if (old != null)
                {
                    Object.DestroyImmediate(old);
                }
            }
            else if (useMeshCollider)
            {
                Collider old = go.GetComponent<Collider>();
                if (old != null)
                {
                    Object.DestroyImmediate(old);
                }

                MeshFilter filter = go.GetComponent<MeshFilter>();
                MeshCollider meshCollider = go.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = filter != null ? filter.sharedMesh : null;
            }

            go.isStatic = true;
            return go;
        }

        private static void AddPointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            Module2PrefabBuilder.AddPointLight(name, parent, position, color, intensity, range);
        }
    }
}
