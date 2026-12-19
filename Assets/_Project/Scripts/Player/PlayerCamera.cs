using QBLASTER.Core;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Third-person camera rig living on the player's CameraPivot (Migration.md 3.3).
    /// Pitches the pivot, keeps the camera in front of World geometry (SphereCast radius
    /// + backstop ray with margin), ignores the invisible CameraBlocker layer so jumping and
    /// looking down never collapse the camera into the player, hides the body below 1.5 m,
    /// runs the damage shake and switches to the death camera/listener.
    /// </summary>
    public sealed class PlayerCamera : MonoBehaviour
    {
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private AudioListener gameplayListener;
        [SerializeField] private Camera deathCamera;
        [SerializeField] private AudioListener deathListener;

        private PlayerController _player;

        private float _shakeTime;
        private float _shakePhase;
        private Vector3 _shakeOffset;
        private float _shakeRollDegrees;

        private float _currentSafeFraction = 1f;
        private float _currentDistance;
        private bool _modelHidden;

        public Camera GameplayCamera => gameplayCamera;
        public AudioListener GameplayListener => gameplayListener;
        public Camera DeathCamera => deathCamera;
        public AudioListener DeathListener => deathListener;
        public bool DeathCameraActive => deathCamera != null && deathCamera.enabled;

        public float ShakeTimeRemaining => _shakeTime;
        public Vector3 ShakeOffset => _shakeOffset;
        public float ShakeRollDegrees => _shakeRollDegrees;
        public float CurrentSafeFraction => _currentSafeFraction;
        public float CurrentDistance => _currentDistance;
        public bool ModelHidden => _modelHidden;

        /// <summary>Editor/prefab wiring.</summary>
        public void Configure(Camera gameplayCamera, AudioListener gameplayListener, Camera deathCamera = null, AudioListener deathListener = null)
        {
            this.gameplayCamera = gameplayCamera;
            this.gameplayListener = gameplayListener;
            this.deathCamera = deathCamera;
            this.deathListener = deathListener;
        }

        public void SetDeathCamera(Camera camera, AudioListener listener = null)
        {
            deathCamera = camera;
            deathListener = listener != null ? listener : (camera != null ? camera.GetComponent<AudioListener>() : null);
            if (deathCamera != null && gameplayCamera != null && gameplayCamera.enabled)
            {
                deathCamera.enabled = false;
                if (deathListener != null)
                {
                    deathListener.enabled = false;
                }
            }
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
            if (_player != null)
            {
                _player.Died += HandleDied;
                _player.Respawned += HandleRespawned;
            }

            ConfigureGameplayCamera();
            SetGameplayCameraActive(true);
            SyncPivotToAim();
            ApplyCameraPlacement();
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.Died -= HandleDied;
                _player.Respawned -= HandleRespawned;
            }
        }

        private void ResolveReferences()
        {
            if (_player == null)
            {
                _player = GetComponentInParent<PlayerController>();
            }

            if (gameplayCamera == null)
            {
                gameplayCamera = GetComponentInChildren<Camera>(true);
            }

            if (gameplayListener == null && gameplayCamera != null)
            {
                gameplayListener = gameplayCamera.GetComponent<AudioListener>();
            }

            if (deathCamera != null && deathListener == null)
            {
                deathListener = deathCamera.GetComponent<AudioListener>();
            }
        }

        private void ConfigureGameplayCamera()
        {
            if (gameplayCamera == null)
            {
                return;
            }

            gameplayCamera.fieldOfView = PlayerTuning.CameraFov;
            gameplayCamera.nearClipPlane = PlayerTuning.CameraNear;
            gameplayCamera.farClipPlane = PlayerTuning.CameraFar;
            gameplayCamera.transform.localPosition = PlayerCameraMath.DesiredLocalOffset;
            gameplayCamera.transform.localRotation = Quaternion.identity;
        }

        private void LateUpdate()
        {
            if (_player == null)
            {
                return;
            }

            UpdateShake(Time.deltaTime);
            SyncPivotToAim();
            ApplyCameraPlacement();
        }

        public void ApplyPitchImmediate(float pitchDegrees)
        {
            // Gameplay pitch: positive = up, negative = down. In Unity X rotation positive tilts +Z down.
            transform.localRotation = Quaternion.Euler(-pitchDegrees, 0f, 0f);
        }

        private void SyncPivotToAim()
        {
            if (_player != null)
            {
                ApplyPitchImmediate(_player.AimPitchDegrees);
            }
        }

        /// <summary>Recomputes the camera pose right now (LateUpdate does this every frame).</summary>
        public void RefreshNow()
        {
            SyncPivotToAim();
            ApplyCameraPlacement();
        }

        private void ApplyCameraPlacement()
        {
            if (gameplayCamera == null)
            {
                return;
            }

            Vector3 desired = PlayerCameraMath.DesiredLocalOffset;
            Vector3 origin = transform.position;
            Vector3 target = transform.TransformPoint(desired);
            Vector3 delta = target - origin;
            float fullDistance = delta.magnitude;

            float safeFraction = 1f;
            if (fullDistance > 1e-5f)
            {
                Vector3 direction = delta / fullDistance;
                bool sphereHit = Physics.SphereCast(
                    origin,
                    PlayerTuning.CameraCollisionRadius,
                    direction,
                    out RaycastHit sphereCastHit,
                    fullDistance,
                    GameLayers.CameraBlockMask,
                    QueryTriggerInteraction.Ignore);
                bool rayHit = Physics.Raycast(
                    origin,
                    direction,
                    out RaycastHit raycastHit,
                    fullDistance,
                    GameLayers.CameraBlockMask,
                    QueryTriggerInteraction.Ignore);

                safeFraction = PlayerCameraMath.SafeFraction(
                    sphereHit,
                    sphereHit ? sphereCastHit.distance : 0f,
                    rayHit,
                    rayHit ? raycastHit.distance : 0f,
                    fullDistance);
            }

            _currentSafeFraction = safeFraction;
            _currentDistance = PlayerCameraMath.SafeDistance(safeFraction);
            _modelHidden = PlayerCameraMath.ShouldHideModel(_currentDistance);

            Vector3 safeOffset = desired * safeFraction;
            gameplayCamera.transform.localPosition = safeOffset + _shakeOffset;
            gameplayCamera.transform.localRotation = Quaternion.Euler(0f, 0f, _shakeRollDegrees);

            if (_player != null)
            {
                _player.SetCameraHidden(_modelHidden);
            }
        }

        // ---- damage shake (0.22 s, amplitude 0.0825, linear fade, roll 0.75 deg, FOV untouched)

        public void StartDamageShake()
        {
            _shakeTime = PlayerTuning.DamageShakeDuration;
            _shakePhase = Random.value * Mathf.PI * 2f;
        }

        private void UpdateShake(float dt)
        {
            if (_shakeTime <= 0f)
            {
                if (_shakeOffset != Vector3.zero || _shakeRollDegrees != 0f)
                {
                    _shakeOffset = Vector3.zero;
                    _shakeRollDegrees = 0f;
                }

                return;
            }

            _shakeTime = Mathf.Max(_shakeTime - dt, 0f);
            float fade = _shakeTime / PlayerTuning.DamageShakeDuration;
            _shakePhase += dt * PlayerTuning.ShakePhaseSpeed;
            _shakeOffset = PlayerCameraMath.ShakeOffset(_shakePhase, fade);
            _shakeRollDegrees = PlayerCameraMath.ShakeRollDegrees(_shakePhase, fade);
        }

        // ---- death camera / single AudioListener

        private void HandleDied()
        {
            if (gameplayCamera == null)
            {
                return;
            }

            // Without an assigned DeathCamera prototype the gameplay camera and its listener stay active.
            if (deathCamera == null)
            {
                return;
            }

            if (!deathCamera.gameObject.activeSelf)
            {
                deathCamera.gameObject.SetActive(true);
            }

            gameplayCamera.enabled = false;
            if (gameplayListener != null)
            {
                gameplayListener.enabled = false;
            }

            deathCamera.enabled = true;
            if (deathListener != null)
            {
                deathListener.enabled = true;
            }
        }

        private void HandleRespawned()
        {
            SetGameplayCameraActive(true);
        }

        private void SetGameplayCameraActive(bool active)
        {
            if (gameplayCamera != null)
            {
                gameplayCamera.enabled = active;
            }

            if (gameplayListener != null)
            {
                gameplayListener.enabled = active;
            }

            if (deathCamera != null)
            {
                deathCamera.enabled = !active;
                if (deathListener != null)
                {
                    deathListener.enabled = !active;
                }
            }
        }
    }
}
