using System.Collections.Generic;
using System.IO;
using QBLASTER.Effects;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Renders documentation/verification previews for Module 2 content to Docs/Previews.
    /// Runs in the editor (batch or interactive) with camera.Render() into a RenderTexture.
    /// </summary>
    public static class Module2PreviewBuilder
    {
        public static string PreviewDir => Path.Combine(Directory.GetCurrentDirectory(), "Docs", "Previews");

        [MenuItem("QBLASTER/Dev/Render Module 2 Previews")]
        public static void RenderAll()
        {
            Directory.CreateDirectory(PreviewDir);
            Directory.CreateDirectory(Path.Combine(PreviewDir, "weapons"));

            RenderShowcase();

            foreach (string letter in Module2PrefabBuilder.Letters)
            {
                RenderWeapon(letter);
            }

            RenderCharacters();
            RenderProps();
            Debug.Log("[QBLASTER] Module 2 previews rendered to " + PreviewDir);
        }

        public static void RenderShowcase()
        {
            EditorSceneManager.OpenScene(Module2ArenaBuilder.ShowcaseScenePath, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[QBLASTER] Showcase scene has no MainCamera.");
                return;
            }

            RenderCamera(cam, Path.Combine(PreviewDir, "module2_showcase.png"), 1280, 720);
        }

        public static void RenderWeapon(string letter)
        {
            Camera cam = SetupPreviewScene(28f, new Color(0.045f, 0.055f, 0.075f, 1f), 0.35f, 0.42f, 0.5f, null);
            string prefabPath = Module2PrefabBuilder.WeaponPrefabRoot + "/Weapon_" + letter + ".prefab";
            var weapon = Module2PrefabBuilder.InstantiatePrefab(prefabPath, null, Vector3.zero, Vector3.zero);
            weapon.name = "Weapon_" + letter;

            // Marker spheres: Grip = green, Muzzle = red, Up = blue, Flash = yellow.
            Material green = AssetDatabase.LoadAssetAtPath<Material>(Module2PrefabBuilder.MaterialRoot + "/Dev/Axis_Y_Green.mat");
            Material red = AssetDatabase.LoadAssetAtPath<Material>(Module2PrefabBuilder.MaterialRoot + "/Dev/Axis_X_Red.mat");
            Material blue = AssetDatabase.LoadAssetAtPath<Material>(Module2PrefabBuilder.MaterialRoot + "/Dev/Axis_Z_Blue.mat");
            Material yellow = MaterialFactory.CreateOrUpdateUnlit(Module2PrefabBuilder.MaterialRoot + "/Dev/Marker_Yellow.mat", new Color(1f, 0.85f, 0.1f), new Color(1f, 0.85f, 0.1f), 1.5f);
            AddMarker(weapon.transform, "Grip", green, 0.018f);
            AddMarker(weapon.transform, "Muzzle", red, 0.018f);
            AddMarker(weapon.transform, "Up", blue, 0.018f);
            AddMarker(weapon.transform, "Flash", yellow, 0.012f);

            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 0.4f);
            bool hasBounds = false;
            foreach (Renderer r in weapon.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("Marker")) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; } else bounds.Encapsulate(r.bounds);
            }

            Vector3 center = bounds.center;
            float distance = Mathf.Max(0.65f, bounds.size.magnitude * 1.28f);
            Vector3 direction = new Vector3(0.95f, 0.55f, 1.0f).normalized;
            cam.transform.position = center + direction * distance;
            cam.transform.LookAt(center);
            cam.nearClipPlane = 0.02f;
            RenderCamera(cam, Path.Combine(PreviewDir, "weapons", "weapon_" + letter + ".png"), 640, 480);
        }

        private static void AddMarker(Transform weaponRoot, string markerName, Material material, float radius)
        {
            Transform marker = weaponRoot.Find(markerName);
            if (marker == null)
            {
                return;
            }

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.name = "Marker_" + markerName;
            sphere.transform.SetParent(marker, false);
            sphere.transform.localScale = Vector3.one * radius;
            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        public static void RenderCharacters()
        {
            Material ground = Module2PrefabBuilder.Mat("Dev/Dev_Floor");
            Camera cam = SetupPreviewScene(38f, new Color(0.045f, 0.055f, 0.075f, 1f), 0.38f, 0.44f, 0.52f, ground);
            string props = Module2PrefabBuilder.PropPrefabRoot;
            // Team colour lives in the mesh UVs (GLB variants converted to FBX), the palette texture is shared.
            Module2PrefabBuilder.InstantiatePrefab(props + "/Mannequin_Neutral.prefab", null, new Vector3(2.4f, 0f, 0f), Vector3.zero);
            Module2PrefabBuilder.InstantiatePrefab(props + "/Mannequin_Blue.prefab", null, new Vector3(0.8f, 0f, 0f), Vector3.zero);
            Module2PrefabBuilder.InstantiatePrefab(props + "/Mannequin_Red.prefab", null, new Vector3(-0.8f, 0f, 0f), Vector3.zero);
            Module2PrefabBuilder.InstantiatePrefab(Module2PrefabBuilder.CharacterPrefabRoot + "/Player.prefab", null, new Vector3(-2.4f, 0f, 0f), Vector3.zero);
            ForceTmpUpdate();
            cam.transform.position = new Vector3(0f, 1.55f, 6.6f);
            cam.transform.LookAt(new Vector3(0f, 1.0f, 0f));
            RenderCamera(cam, Path.Combine(PreviewDir, "module2_characters.png"), 1280, 720);
        }

        public static void RenderProps()
        {
            Material ground = Module2PrefabBuilder.Mat("Dev/Dev_Floor");
            Camera cam = SetupPreviewScene(42f, new Color(0.045f, 0.055f, 0.075f, 1f), 0.42f, 0.48f, 0.56f, ground);
            string props = Module2PrefabBuilder.PropPrefabRoot;
            Module2PrefabBuilder.InstantiatePrefab(props + "/WeaponPickup_A.prefab", null, new Vector3(-1.15f, 0f, 0.9f), Vector3.zero);
            Module2PrefabBuilder.InstantiatePrefab(props + "/WeaponPickup_C.prefab", null, new Vector3(1.15f, 0f, 0.9f), Vector3.zero);
            Module2PrefabBuilder.InstantiatePrefab(props + "/WallGun.prefab", null, new Vector3(-2.9f, 1.45f, -0.2f), new Vector3(0f, 62f, 0f));
            Module2PrefabBuilder.InstantiatePrefab(props + "/ArsenalTarget.prefab", null, new Vector3(2.45f, 1.95f, 1.4f), Vector3.zero);
            ForceTmpUpdate();
            cam.transform.position = new Vector3(0f, 2.3f, 7.2f);
            cam.transform.LookAt(new Vector3(0f, 1.2f, 0.2f));
            RenderCamera(cam, Path.Combine(PreviewDir, "module2_props.png"), 1280, 720);
        }

        // ------------------------------------------------------------ helpers

        private static Camera SetupPreviewScene(float fov, Color background, float ambientR, float ambientG, float ambientB, Material groundMaterial)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(ambientR, ambientG, ambientB, 1f);
            RenderSettings.fog = false;

            var lightGo = new GameObject("Sun");
            lightGo.transform.rotation = Quaternion.Euler(42f, 32f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.84f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;

            if (groundMaterial != null)
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(ground.GetComponent<Collider>());
                ground.name = "PreviewGround";
                ground.transform.position = new Vector3(0f, -0.25f, 0f);
                ground.transform.localScale = new Vector3(40f, 0.5f, 40f);
                ground.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;
            }

            var camGo = new GameObject("PreviewCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            cam.allowHDR = false;
            return cam;
        }

        private static void ForceTmpUpdate()
        {
            // Billboard runs in LateUpdate at runtime; in edit-mode previews orient labels to the camera manually.
            Camera cam = Camera.main;
            if (cam != null)
            {
                foreach (Billboard billboard in Object.FindObjectsByType<Billboard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    billboard.transform.rotation = Billboard.RotationFor(cam);
                }
            }

            foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                text.ForceMeshUpdate();
            }
        }

        private static void RenderCamera(Camera cam, string outputPath, int width, int height)
        {
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            RenderTexture previousTarget = cam.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = previousActive;
            cam.targetTexture = previousTarget;
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllBytes(outputPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
