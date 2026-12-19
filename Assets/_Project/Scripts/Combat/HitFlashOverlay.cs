using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.Combat
{
    /// <summary>
    /// Unity replacement for Godot's material_overlay hit flash: duplicates the target's meshes as
    /// overlay renderers using a shared transparent red unlit material and toggles them on for 0.1 s.
    /// Works for skinned mannequins (copies bones/mesh) and static arsenal targets (copies mesh).
    /// </summary>
    public sealed class HitFlashOverlay : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer[] skinnedSources;
        [SerializeField] private MeshRenderer[] meshSources;
        [SerializeField] private Material overlayMaterial;

        private readonly List<Renderer> _overlays = new List<Renderer>();
        private float _flashLeft;
        private bool _built;

        public float FlashRemaining => _flashLeft;
        public bool IsFlashing => _flashLeft > 0f;
        public Material OverlayMaterial => overlayMaterial;
        public int SkinnedSourceCount => skinnedSources != null ? skinnedSources.Length : 0;
        public int MeshSourceCount => meshSources != null ? meshSources.Length : 0;
        public int OverlayCount
        {
            get
            {
                BuildIfNeeded();
                return _overlays.Count;
            }
        }

        public void Configure(SkinnedMeshRenderer[] skinned, MeshRenderer[] meshes, Material material)
        {
            skinnedSources = skinned;
            meshSources = meshes;
            overlayMaterial = material;
        }

        private void Awake()
        {
            BuildIfNeeded();
        }

        public void BuildIfNeeded()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            if (skinnedSources != null)
            {
                for (int i = 0; i < skinnedSources.Length; i++)
                {
                    BuildSkinnedOverlay(skinnedSources[i], i);
                }
            }

            if (meshSources != null)
            {
                for (int i = 0; i < meshSources.Length; i++)
                {
                    BuildMeshOverlay(meshSources[i], i);
                }
            }
        }

        private void BuildSkinnedOverlay(SkinnedMeshRenderer source, int index)
        {
            if (source == null || source.sharedMesh == null)
            {
                return;
            }

            var go = new GameObject("HitFlash_" + index);
            go.layer = source.gameObject.layer;
            go.transform.SetParent(source.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var overlay = go.AddComponent<SkinnedMeshRenderer>();
            overlay.sharedMesh = source.sharedMesh;
            overlay.bones = source.bones;
            overlay.rootBone = source.rootBone;
            overlay.localBounds = source.localBounds;
            overlay.updateWhenOffscreen = false;
            overlay.sharedMaterial = overlayMaterial;
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.receiveShadows = false;
            overlay.enabled = false;
            _overlays.Add(overlay);
        }

        private void BuildMeshOverlay(MeshRenderer source, int index)
        {
            if (source == null)
            {
                return;
            }

            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            if (sourceFilter == null || sourceFilter.sharedMesh == null)
            {
                return;
            }

            var go = new GameObject("HitFlash_" + index);
            go.layer = source.gameObject.layer;
            go.transform.SetParent(source.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = sourceFilter.sharedMesh;
            var overlay = go.AddComponent<MeshRenderer>();
            overlay.sharedMaterial = overlayMaterial;
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.receiveShadows = false;
            overlay.enabled = false;
            _overlays.Add(overlay);
        }

        public void Flash(float seconds = 0.1f)
        {
            BuildIfNeeded();
            _flashLeft = Mathf.Max(_flashLeft, seconds);
            SetOverlaysEnabled(true);
        }

        public void Clear()
        {
            _flashLeft = 0f;
            SetOverlaysEnabled(false);
        }

        private void SetOverlaysEnabled(bool enabled)
        {
            for (int i = 0; i < _overlays.Count; i++)
            {
                if (_overlays[i] != null)
                {
                    _overlays[i].enabled = enabled;
                }
            }
        }

        private void Update()
        {
            if (_flashLeft <= 0f)
            {
                return;
            }

            _flashLeft -= Time.deltaTime;
            if (_flashLeft <= 0f)
            {
                _flashLeft = 0f;
                SetOverlaysEnabled(false);
            }
        }
    }
}
