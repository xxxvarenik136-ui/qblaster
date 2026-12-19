using System;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Weapons;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Root gameplay component of the player. Gathers one PlayerInputFrame per FixedUpdate into a
    /// 128-frame ring buffer and exposes Simulate(frame, dt) as the only place that changes movement state.
    /// Camera, animation, model and effects run outside Simulate (Migration.md 3.1-3.6).
    /// Also exposes the Player API contracts from Appendix D (weapons, inventory, IWeaponCollector, IDamageable).
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(CharacterController), typeof(PlayerMotor), typeof(PlayerLifecycle))]
    public sealed class PlayerController : MonoBehaviour, IWeaponCollector, IDamageable
    {
        [Header("References")]
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerLifecycle lifecycle;
        [SerializeField] private PlayerInput inputSource;
        [SerializeField] private PlayerCamera cameraRig;
        [SerializeField] private PlayerAnimation animationController;
        [SerializeField] private PlayerTeamVisual teamVisual;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform modelRoot;
        [SerializeField] private SkinnedMeshRenderer[] bodyRenderers;
        [SerializeField] private Transform weaponSocket;
        [SerializeField] private Animator animator;
        [SerializeField] private WeaponInventory inventory;
        [SerializeField] private PlayerWeaponController weapons;

        [Header("Gameplay")]
        [Tooltip("False while the player is waiting for team selection (wall gun stays silent, Godot physics_process disabled).")]
        [SerializeField] private bool gameplayActive = true;

        [Header("Network")]
        [Tooltip("False for remote/server copies: no local input gathering and no local FixedUpdate simulation.")]
        [SerializeField] private bool localController = true;

        [SerializeField] private string team = PlayerTuning.TeamBlue;

        private readonly InputHistoryBuffer _history = new InputHistoryBuffer(PlayerTuning.MaxInputHistory);
        private Vector2 _touchMove;
        private bool _jumpRequested;
        private int _inputSequence;
        private int _simulatedFrameCount;
        private PlayerInputFrame _lastInputFrame;

        private float _aimYaw;
        private float _aimPitch = PlayerTuning.DefaultPitchDegrees;

        private bool _selectionHidden;
        private bool _cameraHidden;
        private string _teamModelApplied = string.Empty;

        // ---- events (HealthChanged / Died / Respawned match the Godot signals)
        public event Action<int, int> HealthChanged;
        public event Action Died;
        public event Action Respawned;
        /// <summary>Raised whenever the player is teleported to its spawn and logic state is reset (also on fall respawn).</summary>
        public event Action RespawnTeleported;
        /// <summary>Godot signal target_hit(headshot): raised when a delayed enemy hit is applied.</summary>
        public event Action<bool> TargetHit;

        // ---- properties
        public PlayerMotor Motor => motor;
        public WeaponInventory Inventory => inventory;
        public PlayerWeaponController Weapons => weapons;

        public bool GameplayActive
        {
            get => gameplayActive;
            set => gameplayActive = value;
        }

        public PlayerLifecycle Lifecycle => lifecycle;
        public PlayerInput InputSource => inputSource;
        public PlayerCamera CameraRig => cameraRig;
        public PlayerAnimation AnimationController => animationController;
        public PlayerTeamVisual TeamVisual => teamVisual;
        public CharacterController CharacterController => characterController;
        public Transform VisualRoot => visualRoot;
        public Transform ModelRoot => modelRoot;
        public Transform WeaponSocket => weaponSocket;
        public Animator Animator => animator;

        public bool LocalController
        {
            get => localController;
            set => localController = value;
        }

        public float AimYawDegrees => _aimYaw;
        public float AimPitchDegrees => _aimPitch;
        public Vector3 Velocity => motor != null ? motor.Velocity : Vector3.zero;
        public float PlanarSpeed => motor != null ? motor.PlanarSpeed : 0f;
        public bool IsGrounded => motor != null && motor.IsGrounded;
        public bool GroundedBySphere => motor != null && motor.GroundedBySphere;
        public float CoyoteRemaining => motor != null ? motor.CoyoteRemaining : 0f;
        public float JumpBufferRemaining => motor != null ? motor.JumpBufferRemaining : 0f;
        public bool IsCameraHidden => _cameraHidden;
        public bool IsSelectionHidden => _selectionHidden;
        public int InputHistoryCount => _history.Count;
        public PlayerInputFrame LastInputFrame => _lastInputFrame;
        public int SimulatedFrameCount => _simulatedFrameCount;
        public float MaxHealth => PlayerLifecycle.MaxHealth;
        public int Health => lifecycle != null ? lifecycle.Health : 0;
        public float RespawnRemaining => lifecycle != null ? lifecycle.RespawnRemaining : 0f;

        /// <summary>Look sensitivity multiplier from SettingsService (1.0 when services are unavailable).</summary>
        public float LookSensitivity
        {
            get
            {
                if (!localController)
                {
                    return 1f;
                }

                SettingsServiceHolder.TryGetLookSensitivity(out float sensitivity);
                return sensitivity;
            }
        }

        public static bool IsValidTeam(string value)
        {
            return value == PlayerTuning.TeamBlue || value == PlayerTuning.TeamRed;
        }

        /// <summary>Editor/prefab builder wiring.</summary>
        public void Configure(
            PlayerMotor motor,
            PlayerLifecycle lifecycle,
            PlayerInput inputSource,
            PlayerCamera cameraRig,
            PlayerAnimation animationController,
            PlayerTeamVisual teamVisual,
            CharacterController characterController,
            Transform visualRoot,
            Transform modelRoot,
            SkinnedMeshRenderer[] bodyRenderers,
            Transform weaponSocket,
            Animator animator)
        {
            this.motor = motor;
            this.lifecycle = lifecycle;
            this.inputSource = inputSource;
            this.cameraRig = cameraRig;
            this.animationController = animationController;
            this.teamVisual = teamVisual;
            this.characterController = characterController;
            this.visualRoot = visualRoot;
            this.modelRoot = modelRoot;
            this.bodyRenderers = bodyRenderers;
            this.weaponSocket = weaponSocket;
            this.animator = animator;
        }

        /// <summary>Editor/prefab builder wiring for Module 4 components.</summary>
        public void ConfigureWeapons(WeaponInventory weaponInventory, PlayerWeaponController weaponController)
        {
            inventory = weaponInventory;
            weapons = weaponController;
        }

        private void Awake()
        {
            ResolveReferences();
            IgnoreOwnHitboxCollisions();
            if (lifecycle != null)
            {
                lifecycle.HealthChanged += HandleHealthChanged;
                lifecycle.Damaged += HandleDamaged;
                lifecycle.Died += HandleDied;
                lifecycle.Respawned += HandleRespawned;
            }

            if (weapons != null)
            {
                weapons.TargetHit += HandleTargetHit;
            }

            if (!IsValidTeam(team))
            {
                team = PlayerTuning.TeamBlue;
            }

            // Default model is blue; apply once so a freshly instantiated player always matches its team.
            _teamModelApplied = team;
            teamVisual?.ApplyTeam(team);
        }

        private void ResolveReferences()
        {
            motor ??= GetComponent<PlayerMotor>();
            lifecycle ??= GetComponent<PlayerLifecycle>();
            inputSource ??= GetComponent<PlayerInput>();
            characterController ??= GetComponent<CharacterController>();
            cameraRig ??= GetComponentInChildren<PlayerCamera>(true);
            animationController ??= GetComponent<PlayerAnimation>();
            teamVisual ??= GetComponent<PlayerTeamVisual>();
            inventory ??= GetComponent<WeaponInventory>();
            weapons ??= GetComponent<PlayerWeaponController>();
            animator ??= GetComponentInChildren<Animator>(true);
            if (visualRoot == null)
            {
                visualRoot = transform.Find("VisualRoot");
            }

            if (modelRoot == null && visualRoot != null)
            {
                modelRoot = visualRoot.Find("Model");
            }

            if (bodyRenderers == null || bodyRenderers.Length == 0)
            {
                bodyRenderers = modelRoot != null
                    ? modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    : GetComponentsInChildren<SkinnedMeshRenderer>(true);
            }

            if (weaponSocket == null && modelRoot != null)
            {
                weaponSocket = FindDeepChild(modelRoot, "WeaponSocket");
            }
        }

        private void IgnoreOwnHitboxCollisions()
        {
            if (characterController == null)
            {
                return;
            }

            foreach (Hitbox hitbox in GetComponentsInChildren<Hitbox>(true))
            {
                Collider hitCollider = hitbox != null ? hitbox.OwnCollider : null;
                if (hitCollider != null)
                {
                    Physics.IgnoreCollision(characterController, hitCollider);
                }
            }
        }

        private static Transform FindDeepChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindDeepChild(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        // ---- lifecycle forwarding

        private void HandleHealthChanged(int current, int max)
        {
            HealthChanged?.Invoke(current, max);
        }

        private void HandleDamaged(int amount)
        {
            if (localController && cameraRig != null)
            {
                cameraRig.StartDamageShake();
            }
        }

        private void HandleDied()
        {
            Died?.Invoke();
        }

        private void HandleRespawned()
        {
            Respawned?.Invoke();
        }

        private void HandleTargetHit(bool headshot)
        {
            TargetHit?.Invoke(headshot);
        }

        // ---- unity loop

        private void Update()
        {
            // Body yaw follows aim immediately between physics ticks (Godot _process rotation.y = _aim_yaw).
            if (localController)
            {
                transform.rotation = Quaternion.Euler(0f, _aimYaw, 0f);
            }
        }

        private void FixedUpdate()
        {
            if (!localController || !gameplayActive || !IsAlive())
            {
                return;
            }

            PlayerInputFrame frame = GatherInput();
            frame.Sequence = ++_inputSequence;
            _history.Add(frame);
            _lastInputFrame = frame;

            Simulate(frame, Time.fixedDeltaTime);

            if (transform.position.y < PlayerTuning.FallRespawnY)
            {
                Respawn();
            }
        }

        private PlayerInputFrame GatherInput()
        {
            Vector2 keyboard = inputSource != null && inputSource.isActiveAndEnabled
                ? inputSource.ReadMove()
                : Vector2.zero;

            PlayerInputFrame frame = new PlayerInputFrame
            {
                Move = PlayerMovementMath.ChooseMove(_touchMove, keyboard),
                AimYawDegrees = _aimYaw,
                AimPitchDegrees = _aimPitch,
                Jump = _jumpRequested,
            };
            _jumpRequested = false;
            return frame;
        }

        /// <summary>
        /// Network/local entry point. The only place that changes movement state for a tick.
        /// </summary>
        public void Simulate(PlayerInputFrame frame, float dt)
        {
            if (dt <= 0f || !IsAlive())
            {
                return;
            }

            _aimYaw = PlayerMovementMath.WrapYaw(frame.AimYawDegrees);
            _aimPitch = Mathf.Clamp(frame.AimPitchDegrees, PlayerTuning.MinPitchDegrees, PlayerTuning.MaxPitchDegrees);
            transform.rotation = Quaternion.Euler(0f, _aimYaw, 0f);

            if (motor != null)
            {
                motor.Simulate(frame, dt, transform.right, transform.forward);
            }

            _simulatedFrameCount++;
        }

        // ---- public input API (Godot player.gd equivalents)

        /// <summary>Mobile joystick vector (x = right, y = forward). Length is limited to 1.</summary>
        public void SetMoveInput(Vector2 value)
        {
            _touchMove = Vector2.ClampMagnitude(value, 1f);
        }

        /// <summary>Look drag in pixels (x = right, y = up), scaled by 0.0042 rad/px * look_sensitivity.</summary>
        public void AddLookInput(Vector2 relativePixels)
        {
            float radPerPixel = PlayerTuning.TouchLookSensitivityRadPerPixel * LookSensitivity;
            Vector2 aim = PlayerMovementMath.ApplyLook(_aimYaw, _aimPitch, relativePixels, radPerPixel);
            _aimYaw = aim.x;
            _aimPitch = aim.y;
        }

        /// <summary>Queues a jump edge for the next gathered input frame (jump buffer lives in Simulate).</summary>
        public void RequestJump()
        {
            if (!localController || !IsAlive())
            {
                return;
            }

            _jumpRequested = true;
        }

        public void SetSpawnTransform(Transform spawn)
        {
            lifecycle?.SetSpawnTransform(spawn);
        }

        /// <summary>Pitch in the original convention: positive = look up, negative = look down; clamped to [-62, 52].</summary>
        public void SetAimPitchDegrees(float value)
        {
            _aimPitch = Mathf.Clamp(value, PlayerTuning.MinPitchDegrees, PlayerTuning.MaxPitchDegrees);
            cameraRig?.ApplyPitchImmediate(_aimPitch);
        }

        // ---- team / visibility

        public void SetTeam(string value)
        {
            if (!IsValidTeam(value))
            {
                return;
            }

            team = value;
            if (_teamModelApplied == value)
            {
                return;
            }

            _teamModelApplied = value;
            teamVisual?.ApplyTeam(value);
        }

        public string GetTeam()
        {
            return team;
        }

        /// <summary>Hides the visual and disables the collider; camera and Update keep running (Godot set_selection_hidden).</summary>
        public void SetSelectionHidden(bool hidden)
        {
            _selectionHidden = hidden;
            UpdateVisualActiveState();
            UpdateColliderState();
        }

        /// <summary>Called by PlayerCamera when occlusion pulls the camera closer than 1.5 m.</summary>
        public void SetCameraHidden(bool hidden)
        {
            if (_cameraHidden == hidden)
            {
                return;
            }

            _cameraHidden = hidden;
            RefreshBodyRendererState();
        }

        private void RefreshBodyRendererState()
        {
            if (bodyRenderers == null)
            {
                return;
            }

            bool visible = !_cameraHidden;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] != null)
                {
                    // Disabling only the SkinnedMeshRenderers keeps the skeleton and WeaponSocket active,
                    // so a weapon parented to hand.r stays visible when the body is hidden (Migration.md 3.3).
                    bodyRenderers[i].enabled = visible;
                }
            }
        }

        private bool ColliderAllowed => lifecycle == null ? !_selectionHidden : lifecycle.IsAlive() && !_selectionHidden;

        private void UpdateVisualActiveState()
        {
            if (visualRoot == null)
            {
                return;
            }

            bool visible = (lifecycle == null || lifecycle.IsAlive()) && !_selectionHidden;
            if (visualRoot.gameObject.activeSelf != visible)
            {
                visualRoot.gameObject.SetActive(visible);
            }
        }

        private void UpdateColliderState()
        {
            if (characterController != null)
            {
                characterController.enabled = ColliderAllowed;
            }
        }

        // ---- health / respawn API

        public void TakeDamage(int amount, string sourceTeam = "")
        {
            lifecycle?.TakeDamage(amount, sourceTeam);
        }

        public int GetHealth()
        {
            return lifecycle != null ? lifecycle.GetHealth() : 0;
        }

        public bool IsAlive()
        {
            return lifecycle == null || lifecycle.IsAlive();
        }

        /// <summary>Explicit respawn (fall recovery). Does not reset inventory/ammo; ignored while dead.</summary>
        public void Respawn()
        {
            lifecycle?.Respawn();
        }

        /// <summary>IDamageable adapter (turret/generic hitscan): friendly fire is filtered by PlayerLifecycle.</summary>
        void IDamageable.TakeDamage(int amount, Vector3 hitPoint, string attackerTeam)
        {
            TakeDamage(amount, attackerTeam);
        }

        bool IDamageable.IsAlive => IsAlive();

        // ---- weapons / inventory API (Appendix D)

        public void StartFiring()
        {
            weapons?.StartFiring();
        }

        public void StopFiring()
        {
            weapons?.StopFiring();
        }

        public void EquipWeaponScene(WeaponView view)
        {
            weapons?.EquipWeaponScene(view);
        }

        public void CollectWeapon(string weaponId, int ammo = WeaponTuning.DefaultStartAmmo)
        {
            inventory?.Collect(weaponId, ammo);
        }

        // ---- internal hooks used by PlayerLifecycle

        internal void HandleDeathState()
        {
            motor?.ResetState();
            _touchMove = Vector2.zero;
            _jumpRequested = false;
            UpdateVisualActiveState();
            UpdateColliderState();
        }

        internal void HandleRespawnTeleport(Vector3 position, Quaternion rotation)
        {
            TeleportCharacter(position, rotation);
            motor?.ResetState();
            _touchMove = Vector2.zero;
            _jumpRequested = false;
            UpdateVisualActiveState();
            UpdateColliderState();
            RefreshBodyRendererState();
            RespawnTeleported?.Invoke();
        }

        internal void TeleportTo(Vector3 position, Quaternion rotation)
        {
            TeleportCharacter(position, rotation);
            UpdateColliderState();
        }

        private void TeleportCharacter(Vector3 position, Quaternion rotation)
        {
            if (characterController != null && characterController.enabled)
            {
                characterController.enabled = false;
            }

            transform.SetPositionAndRotation(position, rotation);

            if (characterController != null)
            {
                characterController.enabled = ColliderAllowed;
            }
        }

        // ---- history access

        public bool TryGetHistoryFrame(int indexFromOldest, out PlayerInputFrame frame)
        {
            if (indexFromOldest < 0 || indexFromOldest >= _history.Count)
            {
                frame = default;
                return false;
            }

            frame = _history[indexFromOldest];
            return true;
        }

        public bool TryGetHistoryBySequence(int sequence, out PlayerInputFrame frame)
        {
            return _history.TryGetBySequence(sequence, out frame);
        }

        public void ClearHistory()
        {
            _history.Clear();
        }

        // ---- settings lookup without hard dependency on GameServices being initialized in isolated tests

        private static class SettingsServiceHolder
        {
            public static void TryGetLookSensitivity(out float sensitivity)
            {
                sensitivity = 1f;
                try
                {
                    if (GameServices.IsReady && GameServices.Settings != null)
                    {
                        sensitivity = GameServices.Settings.LookSensitivity;
                    }
                }
                catch (Exception)
                {
                    sensitivity = 1f;
                }
            }
        }
    }
}
