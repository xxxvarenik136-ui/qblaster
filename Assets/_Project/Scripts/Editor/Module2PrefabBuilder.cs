using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Level;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds Module 2 prefabs from the imported content: 8 weapon prefabs, player and mannequin
    /// prefabs, turret, pickups, arsenal target and the 7 environment prefabs. No gameplay logic.
    /// </summary>
    public static class Module2PrefabBuilder
    {
        public const string PrefabRoot = "Assets/_Project/Prefabs";
        public const string EnvPrefabRoot = PrefabRoot + "/Environment";
        public const string WeaponPrefabRoot = PrefabRoot + "/Weapons";
        public const string CharacterPrefabRoot = PrefabRoot + "/Characters";
        public const string PropPrefabRoot = PrefabRoot + "/Props";
        public const string MaterialRoot = "Assets/_Project/Art/Materials";
        public const string BlasterModelRoot = "Assets/ThirdParty/Kenney_Blasters/Models";
        public const string MannequinModelPath = "Assets/ThirdParty/KayKit_Animations/Models/Mannequin_Medium.fbx";
        public const string MannequinBlueModelPath = "Assets/ThirdParty/KayKit_Animations/Models/Mannequin_Medium_Blue.fbx";
        public const string MannequinRedModelPath = "Assets/ThirdParty/KayKit_Animations/Models/Mannequin_Medium_Red.fbx";
        public const string BitsModelRoot = "Assets/ThirdParty/KayKit_PrototypeBits/Models";
        public const string AnimatorControllerPath = "Assets/_Project/Art/Characters/CharacterAnimator.controller";
        public const string TextLabelTint = "#E6F7FF";

        public static readonly string[] Letters = { "A", "B", "C", "D", "E", "F", "G", "H" };

        // Submesh material slot order recorded from the imported FBX files (materialImportMode = None keeps slots, not materials).
        private static readonly Dictionary<string, string[]> WeaponSlotMaterials = new Dictionary<string, string[]>
        {
            { "A", new[] { "Metal", "Dark", "DarkMetal", "Purple" } },
            { "B", new[] { "Metal", "Pink", "DarkMetal", "Dark" } },
            { "C", new[] { "Dark", "DarkMetal", "Metal", "Pink" } },
            { "D", new[] { "Metal", "Dark", "DarkMetal", "Purple", "Default" } },
            { "E", new[] { "Yellow", "Dark", "Default", "Metal", "DarkMetal" } },
            { "F", new[] { "DarkMetal", "Purple", "Dark", "Default", "Metal" } },
            { "G", new[] { "Metal", "DarkMetal", "Dark", "Yellow" } },
            { "H", new[] { "Metal", "Pink", "DarkMetal", "Dark" } },
        };

        // Marker positions from Migration.md 2.2 (Godot scene coordinates).
        private static readonly Dictionary<string, Vector3> GodotGrip = new Dictionary<string, Vector3>
        {
            { "A", new Vector3(-0.15f, -0.10397542f, -0.35500005f) },
            { "B", new Vector3(-0.15f, -0.122840285f, -0.32947725f) },
            { "C", new Vector3(-0.15f, -0.08500001f, -0.39652276f) },
        };

        // Only calibrated Blaster B keeps its Godot flash marker. The Godot flash markers of A and C were
        // derived from B (same Y offset, wrong barrel height), so those two use the calibrated muzzle instead.
        private static readonly Dictionary<string, Vector3> GodotFlash = new Dictionary<string, Vector3>
        {
            { "B", new Vector3(-0.14958858f, 0.045744397f, 0.058534592f) },
        };

        public struct WeaponMarkers
        {
            public Vector3 Grip;
            public Vector3 Muzzle;
            public Vector3 Up;
            public Vector3 Flash;
        }

        [MenuItem("QBLASTER/Setup/4. Build Module 2 Prefabs")]
        public static void BuildAll()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ProjectConfigurator.EnsureFolder(EnvPrefabRoot);
            ProjectConfigurator.EnsureFolder(WeaponPrefabRoot);
            ProjectConfigurator.EnsureFolder(CharacterPrefabRoot);
            ProjectConfigurator.EnsureFolder(PropPrefabRoot);

            BuildEnvironmentPrefabs();
            BuildWeaponPrefabs();
            BuildPlayerPrefab();
            BuildMannequinPrefabs();
            BuildWallGunPrefab();
            BuildPickupPrefabs();
            BuildArsenalTargetPrefab();
            Module2ArenaBuilder.BuildArenaPrefab();

            AssetDatabase.SaveAssets();
            Debug.Log("[QBLASTER] Module 2 prefabs built.");
        }

        // ------------------------------------------------------------ shared helpers

        public static Material Mat(string relativePath)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/" + relativePath + ".mat");
            if (material == null)
            {
                Debug.LogWarning("[QBLASTER] Material missing: " + relativePath);
            }

            return material;
        }

        public static GameObject NewObject(string name, Transform parent, Vector3 localPosition, int layer = -1)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPosition;
            if (layer >= 0)
            {
                go.layer = layer;
            }

            return go;
        }

        public static GameObject AddModel(string fbxPath, Transform parent, string name, Material[] materials, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab == null)
            {
                Debug.LogError("[QBLASTER] FBX not found: " + fbxPath);
                return null;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            inst.transform.localEulerAngles = localEuler;
            inst.transform.localScale = localScale;
            if (materials != null && materials.Length > 0)
            {
                foreach (Renderer renderer in inst.GetComponentsInChildren<Renderer>(true))
                {
                    int count = renderer.sharedMaterials.Length;
                    if (count == 0)
                    {
                        count = 1;
                    }

                    var assigned = new Material[count];
                    for (int i = 0; i < count; i++)
                    {
                        assigned[i] = materials[Mathf.Min(i, materials.Length - 1)];
                    }

                    renderer.sharedMaterials = assigned;
                }
            }

            return inst;
        }

        public static GameObject AddPrimitive(PrimitiveType type, string name, Transform parent, Vector3 size, Vector3 localPos, Vector3 localEuler, Material material, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public static GameObject AddMesh(string name, Transform parent, Mesh mesh, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material material, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public static GameObject AddPointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return go;
        }

        public static TextMeshPro AddWorldLabel(string name, Transform parent, string text, float fontSize, float localScale, Color color, Color outlineColor, Vector3 localPos, TMP_FontAsset font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * localScale;
            var label = go.AddComponent<TextMeshPro>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.richText = false;
            label.outlineWidth = 0.2f;
            label.outlineColor = outlineColor;
            label.rectTransform.sizeDelta = new Vector2(12f, 3f);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            go.AddComponent<Billboard>();
            return label;
        }

        public static TMP_FontAsset LoadFont(string assetName)
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/" + assetName + " SDF.asset");
        }

        public static void SetStaticRecursive(GameObject root)
        {
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
        }

        public static void SetLayerRecursive(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }

        public static GameObject SavePrefab(GameObject root, string assetPath)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, assetPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null)
            {
                Debug.LogError("[QBLASTER] Failed to save prefab " + assetPath);
            }

            return prefab;
        }

        public static GameObject InstantiatePrefab(string assetPath, Transform parent, Vector3 localPos, Vector3 localEuler)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogError("[QBLASTER] Prefab not found: " + assetPath);
                return null;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (parent != null)
            {
                inst.transform.SetParent(parent, false);
            }

            inst.transform.localPosition = localPos;
            inst.transform.localEulerAngles = localEuler;
            return inst;
        }

        // ------------------------------------------------------------ environment prefabs

        public static void BuildEnvironmentPrefabs()
        {
            Material bits = Mat("Environment/Mat_PrototypeBits");

            // Floor tile: 4x4 m, top surface at local y = 0. Model occupies y in [-0.5, 0].
            {
                var root = NewObject("Env_Floor_4x4", null, Vector3.zero, GameLayers.World);
                var modelRoot = NewObject("Model", root.transform, new Vector3(0f, -0.5f, 0f));
                AddModel(BitsModelRoot + "/Floor.fbx", modelRoot.transform, "Floor", new[] { bits }, Vector3.zero, Vector3.zero, Vector3.one);
                foreach (Renderer renderer in modelRoot.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off; // Godot floor: cast_shadow = OFF
                }

                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, -0.25f, 0f);
                box.size = new Vector3(4f, 0.5f, 4f);
                SetStaticRecursive(root);
                SavePrefab(root, EnvPrefabRoot + "/Env_Floor_4x4.prefab");
            }

            // Walls: 4 m wide, 4 m high, collider 4 x 4 x 0.53, decorated side faces +Z.
            BuildWallPrefab("Env_Wall_4x4", "Wall.fbx", bits);
            BuildWallPrefab("Env_WallDecorated_4x4", "Wall_Decorated.fbx", bits);

            // Pillar: 1 x 4.1 x 1, collider center y = 2.05.
            {
                var root = NewObject("Env_PillarB", null, Vector3.zero, GameLayers.World);
                AddModel(BitsModelRoot + "/Pillar_B.fbx", root.transform, "Model", new[] { bits }, Vector3.zero, Vector3.zero, Vector3.one);
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 2.05f, 0f);
                box.size = new Vector3(1f, 4.1f, 1f);
                SetStaticRecursive(root);
                SavePrefab(root, EnvPrefabRoot + "/Env_PillarB.prefab");
            }

            // Cube: 2 x 2 x 2, collider center y = 1.
            {
                var root = NewObject("Env_Cube2", null, Vector3.zero, GameLayers.World);
                AddModel(BitsModelRoot + "/Primitive_Cube_Small.fbx", root.transform, "Model", new[] { bits }, Vector3.zero, Vector3.zero, Vector3.one);
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1f, 0f);
                box.size = new Vector3(2f, 2f, 2f);
                SetStaticRecursive(root);
                SavePrefab(root, EnvPrefabRoot + "/Env_Cube2.prefab");
            }

            // Pallet: 2 x 1.5 x 2, collider center y = 0.75.
            {
                var root = NewObject("Env_Pallet", null, Vector3.zero, GameLayers.World);
                AddModel(BitsModelRoot + "/Pallet_Small_Decorated_A.fbx", root.transform, "Model", new[] { bits }, Vector3.zero, Vector3.zero, Vector3.one);
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.75f, 0f);
                box.size = new Vector3(2f, 1.5f, 2f);
                SetStaticRecursive(root);
                SavePrefab(root, EnvPrefabRoot + "/Env_Pallet.prefab");
            }

            // Arsenal target wall: 2 x 2 x 0.2 model (centered), collider 2 x 2 x 0.3.
            {
                var root = NewObject("Env_ArsenalTargetWall", null, Vector3.zero, GameLayers.World);
                AddModel(BitsModelRoot + "/target_wall_large_A.fbx", root.transform, "Model", new[] { bits }, Vector3.zero, Vector3.zero, Vector3.one);
                var box = root.AddComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = new Vector3(2f, 2f, 0.3f);
                SetStaticRecursive(root);
                SavePrefab(root, EnvPrefabRoot + "/Env_ArsenalTargetWall.prefab");
            }
        }

        private static void BuildWallPrefab(string prefabName, string fbxFile, Material bits)
        {
            var root = NewObject(prefabName, null, Vector3.zero, GameLayers.World);
            AddModel(BitsModelRoot + "/" + fbxFile, root.transform, "Model", new[] { bits }, Vector3.zero, Vector3.zero, Vector3.one);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, 0f);
            box.size = new Vector3(4f, 4f, 0.53f);
            root.AddComponent<BulletDecalSurface>();
            SetStaticRecursive(root);
            SavePrefab(root, EnvPrefabRoot + "/" + prefabName + ".prefab");
        }

        // ------------------------------------------------------------ weapons

        /// <summary>
        /// Package a Godot weapon-scene point into the centered Unity prefab frame where
        /// Model sits at (0,0,0) rotated 180 deg around Y (barrel = +Z, grip = -Z).
        /// Godot model node offset is (-0.15, 0, -0.15), so clean = (-(g.x + 0.15), g.y, g.z + 0.15).
        /// </summary>
        public static Vector3 GodotPointToCleanWeaponFrame(Vector3 godotPoint)
        {
            return new Vector3(-(godotPoint.x + 0.15f), godotPoint.y, godotPoint.z + 0.15f);
        }

        public static WeaponMarkers ComputeWeaponMarkers(string letter)
        {
            string path = BlasterModelRoot + "/blaster" + letter + ".fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var filter = prefab.GetComponentInChildren<MeshFilter>();
            Mesh mesh = filter.sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Bounds bounds = mesh.bounds;
            float extY = bounds.extents.y;
            float extZ = bounds.extents.z;

            // Muzzle: center of the front-most cross-section (front = -Z in the FBX mesh, which becomes +Z
            // after the Model child is rotated 180 degrees around Y). Using the bounding box of the front
            // 2.5% slice keeps the marker centered on flat/rectangular muzzles (e.g. blaster A).
            float tipThreshold = bounds.min.z + bounds.size.z * 0.025f;
            float tipMinX = float.MaxValue, tipMaxX = float.MinValue, tipMinY = float.MaxValue, tipMaxY = float.MinValue;
            int tipCount = 0;
            foreach (Vector3 v in vertices)
            {
                if (v.z <= tipThreshold)
                {
                    tipMinX = Mathf.Min(tipMinX, v.x);
                    tipMaxX = Mathf.Max(tipMaxX, v.x);
                    tipMinY = Mathf.Min(tipMinY, v.y);
                    tipMaxY = Mathf.Max(tipMaxY, v.y);
                    tipCount++;
                }
            }

            float tipCenterX = tipCount > 0 ? (tipMinX + tipMaxX) * 0.5f : bounds.center.x;
            float tipCenterY = tipCount > 0 ? (tipMinY + tipMaxY) * 0.5f : bounds.center.y;
            Vector3 muzzle = new Vector3(-tipCenterX, tipCenterY, -bounds.min.z);

            // Up: top center of the model.
            Vector3 up = new Vector3(0f, extY, 0f);

            Vector3 grip;
            if (GodotGrip.TryGetValue(letter, out Vector3 godotGrip))
            {
                grip = GodotPointToCleanWeaponFrame(godotGrip);
            }
            else
            {
                // Rear-bottom region of the mesh (rear = +Z in the FBX mesh).
                float rearThreshold = bounds.max.z - extZ * 0.3f;
                float minY = float.MaxValue;
                foreach (Vector3 v in vertices)
                {
                    if (v.z >= rearThreshold && v.y < minY)
                    {
                        minY = v.y;
                    }
                }

                Vector3 lowSum = Vector3.zero;
                int lowCount = 0;
                foreach (Vector3 v in vertices)
                {
                    if (v.z >= rearThreshold && v.y <= minY + 0.02f)
                    {
                        lowSum += v;
                        lowCount++;
                    }
                }

                Vector3 low = lowCount > 0 ? lowSum / lowCount : new Vector3(0f, minY, bounds.max.z - extZ * 0.1f);
                grip = new Vector3(-low.x, minY, -low.z);
            }

            Vector3 flash = GodotFlash.TryGetValue(letter, out Vector3 godotFlash)
                ? GodotPointToCleanWeaponFrame(godotFlash)
                : muzzle;

            return new WeaponMarkers { Grip = grip, Muzzle = muzzle, Up = up, Flash = flash };
        }

        public static void BuildWeaponPrefabs()
        {
            foreach (string letter in Letters)
            {
                BuildWeaponPrefab(letter);
            }
        }

        private static void BuildWeaponPrefab(string letter)
        {
            string fbxPath = BlasterModelRoot + "/blaster" + letter + ".fbx";
            Material[] materials = WeaponSlotMaterials[letter].Select(name => Mat("Weapons/Kenney_" + name)).ToArray();

            var root = NewObject("Weapon_" + letter, null, Vector3.zero);

            // Model faces +Z in prefab space; its native FBX pivot offset is removed so markers stay centered.
            var model = AddModel(fbxPath, root.transform, "Model", materials, Vector3.zero, new Vector3(0f, 180f, 0f), Vector3.one);
            if (model != null)
            {
                var animator = model.GetComponent<Animator>();
                if (animator != null)
                {
                    UnityEngine.Object.DestroyImmediate(animator);
                }
            }

            WeaponMarkers markers = ComputeWeaponMarkers(letter);
            GameObject grip = NewObject("Grip", root.transform, markers.Grip);
            GameObject muzzle = NewObject("Muzzle", root.transform, markers.Muzzle);
            GameObject up = NewObject("Up", root.transform, markers.Up);
            GameObject flash = NewObject("Flash", root.transform, markers.Flash);

            // Module 4: typed marker access used by WeaponMount and the hitscan.
            var weaponView = root.AddComponent<WeaponView>();
            weaponView.Configure(grip.transform, muzzle.transform, up.transform, flash.transform);

            SavePrefab(root, WeaponPrefabRoot + "/Weapon_" + letter + ".prefab");
            Debug.Log($"[QBLASTER] Weapon_{letter}: Grip={markers.Grip:F3} Muzzle={markers.Muzzle:F3} Up={markers.Up:F3} Flash={markers.Flash:F3}");
        }

        // ------------------------------------------------------------ characters / mannequins

        public static GameObject AddCharacterModel(Transform parent, string name, Material material, Vector3 localPos, string fbxPath = MannequinModelPath)
        {
            var model = AddModel(fbxPath, parent, name, new[] { material }, localPos, Vector3.zero, Vector3.one);

            // The Blue/Red GLB->FBX conversions carry Rig_Medium = -90 deg X and "root" = +90 deg X
            // (they cancel in the bind pose). The extracted clips key Rig_Medium to identity and never
            // animate "root", so in Play Mode the leftover +90 deg root would lay the skeleton flat along +Z.
            // Keep the prefab's bind-pose transforms intact and normalize both bones at runtime instead
            // (the neutral Mannequin_Medium.fbx has root = identity and needs no fixer).
            Transform skeletonRoot = FindDeepChild(model.transform, "root");
            if (skeletonRoot != null && Quaternion.Angle(skeletonRoot.localRotation, Quaternion.identity) > 0.01f)
            {
                Transform rigRoot = FindDeepChild(model.transform, "Rig_Medium");
                var fixer = model.AddComponent<SkeletonRootFixer>();
                fixer.Configure(rigRoot, skeletonRoot);
            }

            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.sharedMaterial = material;
                renderer.updateWhenOffscreen = false;
            }

            var animator = model.GetComponent<Animator>();
            if (animator == null)
            {
                animator = model.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorControllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return model;
        }

        public static void BuildPlayerPrefab()
        {
            // Module 3 extends the Module 2 player prefab with CharacterController, runtime components and the camera.
            Module3PrefabBuilder.BuildPlayerPrefab();
        }

        public static void BuildMannequinPrefabs()
        {
            Mesh baseMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_MannequinBase", 0.58f, 0.64f, 0.08f, 32);
            Mesh ringMesh = MeshFactory.CreateOrUpdateTorus("Torus_MannequinRing", 0.54f, 0.59f, 32, 8);
            BuildMannequinPrefab("Mannequin_Neutral", "Characters/Mat_Mannequin_Neutral", MannequinModelPath, baseMesh, ringMesh);
            BuildMannequinPrefab("Mannequin_Blue", "Characters/Mat_Mannequin_Blue", MannequinBlueModelPath, baseMesh, ringMesh);
            BuildMannequinPrefab("Mannequin_Red", "Characters/Mat_Mannequin_Red", MannequinRedModelPath, baseMesh, ringMesh);
        }

        private static void BuildMannequinPrefab(string prefabName, string materialPath, string fbxPath, Mesh baseMesh, Mesh ringMesh)
        {
            Material character = Mat(materialPath);
            var root = NewObject("Mannequin", null, Vector3.zero, GameLayers.World);

            AddMesh("Base", root.transform, baseMesh, new Vector3(0f, 0.04f, 0f), Vector3.zero, Vector3.one, Mat("Props/Mat_MannequinBase"));
            AddMesh("Ring", root.transform, ringMesh, new Vector3(0f, 0.085f, 0f), Vector3.zero, Vector3.one, Mat("Props/Mat_MannequinRing"));
            GameObject model = AddCharacterModel(root.transform, "Model", character, new Vector3(0f, 0.08f, 0f), fbxPath);

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 1.155f, 0f);
            capsule.radius = 0.45f;
            capsule.height = 2.15f;
            capsule.direction = 1;

            // Module 5: hit flash overlay (duplicated skinned meshes with a red unlit material) + target logic.
            SkinnedMeshRenderer[] renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var hitFlash = root.AddComponent<HitFlashOverlay>();
            hitFlash.Configure(renderers, null, Mat("Props/Mat_HitFlashMannequin"));
            var mannequin = root.AddComponent<Mannequin>();
            mannequin.Configure(Mannequin.DefaultMaxHealth, model, model.GetComponent<Animator>(), hitFlash);

            SavePrefab(root, PropPrefabRoot + "/" + prefabName + ".prefab");
        }

        // ------------------------------------------------------------ wall gun (turret)

        public static void BuildWallGunPrefab()
        {
            Material metal = Mat("Props/Mat_TurretMetal");
            Material dark = Mat("Props/Mat_TurretDark");
            Material glow = Mat("Props/Mat_TurretGlow");
            Mesh barrelMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_TurretBarrel", 0.055f, 0.075f, 0.92f, 16);

            var root = NewObject("WallGun", null, Vector3.zero);

            AddPrimitive(PrimitiveType.Cube, "Mount", root.transform, new Vector3(0.95f, 0.62f, 0.22f), Vector3.zero, Vector3.zero, metal);
            AddPrimitive(PrimitiveType.Cube, "MountTrim", root.transform, new Vector3(0.07f, 0.035f, 0.62f), new Vector3(0f, -0.21f, 0.12f), Vector3.zero, glow);

            var aim = NewObject("Aim", root.transform, new Vector3(0f, 0f, 0.2f));
            AddPrimitive(PrimitiveType.Sphere, "Joint", aim.transform, new Vector3(0.38f, 0.38f, 0.38f), Vector3.zero, Vector3.zero, dark);
            AddPrimitive(PrimitiveType.Cube, "Body", aim.transform, new Vector3(0.36f, 0.28f, 0.82f), new Vector3(0f, 0f, 0.45f), Vector3.zero, metal);
            AddPrimitive(PrimitiveType.Cube, "Strip", aim.transform, new Vector3(0.07f, 0.035f, 0.62f), new Vector3(0f, 0.16f, 0.45f), Vector3.zero, glow);
            AddMesh("Barrel", aim.transform, barrelMesh, new Vector3(0f, 0.02f, 1.08f), new Vector3(90f, 0f, 0f), Vector3.one, metal);
            // Built-in cylinder: 1 m diameter, 2 m tall -> scale (0.26, 0.1, 0.26) gives r = 0.13, length = 0.2 along Z.
            AddPrimitive(PrimitiveType.Cylinder, "Drum", aim.transform, new Vector3(0.26f, 0.1f, 0.26f), new Vector3(0f, -0.19f, 0.42f), new Vector3(90f, 0f, 0f), dark);
            AddPrimitive(PrimitiveType.Sphere, "Eye", aim.transform, new Vector3(0.13f, 0.13f, 0.13f), new Vector3(0f, 0.19f, 0.62f), Vector3.zero, glow);
            AddPointLight("EyeLight", aim.transform, new Vector3(0f, 0.19f, 0.66f), new Color(1f, 0.2f, 0.1f), 0.7f, 1.6f);
            NewObject("Muzzle", aim.transform, new Vector3(0f, 0.02f, 1.56f));
            AddPointLight("MuzzleLight", aim.transform, new Vector3(0f, 0.02f, 1.56f), new Color(1f, 0.3f, 0.12f), 0f, 3f);

            // Module 5: wall-mounted sentry logic (auto-resolves Aim/Muzzle/MuzzleLight in Awake).
            root.AddComponent<WallGun>();

            SavePrefab(root, PropPrefabRoot + "/WallGun.prefab");
        }

        // ------------------------------------------------------------ pickups

        public static void BuildPickupPrefabs()
        {
            Mesh padMesh = MeshFactory.CreateOrUpdateCylinder("Cylinder_PickupPad", 0.9f, 0.9f, 0.08f, 32);
            Mesh ringMesh = MeshFactory.CreateOrUpdateTorus("Torus_PickupRing", 0.82f, 0.92f, 32, 8);
            BuildPickupPrefab("WeaponPickup_A", "A", "a", padMesh, ringMesh, Mat("Props/Mat_PickupGlowA"), new Color(0.25f, 0.8f, 1f), new Color(0.45f, 0.9f, 1f));
            BuildPickupPrefab("WeaponPickup_C", "C", "c", padMesh, ringMesh, Mat("Props/Mat_PickupGlowC"), new Color(0.3f, 1f, 0.45f), new Color(0.45f, 1f, 0.58f));
        }

        private static void BuildPickupPrefab(string prefabName, string labelText, string weaponLetter, Mesh padMesh, Mesh ringMesh, Material glowMaterial, Color lightColor, Color labelColor)
        {
            var root = NewObject(prefabName, null, Vector3.zero, GameLayers.Pickup);

            // Godot: Area3D with CylinderShape3D (height 2, radius 0.9) at (0,1,0), mask = Player.
            // Unity has no cylinder trigger shape; a capsule trigger of the same radius/height is the closest fit.
            var trigger = root.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1f, 0f);
            trigger.radius = 0.9f;
            trigger.height = 2f;
            trigger.direction = 1;

            var visual = NewObject("Visual", root.transform, Vector3.zero);
            AddMesh("Pad", visual.transform, padMesh, new Vector3(0f, 0.04f, 0f), Vector3.zero, Vector3.one, Mat("Props/Mat_PickupPad"));
            AddMesh("Ring", visual.transform, ringMesh, new Vector3(0f, 0.1f, 0f), Vector3.zero, Vector3.one, glowMaterial);

            var gunPivot = NewObject("GunPivot", visual.transform, new Vector3(0f, 1f, 0f));
            // Weapon prefab is centered (barrel +Z); scale 2 like the Godot pickup scene. Parent the FBX directly
            // so the pickup visual stays lightweight (no markers / animator).
            string fbxPath = BlasterModelRoot + "/blaster" + weaponLetter.ToUpperInvariant() + ".fbx";
            Material[] weaponMats = WeaponSlotMaterials[weaponLetter.ToUpperInvariant()].Select(name => Mat("Weapons/Kenney_" + name)).ToArray();
            AddModel(fbxPath, gunPivot.transform, "GunModel", weaponMats, Vector3.zero, new Vector3(0f, 180f, 0f), Vector3.one * 2f);

            TextMeshPro label = AddWorldLabel("Label" + labelText, visual.transform, labelText, 8f, 0.62f, labelColor, new Color(0.01f, 0.03f, 0.05f, 0.9f), new Vector3(0f, 1.65f, 0f), LoadFont("LilitaOne"));

            GameObject light = AddPointLight("Light", visual.transform, new Vector3(0f, 1.2f, 0f), lightColor, 1.2f, 3.5f);

            // Module 5: arena pickup logic (spin/bob, 8 s respawn, 30 rounds).
            var pickup = root.AddComponent<WeaponPickup>();
            pickup.Configure(weaponLetter, WeaponPickup.DefaultAmmo, WeaponPickup.DefaultRespawnTime, WeaponPickup.DefaultSpinSpeed, WeaponPickup.DefaultBobHeight, gunPivot.transform, label.gameObject, light);

            SavePrefab(root, PropPrefabRoot + "/" + prefabName + ".prefab");
        }

        // ------------------------------------------------------------ arsenal target

        public static void BuildArsenalTargetPrefab()
        {
            var root = NewObject("Target", null, Vector3.zero, GameLayers.World);

            var box = root.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(2f, 2f, 0.3f);

            var visual = NewObject("Visual", root.transform, Vector3.zero);
            AddModel(BitsModelRoot + "/target_wall_large_A.fbx", visual.transform, "Model", new[] { Mat("Environment/Mat_PrototypeBits") }, Vector3.zero, Vector3.zero, Vector3.one);

            TextMeshPro healthLabel = AddWorldLabel("HealthLabel", root.transform, "01  //  100 HP", 4f, 0.55f, new Color(0.55f, 1f, 0.62f), new Color(0.01f, 0.03f, 0.05f, 0.95f), new Vector3(0f, 1.36f, 0.15f), LoadFont("RussoOne"));

            // Module 5: target logic + hit flash overlay for the static target-wall mesh.
            MeshRenderer[] targetMeshes = visual.GetComponentsInChildren<MeshRenderer>(true);
            var hitFlash = root.AddComponent<HitFlashOverlay>();
            hitFlash.Configure(null, targetMeshes, Mat("Props/Mat_HitFlashTarget"));
            var arsenalTarget = root.AddComponent<ArsenalTarget>();
            arsenalTarget.Configure(healthLabel, visual, box, hitFlash, 1);

            SavePrefab(root, PropPrefabRoot + "/ArsenalTarget.prefab");
        }

        // ------------------------------------------------------------ misc

        public static Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
        }
    }
}
