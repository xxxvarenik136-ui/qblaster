using System.Collections.Generic;
using QBLASTER.Core;
using QBLASTER.EditorTools;
using QBLASTER.Player;
using QBLASTER.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds Assets/_Project/Scenes/MainMenu.unity (Godot main_menu.tscn): arena background without
    /// pickup drones, menu ceiling, animated hero on a glowing platform, hero lights, 46° menu camera,
    /// MainMenuHud prefab (Module 8 UI) and an EventSystem.
    /// </summary>
    public static class Module8SceneBuilder
    {
        public const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        public static readonly Vector3 HeroPosition = new Vector3(2.8f, 0.16f, -1.35f);
        public static readonly Vector3 PlatformPosition = new Vector3(2.8f, 0f, -1.35f);
        public static readonly Vector3 CameraPosition = new Vector3(5.8f, 1.8f, -5.3f);
        public static readonly Vector3 CameraTarget = new Vector3(1.85f, 1.15f, -1.35f);

        public static void BuildMainMenuScene()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Scenes");
            ProjectConfigurator.EnsureFolder("Assets/_Project/Art/Materials/UI");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneSkyboxUtility.ApplyToCurrentScene(SceneSkyboxUtility.SkyboxIndexForScene("MainMenu"));

            var root = new GameObject("MainMenu");

            // No old arena diorama or menu roof: the hero stands on the glowing platform against the day skybox.
            Material menuFloorMaterial = PrototypeMaterialLibrary.ProBuilderDefault;
            GameObject menuFloor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            menuFloor.name = "MenuFloor";
            menuFloor.transform.SetParent(root.transform, false);
            menuFloor.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            menuFloor.transform.localScale = new Vector3(32f, 0.12f, 32f);
            Collider menuFloorCollider = menuFloor.GetComponent<Collider>();
            if (menuFloorCollider != null)
            {
                Object.DestroyImmediate(menuFloorCollider);
            }

            MeshRenderer menuFloorRenderer = menuFloor.GetComponent<MeshRenderer>();
            if (menuFloorRenderer != null)
            {
                menuFloorRenderer.sharedMaterial = menuFloorMaterial;
                menuFloorRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            menuFloor.isStatic = true;

            // Hero platform: base cylinder, glowing torus ring and point light.
            Mesh baseMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_MenuPedestalBase", 1.18f, 1.3f, 0.16f, 64);
            Mesh ringMesh = MeshFactory.CreateOrUpdateTorus("Torus_MenuRing", 1.12f, 1.23f, 64, 12);
            Material pedestalMaterial = MaterialFactory.CreateOrUpdateLit("Assets/_Project/Art/Materials/UI/Mat_MenuPedestal.mat", new Color(0.07f, 0.09f, 0.12f), 0.5f, 0.68f);
            Material ringMaterial = MaterialFactory.CreateOrUpdateLit(
                "Assets/_Project/Art/Materials/UI/Mat_MenuRing.mat",
                new Color(0.04f, 0.42f, 0.52f),
                0f,
                0.76f,
                null,
                new Color(0.12f, 0.85f, 1f),
                3.4f);

            var platform = new GameObject("HeroPlatform");
            platform.transform.SetParent(root.transform, false);
            platform.transform.localPosition = PlatformPosition;
            Module2PrefabBuilder.AddMesh("Base", platform.transform, baseMesh, new Vector3(0f, 0.08f, 0f), Vector3.zero, Vector3.one, pedestalMaterial);
            Module2PrefabBuilder.AddMesh("Ring", platform.transform, ringMesh, new Vector3(0f, 0.165f, 0f), Vector3.zero, Vector3.one, ringMaterial, false);
            Module2PrefabBuilder.AddPointLight("PlatformLight", platform.transform, new Vector3(0f, 0.4f, 0f), new Color(0.12f, 0.82f, 1f), 1.8f, 3.2f);

            // Hero: static display copy of the player prefab (blue, weapon A, fire pose, non-local).
            GameObject hero = Module2PrefabBuilder.InstantiatePrefab(Module3PrefabBuilder.PlayerPrefabPath, root.transform, HeroPosition, new Vector3(0f, 180f, 0f));
            hero.name = "Hero";
            hero.transform.localScale = Vector3.one * 1.08f;
            hero.layer = 0;

            PlayerController heroPlayer = hero.GetComponent<PlayerController>();
            if (heroPlayer != null)
            {
                var serializedPlayer = new SerializedObject(heroPlayer);
                SerializedProperty localProp = serializedPlayer.FindProperty("localController");
                if (localProp != null)
                {
                    localProp.boolValue = false;
                }

                SerializedProperty activeProp = serializedPlayer.FindProperty("gameplayActive");
                if (activeProp != null)
                {
                    activeProp.boolValue = false;
                }

                SerializedProperty teamProp = serializedPlayer.FindProperty("team");
                if (teamProp != null)
                {
                    teamProp.stringValue = PlayerTuning.TeamBlue;
                }

                serializedPlayer.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(heroPlayer);
            }

            CharacterController controller = hero.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            }

            PlayerInput heroInput = hero.GetComponent<PlayerInput>();
            if (heroInput != null)
            {
                heroInput.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(heroInput);
            }

            PlayerAnimation heroAnimation = hero.GetComponent<PlayerAnimation>();
            if (heroAnimation != null)
            {
                heroAnimation.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(heroAnimation);
            }

            PlayerCamera heroCameraRig = hero.GetComponentInChildren<PlayerCamera>(true);
            if (heroCameraRig != null)
            {
                heroCameraRig.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(heroCameraRig);
            }

            foreach (Camera heroCamera in hero.GetComponentsInChildren<Camera>(true))
            {
                heroCamera.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(heroCamera);
            }

            foreach (AudioListener heroListener in hero.GetComponentsInChildren<AudioListener>(true))
            {
                heroListener.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(heroListener);
            }

            // Compensate the prefab's CharacterController skin offset so the soles stand on the platform top (y = 0.16).
            Transform visualRoot = hero.transform.Find("VisualRoot");
            if (visualRoot != null)
            {
                Vector3 visualPos = visualRoot.localPosition;
                visualPos.y += 0.08f;
                visualRoot.localPosition = visualPos;
                PrefabUtility.RecordPrefabInstancePropertyModifications(visualRoot);
            }

            // Directional sunlight for the menu scene (settings shadow toggles also target "Sun").
            Module1SceneBuilder.CreateDirectionalLight(root.transform, new Vector3(48f, 35f, 0f), new Color(1f, 0.94f, 0.82f), 1.15f).name = "Sun";

            // Hero lights.
            Module2PrefabBuilder.AddPointLight("HeroKeyLight", root.transform, new Vector3(4.2f, 3.1f, -3.5f), new Color(0.72f, 0.9f, 1f), 2.2f, 5.5f, true);
            Module2PrefabBuilder.AddPointLight("HeroRimLight", root.transform, new Vector3(1.2f, 2.2f, 0.4f), new Color(0.16f, 0.68f, 1f), 2.6f, 4.5f);

            // Menu camera: 46°, near 0.05, far 60, looks at the hero.
            Quaternion cameraRotation = Quaternion.LookRotation((CameraTarget - CameraPosition).normalized, Vector3.up);
            GameObject cameraObject = Module1SceneBuilder.CreateCamera(
                "MenuCamera",
                CameraPosition,
                cameraRotation,
                46f,
                0.05f,
                60f,
                new Color(0.025f, 0.035f, 0.055f, 1f),
                true,
                true);
            cameraObject.transform.SetParent(root.transform, true);
            cameraObject.tag = "MainCamera";
            Camera menuCamera = cameraObject.GetComponent<Camera>();
            AudioListener menuListener = cameraObject.GetComponent<AudioListener>();

            // Menu HUD prefab instance (live-menu Canvas + settings + benchmark + dialogs).
            GameObject hudInstance = Module2PrefabBuilder.InstantiatePrefab(Module8PrefabBuilder.MainMenuHudPrefabPath, root.transform, Vector3.zero, Vector3.zero);
            hudInstance.name = "MenuLayer";
            MainMenuView menuView = hudInstance.GetComponent<MainMenuView>();
            if (menuView != null)
            {
                SerializedObject viewSerialized = new SerializedObject(menuView);
                SerializedProperty heroProp = viewSerialized.FindProperty("hero");
                if (heroProp != null)
                {
                    heroProp.objectReferenceValue = heroPlayer;
                }

                SerializedProperty camProp = viewSerialized.FindProperty("menuCamera");
                if (camProp != null)
                {
                    camProp.objectReferenceValue = menuCamera;
                }

                SerializedProperty listenerProp = viewSerialized.FindProperty("menuListener");
                if (listenerProp != null)
                {
                    listenerProp.objectReferenceValue = menuListener;
                }

                viewSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(menuView);
            }

            MenuUiBuilder.EnsureEventSystem(root.transform);

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == MainMenuScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(MainMenuScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Debug.Log("[QBLASTER] Module 8 main menu scene built: " + MainMenuScenePath);
        }
    }
}
