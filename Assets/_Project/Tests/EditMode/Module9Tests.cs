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
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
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
            Assert.IsTrue(System.IO.File.Exists(MainScenePath));
            Assert.IsTrue(System.IO.File.Exists(ArsenalScenePath));
            Assert.IsTrue(System.IO.File.Exists(MainMenuScenePath));

            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(4, scenes.Length, "Final build list contains only the four game scenes");
            CollectionAssert.AreEqual(
                new[] { BootScenePath, MainMenuScenePath, MainScenePath, ArsenalScenePath },
                scenes.Select(s => s.path).ToArray());
            Assert.IsTrue(scenes.All(s => s.enabled), "all four final scenes are enabled");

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

        // ------------------------------------------------------------ Main

        [Test]
        public void MainScene_HasArenaPlayerFlowHudWallGunAndDeathCamera()
        {
            bool opened = false;
            Scene scene = OpenSceneAdditive(MainScenePath, out opened);
            try
            {
                Transform root = FindRoot(scene, "Main");
                Assert.IsNotNull(root);

                Transform arena = root.Find("Arena");
                Assert.IsNotNull(arena, "Arena (Env_Arena) missing");
                Assert.IsNotNull(arena.Find("Spawn"));
                Assert.AreEqual(new Vector3(0f, 0f, -4.5f), arena.Find("Spawn").position);
                Assert.IsNotNull(arena.Find("WeaponPickupA"));
                Assert.IsNotNull(arena.Find("WeaponPickupC"));
                Transform cameraCeiling = arena.Find("CameraCeiling");
                Assert.IsNotNull(cameraCeiling, "CameraCeiling missing in Main/Arena");
                Assert.AreEqual(GameLayers.CameraBlocker, cameraCeiling.gameObject.layer);
                BoxCollider ceilingBox = cameraCeiling.GetComponent<BoxCollider>();
                Assert.IsNotNull(ceilingBox);
                Assert.AreEqual(new Vector3(60f, 0.2f, 60f), ceilingBox.size);
                Assert.AreEqual(3.9f, ceilingBox.center.y, 1e-4f);

                // Player.
                Transform playerTransform = root.Find("Player");
                Assert.IsNotNull(playerTransform);
                Assert.AreEqual(new Vector3(0f, 0f, -4.5f), playerTransform.position);
                PlayerController player = playerTransform.GetComponent<PlayerController>();
                Assert.IsNotNull(player);
                Assert.IsNotNull(player.CameraRig);
                Assert.IsTrue(player.CharacterController.enabled, "saved player collider is on; flow disables it at Start");
                Assert.IsTrue(player.VisualRoot.gameObject.activeSelf, "saved player is visible; flow hides it at Start");

                // Death camera + PlayerCamera wiring.
                Transform deathCameraTransform = root.Find("DeathCamera");
                Assert.IsNotNull(deathCameraTransform);
                Camera deathCamera = deathCameraTransform.GetComponent<Camera>();
                Assert.IsNotNull(deathCamera);
                Assert.AreEqual(new Vector3(-8.8f, 6.2f, -8.8f), deathCameraTransform.position);
                Assert.AreEqual(68f, deathCamera.fieldOfView, 1e-4f);
                Assert.AreEqual(0.05f, deathCamera.nearClipPlane, 1e-4f);
                Assert.AreEqual(80f, deathCamera.farClipPlane, 1e-4f);
                Assert.IsFalse(deathCamera.enabled);
                Assert.AreEqual("Untagged", deathCameraTransform.tag);
                AudioListener deathListener = deathCameraTransform.GetComponent<AudioListener>();
                Assert.IsNotNull(deathListener);
                Assert.IsFalse(deathListener.enabled);
                Assert.IsNotNull(deathCameraTransform.GetComponent<CameraQualityApplier>());
                Vector3 targetDir = (new Vector3(0f, 0.3f, 0.5f) - deathCameraTransform.position).normalized;
                Assert.Greater(Vector3.Dot(deathCameraTransform.forward, targetDir), 0.999f);
                Assert.AreSame(deathCamera, player.CameraRig.DeathCamera);
                Assert.AreSame(deathListener, player.CameraRig.DeathListener);

                // Mannequin manager.
                Transform managerTransform = root.Find("MannequinManager");
                Assert.IsNotNull(managerTransform);
                MannequinManager manager = managerTransform.GetComponent<MannequinManager>();
                Assert.IsNotNull(manager);
                Assert.AreEqual("Mannequin_Blue", manager.TeamBluePrefab.name);
                Assert.AreEqual("Mannequin_Red", manager.TeamRedPrefab.name);

                // Wall gun: (-9.55, 1.35, 3) firing into the room (+X).
                Transform wallGunTransform = root.Find("WallGun");
                Assert.IsNotNull(wallGunTransform);
                Assert.AreEqual(new Vector3(-9.55f, 1.35f, 3f), wallGunTransform.position);
                Assert.Greater(Vector3.Dot(wallGunTransform.forward, Vector3.right), 0.999f);
                WallGun wallGun = wallGunTransform.GetComponent<WallGun>();
                Assert.IsNotNull(wallGun);

                // HUD prefab.
                Transform hudTransform = root.Find("HudRoot");
                Assert.IsNotNull(hudTransform);
                HudController hud = hudTransform.GetComponent<HudController>();
                Assert.IsNotNull(hud);
                Assert.AreSame(player, hud.Player);
                Assert.IsTrue(hud.HudCanvas.enabled);
                Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
                Assert.IsNotNull(hud.TeamSelect);
                Assert.IsTrue(hud.TeamSelect.gameObject.activeSelf, "TeamSelect is visible at Main start");
                Assert.IsNotNull(hud.MobileControls);
                Assert.IsNotNull(hud.Hotbar);
                Assert.IsNotNull(hud.HealthBar);
                Assert.IsNotNull(hud.Vignette);
                Assert.IsNotNull(hud.DeathTimer);
                Assert.AreEqual(2, new SerializedObject(hud.MobileControls).FindProperty("uiBlockers").arraySize, "hotbar + team select blockers");
                Assert.IsNotNull(hud.DeathTimer.TitleLabel);
                Assert.IsNotNull(hud.DeathTimer.NumberLabel);

                // Flow wiring.
                Transform flowTransform = root.Find("MainSceneFlow");
                Assert.IsNotNull(flowTransform);
                MainSceneFlow flow = flowTransform.GetComponent<MainSceneFlow>();
                Assert.IsNotNull(flow);
                var flowSerialized = new SerializedObject(flow);
                AssertRef(player, flowSerialized, "player");
                AssertRef(arena.Find("Spawn"), flowSerialized, "spawnPoint");
                AssertRef(manager, flowSerialized, "mannequins");
                AssertRef(wallGun, flowSerialized, "wallGun");
                AssertRef(hud, flowSerialized, "hud");
                AssertRef(hud.TeamSelect, flowSerialized, "teamSelect");
                AssertRef(hud.HealthBar, flowSerialized, "healthBar");
                AssertRef(hud.MobileControls, flowSerialized, "mobileControls");
                AssertRef(hud.Hotbar, flowSerialized, "hotbar");
                AssertRef(player.InputSource, flowSerialized, "playerInput");
                AssertRef(deathCamera, flowSerialized, "deathCamera");

                // Exactly one active AudioListener in Main.
                AudioListener[] listeners = root.GetComponentsInChildren<AudioListener>(true);
                Assert.AreEqual(2, listeners.Length, "gameplay listener + disabled death listener");
                Assert.AreEqual(1, listeners.Count(l => l.enabled));
            }
            finally
            {
                CloseIfOpened(scene, opened);
            }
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

                // Ceiling mesh + 6 light panels + CameraCeiling.
                Transform ceiling = root.Find("Ceiling");
                Assert.IsNotNull(ceiling);
                Assert.AreEqual(new Vector3(0f, 5.7f, 0f), ceiling.localPosition);
                Assert.AreEqual(new Vector3(36f, 0.2f, 24f), ceiling.localScale);
                Assert.AreEqual(ShadowCastingMode.Off, ceiling.GetComponent<MeshRenderer>().shadowCastingMode);
                Assert.IsNull(ceiling.GetComponent<Collider>());
                for (int i = 0; i < 6; i++)
                {
                    int ix = i / 2;
                    int iz = i % 2;
                    Transform panel = root.Find($"CeilingPanel_{ix}_{iz}");
                    Assert.IsNotNull(panel, "missing ceiling panel " + i);
                    Assert.AreEqual(5.56f, panel.localPosition.y, 1e-4f);
                    Assert.AreEqual(new Vector3(2.4f, 0.06f, 0.6f), panel.localScale);
                    Assert.AreEqual(ShadowCastingMode.Off, panel.GetComponent<MeshRenderer>().shadowCastingMode);
                    Assert.IsNull(panel.GetComponent<Collider>());
                }

                Transform cameraCeiling = root.Find("CameraCeiling");
                Assert.IsNotNull(cameraCeiling);
                Assert.AreEqual(GameLayers.CameraBlocker, cameraCeiling.gameObject.layer);
                BoxCollider cameraCeilingBox = cameraCeiling.GetComponent<BoxCollider>();
                Assert.IsNotNull(cameraCeilingBox);
                Assert.AreEqual(new Vector3(80f, 0.2f, 80f), cameraCeilingBox.size);
                Assert.AreEqual(3.9f, cameraCeilingBox.center.y, 1e-4f);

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
