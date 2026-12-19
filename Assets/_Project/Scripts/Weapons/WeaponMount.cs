using QBLASTER.Player;
using UnityEngine;

namespace QBLASTER.Weapons
{
    /// <summary>
    /// Weapon attachment hierarchy (Migration.md 4.3): hand.r → WeaponSocket → WeaponAimPivot → WeaponView.
    /// Calibrates the weapon local transform once from the Idle_A hand pose so the grip sits in the hand,
    /// the barrel (+Z) points along the player's forward and the top (+Y) points up, then turns the aim
    /// pivot while fireWeight > 0 so the barrel stays aimed forward during firing.
    /// </summary>
    public sealed class WeaponMount : MonoBehaviour
    {
        [SerializeField] private Transform weaponSocket;
        [SerializeField] private Transform handBone;
        [SerializeField] private Transform modelRoot;
        [SerializeField] private Transform aimPivot;

        [Header("Hand pose offset (player-local axes: X right, Y up, Z forward)")]
        [Tooltip("Meters added to the hand bone position for the weapon grip.")]
        [SerializeField] private Vector3 handPositionOffset = Vector3.zero;
        [Tooltip("Degrees added to the aimed weapon orientation (X pitch, Y yaw, Z roll).")]
        [SerializeField] private Vector3 handRotationOffsetEuler = Vector3.zero;

        private PlayerController _player;
        private WeaponView _currentView;
        private Animator _animator;
        private Quaternion _calibratedLocalRotation = Quaternion.identity;
        private Quaternion _handIdleWorldRotation = Quaternion.identity;
        private Quaternion _playerIdleWorldRotation = Quaternion.identity;
        private bool _calibrated;

        public Transform WeaponSocket => weaponSocket;
        public Transform HandBone => handBone;
        public Transform AimPivot => aimPivot;
        public WeaponView CurrentView => _currentView;
        public bool IsCalibrated => _calibrated;
        public Quaternion CalibratedLocalRotation => _calibratedLocalRotation;
        public Transform Grip => _currentView != null ? _currentView.Grip : null;
        public Transform Muzzle => _currentView != null ? _currentView.Muzzle : null;
        public Transform Flash => _currentView != null ? _currentView.Flash : null;
        public Transform Up => _currentView != null ? _currentView.Up : null;
        public Vector3 HandPositionOffset { get => handPositionOffset; set => handPositionOffset = value; }
        public Vector3 HandRotationOffsetEuler { get => handRotationOffsetEuler; set => handRotationOffsetEuler = value; }

        public void SetHandOffset(Vector3 positionOffset, Vector3 rotationOffsetEuler)
        {
            handPositionOffset = positionOffset;
            handRotationOffsetEuler = rotationOffsetEuler;
        }

        public void Configure(Transform weaponSocket, Transform handBone, Transform modelRoot, Transform aimPivot = null)
        {
            this.weaponSocket = weaponSocket;
            this.handBone = handBone;
            this.modelRoot = modelRoot;
            this.aimPivot = aimPivot;
        }

        private void Awake()
        {
            _player = GetComponentInParent<PlayerController>();
            ResolveReferences();
            EnsureAimPivot();
        }

        public void ResolveReferences()
        {
            if (_player == null)
            {
                _player = GetComponentInParent<PlayerController>();
            }

            if (modelRoot == null && _player != null)
            {
                modelRoot = _player.ModelRoot;
            }

            if (handBone == null && modelRoot != null)
            {
                handBone = FindDeep(modelRoot, "hand.r");
            }

            if (weaponSocket == null && modelRoot != null)
            {
                weaponSocket = FindDeep(modelRoot, "WeaponSocket");
            }

            if (aimPivot == null && weaponSocket != null)
            {
                aimPivot = weaponSocket.Find("WeaponAimPivot");
            }
        }

        private void EnsureAimPivot()
        {
            if (weaponSocket == null)
            {
                return;
            }

            if (aimPivot == null)
            {
                aimPivot = weaponSocket.Find("WeaponAimPivot");
            }

            if (aimPivot == null)
            {
                var pivotObject = new GameObject("WeaponAimPivot");
                pivotObject.transform.SetParent(weaponSocket, false);
                aimPivot = pivotObject.transform;
            }

            if (aimPivot.parent != weaponSocket)
            {
                aimPivot.SetParent(weaponSocket, false);
            }

            aimPivot.localPosition = Vector3.zero;
            aimPivot.localRotation = Quaternion.identity;
            aimPivot.localScale = Vector3.one;
        }

