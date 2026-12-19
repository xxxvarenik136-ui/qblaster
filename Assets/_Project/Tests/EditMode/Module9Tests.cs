using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.EditorTools;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode checks for Module 9: final build scene list + Boot target, Main scene (arena, player,
    /// mannequins, wall gun, DeathCamera, HUD/flow wiring, listeners), Arsenal scene (32x20 geometry,
    /// lighting, 8 displays with B/A/C pedestals + D-H empty, wall gun, DeathCamera, HUD without
    /// TeamSelect + ArsenalHud) and the CameraCeiling/CameraBlocker decision.
    /// </summary>
    public sealed class Module9Tests
    {
        private const string LegacyMainScenePath = "Assets/_Project/Scenes/Main.unity";
        private const string ArsenalScenePath = "Assets/_Project/Scenes/Arsenal.unity";
        private const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string ArsenalHudPrefabPath = "Assets/_Project/Prefabs/UI/ArsenalHud.prefab";
        private const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";

        private static void AssertColor(Color expected, Color actual, float tolerance = 1e-3f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "b");
            Assert.AreEqual(expected.a, actual.a, tolerance, "a");
        }

        private static Scene OpenSceneAdditive(string path, out bool openedHere)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                openedHere = true;
            }
            else
            {
                openedHere = false;
            }

            return scene;
        }

        private static void CloseIfOpened(Scene scene, bool openedHere)
        {
            if (openedHere && scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Transform FindRoot(Scene scene, string name)
        {
            return scene.GetRootGameObjects().Select(r => r.transform).FirstOrDefault(t => t.name == name);
        }

        private static T FindDeep<T>(Transform root, string name) where T : Component
        {
            Transform t = MenuUiRuntime.FindDeep(root, name);
            Assert.IsNotNull(t, "Missing " + name);
            T component = t.GetComponent<T>();
            Assert.IsNotNull(component, name + " needs " + typeof(T).Name);
            return component;
        }

        private static void AssertRef(Object expected, SerializedObject serialized, string propertyName)
        {
            SerializedProperty prop = serialized.FindProperty(propertyName);
            Assert.IsNotNull(prop, "Missing serialized property " + propertyName);
            Assert.AreSame(expected, prop.objectReferenceValue, propertyName);
        }

        // ------------------------------------------------------------ build scenes / boot

        [Test]
        public void FinalScenes_BootTargetAndLegacyDecision()
        {
            Assert.IsFalse(System.IO.File.Exists(LegacyMainScenePath), "legacy Main map must be removed");
            Assert.IsTrue(System.IO.File.Exists(MapCatalog.SmallScenePath));
            Assert.IsTrue(System.IO.File.Exists(MapCatalog.MediumScenePath));
            Assert.IsTrue(System.IO.File.Exists(MapCatalog.BigScenePath));
            Assert.IsTrue(System.IO.File.Exists(ArsenalScenePath));
            Assert.IsTrue(System.IO.File.Exists(MainMenuScenePath));

            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(6, scenes.Length, "Final build list contains Boot, MainMenu, 3 maps and Arsenal");
            CollectionAssert.AreEqual(
                new[] { BootScenePath, MainMenuScenePath, MapCatalog.SmallScenePath, MapCatalog.MediumScenePath, MapCatalog.BigScenePath, ArsenalScenePath },
                scenes.Select(s => s.path).ToArray());
            Assert.IsTrue(scenes.All(s => s.enabled), "all six final scenes are enabled");

            // Legacy dev scenes remain on disk for dev checks/tests but are excluded from the player build.
            foreach (string devScene in new[]
                     {
                         "Assets/_Project/Scenes/Dev/FoundationProbe.unity",
                         "Assets/_Project/Scenes/Dev/AxisProbe.unity",
                         "Assets/_Project/Scenes/Dev/Module2Showcase.unity",
                         "Assets/_Project/Scenes/Dev/Module3Debug.unity",
                         "Assets/_Project/Scenes/Dev/Module45Debug.unity",
                         "Assets/_Project/Scenes/Dev/Module7Debug.unity",
                     })
            {
                Assert.IsTrue(System.IO.File.Exists(devScene), devScene + " asset kept");
                Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == devScene && s.enabled), devScene + " excluded from build");
            }

            // Boot target switched from FoundationProbe to MainMenu.
            bool opened = false;
            Scene bootScene = OpenSceneAdditive(BootScenePath, out opened);
            try
            {
                Bootstrapper bootstrapper = bootScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Bootstrapper>(true)).FirstOrDefault();
                Assert.IsNotNull(bootstrapper);
                Assert.AreEqual("MainMenu", bootstrapper.TargetScene);
            }
            finally
            {
                CloseIfOpened(bootScene, opened);
            }

            // CameraCeiling remains on CameraBlocker, but camera collision uses World geometry only.
            Assert.AreEqual(1 << GameLayers.World, GameLayers.CameraBlockMask);
        }

        // ------------------------------------------------------------ prototype maps

        [Test]
        public void PrototypeMaps_HaveProBuilderGeometryNoRoofsAndGameplayRig()
        {
            var maps = new[]
            {
                (info: MapCatalog.Small, path: MapCatalog.SmallScenePath, spawn: new Vector3(0f, 0f, -3.5f)),
                (info: MapCatalog.Medium, path: MapCatalog.MediumScenePath, spawn: new Vector3(0f, 0f, -7f)),
                (info: MapCatalog.Big, path: MapCatalog.BigScenePath, spawn: new Vector3(0f, 0f, -10.5f)),
            };

            foreach (var entry in maps)
            {
                bool opened = false;
                Scene scene = OpenSceneAdditive(entry.path, out opened);
                try
                {
                    Transform root = FindRoot(scene, entry.info.SceneName);
                    Assert.IsNotNull(root, entry.info.SceneName + " root missing");

                    Transform geometry = root.Find("Geometry");
                    Assert.IsNotNull(geometry, entry.info.SceneName + " Geometry missing");
                    Assert.IsNull(root.Find("Ceiling"), entry.info.SceneName + " must not have a roof");
                    Assert.IsNull(root.Find("CameraCeiling"), entry.info.SceneName + " must not have a ceiling");
                    foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    {
                        string lower = child.name.ToLowerInvariant();
                        Assert.IsFalse(lower.Contains("ceiling") || lower.Contains("roof"), entry.info.SceneName + " contains roof object " + child.name);
                    }

                    Transform floor = geometry.Find("Floor");
                    Assert.IsNotNull(floor, entry.info.SceneName + " floor missing");
                    Assert.AreEqual("ProBuilderDefault", floor.GetComponent<Renderer>().sharedMaterial.name, "floor must use ProBuilder material");
                    Assert.IsNotNull(floor.GetComponent<Collider>());
                    Assert.AreEqual(GameLayers.World, floor.gameObject.layer);

                    for (int i = 0; i < 8; i++)
                    {
                        Transform wall = geometry.Find("OuterWall_" + i);
                        Assert.IsNotNull(wall, entry.info.SceneName + " missing wall " + i);
                        Assert.AreEqual("ProBuilderDefault", wall.GetComponent<Renderer>().sharedMaterial.name, "wall must use ProBuilder material");
                        Assert.IsNotNull(wall.GetComponent<Collider>());
                        Assert.AreEqual(GameLayers.World, wall.gameObject.layer);
                    }

                    Assert.IsNotNull(geometry.Find("BlueBase_Pad"), "blue spawn pad missing");
                    Assert.IsNotNull(geometry.Find("RedBase_Pad"), "red spawn pad missing");
                    Assert.Greater(geometry.childCount, entry.info.SceneName == MapCatalog.SmallSceneName ? 20 : 30, "prototype geometry count");

                    Transform spawn = root.Find("Spawn");
                    Assert.IsNotNull(spawn);
                    Assert.AreEqual(entry.spawn.x, spawn.position.x, 1e-3f);
                    Assert.AreEqual(entry.spawn.y, spawn.position.y, 1e-3f);
                    Assert.AreEqual(entry.spawn.z, spawn.position.z, 1e-3f);

                    Transform playerTransform = root.Find("Player");
                    Assert.IsNotNull(playerTransform);
                    Assert.AreEqual(entry.spawn.x, playerTransform.position.x, 1e-3f);
                    Assert.AreEqual(entry.spawn.z, playerTransform.position.z, 1e-3f);
                    PlayerController player = playerTransform.GetComponent<PlayerController>();
                    Assert.IsNotNull(player);
                    Assert.IsNotNull(player.CameraRig);

                    Transform managerTransform = root.Find("MannequinManager");
                    Assert.IsNotNull(managerTransform);
                    Assert.IsNotNull(managerTransform.GetComponent<MannequinManager>());
                    Transform wallGunTransform = root.Find("WallGun");
                    Assert.IsNotNull(wallGunTransform);
                    WallGun wallGun = wallGunTransform.GetComponent<WallGun>();
                    Assert.IsNotNull(wallGun);
                    Transform deathCameraTransform = root.Find("DeathCamera");
                    Assert.IsNotNull(deathCameraTransform);
                    Camera deathCamera = deathCameraTransform.GetComponent<Camera>();
                    Assert.IsNotNull(deathCamera);
                    Assert.IsFalse(deathCamera.enabled);
                    Transform hudTransform = root.Find("HudRoot");
                    Assert.IsNotNull(hudTransform);
                    HudController hud = hudTransform.GetComponent<HudController>();
                    Assert.IsNotNull(hud);
                    Assert.IsTrue(hud.TeamSelect.gameObject.activeSelf, "TeamSelect starts visible");
                    Assert.IsNotNull(root.Find("WeaponPickupA"));
                    Assert.IsNotNull(root.Find("WeaponPickupC"));

                    Transform flowTransform = root.Find("MainSceneFlow");
                    Assert.IsNotNull(flowTransform);
                    MainSceneFlow flow = flowTransform.GetComponent<MainSceneFlow>();
                    Assert.IsNotNull(flow);
                    var flowSerialized = new SerializedObject(flow);
                    AssertRef(player, flowSerialized, "player");
                    AssertRef(spawn, flowSerialized, "spawnPoint");
                    AssertRef(managerTransform.GetComponent<MannequinManager>(), flowSerialized, "mannequins");
                    AssertRef(wallGun, flowSerialized, "wallGun");
                    AssertRef(hud, flowSerialized, "hud");
                    AssertRef(hud.TeamSelect, flowSerialized, "teamSelect");
                    AssertRef(hud.MobileControls, flowSerialized, "mobileControls");
                    AssertRef(hud.Hotbar, flowSerialized, "hotbar");
                    AssertRef(player.InputSource, flowSerialized, "playerInput");
                    AssertRef(deathCamera, flowSerialized, "deathCamera");

                    EventSystem[] systems = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).ToArray();
                    Assert.AreEqual(1, systems.Length, entry.info.SceneName + " needs one EventSystem");
                    AudioListener[] listeners = root.GetComponentsInChildren<AudioListener>(true);
                    Assert.AreEqual(1, listeners.Count(l => l.enabled), entry.info.SceneName + " needs one active AudioListener");
                }
                finally
                {
                    CloseIfOpened(scene, opened);
                }
            }
        }

        [Test]
        public void AllScenes_HaveDaySkyboxAndSkyboxCameras()
        {
            string[] scenePaths = System.IO.Directory.GetFiles("Assets/_Project/Scenes", "*.unity", System.IO.SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .ToArray();
            Assert.GreaterOrEqual(scenePaths.Length, 12, "Boot, MainMenu, Arsenal, 3 maps and 6 dev scenes");

            foreach (string path in scenePaths)
            {
                string yaml = System.IO.File.ReadAllText(path);
                System.Text.RegularExpressions.Match skybox = System.Text.RegularExpressions.Regex.Match(
                    yaml,
                    @"m_SkyboxMaterial: \{fileID: (\d+), guid: ([0-9a-f]+)");
                Assert.IsTrue(skybox.Success && skybox.Groups[1].Value != "0", path + " must have a skybox material");
                string materialPath = AssetDatabase.GUIDToAssetPath(skybox.Groups[2].Value);
                StringAssert.StartsWith("Assets/Fantasy Skybox FREE/Cubemaps/Classic/FS000_Day_", materialPath, path + " must use a daytime Fantasy Skybox material");

                System.Text.RegularExpressions.MatchCollection clearFlags = System.Text.RegularExpressions.Regex.Matches(yaml, @"m_ClearFlags: (\d+)");
                Assert.Greater(clearFlags.Count, 0, path + " should contain at least one camera");
                foreach (System.Text.RegularExpressions.Match match in clearFlags)
                {
                    Assert.AreEqual("1", match.Groups[1].Value, path + " camera must use CameraClearFlags.Skybox");
                }
            }

            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/Player.prefab");
            Camera gameplayCamera = playerPrefab.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(gameplayCamera);
            Assert.AreEqual(CameraClearFlags.Skybox, gameplayCamera.clearFlags, "Player gameplay camera must render the skybox");
        }

        // ------------------------------------------------------------ Arsenal

        [Test]
        public void ArsenalScene_HasArenaGeometryDisplaysWallGunHudAndFlow()
        {
            bool opened = false;
            Scene scene = OpenSceneAdditive(ArsenalScenePath, out opened);
            try
            {
                Transform root = FindRoot(scene, "Arsenal");
                Assert.IsNotNull(root);

                // Floor collision + 8x5 tiles.
                Transform floor = root.Find("Floor");
                Assert.IsNotNull(floor);
                Assert.AreEqual(GameLayers.World, floor.gameObject.layer);
                BoxCollider floorBox = floor.GetComponent<BoxCollider>();
                Assert.IsNotNull(floorBox);
                Assert.AreEqual(new Vector3(0f, -0.25f, 0f), floorBox.center);
                Assert.AreEqual(new Vector3(32f, 0.5f, 20f), floorBox.size);
                Transform floorVisual = floor.Find("Visual");
                Assert.IsNotNull(floorVisual);
                Assert.AreEqual(40, floorVisual.childCount, "8x5 floor tiles");
                Assert.IsTrue(floorVisual.Cast<Transform>().All(t => t.name.StartsWith("Floor_")));
                foreach (Renderer renderer in floorVisual.GetComponentsInChildren<Renderer>())
                {
                    Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode, "floor casts no shadows");
                }

                // Walls: 8 north + 8 south + 5 east + 5 west.
                (string row, int count, float yaw, bool alongX)[] rows =
                {
                    ("WallsNorth", 8, 180f, true),
                    ("WallsSouth", 8, 0f, true),
                    ("WallsEast", 5, -90f, false),
                    ("WallsWest", 5, 90f, false),
                };
                int wallCount = 0;
                foreach ((string rowName, int count, float yaw, bool alongX) in rows)
                {
                    Transform row = root.Find(rowName);
                    Assert.IsNotNull(row, rowName);
                    Assert.AreEqual(count, row.childCount, rowName + " segments");
                    for (int i = 0; i < row.childCount; i++)
                    {
                        Transform wall = row.GetChild(i);
                        Assert.AreEqual("Wall_" + i, wall.name);
                        wallCount++;
                        Assert.IsNotNull(wall.GetComponentInChildren<BulletDecalSurface>(true), wall.name + " accepts decals");
                        BoxCollider box = wall.GetComponentInChildren<BoxCollider>(true);
                        Assert.IsNotNull(box, wall.name + " collision");
                        Assert.AreEqual(GameLayers.World, box.gameObject.layer);
                        Assert.AreEqual(2f, box.center.y, 1e-3f);
                        Assert.AreEqual(4f, box.size.x, 1e-3f);
                        Assert.AreEqual(4f, box.size.y, 1e-3f);
                        Assert.AreEqual(0.53f, box.size.z, 1e-3f);
                        Assert.Less(Quaternion.Angle(wall.rotation, Quaternion.Euler(0f, yaw, 0f)), 0.5f, wall.name + " faces inward");
                    }
                }

                Assert.AreEqual(26, wallCount);

                // No roof/ceiling geometry in Arsenal.
                Assert.IsNull(root.Find("Ceiling"), "Arsenal roof must be removed");
                Assert.IsNull(root.Find("CameraCeiling"), "Arsenal camera ceiling must be removed");
                for (int i = 0; i < 6; i++)
                {
                    Assert.IsNull(root.Find($"CeilingPanel_{i / 2}_{i % 2}"), "Arsenal ceiling panels must be removed");
                }

                // Lights.
                Light sun = root.Find("Sun").GetComponent<Light>();
                Assert.AreEqual(LightType.Directional, sun.type);
                AssertColor(new Color(1f, 0.95f, 0.82f), sun.color);
                Assert.AreEqual(1.3f, sun.intensity, 1e-4f);
                Assert.AreEqual(LightShadows.Soft, sun.shadows);
                Light cyan = root.Find("CyanLight").GetComponent<Light>();
                Assert.AreEqual(new Vector3(-11f, 4.2f, -5f), cyan.transform.position);
                AssertColor(new Color(0.3f, 0.75f, 1f), cyan.color);
                Assert.AreEqual(1.25f, cyan.intensity, 1e-4f);
                Assert.AreEqual(18f, cyan.range, 1e-4f);
                Light warm = root.Find("WarmLight").GetComponent<Light>();
                Assert.AreEqual(new Vector3(11f, 4.2f, -5f), warm.transform.position);
                Assert.AreEqual(1f, warm.intensity, 1e-4f);
                Assert.AreEqual(18f, warm.range, 1e-4f);
                Light west = root.Find("TargetLightWest").GetComponent<Light>();
                Assert.AreEqual(new Vector3(-8f, 3.6f, 6f), west.transform.position);
                Assert.AreEqual(1.35f, west.intensity, 1e-4f);
                Assert.AreEqual(14f, west.range, 1e-4f);
                Light east = root.Find("TargetLightEast").GetComponent<Light>();
                Assert.AreEqual(new Vector3(8f, 3.6f, 6f), east.transform.position);
                Assert.AreEqual(1.35f, east.intensity, 1e-4f);
                Assert.AreEqual(14f, east.range, 1e-4f);
                Light fill = root.Find("CenterFill").GetComponent<Light>();
                Assert.AreEqual(new Vector3(0f, 3.4f, -2.5f), fill.transform.position);
                AssertColor(new Color(1f, 0.94f, 0.84f), fill.color);
                Assert.AreEqual(1.15f, fill.intensity, 1e-4f);
                Assert.AreEqual(20f, fill.range, 1e-4f);

                // Props.
                Assert.AreEqual(new Vector3(-15f, 0f, -8.5f), root.Find("PillarSW").position);
                Assert.AreEqual(new Vector3(15f, 0f, -8.5f), root.Find("PillarSE").position);
                Assert.AreEqual(new Vector3(-14f, 0f, -4f), root.Find("CubeSW").position);
                Assert.AreEqual(new Vector3(14f, 0f, -4f), root.Find("CubeSE").position);
                Assert.AreEqual(new Vector3(-9f, 0f, -8.3f), root.Find("PalletSW").position);
                Assert.AreEqual(new Vector3(9f, 0f, -8.3f), root.Find("PalletSE").position);
                Assert.AreEqual(new Vector3(0f, 0f, -4.5f), root.Find("Spawn").position);

                // Displays: 8 X slots, targets 1..8, pedestals B/A/C + five empties.
                Transform displays = root.Find("Displays");
                Assert.IsNotNull(displays);
                Assert.AreEqual(8, displays.childCount);
                float[] xs = { -14f, -10f, -6f, -2f, 2f, 6f, 10f, 14f };
                string[] weaponIds = { "b", "a", "c" };
                for (int i = 0; i < 8; i++)
                {
                    Transform display = displays.GetChild(i);
                    Assert.AreEqual($"Display{i + 1:00}", display.name);
                    Assert.AreEqual(xs[i], display.position.x, 1e-4f);

                    Transform targetTransform = display.Find("Target");
                    Assert.IsNotNull(targetTransform, display.name + " target");
                    Assert.AreEqual(new Vector3(xs[i], 2.4f, 9.72f), targetTransform.position);
                    ArsenalTarget target = targetTransform.GetComponent<ArsenalTarget>();
                    Assert.IsNotNull(target);
                    Assert.AreEqual(i + 1, target.SlotNumber);

                    Transform pedestal = display.Find("Pedestal");
                    Assert.IsNotNull(pedestal, display.name + " pedestal");
                    Assert.AreEqual(new Vector3(xs[i], 0f, 7f), pedestal.position);
                    Assert.AreEqual(1.3f, pedestal.localScale.x, 1e-4f);
                    Transform slotTransform = pedestal.Find("SlotNumber");
                    Assert.IsNotNull(slotTransform, display.name + " slot number label");
                    TextMeshPro slotLabel = slotTransform.GetComponent<TextMeshPro>();
                    Assert.IsNotNull(slotLabel);
                    Assert.AreEqual((i + 1).ToString("00"), slotLabel.text, display.name + " slot number");
                    ArsenalPickup pickup = pedestal.GetComponent<ArsenalPickup>();
                    if (i < 3)
                    {
                        Assert.IsNotNull(pickup, display.name + " needs a pickup");
                        Assert.AreEqual(weaponIds[i], pickup.WeaponId);
                        Assert.AreEqual(30, pickup.Ammo);
                        Assert.AreEqual(8f, pickup.RespawnTime, 1e-4f);
                    }
                    else
                    {
                        Assert.IsNull(pickup, display.name + " is an empty pedestal (D-H)");
                    }
                }

                Assert.AreEqual(8, root.GetComponentsInChildren<ArsenalTarget>(true).Length);
                Assert.AreEqual(3, root.GetComponentsInChildren<ArsenalPickup>(true).Length);

                // Player + death camera + wall gun.
                Transform playerTransform = root.Find("Player");
                Assert.IsNotNull(playerTransform);
                Assert.AreEqual(new Vector3(0f, 0f, -4.5f), playerTransform.position);
                PlayerController player = playerTransform.GetComponent<PlayerController>();
                Assert.IsNotNull(player);
                Assert.AreEqual("blue", player.GetTeam());
                Transform deathCameraTransform = root.Find("DeathCamera");
                Assert.IsNotNull(deathCameraTransform);
                Assert.AreEqual(new Vector3(0f, 7.5f, -13f), deathCameraTransform.position);
                Camera deathCamera = deathCameraTransform.GetComponent<Camera>();
                Assert.IsNotNull(deathCamera);
                Assert.AreEqual(68f, deathCamera.fieldOfView, 1e-4f);
                Assert.AreEqual(0.05f, deathCamera.nearClipPlane, 1e-4f);
                Assert.AreEqual(100f, deathCamera.farClipPlane, 1e-4f);
                Assert.IsFalse(deathCamera.enabled);
                AudioListener deathListener = deathCameraTransform.GetComponent<AudioListener>();
                Assert.IsNotNull(deathListener);
                Assert.IsFalse(deathListener.enabled);
                Vector3 targetDir = (new Vector3(0f, 1.4f, 6f) - deathCameraTransform.position).normalized;
                Assert.Greater(Vector3.Dot(deathCameraTransform.forward, targetDir), 0.999f);
                Assert.AreSame(deathCamera, player.CameraRig.DeathCamera);
                Assert.AreSame(deathListener, player.CameraRig.DeathListener);

                Transform wallGunTransform = root.Find("WallGun");
                Assert.IsNotNull(wallGunTransform);
                Assert.AreEqual(new Vector3(15.706f, 1.428f, -5.999f), wallGunTransform.position);
                Assert.Greater(Vector3.Dot(wallGunTransform.forward, Vector3.left), 0.999f);
                WallGun wallGun = wallGunTransform.GetComponent<WallGun>();
                Assert.IsNotNull(wallGun);

                // HUD + Arsenal overlay.
                Transform hudTransform = root.Find("HudRoot");
                Assert.IsNotNull(hudTransform);
                HudController hud = hudTransform.GetComponent<HudController>();
                Assert.IsNotNull(hud);
                Assert.AreSame(player, hud.Player);
                Assert.IsTrue(hud.HudCanvas.enabled);
                Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
                Assert.IsNotNull(hud.TeamSelect);
                Assert.IsFalse(hud.TeamSelect.gameObject.activeSelf, "Arsenal has no TeamSelect");
                Assert.AreEqual(2, new SerializedObject(hud.MobileControls).FindProperty("uiBlockers").arraySize);

                Transform arsenalHud = root.Find("ArsenalHud");
                Assert.IsNotNull(arsenalHud);
                Canvas arsenalCanvas = arsenalHud.GetComponentInChildren<Canvas>(true);
                Assert.IsNotNull(arsenalCanvas);
                Assert.AreEqual(20, arsenalCanvas.sortingOrder);
                Assert.IsNotNull(arsenalCanvas.GetComponent<GraphicRaycaster>());
                CanvasScaler arsenalScaler = arsenalCanvas.GetComponent<CanvasScaler>();
                Assert.AreEqual(new Vector2(1280f, 720f), arsenalScaler.referenceResolution);
                Assert.IsNotNull(arsenalHud.GetComponentInChildren<SafeAreaFitter>(true));
                Assert.AreEqual("АРСЕНАЛ", FindDeep<TMP_Text>(arsenalHud, "Title").text);
                Assert.AreEqual("8 МИШЕНЕЙ  //  3 ПУШКИ", FindDeep<TMP_Text>(arsenalHud, "Subtitle").text);
                Assert.AreEqual("ESC — В МЕНЮ", FindDeep<TMP_Text>(arsenalHud, "Hint").text);
                Button backButton = FindDeep<Button>(arsenalHud, "BackButton");
                Assert.AreEqual("←  НАЗАД", MenuUiRuntime.LabelOf(backButton).text);
                Assert.IsTrue(backButton.targetGraphic.raycastTarget, "back button is a UI blocker");

                // Flow wiring.
                Transform flowTransform = root.Find("ArsenalSceneFlow");
                Assert.IsNotNull(flowTransform);
                ArsenalSceneFlow flow = flowTransform.GetComponent<ArsenalSceneFlow>();
                Assert.IsNotNull(flow);
                var flowSerialized = new SerializedObject(flow);
                AssertRef(player, flowSerialized, "player");
                AssertRef(root.Find("Spawn"), flowSerialized, "spawnPoint");
                AssertRef(wallGun, flowSerialized, "wallGun");
                AssertRef(hud, flowSerialized, "hud");
                AssertRef(hud.TeamSelect, flowSerialized, "teamSelect");
                AssertRef(hud.HealthBar, flowSerialized, "healthBar");
                AssertRef(hud.MobileControls, flowSerialized, "mobileControls");
                AssertRef(hud.Hotbar, flowSerialized, "hotbar");
                AssertRef(player.InputSource, flowSerialized, "playerInput");
                AssertRef(deathCamera, flowSerialized, "deathCamera");
                AssertRef(backButton, flowSerialized, "backButton");
                AssertRef((RectTransform)backButton.transform, flowSerialized, "backButtonRect");

                // One EventSystem + one active AudioListener.
                EventSystem[] systems = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).ToArray();
                Assert.AreEqual(1, systems.Length);
                Assert.IsNotNull(systems[0].GetComponent<InputSystemUIInputModule>());
                AudioListener[] listeners = root.GetComponentsInChildren<AudioListener>(true);
                Assert.AreEqual(2, listeners.Length);
                Assert.AreEqual(1, listeners.Count(l => l.enabled));
            }
            finally
            {
                CloseIfOpened(scene, opened);
            }
        }

        [Test]
        public void ArsenalHudPrefab_HasTitleBackButtonAndCanvas()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArsenalHudPrefabPath);
            Assert.IsNotNull(prefab);
            Canvas canvas = prefab.GetComponentInChildren<Canvas>(true);
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.AreEqual(20, canvas.sortingOrder);
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            Assert.AreEqual(1280f, scaler.referenceResolution.x);
            Assert.AreEqual(720f, scaler.referenceResolution.y);
            Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 1e-4f);
            Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>());
            Assert.IsNotNull(prefab.GetComponentInChildren<SafeAreaFitter>(true));

            TMP_Text title = FindDeep<TMP_Text>(prefab.transform, "Title");
            Assert.AreEqual("АРСЕНАЛ", title.text);
            Assert.AreEqual(30, title.fontSize);
            AssertColor(MenuTheme.Gold, title.color);
            Assert.AreEqual("8 МИШЕНЕЙ  //  3 ПУШКИ", FindDeep<TMP_Text>(prefab.transform, "Subtitle").text);
            Assert.AreEqual(12, FindDeep<TMP_Text>(prefab.transform, "Subtitle").fontSize);
            Assert.AreEqual("ESC — В МЕНЮ", FindDeep<TMP_Text>(prefab.transform, "Hint").text);

            Transform backTransform = MenuUiRuntime.FindDeep(prefab.transform, "BackButton");
            Assert.IsNotNull(backTransform);
            TMP_Text backLabel = MenuUiRuntime.LabelOf(backTransform.GetComponent<Button>());
            Assert.AreEqual("←  НАЗАД", backLabel.text);
            Assert.AreEqual(18, backLabel.fontSize);
            var backRect = (RectTransform)backTransform;
            Assert.AreEqual(new Vector2(0.845f, 0.9f), backRect.anchorMin);
            Assert.AreEqual(new Vector2(0.965f, 0.965f), backRect.anchorMax);
        }
    }
}
