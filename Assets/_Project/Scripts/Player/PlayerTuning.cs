namespace QBLASTER.Player
{
    /// <summary>
    /// Single source of truth for Module 3 numbers (Migration.md 3.1-3.6, player.gd constants).
    /// 1 unit = 1 metre, angles in degrees at the API boundary.
    /// </summary>
    public static class PlayerTuning
    {
        public const string TeamBlue = "blue";
        public const string TeamRed = "red";

        // ---- Input (3.1)
        public const int MaxInputHistory = 128;
        public const float TouchLookSensitivityRadPerPixel = 0.0042f;
        public const float JoystickPriorityThreshold = 0.05f;
        public const float MinPitchDegrees = -62f;
        public const float MaxPitchDegrees = 52f;
        public const float DefaultPitchDegrees = -15f;
        public const float JumpBufferTime = 0.15f;
        public const float CoyoteTime = 0.12f;

        // ---- Movement (3.2)
        public const float RunSpeed = 6.5f;
        public const float BackwardSpeedMultiplier = 0.55f;
        public const float Acceleration = 42f;
        public const float Deceleration = 55f;
        public const float AirAcceleration = 14f;
        /// <summary>Godot player.gd uses air_acceleration * 0.35 when airborne without input.</summary>
        public const float AirNoInputDecelerationFactor = 0.35f;
        public const float JumpVelocity = 7f;
        public const float GravityStrength = 18f;

        // CharacterController shape.
        public const float ControllerRadius = 0.42f;
        public const float ControllerHeight = 2.0f;
        public const float ControllerCenterY = 1.0f;
        public const float ControllerSlopeLimit = 45f;
        public const float ControllerStepOffset = 0.3f;
        public const float ControllerSkinWidth = 0.08f;
        public const float MinGroundNormalY = 0.70710678f; // cos(45 deg)

        // Ground probe (sphere cast under the feet).
        // The probe sphere (radius 0.36) starts 0.12 m above the feet; 0.21 m reach covers the
        // CharacterController skinWidth (0.08 m) resting offset (0.20 m travel) with 0.01 m tolerance,
        // without grabbing a ledge we have already stepped off.
        public const float GroundProbeRadiusInset = 0.06f;
        public const float GroundProbeLift = 0.06f;
        public const float GroundProbeDistance = 0.21f;
        /// <summary>Downward helper velocity used only for CharacterController.Move while grounded (floor snap).</summary>
        public const float GroundStickSpeed = 0.5f;

        /// <summary>
        /// The CharacterController resolves to rest skinWidth above the floor. In the Idle_A/walk
        /// animation the mannequin soles sit at the model origin (not below it), so lowering
        /// VisualRoot by skinWidth (0.08 m) puts the feet on the ground without negative scale.
        /// </summary>
        public const float CharacterSoleBelowOrigin = 0f;
        public const float VisualRootLocalY = CharacterSoleBelowOrigin - ControllerSkinWidth;

        public const float FallRespawnY = -15f;

        // ---- Camera (3.3)
        public const float CameraShoulder = 1.3f;
        public const float CameraHeight = 0.5f;
        public const float CameraDistance = 4.8f;
        public const float CameraFov = 84f;
        public const float CameraNear = 0.05f;
        public const float CameraFar = 80f;
        public const float CameraCollisionRadius = 0.22f;
        public const float CameraBackstopMargin = 0.06f;
        public const float CameraHideDistance = 1.5f;
        public const float CameraPivotHeight = 1.7f;

        public const float DamageShakeDuration = 0.22f;
        public const float DamageShakeStrength = 0.0825f;
        public const float DamageShakeRollDegrees = 0.75f;
        public const float ShakePhaseSpeed = 72f;
        public const float ShakeOffsetPhaseX = 1.7f;
        public const float ShakeOffsetPhaseY = 1.3f;
        public const float ShakeRollPhase = 0.9f;

        // ---- Animation (3.4)
        public const float LocomotionBlend = 0.30f;
        public const float IdleBlend = 0.12f;
        public const float JumpStartBlend = 0.10f;
        public const float AirBlend = 0.20f;
        public const float LandBlend = 0.12f;
        public const float LandMovingHold = 0.08f;
        public const float LandMovingSpeed = 0.75f;
        public const float LocomotionMovingSpeed = 0.15f;
        public const float StrafeThresholdFactor = 0.9f;
        public const float WalkSpeedFraction = 0.55f;
        public const float DefaultClipLength = 0.4f;

        // ---- Health / lifecycle (3.6)
        public const int MaxHealth = 100;
        public const float RespawnDelay = 5f;
    }

    public enum PlayerAnimState
    {
        Locomotion = 0,
        JumpStart = 1,
        Airborne = 2,
        Land = 3,
    }

    /// <summary>Names of the 9 Animator states/clips from Module 2.</summary>
    public static class PlayerClips
    {
        public const string Idle = "Idle_A";
        public const string WalkForward = "Walking_A";
        public const string RunForward = "Running_A";
        public const string WalkBackward = "Walking_Backwards";
        public const string StrafeLeft = "Running_Strafe_Left";
        public const string StrafeRight = "Running_Strafe_Right";
        public const string JumpStart = "Jump_Start";
        public const string JumpIdle = "Jump_Idle";
        public const string JumpLand = "Jump_Land";
    }
}
