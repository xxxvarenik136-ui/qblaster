using QBLASTER.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace QBLASTER.Effects
{
    /// <summary>
    /// Player-held muzzle flash (Migration.md 6.3, Godot player.gd _setup_muzzle_flash):
    /// a world-size-independent glow sphere + point light visible for 0.05 s, and the 8-frame 60 fps
    /// Flame sprite that plays its full 0.133 s. The visual rig follows the current weapon's Flash
    /// marker (falling back to Muzzle) without reparenting into the weapon prefab, so the world scale
    /// stays 1 even at WeaponScale 1.35 and a weapon swap can never destroy the rig.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public sealed class PlayerMuzzleFlash : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerWeaponController weapons;

        private PlayerCamera _cameraRig;
        private EffectService _service;
        private Transform _pivot;
        private Transform _glow;
        private Transform _flame;
        private MeshRenderer _glowRenderer;
        private MeshRenderer _flameRenderer;
        private Light _glowLight;
        private Transform _marker;
        private Transform _weaponRoot;

        private float _markerScale = 1f;
        private float _glowRemaining;
        private float _flameElapsed;
        private int _frame = -1;
        private bool _built;
        private float _lastRollDegrees;

        public int PlayCount { get; private set; }
        public bool IsBuilt => _built;
        public Transform CurrentMarker => _marker;
        public Transform Pivot => _pivot;
        public Transform GlowTransform => _glow;
        public Transform FlameTransform => _flame;
        public MeshRenderer GlowRenderer => _glowRenderer;
        public MeshRenderer FlameRenderer => _flameRenderer;
        public Light GlowLight => _glowLight;
        public bool GlowVisible => _glowRenderer != null && _glowRenderer.enabled;
        public bool FlameVisible => _flameRenderer != null && _flameRenderer.enabled;
        public int FlameFrame => _frame;
        public float GlowRemaining => _glowRemaining;
        public float FlameElapsed => _flameElapsed;
        public float MarkerScale => _markerScale;
        public float FlameWorldSize => _flame != null ? _flame.lossyScale.x : 0f;
        public float FlameRollDegrees => _lastRollDegrees;

        public void Configure(PlayerController playerController, PlayerWeaponController weaponController)
        {
            player = playerController;
            weapons = weaponController;
        }

        private void Awake()
        {
            if (player == null)
            {
                player = GetComponent<PlayerController>();
            }

            if (weapons == null)
            {
                weapons = GetComponent<PlayerWeaponController>();
            }

            if (player != null)
            {
                _cameraRig = player.CameraRig;
            }

            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_built)
            {
                return;
            }

            _service = EffectService.Instance;
            if (_service == null)
            {
                Debug.LogWarning("[PlayerMuzzleFlash] EffectService is not available; muzzle flash visuals are disabled.");
                return;
            }

            var pivotObject = new GameObject("MuzzleFlashPivot");
            _pivot = pivotObject.transform;
            _pivot.SetParent(transform, false);

            var glowObject = new GameObject("Glow");
            _glow = glowObject.transform;
            _glow.SetParent(_pivot, false);
            glowObject.AddComponent<MeshFilter>().sharedMesh = EffectMeshes.Sphere;
            _glowRenderer = glowObject.AddComponent<MeshRenderer>();
            _glowRenderer.sharedMaterial = _service.GetOpaqueUnlitMaterial(EffectTuning.PlayerMuzzleGlowColor);
            _glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _glowRenderer.receiveShadows = false;
            _glowRenderer.enabled = false;
            _glow.localScale = Vector3.one * (EffectTuning.PlayerMuzzleGlowRadius * 2f);

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(_glow, false);
            _glowLight = lightObject.AddComponent<Light>();
            _glowLight.type = LightType.Point;
            _glowLight.color = EffectTuning.PlayerMuzzleLightColor;
            _glowLight.intensity = EffectTuning.PlayerMuzzleLightEnergy;
            _glowLight.range = EffectTuning.PlayerMuzzleLightRange;
            _glowLight.shadows = LightShadows.None;
            _glowLight.enabled = false;

            var flameObject = new GameObject("Flame");
            _flame = flameObject.transform;
            _flame.SetParent(_pivot, false);
            flameObject.AddComponent<MeshFilter>().sharedMesh = EffectMeshes.Quad;
            _flameRenderer = flameObject.AddComponent<MeshRenderer>();
            _flameRenderer.sharedMaterial = _service.SheetMaterial;
            _flameRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _flameRenderer.receiveShadows = false;
            _flameRenderer.enabled = false;
            _flame.localScale = Vector3.one * (EffectTuning.MuzzleFlashFramePixels * EffectTuning.MuzzleFlashPixelSize);

            _built = true;
        }

        /// <summary>Starts (or restarts) the flash at the weapon's flash marker for a fired shot.</summary>
        public void Play(Transform marker, Transform weaponRoot)
        {
            EnsureBuilt();
            if (!_built || marker == null)
            {
                return;
            }

            _marker = marker;
            _weaponRoot = weaponRoot != null ? weaponRoot : marker;
            PlayCount++;
            _markerScale = Mathf.Max(Mathf.Abs(_marker.lossyScale.x), 0.001f);
            SyncRig();
            _glowRemaining = EffectTuning.PlayerMuzzleGlowVisibleTime;
            _glowRenderer.enabled = true;
            _glowLight.enabled = true;
            _glowLight.intensity = EffectTuning.PlayerMuzzleLightEnergy;
            _flameElapsed = 0f;
            _frame = -1;
            ApplyFrame(0);
            _flameRenderer.enabled = true;
            OrientFlame();
        }

        /// <summary>Stops and hides both glow and flame without touching the marker reference.</summary>
        public void Hide()
        {
            _glowRemaining = 0f;
            _flameElapsed = 0f;
            _frame = -1;
            if (_glowRenderer != null)
            {
                _glowRenderer.enabled = false;
            }

            if (_flameRenderer != null)
            {
                _flameRenderer.enabled = false;
            }

            if (_glowLight != null)
            {
                _glowLight.enabled = false;
                _glowLight.intensity = 0f;
            }
        }

        private void OnDisable()
        {
            Hide();
        }

        private void LateUpdate()
        {
            if (!_built || _marker == null)
            {
                return;
            }

            if (!_glowRenderer.enabled && !_flameRenderer.enabled)
            {
                return;
            }

            float dt = Time.deltaTime;
            SyncRig();

            if (_glowRenderer.enabled)
            {
                _glowRemaining = Mathf.Max(_glowRemaining - dt, 0f);
                if (_glowRemaining <= 0f)
                {
                    _glowRenderer.enabled = false;
                    _glowLight.enabled = false;
                    _glowLight.intensity = 0f;
                }
            }

            if (_flameRenderer.enabled)
            {
                _flameElapsed += dt;
                int index = Mathf.FloorToInt(_flameElapsed * EffectTuning.SpriteFps);
                if (index >= EffectTuning.MuzzleFlashFrames)
                {
                    _flameRenderer.enabled = false;
                    _frame = -1;
                    return;
                }

                if (index != _frame)
                {
                    ApplyFrame(index);
                }

                OrientFlame();
            }
        }

        private void SyncRig()
        {
            if (_marker == null || _pivot == null || _glow == null || _flame == null)
            {
                return;
            }

            _markerScale = Mathf.Max(Mathf.Abs(_marker.lossyScale.x), 0.001f);
            float parentScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), 0.001f);
            _pivot.localScale = Vector3.one / parentScale;
            _pivot.position = _marker.position + _marker.forward * (EffectTuning.PlayerMuzzlePivotOffset * _markerScale);
            _pivot.rotation = _marker.rotation;
            // Glow sphere sits exactly on the marker (Godot sets _muzzle_flash.global_position = marker.global_position).
            _glow.localPosition = new Vector3(0f, 0f, -EffectTuning.PlayerMuzzlePivotOffset * _markerScale);
            _flame.localPosition = Vector3.zero;
            _glow.localScale = Vector3.one * (EffectTuning.PlayerMuzzleGlowRadius * 2f);
            _flame.localScale = Vector3.one * (EffectTuning.MuzzleFlashFramePixels * EffectTuning.MuzzleFlashPixelSize);
        }

        private void ApplyFrame(int index)
        {
            if (_service == null || _flameRenderer == null)
            {
                return;
            }

            _frame = index;
            _service.ApplySheetFrame(
                _flameRenderer,
                _service.MuzzleFlashSheet,
                EffectTuning.MuzzleFlashColumns,
                EffectTuning.MuzzleFlashRows,
                index);
        }

        private void OrientFlame()
        {
            if (_flame == null || _marker == null)
            {
                return;
            }

            Camera cam = _cameraRig != null && _cameraRig.GameplayCamera != null
                ? _cameraRig.GameplayCamera
                : Camera.main;
            if (cam == null)
            {
                return;
            }

            Transform camTransform = cam.transform;
            Vector3 barrel = _weaponRoot != null ? _weaponRoot.forward : _marker.forward;
            Vector3 camForward = camTransform.forward;
            Vector3 projected = barrel - camForward * Vector3.Dot(barrel, camForward);
            float rollDegrees = 0f;
            if (projected.sqrMagnitude > 0.0001f)
            {
                projected.Normalize();
                rollDegrees = Mathf.Atan2(Vector3.Dot(projected, camTransform.up), Vector3.Dot(projected, camTransform.right)) * Mathf.Rad2Deg;
            }

            _lastRollDegrees = rollDegrees;
            _flame.rotation = camTransform.rotation * Quaternion.AngleAxis(rollDegrees, Vector3.forward);
        }
    }
}
