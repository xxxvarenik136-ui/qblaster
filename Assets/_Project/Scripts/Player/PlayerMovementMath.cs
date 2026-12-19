using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Pure movement and look formulas from Migration.md 3.1-3.2 (Godot player.gd simulate/input).
    /// Kept free of scene dependencies so EditMode tests can verify every rule directly.
    /// </summary>
    public static class PlayerMovementMath
    {
        /// <summary>Wraps yaw into [-180, 180) degrees.</summary>
        public static float WrapYaw(float yawDegrees)
        {
            return Mathf.Repeat(yawDegrees + 180f, 360f) - 180f;
        }

        /// <summary>
        /// Applies look drag in pixels (x = right, y = up) with radPerPixel sensitivity.
        /// Returns (yawDegrees, pitchDegrees): yaw wrapped to [-180, 180], pitch clamped to [-62, 52].
        /// </summary>
        public static Vector2 ApplyLook(float yawDegrees, float pitchDegrees, Vector2 pixelDelta, float radPerPixel)
        {
            Vector2 deltaDegrees = pixelDelta * (radPerPixel * Mathf.Rad2Deg);
            float yaw = WrapYaw(yawDegrees + deltaDegrees.x);
            float pitch = Mathf.Clamp(
                pitchDegrees + deltaDegrees.y,
                PlayerTuning.MinPitchDegrees,
                PlayerTuning.MaxPitchDegrees);
            return new Vector2(yaw, pitch);
        }

        public static Vector2 ClampMove(Vector2 move)
        {
            return move.sqrMagnitude > 1f ? move.normalized : move;
        }

        /// <summary>
        /// Touch joystick wins when its length is greater than 0.05; otherwise keyboard.
        /// Result length is limited to 1.
        /// </summary>
        public static Vector2 ChooseMove(Vector2 touchMove, Vector2 keyboardMove)
        {
            float thresholdSqr = PlayerTuning.JoystickPriorityThreshold * PlayerTuning.JoystickPriorityThreshold;
            Vector2 chosen = touchMove.sqrMagnitude > thresholdSqr ? touchMove : keyboardMove;
            return ClampMove(chosen);
        }

        public static float Backpedal(Vector2 move)
        {
            return Mathf.Clamp01(Mathf.Max(0f, -move.y));
        }

        public static float SpeedMultiplier(Vector2 move, float backwardMultiplier)
        {
            return Mathf.Lerp(1f, backwardMultiplier, Backpedal(ClampMove(move)));
        }

        /// <summary>
        /// wish = (right * move.x + forward * move.y) normalized to length &lt;= 1,
        /// scaled by runSpeed * lerp(1, backwardMultiplier, max(0, -move.y)).
        /// </summary>
        public static Vector3 ComputeWishVelocity(Vector3 right, Vector3 forward, Vector2 move, float runSpeed, float backwardMultiplier)
        {
            Vector2 clamped = ClampMove(move);
            float multiplier = Mathf.Lerp(1f, backwardMultiplier, Backpedal(clamped));
            Vector3 direction = right * clamped.x + forward * clamped.y;
            return direction * (runSpeed * multiplier);
        }

        /// <summary>
        /// Grounded with input: acceleration; grounded without input: deceleration;
        /// airborne with input: air acceleration; airborne without input: air acceleration * 0.35
        /// (Godot player.gd line 279; Migration.md 3.2 lists the simplified air value).
        /// </summary>
        public static float AccelerationRate(bool grounded, bool hasInput)
        {
            if (grounded)
            {
                return hasInput ? PlayerTuning.Acceleration : PlayerTuning.Deceleration;
            }

            return hasInput
                ? PlayerTuning.AirAcceleration
                : PlayerTuning.AirAcceleration * PlayerTuning.AirNoInputDecelerationFactor;
        }

        public static bool HasInput(Vector2 move)
        {
            return move.sqrMagnitude > 0.0001f;
        }

        /// <summary>Ideal ballistic apex height for jumpVelocity and gravityStrength: v^2 / (2g).</summary>
        public static float JumpApexHeight()
        {
            return (PlayerTuning.JumpVelocity * PlayerTuning.JumpVelocity) / (2f * PlayerTuning.GravityStrength);
        }

        /// <summary>Time to reach the apex (v / g).</summary>
        public static float TimeToApex()
        {
            return PlayerTuning.JumpVelocity / PlayerTuning.GravityStrength;
        }

        /// <summary>Total airborne time on flat ground (2v / g).</summary>
        public static float FullJumpAirTime()
        {
            return 2f * TimeToApex();
        }
    }

    /// <summary>Pure animation selection and timing rules from Migration.md 3.4 (Godot player.gd).</summary>
    public static class PlayerAnimationMath
    {
        /// <summary>
        /// planarLocalVelocity = (local x, local z) in the player's frame (Unity: +z forward, -z backward).
        /// Mirrors Godot _update_locomotion_animation with the coordinate handedness adapted.
        /// </summary>
        public static string SelectLocomotion(Vector2 planarLocalVelocity, float runSpeed)
        {
            float speed = planarLocalVelocity.magnitude;
            if (speed > PlayerTuning.LocomotionMovingSpeed)
            {
                float absX = Mathf.Abs(planarLocalVelocity.x);
                float absY = Mathf.Abs(planarLocalVelocity.y);
                if (absX > absY * PlayerTuning.StrafeThresholdFactor)
                {
                    return planarLocalVelocity.x > 0f ? PlayerClips.StrafeRight : PlayerClips.StrafeLeft;
                }

                // Unity local +z is forward, so negative z is backpedaling.
                if (planarLocalVelocity.y < 0f)
                {
                    return PlayerClips.WalkBackward;
                }

                if (speed < runSpeed * PlayerTuning.WalkSpeedFraction)
                {
                    return PlayerClips.WalkForward;
                }

                return PlayerClips.RunForward;
            }

            return PlayerClips.Idle;
        }

        /// <summary>Phase sync only for non-idle -> non-idle transitions.</summary>
        public static bool ShouldSyncPhase(string previousClip, string nextClip)
        {
            return !string.IsNullOrEmpty(previousClip)
                && previousClip != PlayerClips.Idle
                && nextClip != PlayerClips.Idle;
        }

        public static float NormalizedPhase(float animatorNormalizedTime)
        {
            return Mathf.Repeat(animatorNormalizedTime, 1f);
        }

        public static float StartOffsetSeconds(float normalizedPhase, float nextClipLength)
        {
            return Mathf.Repeat(normalizedPhase, 1f) * Mathf.Max(nextClipLength, 0f);
        }

        /// <summary>Moving landings hold the planted pose for only 0.08 s; idle landings play the full Jump_Land.</summary>
        public static float LandTimer(float fullLandLength, float planarSpeed)
        {
            return planarSpeed > PlayerTuning.LandMovingSpeed
                ? Mathf.Min(fullLandLength, PlayerTuning.LandMovingHold)
                : fullLandLength;
        }

        public static bool ShouldLeaveLand(float timer, float landElapsed, float planarSpeed)
        {
            return timer <= 0f
                || (planarSpeed > PlayerTuning.LandMovingSpeed && landElapsed >= PlayerTuning.LandMovingHold);
        }

        public static float LandExitBlend(float planarSpeed)
        {
            return planarSpeed > PlayerTuning.LandMovingSpeed
                ? PlayerTuning.LandBlend
                : PlayerTuning.LocomotionBlend;
        }
    }

    /// <summary>Pure camera collision/shake formulas from Migration.md 3.3.</summary>
    public static class PlayerCameraMath
    {
        public static Vector3 DesiredLocalOffset =>
            new Vector3(PlayerTuning.CameraShoulder, PlayerTuning.CameraHeight, -PlayerTuning.CameraDistance);

        /// <summary>Full distance from the pivot to the desired camera position (~3.546 m).</summary>
        public static float FullDesiredDistance => DesiredLocalOffset.magnitude;

        public static float SphereFraction(bool hit, float hitDistance, float fullDistance)
        {
            if (!hit || fullDistance <= 1e-5f)
            {
                return 1f;
            }

            return Mathf.Clamp01(hitDistance / fullDistance);
        }

        /// <summary>Backstop ray: allowed distance = max(rayHit - 0.08, 0).</summary>
        public static float RayFraction(bool hit, float hitDistance, float fullDistance)
        {
            if (!hit || fullDistance <= 1e-5f)
            {
                return 1f;
            }

            float allowed = Mathf.Max(hitDistance - PlayerTuning.CameraBackstopMargin, 0f);
            return Mathf.Clamp01(allowed / fullDistance);
        }

        public static float SafeFraction(bool sphereHit, float sphereDistance, bool rayHit, float rayDistance, float fullDistance)
        {
            return Mathf.Min(
                SphereFraction(sphereHit, sphereDistance, fullDistance),
                RayFraction(rayHit, rayDistance, fullDistance));
        }

        public static float SafeDistance(float safeFraction)
        {
            return FullDesiredDistance * Mathf.Clamp01(safeFraction);
        }

        public static bool ShouldHideModel(float safeDistance)
        {
            return safeDistance < PlayerTuning.CameraHideDistance;
        }

        public static Vector3 ShakeOffset(float phase, float fade)
        {
            return new Vector3(
                Mathf.Sin(phase * PlayerTuning.ShakeOffsetPhaseX),
                Mathf.Cos(phase * PlayerTuning.ShakeOffsetPhaseY),
                0f) * (PlayerTuning.DamageShakeStrength * fade);
        }

        public static float ShakeRollDegrees(float phase, float fade)
        {
            return Mathf.Sin(phase * PlayerTuning.ShakeRollPhase) * PlayerTuning.DamageShakeRollDegrees * fade;
        }
    }
}
