using QBLASTER.Core;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Quake-like movement on a CharacterController (Migration.md 3.2, Godot player.gd simulate).
    /// Pure deterministic simulation: no camera, animation, model or effects are touched here.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        private CharacterController _controller;

        private Vector3 _velocity;
        private bool _isGrounded;
        private bool _groundedBySphere;
        private float _coyoteRemaining;
        private float _jumpBufferRemaining;
        private bool _jumpStarted;

        public Vector3 Velocity => _velocity;
        public bool IsGrounded => _isGrounded;
        public bool GroundedBySphere => _groundedBySphere;
        public float CoyoteRemaining => _coyoteRemaining;
        public float JumpBufferRemaining => _jumpBufferRemaining;
        public bool JumpStarted => _jumpStarted;

        public float PlanarSpeed
        {
            get
            {
                Vector2 planar = new Vector2(_velocity.x, _velocity.z);
                return planar.magnitude;
            }
        }

        public CharacterController Controller => _controller;

        public void Configure(CharacterController controller)
        {
            _controller = controller;
        }

        private void Awake()
        {
            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
            }
        }

        /// <summary>Consumed by PlayerAnimation once per physics tick.</summary>
        public bool ConsumeJumpStarted()
        {
            bool value = _jumpStarted;
            _jumpStarted = false;
            return value;
        }

        public void ResetState()
        {
            _velocity = Vector3.zero;
            _isGrounded = false;
            _groundedBySphere = false;
            _coyoteRemaining = 0f;
            _jumpBufferRemaining = 0f;
            _jumpStarted = false;
        }

        /// <summary>
        /// Advances movement by dt. right/forward are the player's yaw basis vectors
        /// (Unity transform.right / transform.forward). frame.Move: x = right, y = forward.
        /// </summary>
        public void Simulate(PlayerInputFrame frame, float dt, Vector3 right, Vector3 forward)
        {
            if (dt <= 0f)
            {
                return;
            }

            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
                if (_controller == null)
                {
                    return;
                }
            }

            // Ground state at the start of the tick, like Godot is_on_floor() before move_and_slide().
            bool onFloor = CheckGrounded(_velocity.y);
            bool sphere = ProbeGround();
            _groundedBySphere = !(_controller.isGrounded && _velocity.y <= 0.05f) && sphere;
            _isGrounded = onFloor;

            _coyoteRemaining = onFloor
                ? PlayerTuning.CoyoteTime
                : Mathf.Max(_coyoteRemaining - dt, 0f);

            // frame.Jump is the "jump pressed" edge for this tick; the buffer itself lives in Simulate.
            if (frame.Jump)
            {
                _jumpBufferRemaining = PlayerTuning.JumpBufferTime;
            }
            else
            {
                _jumpBufferRemaining = Mathf.Max(_jumpBufferRemaining - dt, 0f);
            }

            Vector3 wish = PlayerMovementMath.ComputeWishVelocity(
                right,
                forward,
                frame.Move,
                PlayerTuning.RunSpeed,
                PlayerTuning.BackwardSpeedMultiplier);
            bool hasInput = PlayerMovementMath.HasInput(frame.Move);
            float rate = PlayerMovementMath.AccelerationRate(onFloor, hasInput);

            _velocity.x = Mathf.MoveTowards(_velocity.x, wish.x, rate * dt);
            _velocity.z = Mathf.MoveTowards(_velocity.z, wish.z, rate * dt);

            _jumpStarted = false;
            bool jumped = false;
            if (_jumpBufferRemaining > 0f && _coyoteRemaining > 0f)
            {
                _velocity.y = PlayerTuning.JumpVelocity;
                _jumpBufferRemaining = 0f;
                _coyoteRemaining = 0f;
                _jumpStarted = true;
                jumped = true;
            }

            if (!onFloor)
            {
                _velocity.y -= PlayerTuning.GravityStrength * dt;
            }
            else if (!jumped)
            {
                _velocity.y = 0f;
            }

            if (_controller.enabled && _controller.gameObject.activeInHierarchy)
            {
                Vector3 displacement = _velocity * dt;
                if (onFloor && !jumped)
                {
                    // Godot's move_and_slide floor snap: a small downward probe keeps the CharacterController
                    // in contact with the ground (its skinWidth makes it resolve to skinWidth above the floor)
                    // without changing the reported vertical velocity.
                    displacement.y = -PlayerTuning.GroundStickSpeed * dt;
                }

                CollisionFlags flags = _controller.Move(displacement);
                if ((flags & CollisionFlags.Above) != 0 && _velocity.y > 0f)
                {
                    _velocity.y = 0f;
                }
            }

            // Post-move state for presentation (HUD, animation state machine).
            _isGrounded = !jumped && CheckGrounded(_velocity.y);
        }

        private bool CheckGrounded(float verticalVelocity)
        {
            // Positive vertical velocity means we are rising even if the capsule still overlaps the ground.
            if (verticalVelocity > 0.05f)
            {
                return false;
            }

            if (_controller != null && _controller.isGrounded)
            {
                return true;
            }

            return ProbeGround();
        }

        /// <summary>
        /// Extra ground check with a sphere cast under the feet, independent of CharacterController.isGrounded.
        /// </summary>
        private bool ProbeGround()
        {
            CharacterController controller = _controller;
            if (controller == null)
            {
                return false;
            }

            float bottomSphereY = controller.center.y - (controller.height * 0.5f - controller.radius);
            float radius = Mathf.Max(controller.radius - PlayerTuning.GroundProbeRadiusInset, 0.05f);
            Vector3 origin = transform.TransformPoint(new Vector3(
                controller.center.x,
                bottomSphereY + PlayerTuning.GroundProbeLift,
                controller.center.z));

            if (Physics.SphereCast(
                    origin,
                    radius,
                    Vector3.down,
                    out RaycastHit hit,
                    PlayerTuning.GroundProbeDistance,
                    GameLayers.WorldMask,
                    QueryTriggerInteraction.Ignore))
            {
                return hit.normal.y >= PlayerTuning.MinGroundNormalY;
            }

            return false;
        }
    }
}