        private static Transform FindDeep(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }
                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// Captures the hand pose from the Idle_A clip and stores the local calibration plus the
        /// player/hand reference rotations used by the hand-following idle/walk pose. Returns false
        /// while the model/Animator is hidden or inactive (for example during TeamSelect), so the
        /// caller can retry on a later frame.
        /// </summary>
        public bool TryCalibrateAtIdle()
        {
            ResolveReferences();
            if (handBone == null)
            {
                return false;
            }

            if (_animator == null)
            {
                _animator = handBone.GetComponentInParent<Animator>();
            }

            if (_animator != null)
            {
                if (!_animator.isActiveAndEnabled)
                {
                    return false;
                }

                if (_animator.runtimeAnimatorController != null)
                {
                    AnimatorCullingMode previousCulling = _animator.cullingMode;
                    _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    _animator.Play(Animator.StringToHash(PlayerClips.Idle), 0, 0f);
                    _animator.Update(0.0001f);
                    _animator.cullingMode = previousCulling;
                }
                else
                {
                    _animator.Update(0.0001f);
                }
            }

            Quaternion handWorld = handBone.rotation;
            Quaternion playerWorld = _player != null ? _player.transform.rotation : transform.rotation;
            _handIdleWorldRotation = handWorld;
            _playerIdleWorldRotation = playerWorld;
            _calibratedLocalRotation = Quaternion.Normalize(Quaternion.Inverse(handWorld) * playerWorld);
            _calibrated = true;
            ApplyCalibrationToCurrentView();
            return true;
        }

        /// <summary>Legacy entry point: calibrates from Idle_A when the model is active.</summary>
        public void Calibrate()
        {
            TryCalibrateAtIdle();
        }

        public void SetCalibration(Quaternion weaponLocalRotation)
        {
            _calibratedLocalRotation = Quaternion.Normalize(weaponLocalRotation);
            _calibrated = true;
            ApplyCalibrationToCurrentView();
        }

        /// <summary>Instantiates the weapon prefab under WeaponAimPivot and applies scale/calibration.</summary>
        public void Equip(WeaponView prefab)
        {
            if (prefab == null)
            {
                return;
            }

            ResolveReferences();
            EnsureAimPivot();
            if (aimPivot == null)
            {
                return;
            }

            if (_currentView != null)
            {
                _currentView.gameObject.SetActive(false);
                Destroy(_currentView.gameObject);
                _currentView = null;
            }

            WeaponView view = Instantiate(prefab, aimPivot, false);
            view.name = prefab.name;
            view.transform.localScale = Vector3.one * WeaponTuning.WeaponScale;
            _currentView = view;
            aimPivot.localRotation = Quaternion.identity;
            ApplyCalibrationToCurrentView();
        }

        private void ApplyCalibrationToCurrentView()
        {
            if (_currentView == null)
            {
                return;
            }

            Quaternion rotation = _calibrated ? _calibratedLocalRotation : Quaternion.identity;
            Transform grip = _currentView.Grip;
            Vector3 gripLocal = grip != null ? grip.localPosition : Vector3.zero;
            _currentView.transform.localRotation = rotation;
            _currentView.transform.localPosition = -(rotation * (gripLocal * WeaponTuning.WeaponScale));
            _currentView.transform.localScale = Vector3.one * WeaponTuning.WeaponScale;
        }

        /// <summary>
        /// Keeps the weapon's barrel (+Z) along the player's forward and its top (+Y) up in both
        /// idle and firing states. The correction cancels the current hand-bone rotation, so it
        /// remains correct regardless of which animation pose is active or when calibration ran.
        /// </summary>
        public void UpdateAimPose(float fireWeight)
        {
            if (aimPivot == null)
            {
                return;
            }

            if (_currentView == null || handBone == null)
            {
                aimPivot.localRotation = Quaternion.identity;
                return;
            }

            Quaternion handWorld = handBone.rotation;
            Quaternion playerWorld = _player != null ? _player.transform.rotation : transform.rotation;
            Quaternion weaponLocal = _calibrated ? _calibratedLocalRotation : Quaternion.identity;

            // Idle/walk: rigidly follow the hand animation, calibrated from Idle_A so the pose in
            // HandRotationOffsetEuler is the reference orientation. Firing: blend to the aim pose
            // whose barrel (+Z) points along player forward and top (+Y) up.
            Quaternion idleViewRelativeToHand = _calibrated
                ? Quaternion.Inverse(_handIdleWorldRotation) * _playerIdleWorldRotation * Quaternion.Euler(handRotationOffsetEuler)
                : playerWorld;
            Quaternion idleLocal = Quaternion.Normalize(idleViewRelativeToHand * Quaternion.Inverse(weaponLocal));
            Quaternion aimLocal = Quaternion.Normalize(Quaternion.Inverse(handWorld) * playerWorld * Quaternion.Inverse(weaponLocal));
            float weight = Mathf.Clamp01(fireWeight);
            aimPivot.localRotation = Quaternion.Normalize(Quaternion.Slerp(idleLocal, aimLocal, weight));
            aimPivot.position = handBone.position + playerWorld * handPositionOffset;
        }
    }
}
