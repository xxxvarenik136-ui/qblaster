using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Core;
using QBLASTER.Dev;
using QBLASTER.EditorTools;
using QBLASTER.Player;
using QBLASTER.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode checks for Module 3: pure movement/look/animation/camera formulas, the 128-frame input
    /// ring buffer, the Player prefab structure (CharacterController, camera rig, team meshes) and the
    /// Module 3 debug scene (walls, CameraCeiling, DeathCamera, single active AudioListener, HUD).
    /// </summary>
    public sealed class Module3Tests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        private const string DebugScenePath = "Assets/_Project/Scenes/Dev/Module3Debug.unity";

        private static void AssertClose(float expected, float actual, float tolerance, string message)
        {
            Assert.AreEqual(expected, actual, tolerance, message);
        }

        // ------------------------------------------------------------ constants and formulas

        [Test]
        public void PlayerTuning_MatchesMigrationNumbers()
        {
            Assert.AreEqual(128, PlayerTuning.MaxInputHistory);
            AssertClose(0.0042f, PlayerTuning.TouchLookSensitivityRadPerPixel, 1e-7f, "look sensitivity");
            AssertClose(0.05f, PlayerTuning.JoystickPriorityThreshold, 1e-7f, "joystick threshold");
            AssertClose(-62f, PlayerTuning.MinPitchDegrees, 0f, "min pitch");
            AssertClose(52f, PlayerTuning.MaxPitchDegrees, 0f, "max pitch");
            AssertClose(-15f, PlayerTuning.DefaultPitchDegrees, 0f, "default pitch");
            AssertClose(0.12f, PlayerTuning.CoyoteTime, 1e-6f, "coyote");
            AssertClose(0.15f, PlayerTuning.JumpBufferTime, 1e-6f, "jump buffer");

            AssertClose(6.5f, PlayerTuning.RunSpeed, 0f, "run speed");
            AssertClose(0.55f, PlayerTuning.BackwardSpeedMultiplier, 0f, "backward multiplier");
            AssertClose(42f, PlayerTuning.Acceleration, 0f, "acceleration");
            AssertClose(55f, PlayerTuning.Deceleration, 0f, "deceleration");
            AssertClose(14f, PlayerTuning.AirAcceleration, 0f, "air acceleration");
            AssertClose(7f, PlayerTuning.JumpVelocity, 0f, "jump velocity");
            AssertClose(18f, PlayerTuning.GravityStrength, 0f, "gravity");

            AssertClose(0.42f, PlayerTuning.ControllerRadius, 0f, "controller radius");
            AssertClose(2.0f, PlayerTuning.ControllerHeight, 0f, "controller height");
            AssertClose(1.0f, PlayerTuning.ControllerCenterY, 0f, "controller center");
            AssertClose(45f, PlayerTuning.ControllerSlopeLimit, 0f, "slope limit");
            AssertClose(0.3f, PlayerTuning.ControllerStepOffset, 0f, "step offset");
            AssertClose(0.08f, PlayerTuning.ControllerSkinWidth, 0f, "skin width");
            AssertClose(-15f, PlayerTuning.FallRespawnY, 0f, "fall respawn Y");

            AssertClose(1.3f, PlayerTuning.CameraShoulder, 0f, "shoulder");
            AssertClose(0.5f, PlayerTuning.CameraHeight, 0f, "camera height");
            AssertClose(4.8f, PlayerTuning.CameraDistance, 0f, "camera distance");
            AssertClose(84f, PlayerTuning.CameraFov, 0f, "fov");
            AssertClose(0.05f, PlayerTuning.CameraNear, 0f, "near");
            AssertClose(80f, PlayerTuning.CameraFar, 0f, "far");
            AssertClose(0.22f, PlayerTuning.CameraCollisionRadius, 0f, "camera radius");
            AssertClose(0.06f, PlayerTuning.CameraBackstopMargin, 0f, "backstop margin");
            AssertClose(1.5f, PlayerTuning.CameraHideDistance, 0f, "hide distance");

            AssertClose(0.22f, PlayerTuning.DamageShakeDuration, 0f, "shake duration");
            AssertClose(0.0825f, PlayerTuning.DamageShakeStrength, 0f, "shake strength");
            AssertClose(0.75f, PlayerTuning.DamageShakeRollDegrees, 0f, "shake roll");

            AssertClose(0.30f, PlayerTuning.LocomotionBlend, 0f, "locomotion blend");
            AssertClose(0.12f, PlayerTuning.IdleBlend, 0f, "idle blend");
            AssertClose(0.10f, PlayerTuning.JumpStartBlend, 0f, "jump start blend");
            AssertClose(0.20f, PlayerTuning.AirBlend, 0f, "air blend");
            AssertClose(0.12f, PlayerTuning.LandBlend, 0f, "land blend");
            AssertClose(0.08f, PlayerTuning.LandMovingHold, 0f, "land moving hold");
            AssertClose(0.75f, PlayerTuning.LandMovingSpeed, 0f, "land moving speed");

            Assert.AreEqual(100, PlayerTuning.MaxHealth);
            AssertClose(5f, PlayerTuning.RespawnDelay, 0f, "respawn delay");
        }

        [Test]
        public void MovementMath_BackpedalWishSpeedsAndRates()
        {
            Vector3 right = Vector3.right;
            Vector3 forward = Vector3.forward;

            Vector3 forwardWish = PlayerMovementMath.ComputeWishVelocity(right, forward, new Vector2(0f, 1f), PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            Assert.AreEqual(new Vector3(0f, 0f, 6.5f), forwardWish, "full forward wish");

            Vector3 backWish = PlayerMovementMath.ComputeWishVelocity(right, forward, new Vector2(0f, -1f), PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            AssertClose(-3.575f, backWish.z, 1e-5f, "full backward wish = 6.5 * 0.55");
            Assert.AreEqual(0f, backWish.x, 1e-6f);

            Vector3 strafeWish = PlayerMovementMath.ComputeWishVelocity(right, forward, new Vector2(1f, 0f), PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            AssertClose(6.5f, strafeWish.x, 1e-5f, "strafing is not slowed down");
            Assert.AreEqual(0f, strafeWish.z, 1e-6f);

            // Clamp to length <= 1 before the backpedal blend: (0,-2) == (0,-1).
            Vector3 clampedWish = PlayerMovementMath.ComputeWishVelocity(right, forward, new Vector2(0f, -2f), PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            AssertClose(-3.575f, clampedWish.z, 1e-5f, "wish input length is clamped to 1");

            // Diagonal back-right: normalized (0.4472, -0.8944), multiplier lerp(1, 0.55, 0.8944) = 0.59751.
            Vector3 diagonalBack = PlayerMovementMath.ComputeWishVelocity(right, forward, new Vector2(0.5f, -1f), PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            AssertClose(1.7369f, diagonalBack.x, 2e-3f, "diagonal back-right x");
            AssertClose(-3.4729f, diagonalBack.z, 2e-3f, "diagonal back-right z");
            AssertClose(3.8838f, diagonalBack.magnitude, 2e-3f, "diagonal back-right speed");

            AssertClose(1f, PlayerMovementMath.SpeedMultiplier(new Vector2(0f, 0f), 0.55f), 1e-6f, "idle multiplier");
            AssertClose(1f, PlayerMovementMath.SpeedMultiplier(new Vector2(1f, 0.5f), 0.55f), 1e-6f, "forward multiplier");
            AssertClose(0.55f, PlayerMovementMath.SpeedMultiplier(new Vector2(0f, -1f), 0.55f), 1e-6f, "backpedal multiplier");

            AssertClose(42f, PlayerMovementMath.AccelerationRate(true, true), 0f, "ground accel");
            AssertClose(55f, PlayerMovementMath.AccelerationRate(true, false), 0f, "ground decel");
            AssertClose(14f, PlayerMovementMath.AccelerationRate(false, true), 0f, "air accel");
            AssertClose(4.9f, PlayerMovementMath.AccelerationRate(false, false), 0f, "air decel (Godot: air_acceleration * 0.35)");

            Assert.IsFalse(PlayerMovementMath.HasInput(Vector2.zero));
            Assert.IsFalse(PlayerMovementMath.HasInput(new Vector2(0.01f, 0f)), "sqrMagnitude == 0.0001 is not > 0.0001");
            Assert.IsTrue(PlayerMovementMath.HasInput(new Vector2(0.02f, 0f)));
        }

        [Test]
        public void MovementMath_LookSensitivityWrapClampAndJoystickPriority()
        {
            AssertClose(0f, PlayerMovementMath.WrapYaw(0f), 1e-5f, "wrap 0");
            AssertClose(-179f, PlayerMovementMath.WrapYaw(181f), 1e-4f, "wrap 181");
            AssertClose(179f, PlayerMovementMath.WrapYaw(-181f), 1e-4f, "wrap -181");
            AssertClose(0f, PlayerMovementMath.WrapYaw(360f), 1e-4f, "wrap 360");
            AssertClose(-1f, PlayerMovementMath.WrapYaw(359f), 1e-4f, "wrap 359");
            Assert.IsTrue(PlayerMovementMath.WrapYaw(180f) >= -180f && PlayerMovementMath.WrapYaw(180f) <= 180f);

            // 100 px * 0.0042 rad/px = 0.42 rad = 24.0642 deg.
            Vector2 aim = PlayerMovementMath.ApplyLook(0f, -15f, new Vector2(100f, 0f), 0.0042f);
            AssertClose(24.0642f, aim.x, 1e-3f, "yaw = pixels.x * 0.0042 rad");
            AssertClose(-15f, aim.y, 1e-5f, "pitch unchanged");

            // Look pixels are Unity-native: y up => pitch increases (Godot convention positive = up).
            aim = PlayerMovementMath.ApplyLook(0f, -15f, new Vector2(0f, 50f), 0.0042f);
            AssertClose(-2.9679f, aim.y, 1e-3f, "50 px up adds 12.032 deg");

            // look_sensitivity scales the same pixel delta.
            Vector2 doubled = PlayerMovementMath.ApplyLook(0f, 0f, new Vector2(100f, 100f), 0.0042f * 2f);
            AssertClose(48.1284f, doubled.x, 2e-3f, "2x sensitivity yaw");
            AssertClose(48.1284f, doubled.y, 2e-3f, "2x sensitivity pitch");

            // Pitch clamps to [-62, 52].
            AssertClose(52f, PlayerMovementMath.ApplyLook(0f, 0f, new Vector2(0f, 100000f), 0.0042f).y, 1e-4f, "pitch max");
            AssertClose(-62f, PlayerMovementMath.ApplyLook(0f, 0f, new Vector2(0f, -100000f), 0.0042f).y, 1e-4f, "pitch min");

            // Large yaw always wraps into [-180, 180].
            float wrapped = PlayerMovementMath.ApplyLook(170f, 0f, new Vector2(100000f, 0f), 0.0042f).x;
            Assert.GreaterOrEqual(wrapped, -180f);
            Assert.LessOrEqual(wrapped, 180f);

            // Joystick priority: strictly greater than 0.05 wins, otherwise keyboard.
            Vector2 keyboard = new Vector2(1f, 0f);
            Vector2 chosen = PlayerMovementMath.ChooseMove(new Vector2(0.04f, 0f), keyboard);
            Assert.AreEqual(keyboard, chosen, "joystick <= 0.05 falls back to keyboard");
            chosen = PlayerMovementMath.ChooseMove(new Vector2(0.05f, 0f), keyboard);
            Assert.AreEqual(keyboard, chosen, "joystick == 0.05 is not > 0.05");
            chosen = PlayerMovementMath.ChooseMove(new Vector2(0.2f, 0f), keyboard);
            Assert.AreEqual(new Vector2(0.2f, 0f), chosen, "joystick > 0.05 overrides keyboard");
            chosen = PlayerMovementMath.ChooseMove(new Vector2(5f, 0f), Vector2.zero);
            Assert.AreEqual(new Vector2(1f, 0f), chosen, "move input is limited to length 1");
            chosen = PlayerMovementMath.ChooseMove(Vector2.zero, new Vector2(1f, 1f));
            AssertClose(1f, chosen.magnitude, 1e-5f, "keyboard diagonal is limited to length 1");
        }

        [Test]
        public void MovementMath_JumpHeightAndAirTimes()
        {
            // v^2 / (2g) = 49 / 36 = 1.3611 m; DoD: jump raises about 1.4 m.
            AssertClose(1.3611f, PlayerMovementMath.JumpApexHeight(), 1e-3f, "ideal jump apex");
            Assert.Greater(PlayerMovementMath.JumpApexHeight(), 1.3f);
            Assert.Less(PlayerMovementMath.JumpApexHeight(), 1.5f);
            AssertClose(7f / 18f, PlayerMovementMath.TimeToApex(), 1e-5f, "time to apex");
            AssertClose(14f / 18f, PlayerMovementMath.FullJumpAirTime(), 1e-5f, "full air time");
        }

        [Test]
        public void InputHistoryBuffer_KeepsLast128FramesInOrder()
        {
            var buffer = new InputHistoryBuffer(PlayerTuning.MaxInputHistory);
            Assert.AreEqual(128, buffer.Capacity);
            Assert.AreEqual(0, buffer.Count);
            Assert.IsFalse(buffer.TryGetLatest(out _));

            for (int i = 1; i <= 128; i++)
            {
                buffer.Add(new PlayerInputFrame { Sequence = i, Move = new Vector2(i, 0f), Jump = i % 2 == 0 });
            }

            Assert.AreEqual(128, buffer.Count);
            Assert.AreEqual(1, buffer[0].Sequence, "oldest after 128 adds");
            Assert.AreEqual(128, buffer[127].Sequence, "newest after 128 adds");
            Assert.AreEqual(128, buffer.TotalAdded);

            for (int i = 129; i <= 200; i++)
            {
                buffer.Add(new PlayerInputFrame { Sequence = i, Move = new Vector2(i, 0f), Jump = i % 2 == 0 });
            }

            Assert.AreEqual(128, buffer.Count, "ring buffer never grows past 128");
            Assert.AreEqual(200, buffer.TotalAdded);
            Assert.AreEqual(73, buffer[0].Sequence, "oldest kept frame after 200 adds");
            Assert.AreEqual(200, buffer[127].Sequence, "newest frame");
            Assert.IsTrue(buffer.TryGetLatest(out PlayerInputFrame latest));
            Assert.AreEqual(200, latest.Sequence);
            Assert.IsFalse(buffer.TryGetBySequence(72, out _), "evicted frame is no longer found");
            Assert.IsTrue(buffer.TryGetBySequence(73, out PlayerInputFrame found));
            Assert.AreEqual(73f, found.Move.x);
            Assert.IsTrue(buffer.TryGetBySequence(200, out _));
            Assert.AreEqual(200, buffer[127].Sequence);

            buffer.Clear();
            Assert.AreEqual(0, buffer.Count);
            Assert.IsFalse(buffer.TryGetLatest(out _));
        }

        [Test]
        public void AnimationMath_SelectsAllNineClipsAndTimings()
        {
            // Idle threshold 0.15 m/s in local velocity.
            Assert.AreEqual("Idle_A", PlayerAnimationMath.SelectLocomotion(Vector2.zero, 6.5f));
            Assert.AreEqual("Idle_A", PlayerAnimationMath.SelectLocomotion(new Vector2(0f, 0.10f), 6.5f));
            Assert.AreEqual("Idle_A", PlayerAnimationMath.SelectLocomotion(new Vector2(0f, 0.15f), 6.5f));

            // Strafe wins when |x| > |y| * 0.9.
            Assert.AreEqual("Running_Strafe_Right", PlayerAnimationMath.SelectLocomotion(new Vector2(0.2f, 0f), 6.5f));
            Assert.AreEqual("Running_Strafe_Left", PlayerAnimationMath.SelectLocomotion(new Vector2(-0.2f, 0f), 6.5f));
            Assert.AreEqual("Running_Strafe_Right", PlayerAnimationMath.SelectLocomotion(new Vector2(0.40f, 0.30f), 6.5f), "|0.4| > |0.3| * 0.9");
            Assert.AreEqual("Running_A", PlayerAnimationMath.SelectLocomotion(new Vector2(0.20f, 4.0f), 6.5f), "|0.2| <= |4.0| * 0.9 is not strafing");

            // Forward: Running_A at >= runSpeed * 0.55 (3.575), Walking_A below.
            Assert.AreEqual("Walking_A", PlayerAnimationMath.SelectLocomotion(new Vector2(0f, 3.5f), 6.5f));
            Assert.AreEqual("Running_A", PlayerAnimationMath.SelectLocomotion(new Vector2(0f, 3.6f), 6.5f));
            Assert.AreEqual("Walking_A", PlayerAnimationMath.SelectLocomotion(new Vector2(0f, 1.95f), 6.5f));

            // Unity local -z is backpedaling.
            Assert.AreEqual("Walking_Backwards", PlayerAnimationMath.SelectLocomotion(new Vector2(0f, -1f), 6.5f));
            Assert.AreEqual("Walking_Backwards", PlayerAnimationMath.SelectLocomotion(new Vector2(0.3f, -3.0f), 6.5f));

            // Phase sync only for non-idle -> non-idle.
            Assert.IsTrue(PlayerAnimationMath.ShouldSyncPhase("Running_A", "Walking_A"));
            Assert.IsTrue(PlayerAnimationMath.ShouldSyncPhase("Running_Strafe_Left", "Running_Strafe_Right"));
            Assert.IsFalse(PlayerAnimationMath.ShouldSyncPhase("Idle_A", "Running_A"));
            Assert.IsFalse(PlayerAnimationMath.ShouldSyncPhase("Running_A", "Idle_A"));
            Assert.IsFalse(PlayerAnimationMath.ShouldSyncPhase("", "Running_A"));
            AssertClose(0.25f, PlayerAnimationMath.NormalizedPhase(2.25f), 1e-5f, "phase wraps");
            AssertClose(0.75f, PlayerAnimationMath.NormalizedPhase(-0.25f), 1e-5f, "negative phase wraps");
            AssertClose(0.25f * 1.0667f, PlayerAnimationMath.StartOffsetSeconds(0.25f, 1.0667f), 1e-4f, "offset in seconds of new clip");

            // Land timings: moving > 0.75 m/s holds 0.08 s, idle plays the full 0.6667 s Jump_Land.
            AssertClose(0.6667f, PlayerAnimationMath.LandTimer(0.6667f, 0.5f), 1e-5f, "idle landing full length");
            AssertClose(0.08f, PlayerAnimationMath.LandTimer(0.6667f, 0.76f), 1e-5f, "moving landing 0.08 s hold");
            AssertClose(0.05f, PlayerAnimationMath.LandTimer(0.05f, 6.5f), 1e-5f, "never longer than the clip itself");
            Assert.IsFalse(PlayerAnimationMath.ShouldLeaveLand(0.3f, 0.1f, 0.5f), "idle landing stays in Jump_Land");
            Assert.IsTrue(PlayerAnimationMath.ShouldLeaveLand(0f, 0.2f, 0.5f), "timer expired leaves land");
            Assert.IsFalse(PlayerAnimationMath.ShouldLeaveLand(0.5f, 0.05f, 5f), "moving hold not reached yet");
            Assert.IsTrue(PlayerAnimationMath.ShouldLeaveLand(0.5f, 0.08f, 5f), "moving hold 0.08 s reached");
            AssertClose(0.12f, PlayerAnimationMath.LandExitBlend(5f), 1e-6f, "moving landing exits with 0.12 blend");
            AssertClose(0.30f, PlayerAnimationMath.LandExitBlend(0.5f), 1e-6f, "idle landing exits with 0.30 blend");
        }

        [Test]
        public void CameraMath_MaskFractionsHideThresholdAndShake()
        {
            Assert.AreEqual(1 << GameLayers.World, GameLayers.CameraBlockMask, "camera collides with World geometry only");
            Assert.AreEqual(new Vector3(1.3f, 0.5f, -4.8f), PlayerCameraMath.DesiredLocalOffset);
            AssertClose(4.998f, PlayerCameraMath.FullDesiredDistance, 1e-3f, "full pivot->camera distance");

            // No hits -> full distance.
            AssertClose(1f, PlayerCameraMath.SafeFraction(false, 0f, false, 0f, 3.546f), 1e-6f, "no obstruction");
            // Sphere cast hit at 2.0 of 3.5.
            AssertClose(2f / 3.5f, PlayerCameraMath.SafeFraction(true, 2f, false, 0f, 3.5f), 1e-5f, "sphere hit fraction");
            // Backstop ray at 1.0 -> (1.0 - 0.06) / 3.5.
            AssertClose(0.94f / 3.5f, PlayerCameraMath.SafeFraction(false, 0f, true, 1f, 3.5f), 1e-5f, "backstop ray with 0.06 m margin");
            // min(sphere, ray) wins.
            AssertClose(0.94f / 3.5f, PlayerCameraMath.SafeFraction(true, 2f, true, 1f, 3.5f), 1e-5f, "min of sphere and ray");
            AssertClose(1f / 3.5f, PlayerCameraMath.SafeFraction(true, 1f, true, 2f, 3.5f), 1e-5f, "sphere wins when smaller");
            // Ray closer than the 0.06 margin collapses to the pivot.
            AssertClose(0f, PlayerCameraMath.SafeFraction(false, 0f, true, 0.05f, 3.5f), 1e-6f, "backstop margin clamps to 0");
            // Fractions clamp to 1.
            AssertClose(1f, PlayerCameraMath.SphereFraction(true, 5f, 3.5f), 1e-6f, "fraction clamped to 1");
            AssertClose(0f, PlayerCameraMath.SphereFraction(true, 0f, 3.5f), 1e-6f, "fraction 0");

            // Hide the model strictly below 1.5 m.
            Assert.IsTrue(PlayerCameraMath.ShouldHideModel(1.49f));
            Assert.IsFalse(PlayerCameraMath.ShouldHideModel(1.5f));
            Assert.IsFalse(PlayerCameraMath.ShouldHideModel(1.51f));
            AssertClose(2.499f, PlayerCameraMath.SafeDistance(0.5f), 1e-3f, "safe distance = full * fraction");
            Assert.IsFalse(PlayerCameraMath.ShouldHideModel(PlayerCameraMath.SafeDistance(0.5f)), "2.5 m keeps the model visible");
            Assert.IsFalse(PlayerCameraMath.ShouldHideModel(PlayerCameraMath.SafeDistance(0.4f)), "2.0 m keeps the model visible");
            Assert.IsTrue(PlayerCameraMath.ShouldHideModel(PlayerCameraMath.SafeDistance(0.3f)), "1.5 m hides the model");

            // Shake: phase 0 -> (0, +0.0825, 0) at fade 1, roll 0; bounded by amplitude and 0.75 deg.
            Vector3 start = PlayerCameraMath.ShakeOffset(0f, 1f);
            AssertClose(0f, start.x, 1e-6f, "shake x at phase 0");
            AssertClose(0.0825f, start.y, 1e-6f, "shake y at phase 0");
            AssertClose(0f, start.z, 1e-6f, "shake never touches Z");
            AssertClose(0f, PlayerCameraMath.ShakeRollDegrees(0f, 1f), 1e-6f, "roll at phase 0");
            for (int i = 0; i < 20; i++)
            {
                float phase = i * 0.7f;
                Vector3 offset = PlayerCameraMath.ShakeOffset(phase, 0.5f);
                Assert.LessOrEqual(Mathf.Abs(offset.x), 0.0825f * 0.5f + 1e-5f, "shake X scales with linear fade");
                Assert.LessOrEqual(Mathf.Abs(offset.y), 0.0825f * 0.5f + 1e-5f, "shake Y scales with linear fade");
                Assert.LessOrEqual(offset.magnitude, 0.0825f * 0.5f * Mathf.Sqrt(2f) + 1e-5f, "shake vector bound");
                Assert.LessOrEqual(Mathf.Abs(PlayerCameraMath.ShakeRollDegrees(phase, 0.5f)), 0.75f * 0.5f + 1e-5f, "roll bound");
            }

            Assert.AreEqual(Vector3.zero, PlayerCameraMath.ShakeOffset(1.1f, 0f), "fade 0 -> zero offset");
            AssertClose(0f, PlayerCameraMath.ShakeRollDegrees(1.1f, 0f), 1e-6f, "fade 0 -> zero roll");
        }

        [Test]
        public void TeamValidation_OnlyBlueAndRed()
        {
            Assert.IsTrue(PlayerController.IsValidTeam("blue"));
            Assert.IsTrue(PlayerController.IsValidTeam("red"));
            Assert.IsFalse(PlayerController.IsValidTeam("Blue"));
            Assert.IsFalse(PlayerController.IsValidTeam("green"));
            Assert.IsFalse(PlayerController.IsValidTeam(""));
            Assert.IsFalse(PlayerController.IsValidTeam(null));
        }

        // ------------------------------------------------------------ prefab

        [Test]
        public void PlayerPrefab_HasCharacterControllerCameraRigAndTeamMeshes()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab);
            Assert.AreEqual(GameLayers.Player, prefab.layer);
            Assert.IsNull(prefab.GetComponent<Rigidbody>(), "Player uses CharacterController, no Rigidbody");

            // CharacterController body from Migration.md 3.2.
            var controller = prefab.GetComponent<CharacterController>();
            Assert.IsNotNull(controller);
            AssertClose(0.42f, controller.radius, 1e-5f, "cc radius");
            AssertClose(2.0f, controller.height, 1e-5f, "cc height");
            Assert.AreEqual(new Vector3(0f, 1f, 0f), controller.center, "cc center");
            AssertClose(45f, controller.slopeLimit, 1e-4f, "cc slope");
            AssertClose(0.3f, controller.stepOffset, 1e-5f, "cc step");
            AssertClose(0.08f, controller.skinWidth, 1e-5f, "cc skin");

            // Runtime components.
            Assert.IsNotNull(prefab.GetComponent<PlayerMotor>());
            Assert.IsNotNull(prefab.GetComponent<PlayerLifecycle>());
            Assert.IsNotNull(prefab.GetComponent<PlayerInput>());
            Assert.IsNotNull(prefab.GetComponent<PlayerAnimation>());
            Assert.IsNotNull(prefab.GetComponent<PlayerTeamVisual>());
            Transform playerVisualRoot = prefab.transform.Find("VisualRoot");
            Assert.IsNotNull(playerVisualRoot);
            Assert.AreEqual(PlayerTuning.VisualRootLocalY, playerVisualRoot.localPosition.y, 1e-5f,
                "VisualRoot Y aligns the mannequin soles with the floor (-skinWidth = -0.08)");
            Assert.AreEqual(-0.08f, PlayerTuning.VisualRootLocalY, 1e-5f);
            var playerController = prefab.GetComponent<PlayerController>();
            Assert.IsNotNull(playerController);
            Assert.AreEqual("blue", playerController.GetTeam(), "Player is blue by default");

            // CameraPivot + Camera.
            Transform pivot = prefab.transform.Find("CameraPivot");
            Assert.IsNotNull(pivot);
            Assert.AreEqual(new Vector3(0f, 1.7f, 0f), pivot.localPosition, "pivot height 1.7");
            Transform cameraTransform = pivot.Find(Module3PrefabBuilder.CameraObjectName);
            Assert.IsNotNull(cameraTransform, "Camera must be a child of CameraPivot");
            AssertVector(new Vector3(1.3f, 0.5f, -4.8f), cameraTransform.localPosition, 1e-5f, "camera local offset");
            Assert.AreEqual(Quaternion.identity, cameraTransform.localRotation, "camera looks along +Z");
            var camera = cameraTransform.GetComponent<Camera>();
            Assert.IsNotNull(camera);
            AssertClose(84f, camera.fieldOfView, 1e-4f, "fov");
            AssertClose(0.05f, camera.nearClipPlane, 1e-5f, "near");
            AssertClose(80f, camera.farClipPlane, 1e-5f, "far");
            Assert.AreEqual("MainCamera", cameraTransform.tag);
            Assert.IsNotNull(cameraTransform.GetComponent<CameraQualityApplier>(), "FXAA needs CameraQualityApplier on the gameplay camera");
            var listener = cameraTransform.GetComponent<AudioListener>();
            Assert.IsNotNull(listener, "Gameplay camera owns the AudioListener");
            Assert.IsTrue(listener.enabled);

            var playerCamera = pivot.GetComponent<PlayerCamera>();
            Assert.IsNotNull(playerCamera, "PlayerCamera lives on CameraPivot");
            Assert.AreSame(camera, playerCamera.GameplayCamera);
            Assert.AreSame(listener, playerCamera.GameplayListener);
            Assert.IsNull(playerCamera.DeathCamera, "DeathCamera is wired per scene (prototype in Module3Debug, main scene in Module 9)");

            // Exactly one AudioListener in the prefab.
            var prefabListeners = prefab.GetComponentsInChildren<AudioListener>(true);
            Assert.AreEqual(1, prefabListeners.Length, "Player prefab must contain exactly one AudioListener");
            Assert.AreEqual(1, prefabListeners.Count(l => l.enabled));

            // Animator untouched and assigned to PlayerAnimation.
            var animator = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator);
            Transform skeletonRoot = Module2PrefabBuilder.FindDeepChild(prefab.transform, "root");
            Assert.IsNotNull(skeletonRoot, "Skeleton root bone missing");
            Assert.IsNotNull(animator.gameObject.GetComponent<SkeletonRootFixer>(),
                "Converted Blue/Red models need SkeletonRootFixer so the Animator keeps the character upright in Play Mode");
            Assert.AreEqual("CharacterAnimator", animator.runtimeAnimatorController.name);
            Assert.IsFalse(animator.applyRootMotion);
            var playerAnimation = prefab.GetComponent<PlayerAnimation>();
            Assert.AreSame(animator, playerAnimation.Animator);

            // Team visual: 6 renderer pairs, blue/red meshes are different team UV variants.
            var teamVisual = prefab.GetComponent<PlayerTeamVisual>();
            Assert.AreEqual(6, teamVisual.RendererCount);
            Assert.AreEqual("Mat_Mannequin_Blue", teamVisual.BlueMaterial.name);
            Assert.AreEqual("Mat_Mannequin_Red", teamVisual.RedMaterial.name);
            bool foundArmRight = false;
            for (int i = 0; i < teamVisual.RendererCount; i++)
            {
                SkinnedMeshRenderer renderer = teamVisual.GetRenderer(i);
                Mesh blueMesh = teamVisual.GetTeamMesh("blue", i);
                Mesh redMesh = teamVisual.GetTeamMesh("red", i);
                Assert.IsNotNull(renderer, "renderer " + i);
                Assert.IsNotNull(blueMesh, "blue mesh " + i);
                Assert.IsNotNull(redMesh, "red mesh " + i);
                Assert.AreNotSame(blueMesh, redMesh, "red variant must be its own mesh asset");
                Assert.AreEqual("Mat_Mannequin_Blue", renderer.sharedMaterial.name, "prefab default is blue");
                if (renderer.name.Contains("ArmRight"))
                {
                    foundArmRight = true;
                    AssertClose(0.60f, blueMesh.uv.Max(uv => uv.x), 0.03f, "blue UV variant");
                    AssertClose(0.84f, redMesh.uv.Max(uv => uv.x), 0.03f, "red UV variant");
                }
            }

            Assert.IsTrue(foundArmRight, "ArmRight renderer missing");
            Transform socket = Module2PrefabBuilder.FindDeepChild(prefab.transform, "WeaponSocket");
            Assert.IsNotNull(socket);
            Assert.AreEqual("hand.r", socket.parent.name, "WeaponSocket stays under hand.r");

            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                Assert.Greater(t.localScale.x, 0f);
                Assert.Greater(t.localScale.y, 0f);
                Assert.Greater(t.localScale.z, 0f);
            }
        }

        private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance, string message)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, message + ".x");
            Assert.AreEqual(expected.y, actual.y, tolerance, message + ".y");
            Assert.AreEqual(expected.z, actual.z, tolerance, message + ".z");
        }

        // ------------------------------------------------------------ debug scene

        [Test]
        public void DebugScene_HasWallsCameraCeilingDeathCameraAndSingleActiveListener()
        {
            Assert.IsTrue(System.IO.File.Exists(DebugScenePath), "Module3Debug scene must exist");
            Assert.IsTrue(System.IO.File.Exists(DebugScenePath), "Module3Debug scene asset is kept for dev checks");
            Assert.IsFalse(
                EditorBuildSettings.scenes.Any(s => s.path == DebugScenePath && s.enabled),
                "Module3Debug is excluded from the final player build (Module 9 decision)");

            bool openedHere = false;
            Scene scene = SceneManager.GetSceneByPath(DebugScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(DebugScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                GameObject root = roots.FirstOrDefault(r => r.name == "Module3Debug");
                Assert.IsNotNull(root, "Module3Debug root missing");
                Transform rootTransform = root.transform;

                // Floor and static world walls for camera collision.
                Transform ground = rootTransform.Find("Ground");
                Assert.IsNotNull(ground);
                Assert.AreEqual(GameLayers.World, ground.gameObject.layer);
                Assert.IsNotNull(ground.GetComponent<BoxCollider>());
                Transform cameraWall = rootTransform.Find("CameraTestWall_Back");
                Assert.IsNotNull(cameraWall, "Wall behind spawn for camera collision test");
                Assert.AreEqual(GameLayers.World, cameraWall.gameObject.layer);
                Assert.IsTrue(cameraWall.gameObject.isStatic);
                Assert.IsNotNull(rootTransform.Find("CorridorWall_Left"));
                Assert.IsNotNull(rootTransform.Find("CorridorWall_Right"));

                // CameraCeiling on CameraBlocker (used by decision 9.2 B).
                Transform ceiling = rootTransform.Find(Module3SceneBuilder.CameraCeilingName);
                Assert.IsNotNull(ceiling);
                Assert.AreEqual(GameLayers.CameraBlocker, ceiling.gameObject.layer);
                var ceilingBox = ceiling.GetComponent<BoxCollider>();
                Assert.IsNotNull(ceilingBox);
                Assert.AreEqual(new Vector3(40f, 0.2f, 40f), ceilingBox.size);
                Assert.AreEqual(new Vector3(0f, 3.9f, 0f), ceilingBox.center);

                // Spawn + player instance.
                Transform spawn = rootTransform.Find(Module3SceneBuilder.SpawnName);
                Assert.IsNotNull(spawn);
                Assert.AreEqual(Module3SceneBuilder.SpawnPosition, spawn.position);

                PlayerController player = null;
                foreach (GameObject r in roots)
                {
                    player = r.GetComponentInChildren<PlayerController>(true);
                    if (player != null)
                    {
                        break;
                    }
                }

                Assert.IsNotNull(player, "Player instance missing in debug scene");
                Assert.AreEqual(GameLayers.Player, player.gameObject.layer);
                Assert.AreEqual(1, roots.Count(r => r.GetComponentsInChildren<PlayerController>(true).Length > 0), "Exactly one Player in the debug scene");
                PlayerCamera rig = player.CameraRig;
                Assert.IsNotNull(rig);

                // Death camera prototype.
                GameObject deathObject = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == Module3SceneBuilder.DeathCameraName)
                    .Select(t => t.gameObject)
                    .FirstOrDefault();
                Assert.IsNotNull(deathObject, "DeathCamera prototype missing");
                var deathCamera = deathObject.GetComponent<Camera>();
                Assert.IsNotNull(deathCamera);
                Assert.AreEqual("Untagged", deathObject.tag, "DeathCamera must not steal the MainCamera tag");
                Assert.IsFalse(deathCamera.enabled, "DeathCamera starts disabled");
                var deathListener = deathObject.GetComponent<AudioListener>();
                Assert.IsNotNull(deathListener, "DeathCamera has its own (disabled) AudioListener");
                Assert.IsFalse(deathListener.enabled, "Death listener starts disabled");
                Assert.IsNotNull(deathObject.GetComponent<CameraQualityApplier>(), "FXAA applier on death camera (settings requirement)");
                Assert.AreSame(deathCamera, rig.DeathCamera, "PlayerCamera must reference the scene DeathCamera");
                Assert.AreSame(deathListener, rig.DeathListener);

                // Gameplay camera active, exactly one enabled listener in the scene.
                Assert.IsNotNull(rig.GameplayCamera);
                Assert.IsTrue(rig.GameplayCamera.enabled);
                Assert.IsNotNull(rig.GameplayListener);
                Assert.IsTrue(rig.GameplayListener.enabled);
                Assert.IsNotNull(rig.GameplayCamera.GetComponent<CameraQualityApplier>());

                List<AudioListener> listeners = roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).ToList();
                Assert.AreEqual(2, listeners.Count, "One listener on gameplay camera, one on death camera");
                Assert.AreEqual(1, listeners.Count(l => l.enabled), "Exactly one enabled AudioListener in the scene");

                // Temporary debug HUD is wired to the player.
                Module3DebugHud hud = roots.SelectMany(r => r.GetComponentsInChildren<Module3DebugHud>(true)).FirstOrDefault();
                Assert.IsNotNull(hud, "Module3DebugHud missing");
                var serializedHud = new SerializedObject(hud);
                Assert.AreSame(player, serializedHud.FindProperty("player").objectReferenceValue, "HUD must reference the scene player");
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
