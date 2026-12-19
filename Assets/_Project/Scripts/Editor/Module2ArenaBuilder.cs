using System.Collections.Generic;
using System.Linq;
using QBLASTER.Core;
using QBLASTER.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds the active arena (Godot scenes/levels/arena_bits.tscn) as a reusable prefab
    /// and a development showcase scene with a 1 m scale grid.
    /// Coordinates follow the project-wide conversion Unity = (g.x, g.y, -g.z); walls face inward.
    /// </summary>
    public static class Module2ArenaBuilder
    {
        public const string ArenaPrefabPath = "Assets/_Project/Prefabs/Environment/Env_Arena.prefab";
        public const string ShowcaseScenePath = "Assets/_Project/Scenes/Dev/Module2Showcase.unity";

        [MenuItem("QBLASTER/Setup/4c. Build Arena Prefab + Showcase Scene")]
        public static void BuildArenaAndShowcase()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes/Dev");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildArenaPrefab();
            BuildShowcaseScene();
            AssetDatabase.SaveAssets();
        }

        public static void BuildArenaPrefab()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const string env = Module2PrefabBuilder.EnvPrefabRoot;
            Material bits = Module2PrefabBuilder.Mat("Environment/Mat_PrototypeBits");

            var root = Module2PrefabBuilder.NewObject("ArenaBits", null, Vector3.zero);

            // ---- Floor: 25 tiles 4x4 m, x/z in [-8..8], top surface at y = 0; one collision box 20 x 0.5 x 20 at y = -0.25.
            var floor = Module2PrefabBuilder.NewObject("Floor", root.transform, Vector3.zero, GameLayers.World);
            var floorVisual = Module2PrefabBuilder.NewObject("Visual", floor.transform, Vector3.zero);
            for (int ix = 0; ix < 5; ix++)
            {
                for (int iz = 0; iz < 5; iz++)
                {
                    // Godot tile: (x, y, z) = (-8 + 4*ix, -0.5, -8 + 4*iz) -> Unity z is negated.
                    float x = -8f + 4f * ix;
                    float z = 8f - 4f * iz;
                    var tile = Module2PrefabBuilder.AddModel(
                        Module2PrefabBuilder.BitsModelRoot + "/Floor.fbx",
                        floorVisual.transform,
                        $"Floor_{ix}_{iz}",
                        new[] { bits },
                        new Vector3(x, -0.5f, z),
                        Vector3.zero,
                        Vector3.one);
                    foreach (Renderer renderer in tile.GetComponentsInChildren<Renderer>())
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off; // Godot floor casts no shadows
                    }

                    Module2PrefabBuilder.SetStaticRecursive(tile);
                }
            }

            var floorCollision = Module2PrefabBuilder.NewObject("Collision", floor.transform, Vector3.zero, GameLayers.World);
            var floorBox = floorCollision.AddComponent<BoxCollider>();
            floorBox.center = new Vector3(0f, -0.25f, 0f);
            floorBox.size = new Vector3(20f, 0.5f, 20f);

            // ---- Walls: 4 sides x 5 segments of 4 m. Prefab front face is +Z, so walls are rotated to face inward.
            // North (Godot z = -10) -> Unity z = +10, faces -Z (yaw 180): Wall, D, D, D, Wall
            BuildWallRow(root.transform, "WallsNorth", new Vector3(0f, 0f, 10f), 180f, true, new[] { false, true, true, true, false });
            // South (Godot z = +10) -> Unity z = -10, faces +Z (yaw 0): D, Wall, Wall, Wall, D
            BuildWallRow(root.transform, "WallsSouth", new Vector3(0f, 0f, -10f), 0f, true, new[] { true, false, false, false, true });
            // East (Godot x = +10) faces -X (yaw -90): Wall, Wall, D, Wall, Wall along Z
            BuildWallRow(root.transform, "WallsEast", new Vector3(10f, 0f, 0f), -90f, false, new[] { false, false, true, false, false });
            // West (Godot x = -10) faces +X (yaw +90)
            BuildWallRow(root.transform, "WallsWest", new Vector3(-10f, 0f, 0f), 90f, false, new[] { false, false, true, false, false });

            // ---- Pillars Pillar_B at (+-7, 0, +-7), collision 1 x 4.1 x 1.
            Instantiate(env + "/Env_PillarB.prefab", root.transform, "PillarNW", new Vector3(-7f, 0f, 7f), 0f);
            Instantiate(env + "/Env_PillarB.prefab", root.transform, "PillarNE", new Vector3(7f, 0f, 7f), 0f);
            Instantiate(env + "/Env_PillarB.prefab", root.transform, "PillarSW", new Vector3(-7f, 0f, -7f), 0f);
            Instantiate(env + "/Env_PillarB.prefab", root.transform, "PillarSE", new Vector3(7f, 0f, -7f), 0f);

            // ---- Cubes Primitive_Cube_Small: Godot (+-6,0,-4.5) and (+-6,0,5) -> Unity z = +4.5 and -5.
            Instantiate(env + "/Env_Cube2.prefab", root.transform, "CubeNW", new Vector3(-6f, 0f, 4.5f), 0f);
            Instantiate(env + "/Env_Cube2.prefab", root.transform, "CubeNE", new Vector3(6f, 0f, 4.5f), 0f);
            Instantiate(env + "/Env_Cube2.prefab", root.transform, "CubeSW", new Vector3(-6f, 0f, -5f), 0f);
            Instantiate(env + "/Env_Cube2.prefab", root.transform, "CubeSE", new Vector3(6f, 0f, -5f), 0f);

            // ---- Pallets: Godot (-3.5,0,-7), (3.5,0,-7), (-8.2,0,2.5), (8.2,0,2.5) -> Unity z = +7, +7, -2.5, -2.5.
            Instantiate(env + "/Env_Pallet.prefab", root.transform, "PalletNW", new Vector3(-3.5f, 0f, 7f), 0f);
            Instantiate(env + "/Env_Pallet.prefab", root.transform, "PalletNE", new Vector3(3.5f, 0f, 7f), 0f);
            Instantiate(env + "/Env_Pallet.prefab", root.transform, "PalletSW", new Vector3(-8.2f, 0f, -2.5f), 0f);
            Instantiate(env + "/Env_Pallet.prefab", root.transform, "PalletSE", new Vector3(8.2f, 0f, -2.5f), 0f);

            // ---- Pickups: Godot A (3.6,0,4), C (-3.6,0,4) -> Unity z = -4.
            Instantiate(Module2PrefabBuilder.PropPrefabRoot + "/WeaponPickup_A.prefab", root.transform, "WeaponPickupA", new Vector3(3.6f, 0f, -4f), 0f);
            Instantiate(Module2PrefabBuilder.PropPrefabRoot + "/WeaponPickup_C.prefab", root.transform, "WeaponPickupC", new Vector3(-3.6f, 0f, -4f), 0f);

            // ---- Camera ceiling blocker: layer CameraBlocker, no mesh, 60 x 0.2 x 60 at y = 3.9.
            var ceiling = Module2PrefabBuilder.NewObject("CameraCeiling", root.transform, Vector3.zero, GameLayers.CameraBlocker);
            var ceilingBox = ceiling.AddComponent<BoxCollider>();
            ceilingBox.center = new Vector3(0f, 3.9f, 0f);
            ceilingBox.size = new Vector3(60f, 0.2f, 60f);

            // ---- Spawn marker: Godot (0,0,6) -> Unity (0,0,-6).
            Module2PrefabBuilder.NewObject("Spawn", root.transform, new Vector3(0f, 0f, -6f));

            // ---- Lights (Godot arena_bits.tscn).
            // Sun: Godot direction converted -> Unity euler (48, 35, 0), warm color, energy 1.35, shadows on.
            var sun = Module2PrefabBuilder.NewObject("Sun", root.transform, Vector3.zero);
            sun.transform.localEulerAngles = new Vector3(48f, 35f, 0f);
            var sunLight = sun.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1f, 0.95f, 0.82f);
            sunLight.intensity = 1.35f;
            sunLight.shadows = LightShadows.Soft;

            // CyanLight: Godot (-6, 3.3, -6) -> Unity (-6, 3.3, 6).
            Module2PrefabBuilder.AddPointLight("CyanLight", root.transform, new Vector3(-6f, 3.3f, 6f), new Color(0.3f, 0.75f, 1f), 1.1f, 8f);
            // WarmLight: Godot (6, 3.3, 5.5) -> Unity (6, 3.3, -5.5).
            Module2PrefabBuilder.AddPointLight("WarmLight", root.transform, new Vector3(6f, 3.3f, -5.5f), new Color(1f, 0.55f, 0.25f), 1.0f, 8f);

            Module2PrefabBuilder.SavePrefab(root, ArenaPrefabPath);
            Debug.Log("[QBLASTER] Env_Arena prefab built: " + ArenaPrefabPath);
        }

        private static void BuildWallRow(Transform parent, string name, Vector3 rowCenter, float yaw, bool alongX, bool[] decorated)
        {
            var row = Module2PrefabBuilder.NewObject(name, parent, rowCenter, GameLayers.World);
            for (int i = 0; i < 5; i++)
            {
                float offset = -8f + 4f * i;
                Vector3 local = alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
                string prefab = decorated[i] ? EnvWallDecorated : EnvWall;
                var wall = Instantiate(prefab, row.transform, "Wall_" + i, local, yaw);
                if (wall != null)
                {
                    wall.transform.localPosition = local;
                }
            }
        }

        private const string EnvWall = Module2PrefabBuilder.EnvPrefabRoot + "/Env_Wall_4x4.prefab";
        private const string EnvWallDecorated = Module2PrefabBuilder.EnvPrefabRoot + "/Env_WallDecorated_4x4.prefab";

        private static GameObject Instantiate(string prefabPath, Transform parent, string name, Vector3 localPos, float yaw)
        {
            var inst = Module2PrefabBuilder.InstantiatePrefab(prefabPath, parent, localPos, new Vector3(0f, yaw, 0f));
            if (inst != null)
            {
                inst.name = name;
            }

            return inst;
        }

        // ------------------------------------------------------------ showcase scene

        public static void BuildShowcaseScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color ambient = new Color(0.55f, 0.66f, 0.82f) * 0.9f;
            ambient.a = 1f;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = false;

            // Complete arena from the reusable prefab.
            var arena = Module2PrefabBuilder.InstantiatePrefab(ArenaPrefabPath, null, Vector3.zero, Vector3.zero);
            arena.name = "Env_Arena";

            // 1 m scale grid over the arena floor (dev only, generated mesh of thin quads).
            Mesh grid = MeshFactory.CreateOrUpdateGrid("Grid_1m", 20f, 1f, 0.02f);
            Material gridMat = MaterialFactory.CreateOrUpdateUnlit(Module2PrefabBuilder.MaterialRoot + "/Dev/Mat_ScaleGrid_1m.mat", new Color(0.1f, 0.8f, 0.95f, 1f), new Color(0.1f, 0.8f, 0.95f, 1f), 1.0f);
            var gridGo = Module2PrefabBuilder.AddMesh("ScaleGrid_1m", null, grid, new Vector3(0f, 0.012f, 0f), Vector3.zero, Vector3.one, gridMat, false);

            // Showcase actors.
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Blue.prefab", null, new Vector3(-1.8f, 0f, 2.2f), new Vector3(0f, 180f, 0f)).name = "Mannequin_Blue";
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Red.prefab", null, new Vector3(1.8f, 0f, 2.2f), new Vector3(0f, 180f, 0f)).name = "Mannequin_Red";
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Neutral.prefab", null, new Vector3(0f, 0f, 2.8f), new Vector3(0f, 180f, 0f)).name = "Mannequin_Neutral";
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/ArsenalTarget.prefab", null, new Vector3(0f, 2.4f, 9.5f), new Vector3(0f, 180f, 0f)).name = "ArsenalTarget_Showcase";
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.PropPrefabRoot + "/WallGun.prefab", null, new Vector3(-9.45f, 1.35f, -1.5f), new Vector3(0f, 90f, 0f)).name = "WallGun";

            var root = new GameObject("Showcase");
            gridGo.transform.SetParent(root.transform, true);

            Vector3 cameraPosition = new Vector3(0f, 2.35f, -8.9f);
            Vector3 cameraTarget = new Vector3(0f, 1.0f, 2.2f);
            GameObject cameraObject = Module1SceneBuilder.CreateCamera("MainCamera", cameraPosition, Quaternion.LookRotation(cameraTarget - cameraPosition), 68f, 0.05f, 80f, new Color(0.025f, 0.035f, 0.055f, 1f), true, true);
            cameraObject.transform.SetParent(root.transform, true);

            EditorSceneManager.SaveScene(scene, ShowcaseScenePath);

            // Add to Build Settings (dev scenes stay enabled until the final build scene list is finalized in Modules 9-10).
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Any(s => s.path == ShowcaseScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ShowcaseScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Debug.Log("[QBLASTER] Module 2 showcase scene built: " + ShowcaseScenePath);
        }
    }
}
