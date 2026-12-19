using System.Collections.Generic;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Animation state machine (Migration.md 3.4, Godot player.gd _update_animation).
    /// Uses the existing 9-state CharacterAnimator controller unchanged: states are switched with
    /// Animator.Play / CrossFadeInFixedTime (seconds), never with root motion or transitions/parameters.
    /// Runs in FixedUpdate after PlayerController.Simulate, outside Simulate itself.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class PlayerAnimation : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        private readonly Dictionary<string, float> _clipLengths = new Dictionary<string, float>();
        private PlayerController _player;

        private bool _initialized;
        private PlayerAnimState _state = PlayerAnimState.Locomotion;
        private float _stateTimer;
        private float _landElapsed;
        private string _currentLocomotion = string.Empty;
        private string _currentClip = string.Empty;
        private float _phase;
        private float _lastBlendSeconds;
        private float _lastSyncPhase = -1f;

        public Animator Animator => animator;
        public PlayerAnimState State => _state;
        public string CurrentClip => _currentClip;
        public string CurrentLocomotion => _currentLocomotion;
        public float CurrentPhase => _phase;
        public float StateTimer => _stateTimer;
        public float LastBlendSeconds => _lastBlendSeconds;
        /// <summary>Normalized phase used for the last non-idle -&gt; non-idle transition; -1 when not phase-synced.</summary>
        public float LastSyncPhase => _lastSyncPhase;

        public void Configure(Animator animator)
        {
            this.animator = animator;
        }

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }
        }

        private void Start()
        {
            if (_player == null)
            {
                _player = GetComponent<PlayerController>();
            }

            if (_player != null)
            {
                _player.RespawnTeleported += HandleRespawnTeleported;
            }

            InitializeIfNeeded();
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.RespawnTeleported -= HandleRespawnTeleported;
            }
        }

        private void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            _clipLengths.Clear();
            AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    _clipLengths[clips[i].name] = clips[i].length;
                }
            }

            _initialized = true;
            _state = PlayerAnimState.Locomotion;
            _stateTimer = 0f;
            _landElapsed = 0f;
            _currentLocomotion = PlayerClips.Idle;
            _currentClip = PlayerClips.Idle;
            _phase = 0f;
            _lastBlendSeconds = 0f;
            _lastSyncPhase = -1f;
            animator.applyRootMotion = false;
            animator.Play(Animator.StringToHash(PlayerClips.Idle), 0, 0f);
        }

        public float GetClipLength(string clipName)
        {
            return _clipLengths.TryGetValue(clipName, out float length)
                ? length
                : PlayerTuning.DefaultClipLength;
        }

        private void FixedUpdate()
        {
            if (!_initialized)
            {
                InitializeIfNeeded();
            }

            if (!_initialized || _player == null || !_player.IsAlive() || animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;

            // Advance the tracked normalized phase of the current clip first (the clip plays during this tick).
            float length = GetClipLength(_currentClip);
            if (length > 0f)
            {
                _phase = Mathf.Repeat(_phase + dt / length, 1f);
            }

            UpdateAnimation(dt);
        }

        private void UpdateAnimation(float dt)
        {
            if (_player.Motor != null && _player.Motor.ConsumeJumpStarted())
            {
                _state = PlayerAnimState.JumpStart;
                _stateTimer = GetClipLength(PlayerClips.JumpStart);
                _currentLocomotion = string.Empty;
                PlayAnimation(PlayerClips.JumpStart, PlayerTuning.JumpStartBlend, false);
                return;
            }

            bool onFloor = _player.IsGrounded;

            switch (_state)
            {
                case PlayerAnimState.Locomotion:
                    if (!onFloor)
                    {
                        EnterAirborne();
                    }
                    else
                    {
                        UpdateLocomotion(-1f);
                    }

                    break;

                case PlayerAnimState.JumpStart:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        EnterAirborne();
                    }

                    break;

                case PlayerAnimState.Airborne:
                    if (onFloor)
                    {
                        EnterLand();
                    }

                    break;

                case PlayerAnimState.Land:
                    _landElapsed += dt;
                    _stateTimer -= dt;
                    float landingSpeed = _player.PlanarSpeed;
                    if (PlayerAnimationMath.ShouldLeaveLand(_stateTimer, _landElapsed, landingSpeed))
                    {
                        _state = PlayerAnimState.Locomotion;
                        _currentLocomotion = string.Empty;
                        UpdateLocomotion(PlayerAnimationMath.LandExitBlend(landingSpeed));
                    }

                    break;
            }
        }

        private void EnterAirborne()
        {
            _state = PlayerAnimState.Airborne;
            _currentLocomotion = string.Empty;
            PlayAnimation(PlayerClips.JumpIdle, PlayerTuning.AirBlend, false);
        }

        private void EnterLand()
        {
            _state = PlayerAnimState.Land;
            _landElapsed = 0f;
            float fullLand = GetClipLength(PlayerClips.JumpLand);
            _stateTimer = PlayerAnimationMath.LandTimer(fullLand, _player.PlanarSpeed);
            _currentLocomotion = string.Empty;
            PlayAnimation(PlayerClips.JumpLand, PlayerTuning.LandBlend, false);
        }

        private void UpdateLocomotion(float blendOverride)
        {
            Vector3 localVelocity = _player.transform.InverseTransformDirection(_player.Velocity);
            Vector2 planar = new Vector2(localVelocity.x, localVelocity.z);
            string anim = PlayerAnimationMath.SelectLocomotion(planar, PlayerTuning.RunSpeed);

            if (anim == _currentLocomotion)
            {
                return;
            }

            string previous = _currentLocomotion;
            _currentLocomotion = anim;
            bool syncPhase = PlayerAnimationMath.ShouldSyncPhase(previous, anim);
            bool touchesIdle = previous == PlayerClips.Idle || anim == PlayerClips.Idle;
            float blend = blendOverride < 0f
                ? (touchesIdle ? PlayerTuning.IdleBlend : PlayerTuning.LocomotionBlend)
                : blendOverride;
            PlayAnimation(anim, blend, syncPhase);
        }

        private void PlayAnimation(string animName, float blendSeconds, bool syncPhase)
        {
            if (_currentClip == animName || animator == null)
            {
                return;
            }

            float phase = 0f;
            bool canSync = syncPhase
                && !string.IsNullOrEmpty(_currentClip)
                && animator.isActiveAndEnabled;
            if (canSync)
            {
                phase = _phase;
            }

            int stateHash = Animator.StringToHash(animName);
            float nextLength = GetClipLength(animName);
            if (blendSeconds <= 0f)
            {
                animator.Play(stateHash, 0, phase);
            }
            else
            {
                // Fixed transition duration in seconds + offset in seconds (phase * next clip length).
                animator.CrossFadeInFixedTime(
                    stateHash,
                    blendSeconds,
                    0,
                    PlayerAnimationMath.StartOffsetSeconds(phase, nextLength));
            }

            _currentClip = animName;
            _phase = phase;
            _lastBlendSeconds = blendSeconds;
            _lastSyncPhase = canSync ? phase : -1f;
        }

        private void HandleRespawnTeleported()
        {
            if (!_initialized)
            {
                InitializeIfNeeded();
            }

            if (!_initialized)
            {
                return;
            }

            _state = PlayerAnimState.Locomotion;
            _stateTimer = 0f;
            _landElapsed = 0f;
            _currentLocomotion = string.Empty;
            PlayAnimation(PlayerClips.Idle, PlayerTuning.LocomotionBlend, false);
        }
    }
}
