using System.Collections.Generic;
using System.Linq;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds the Module 3 Player.prefab: CharacterController, PlayerMotor, PlayerInput,
    /// PlayerController, PlayerLifecycle, PlayerCamera (on CameraPivot), PlayerAnimation,
    /// PlayerTeamVisual and the gameplay camera with AudioListener/CameraQualityApplier.
    /// </summary>
    public static class Module3PrefabBuilder
    {
        public const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        public const string CameraObjectName = "Camera";

        [MenuItem("QBLASTER/Setup/5. Build Module 3 (Player Prefab + Debug Scene)")]
        public static void BuildModule3()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildPlayerPrefab();
            Module3SceneBuilder.BuildModule3Scene();
            AssetDatabase.SaveAssets();
            Debug.Log("[QBLASTER] Module 3 assets built: Player.prefab + Dev/Module3Debug.unity.");
        }

        public static void BuildPlayerPrefab()
        {
            Material blue = Module2PrefabBuilder.Mat("Characters/Mat_Mannequin_Blue");
            Material red = Module2PrefabBuilder.Mat("Characters/Mat_Mannequin_Red");

            var root = Module2PrefabBuilder.NewObject("Player", null, Vector3.zero, GameLayers.Player);

            // VisualRoot has NO negative scale in Unity (Godot's (-1,1,-1) was an import orientation workaround).
            // Vertical offset only: the CharacterController rests skinWidth (0.08) above the floor and the
            // mannequin soles sit 0.13 below the model origin, so +0.05 puts the feet on the ground.
            var visualRoot = Module2PrefabBuilder.NewObject("VisualRoot", root.transform, new Vector3(0f, PlayerTuning.VisualRootLocalY, 0f));
            GameObject model = Module2PrefabBuilder.AddCharacterModel(
                visualRoot.transform,
                "Model",
                blue,
                Vector3.zero,
                Module2PrefabBuilder.MannequinBlueModelPath);

            CharacterHitboxBuilder.AddHitboxes(model.transform, GameLayers.Player);

            // Weapon socket as an added child of the hand.r bone inside the Player prefab
            // (the imported FBX asset itself is never modified).
            Transform hand = Module2PrefabBuilder.FindDeepChild(model.transform, "hand.r");
            Transform socket = null;
            Transform aimPivot = null;
            if (hand != null)
            {
                GameObject socketObject = Module2PrefabBuilder.NewObject("WeaponSocket", hand, Vector3.zero);
                socketObject.transform.localRotation = Quaternion.identity;
                socketObject.transform.localScale = Vector3.one;
                socket = socketObject.transform;
                aimPivot = Module2PrefabBuilder.NewObject("WeaponAimPivot", socket, Vector3.zero).transform;
            }
            else
            {
                Debug.LogWarning("[QBLASTER] hand.r bone not found on Mannequin_Medium_Blue.fbx; WeaponSocket was not created.");
            }

            // One skeleton + Animator; team swapping only exchanges the 6 skinned meshes and the shared material.
            SkinnedMeshRenderer[] renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Dictionary<string, Mesh> redMeshesByName = LoadMeshesByName(Module2PrefabBuilder.MannequinRedModelPath);
            var blueMeshes = new Mesh[renderers.Length];
            var redMeshes = new Mesh[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                blueMeshes[i] = renderers[i].sharedMesh;
                string meshName = blueMeshes[i] != null ? blueMeshes[i].name : string.Empty;
                if (redMeshesByName.TryGetValue(meshName, out Mesh redMesh))
                {
                    redMeshes[i] = redMesh;
                }
                else
                {
                    Debug.LogError($"[QBLASTER] Red team mesh '{meshName}' not found in {Module2PrefabBuilder.MannequinRedModelPath}.");
                }
            }

            Animator animator = model.GetComponent<Animator>();
            if (animator == null)
            {
                animator = model.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(Module2PrefabBuilder.AnimatorControllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            // CharacterController body (Migration.md 3.2).
            var controller = root.AddComponent<CharacterController>();
            controller.radius = PlayerTuning.ControllerRadius;
            controller.height = PlayerTuning.ControllerHeight;
            controller.center = new Vector3(0f, PlayerTuning.ControllerCenterY, 0f);
            controller.slopeLimit = PlayerTuning.ControllerSlopeLimit;
            controller.stepOffset = PlayerTuning.ControllerStepOffset;
            controller.skinWidth = PlayerTuning.ControllerSkinWidth;
            controller.minMoveDistance = 0f;

            // CameraPivot (0, 1.7, 0) + gameplay camera at (1.25, 0.35, -3.3) looking along +Z.
            var pivot = Module2PrefabBuilder.NewObject("CameraPivot", root.transform, new Vector3(0f, PlayerTuning.CameraPivotHeight, 0f));
            var cameraObject = Module2PrefabBuilder.NewObject(CameraObjectName, pivot.transform, PlayerCameraMath.DesiredLocalOffset);
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = PlayerTuning.CameraFov;
            camera.nearClipPlane = PlayerTuning.CameraNear;
            camera.farClipPlane = PlayerTuning.CameraFar;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.055f, 1f);
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.depth = 0f;
            var listener = cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<CameraQualityApplier>();

            // Runtime components.
            var teamVisual = root.AddComponent<PlayerTeamVisual>();
            teamVisual.Configure(renderers, blueMeshes, redMeshes, blue, red);

            var motor = root.AddComponent<PlayerMotor>();
            motor.Configure(controller);

            var lifecycle = root.AddComponent<PlayerLifecycle>();
            var input = root.AddComponent<PlayerInput>();

            var playerCamera = pivot.AddComponent<PlayerCamera>();
            playerCamera.Configure(camera, listener);

            var playerAnimation = root.AddComponent<PlayerAnimation>();
            playerAnimation.Configure(animator);

            var playerController = root.AddComponent<PlayerController>();
            playerController.Configure(
                motor,
                lifecycle,
                input,
                playerCamera,
                playerAnimation,
                teamVisual,
                controller,
                visualRoot.transform,
                model.transform,
                renderers,
                socket,
                animator);

            // Module 4: weapon inventory, socket mount (hand.r → WeaponSocket → WeaponAimPivot → WeaponView)
            // and the firing component. Definitions are created by Module4Configurator before this builder runs.
            var inventory = root.AddComponent<WeaponInventory>();
            inventory.Configure(Module4Configurator.LoadWeaponDefinitions());

            var weaponMount = root.AddComponent<WeaponMount>();
            weaponMount.Configure(socket, hand, model.transform, aimPivot);

            WeaponAudioProfile blasterBProfile = AssetDatabase.LoadAssetAtPath<WeaponAudioProfile>(Module4Configurator.BlasterBProfilePath);
            var weaponController = root.AddComponent<PlayerWeaponController>();
            var muzzleFlash = root.AddComponent<PlayerMuzzleFlash>();
            muzzleFlash.Configure(playerController, weaponController);
            weaponController.Configure(
                playerController,
                inventory,
                weaponMount,
                playerCamera,
                blasterBProfile,
                model.transform,
                Module2PrefabBuilder.FindDeepChild(model.transform, "chest"),
                Module2PrefabBuilder.FindDeepChild(model.transform, "upperarm.r"),
                Module2PrefabBuilder.FindDeepChild(model.transform, "lowerarm.r"),
                Module2PrefabBuilder.FindDeepChild(model.transform, "wrist.r"),
                hand,
                muzzleFlash);
            playerController.ConfigureWeapons(inventory, weaponController);

            Module2PrefabBuilder.SavePrefab(root, PlayerPrefabPath);
            Debug.Log("[QBLASTER] Player.prefab built: Module 3 rig + Module 4 weapons (inventory/mount/firing).");
        }

        private static Dictionary<string, Mesh> LoadMeshesByName(string fbxPath)
        {
            var result = new Dictionary<string, Mesh>();
            foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>())
            {
                result[mesh.name] = mesh;
            }

            return result;
        }
    }
}
