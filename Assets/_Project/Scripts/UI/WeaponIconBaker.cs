using System.Collections.Generic;
using QBLASTER.Weapons;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace QBLASTER.UI
{
    /// <summary>
    /// Bakes the 8 hotbar weapon icons once (Migration.md 7.4): each weapon prefab is rendered in an
    /// isolated orthographic preview camera into a transparent 192x192 RenderTexture, copied to a
    /// Texture2D, then all temporary objects are destroyed. Results are cached by weapon id so the
    /// hotbar never keeps sub-viewports or renders icons every frame.
    /// </summary>
    public static class WeaponIconBaker
    {
        public const int Resolution = 192;
        public const float IconMargin = 1.14f;
        public const int PreviewLayer = 31;

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static int BakeCount { get; private set; }

        public static Texture2D[] BakeAll(WeaponInventory inventory)
        {
            var result = new Texture2D[WeaponHotbarMath.SlotCount];
            if (inventory == null)
            {
                return result;
            }

            IReadOnlyList<WeaponSlot> slots = inventory.Slots;
            for (int i = 0; i < result.Length && i < slots.Count; i++)
            {
                WeaponDefinition definition = slots[i] != null ? slots[i].Definition : null;
                if (definition == null || definition.prefab == null)
                {
                    continue;
                }

                string key = string.IsNullOrEmpty(definition.id) ? definition.prefab.name : definition.id;
                if (Cache.TryGetValue(key, out Texture2D cached) && cached != null)
                {
                    result[i] = cached;
                    continue;
                }

                Texture2D texture = Bake(definition.prefab, key);
                if (texture != null)
                {
                    Cache[key] = texture;
                    result[i] = texture;
                    BakeCount++;
                }
            }

            return result;
        }

        public static Texture2D Bake(WeaponView prefab, string cacheKey = null)
        {
            if (prefab == null)
            {
                return null;
            }

            return Render(prefab);
        }

        public static void ClearCacheForTests()
        {
            foreach (Texture2D texture in Cache.Values)
            {
                if (texture != null)
                {
                    DestroyObject(texture);
                }
            }

            Cache.Clear();
            BakeCount = 0;
        }

        private static Texture2D Render(WeaponView prefab)
        {
            RenderSettingsSnapshot snapshot = RenderSettingsSnapshot.Capture();
            GameObject root = null;
            GameObject cameraObject = null;
            GameObject keyLightObject = null;
            GameObject rimLightObject = null;
            RenderTexture renderTexture = null;
            Texture2D texture = null;
            try
            {
                root = new GameObject("WeaponIconPreviewRoot");
                root.layer = PreviewLayer;
                WeaponView instance = Object.Instantiate(prefab, root.transform, false);
                instance.name = prefab.name + "_IconInstance";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                SetLayerRecursive(instance.gameObject, PreviewLayer);

                if (!TryComputeBounds(instance.transform, out Bounds bounds))
                {
                    return null;
                }

                Vector3 center = bounds.center;
                float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (maxDim < 0.001f)
                {
                    maxDim = 1f;
                }

                Vector3 eyeDirection = new Vector3(1f, 0.5f, 0.3f).normalized;
                Vector3 cameraPosition = center + eyeDirection * (maxDim * 4f);

                cameraObject = new GameObject("WeaponIconPreviewCamera");
                cameraObject.layer = PreviewLayer;
                cameraObject.transform.position = cameraPosition;
                cameraObject.transform.rotation = Quaternion.LookRotation((center - cameraPosition).normalized, Vector3.up);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 1000f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.cullingMask = 1 << PreviewLayer;
                camera.enabled = false;
                UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
                cameraData.renderPostProcessing = false;
                cameraData.renderShadows = false;
                cameraData.requiresColorTexture = false;
                cameraData.requiresDepthTexture = false;

                keyLightObject = CreateDirectionalLight("WeaponIconKeyLight", Quaternion.Euler(-42f, -35f, 0f), new Color(0.92f, 0.96f, 1f), 1.5f);
                rimLightObject = CreateDirectionalLight("WeaponIconRimLight", Quaternion.Euler(-12f, 150f, 0f), new Color(0.35f, 0.65f, 1f), 0.8f);

                // Fit the orthographic frame to the projected AABB, margin 1.14.
                Matrix4x4 worldToCamera = camera.transform.worldToLocalMatrix;
                float extentX = 0f;
                float extentY = 0f;
                Vector3 min = bounds.min;
                Vector3 max = bounds.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? min.x : max.x,
                        (corner & 2) == 0 ? min.y : max.y,
                        (corner & 4) == 0 ? min.z : max.z);
                    Vector3 projected = worldToCamera.MultiplyPoint3x4(point);
                    extentX = Mathf.Max(extentX, Mathf.Abs(projected.x));
                    extentY = Mathf.Max(extentY, Mathf.Abs(projected.y));
                }

                camera.orthographicSize = Mathf.Max(extentX, extentY) * IconMargin;

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.72f * 0.75f, 0.8f * 0.75f, 0.9f * 0.75f, 1f);
                RenderSettings.skybox = null;
                RenderSettings.fog = false;

                renderTexture = new RenderTexture(Resolution, Resolution, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
                {
                    name = "WeaponIconPreviewRT",
                    antiAliasing = 1,
                    useMipMap = false,
                };
                renderTexture.Create();
                camera.targetTexture = renderTexture;
                camera.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = renderTexture;
                texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false, false)
                {
                    name = "WeaponIcon_" + prefab.name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                texture.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0, false);
                texture.Apply(false, false);
                RenderTexture.active = previous;
                camera.targetTexture = null;
                return texture;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[WeaponIconBaker] Failed to bake icon for " + prefab.name + ": " + exception.Message);
                if (texture != null)
                {
                    DestroyObject(texture);
                }

                return null;
            }
            finally
            {
                if (cameraObject != null)
                {
                    DestroyObject(cameraObject);
                }

                if (keyLightObject != null)
                {
                    DestroyObject(keyLightObject);
                }

                if (rimLightObject != null)
                {
                    DestroyObject(rimLightObject);
                }

                if (root != null)
                {
                    DestroyObject(root);
                }

                if (renderTexture != null)
                {
                    DestroyObject(renderTexture);
                }

                snapshot.Restore();
            }
        }

        private static GameObject CreateDirectionalLight(string name, Quaternion rotation, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.rotation = rotation;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return go;
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }

        private static bool TryComputeBounds(Transform root, out Bounds bounds)
        {
            bool has = false;
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                Bounds localBounds = mesh.bounds;
                Matrix4x4 matrix = filters[i].transform.localToWorldMatrix;
                Vector3 min = localBounds.min;
                Vector3 max = localBounds.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? min.x : max.x,
                        (corner & 2) == 0 ? min.y : max.y,
                        (corner & 4) == 0 ? min.z : max.z);
                    Vector3 world = matrix.MultiplyPoint3x4(point);
                    if (!has)
                    {
                        bounds = new Bounds(world, Vector3.zero);
                        has = true;
                    }
                    else
                    {
                        bounds.Encapsulate(world);
                    }
                }
            }

            return has;
        }

        private static void DestroyObject(Object target)
        {
            if (target == null)
            {
                return;
            }

            // Synchronous cleanup: deferred Destroy would leave earlier preview roots on the preview
            // layer until the end of the frame, so the next icon's camera would render them too.
            if (target is RenderTexture renderTexture)
            {
                renderTexture.Release();
            }

            Object.DestroyImmediate(target);
        }

        private readonly struct RenderSettingsSnapshot
        {
            private readonly AmbientMode _ambientMode;
            private readonly Color _ambientLight;
            private readonly Material _skybox;
            private readonly bool _fog;

            private RenderSettingsSnapshot(AmbientMode ambientMode, Color ambientLight, Material skybox, bool fog)
            {
                _ambientMode = ambientMode;
                _ambientLight = ambientLight;
                _skybox = skybox;
                _fog = fog;
            }

            public static RenderSettingsSnapshot Capture()
            {
                return new RenderSettingsSnapshot(RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.skybox, RenderSettings.fog);
            }

            public void Restore()
            {
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.ambientLight = _ambientLight;
                RenderSettings.skybox = _skybox;
                RenderSettings.fog = _fog;
            }
        }
    }
}
