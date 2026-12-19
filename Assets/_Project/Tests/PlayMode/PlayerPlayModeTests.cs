using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Core;
using QBLASTER.Player;
using QBLASTER.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = QBLASTER.Player.PlayerInput;
using SettingsService = QBLASTER.Settings.SettingsService;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 3: movement on CharacterController, coyote/jump buffer, input gathering
    /// and 128-frame history, animation state machine (timings, phase sync), blue/red team swap,
    /// health/death/respawn (single 5 s timer), single AudioListener with the death camera, camera
    /// collision/hide/shake and CameraBlocker/WORLD mask.
    /// </summary>
    public sealed class PlayerPlayModeTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        private const string TestSceneName = "PlayerPlayModeTestScene";

        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private Scene _testScene;
        private bool _lookSensitivityRestored = true;
        private float _originalLookSensitivity = 1f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Run every test in a clean local scene. FoundationPlayModeTests (which may run before us)
            // leaves FoundationProbe loaded with its own camera/AudioListener; unload such leftovers.
            Scene existing = SceneManager.GetSceneByName(TestSceneName);
            _testScene = existing.IsValid() && existing.isLoaded
                ? existing
                : SceneManager.CreateScene(TestSceneName);
            SceneManager.SetActiveScene(_testScene);

            var leftovers = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene == _testScene || scene.name == "DontDestroyOnLoad" || scene.name.StartsWith("InitTestScene"))
                {
                    continue;
                }

                leftovers.Add(scene);
            }

            foreach (Scene scene in leftovers)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
                if (unload != null)
                {
                    while (!unload.isDone)
                    {
                        yield return null;
                    }
                }
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!_lookSensitivityRestored)
            {
                SettingsService settings = GameServices.IsReady ? GameServices.Settings : SettingsService.Instance;
                if (settings != null)
                {
                    settings.SetLookSensitivity(_originalLookSensitivity);
                }

                _lookSensitivityRestored = true;
            }

            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    UnityEngine.Object.Destroy(_cleanup[i]);
                }
            }

            _cleanup.Clear();
            Time.timeScale = 1f;
            yield return null;
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------ helpers

        private GameObject CreateBox(string name, Vector3 center, Vector3 size, int layer = GameLayers.World)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = center;
            go.transform.localScale = size;
            go.layer = layer;
            _cleanup.Add(go);
            Physics.SyncTransforms();
            return go;
        }

        private GameObject CreateFloor(float topY = 0f, float sizeXZ = 60f)
        {
            return CreateBox("TestFloor", new Vector3(0f, topY - 0.5f, 0f), new Vector3(sizeXZ, 1f, sizeXZ));
        }

        private PlayerController SpawnPlayer(Vector3 position, float yawDegrees = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "Player.prefab missing");
            GameObject instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0f, yawDegrees, 0f));
            instance.name = "TestPlayer";
            _cleanup.Add(instance);

            // Tests drive the player through SetMoveInput/AddLookInput/RequestJump or manual Simulate.
            // Disabling PlayerInput keeps real keyboard/mouse events out and leaves the Player action map untouched.
            var playerInput = instance.GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = false;
            }

            return instance.GetComponent<PlayerController>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string description)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartupAsDouble > deadline)
                {
                    Assert.Fail("Timed out waiting for: " + description);
                }

                yield return null;
            }
        }

        private static IEnumerator WaitFixedTicks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private static void ManualTicks(PlayerController player, Vector2 move, bool jump, int ticks)
        {
            var frame = new PlayerInputFrame
            {
                Move = move,
                AimYawDegrees = player.AimYawDegrees,
                AimPitchDegrees = player.AimPitchDegrees,
                Jump = jump,
            };
            for (int i = 0; i < ticks; i++)
            {
                player.Simulate(frame, 1f / 60f);
            }
        }

        private int EnabledListenerCount()
        {
            if (!_testScene.IsValid() || !_testScene.isLoaded)
            {
                return 0;
            }

            return _testScene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<AudioListener>(true))
                .Count(listener => listener.isActiveAndEnabled && listener.enabled);
        }

        private static float CircularPhaseDistance(float a, float b)
        {
            float diff = Mathf.Repeat(a - b, 1f);
            return Mathf.Min(diff, 1f - diff);
        }

        private static Transform FindDeep(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == childName)
                {
                    return t;
                }
            }

            return null;
        }

        private static Bounds CombinedBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        // ------------------------------------------------------------ movement

        [UnityTest]
        public IEnumerator Player_AutoLocomotion_ReachesRunAndBackSpeeds_AndJumpHeight()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);
            yield return WaitUntil(() => player.IsGrounded, 1f, "player grounded at start");

            // The converted Blue/Red rigs must be upright at runtime (SkeletonRootFixer + Animator clips).
            Transform rootBone = FindDeep(player.ModelRoot, "root");
            Assert.IsNotNull(rootBone);
            Assert.Less(Quaternion.Angle(rootBone.localRotation, Quaternion.identity), 0.5f, "skeleton root is normalized at runtime");
            Bounds posedBounds = CombinedBounds(player.ModelRoot);
            Assert.Greater(posedBounds.size.y, 2.0f, "character stands upright (height ~2.2 m)");
            Assert.Less(posedBounds.size.z, 1.2f, "character is not lying along Z");
            Assert.AreEqual(0f, LowestSkinnedVertexY(player), 0.03f, "soles rest on the floor in the animated Idle pose");

            // Forward: 6.5 m/s.
            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => player.Velocity.z > 6.49f, 2f, "run speed reached");
            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(6.5f, player.Velocity.z, 0.01f, "run speed 6.5 m/s");
            Assert.AreEqual(6.5f, player.PlanarSpeed, 0.01f, "planar run speed");
            Assert.Less(Mathf.Abs(player.Velocity.x), 0.01f);
            Assert.Greater(player.transform.position.z, 0.8f, "player actually moved forward");

            // Backward: 6.5 * 0.55 = 3.575 m/s.
            player.SetMoveInput(Vector2.down);
            yield return WaitUntil(() => player.Velocity.z < -3.57f && Mathf.Abs(player.Velocity.z + 3.575f) < 0.01f, 2f, "backward speed reached");
            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(-3.575f, player.Velocity.z, 0.01f, "backward speed 3.575 m/s");
            Assert.AreEqual(3.575f, player.PlanarSpeed, 0.01f, "planar backward speed");

            // Stop and jump in place.
            player.SetMoveInput(Vector2.zero);
            yield return WaitUntil(() => player.PlanarSpeed < 0.01f, 1f, "player stops");
            yield return WaitFixedTicks(2);
            float startY = player.transform.position.y;
            float maxY = startY;
            player.RequestJump();
            yield return WaitUntil(() => !player.IsGrounded && player.Velocity.y > 0f, 0.5f, "jump started");
            bool airborne = true;
            double deadline = Time.realtimeSinceStartupAsDouble + 1.5;
            while (airborne && Time.realtimeSinceStartupAsDouble < deadline)
            {
                maxY = Mathf.Max(maxY, player.transform.position.y);
                if (player.IsGrounded)
                {
                    airborne = false;
                }
                else
                {
                    yield return null;
                }
            }

            Assert.IsFalse(airborne, "player must land within 1.5 s");
            float jumpHeight = maxY - startY;
            Assert.Greater(jumpHeight, 1.28f, "jump height should be about 1.36-1.4 m");
            Assert.Less(jumpHeight, 1.5f, "jump height should be about 1.36-1.4 m");
            Assert.AreEqual(startY, player.transform.position.y, 0.06f, "lands back on the floor");
            Assert.IsTrue(player.IsGrounded);
        }

        [UnityTest]
        public IEnumerator Player_Simulate_CoyoteTime_WorksAndExpires()
        {
            CreateFloor(0f);
            CreateBox("Platform", new Vector3(0f, 1.5f, 0f), new Vector3(4f, 3f, 4f)); // top at y = 3
            yield return null;

            // Within coyote time: 4 falling ticks after leaving the ledge, then jump -> still jumps.
            PlayerController player = SpawnPlayer(new Vector3(0f, 3f, 0f));
            player.LocalController = false;
            Physics.SyncTransforms();
            ManualTicks(player, Vector2.zero, false, 3);
            Assert.IsTrue(player.IsGrounded, "grounded on top of the platform");
            Assert.AreEqual(0.12f, player.CoyoteRemaining, 1e-4f, "coyote refilled while grounded");

            int guard = 0;
            while (player.IsGrounded && guard++ < 240)
            {
                ManualTicks(player, Vector2.up, false, 1);
            }

            Assert.Less(guard, 240, "player runs off the ledge");
            Assert.IsFalse(player.IsGrounded, "airborne after leaving the platform");
            Assert.Greater(player.CoyoteRemaining, 0.1f, "coyote timer was refreshed on the last grounded tick");

            ManualTicks(player, Vector2.up, false, 4);
            float coyoteBeforeJump = player.CoyoteRemaining;
            Assert.Greater(coyoteBeforeJump, 0f, "still inside coyote window after 4 ticks");
            ManualTicks(player, Vector2.up, true, 1);
            Assert.IsTrue(player.Motor.JumpStarted, "buffered jump fires inside the coyote window");
            Assert.Greater(player.Velocity.y, 6.5f, "jump velocity applied while airborne (7 - gravity * dt)");
            Assert.AreEqual(0f, player.CoyoteRemaining, 1e-5f, "coyote consumed by the jump");

            // After coyote time expired: jump press in the air must not fire.
            PlayerController late = SpawnPlayer(new Vector3(0f, 3f, 0f));
            late.LocalController = false;
            Physics.SyncTransforms();
            ManualTicks(late, Vector2.zero, false, 3);
            guard = 0;
            while (late.IsGrounded && guard++ < 240)
            {
                ManualTicks(late, Vector2.up, false, 1);
            }

            Assert.IsFalse(late.IsGrounded);
            ManualTicks(late, Vector2.zero, false, 9);
            Assert.AreEqual(0f, late.CoyoteRemaining, 1e-5f, "coyote expired after 9 ticks (0.15 s > 0.12 s)");
            float velocityBefore = late.Velocity.y;
            ManualTicks(late, Vector2.zero, true, 1);
            Assert.IsFalse(late.Motor.JumpStarted, "no jump after coyote expired");
            Assert.Less(late.Velocity.y, velocityBefore, "still falling after the ignored jump press");
            ManualTicks(late, Vector2.zero, false, 4);
            Assert.IsFalse(late.Motor.JumpStarted, "still no jump while falling outside coyote");
            Assert.Less(late.Velocity.y, 0f);
        }

        [UnityTest]
        public IEnumerator Player_Simulate_JumpBuffer_TriggersOnLandingAndExpires()
        {
            CreateFloor(0f);
            yield return null;

            // Drop from 0.15 m: air time ~0.13 s < 0.15 s buffer -> jump fires on landing.
            PlayerController player = SpawnPlayer(new Vector3(0f, 0.15f, 0f));
            player.LocalController = false;
            Physics.SyncTransforms();
            ManualTicks(player, Vector2.zero, false, 1);
            Assert.IsFalse(player.IsGrounded, "slightly above the floor");
            ManualTicks(player, Vector2.zero, true, 1);
            Assert.IsFalse(player.Motor.JumpStarted, "no jump in mid-air without coyote");
            Assert.Greater(player.JumpBufferRemaining, 0f, "jump press is buffered");
            Assert.IsTrue(player.CoyoteRemaining <= 0f, "no coyote in a fresh drop");

            bool jumpedOnLanding = false;
            for (int i = 0; i < 14 && !jumpedOnLanding; i++)
            {
                ManualTicks(player, Vector2.zero, false, 1);
                if (player.Motor.JumpStarted)
                {
                    jumpedOnLanding = true;
                }
            }

            Assert.IsTrue(jumpedOnLanding, "buffered jump must fire when landing inside the 0.15 s window");
            Assert.Greater(player.Velocity.y, 6.9f, "landing jump applies full 7 m/s (grounded jump skips gravity on that tick)");

            // Drop from 1.0 m: air time ~0.33 s > 0.15 s -> buffer expires, no jump on landing.
            PlayerController high = SpawnPlayer(new Vector3(0f, 1.0f, 0f));
            high.LocalController = false;
            Physics.SyncTransforms();
            ManualTicks(high, Vector2.zero, false, 2);
            Assert.IsFalse(high.IsGrounded);
            ManualTicks(high, Vector2.zero, true, 1);
            Assert.IsFalse(high.Motor.JumpStarted);
            for (int i = 0; i < 30; i++)
            {
                ManualTicks(high, Vector2.zero, false, 1);
                Assert.IsFalse(high.Motor.JumpStarted, "expired jump buffer must not trigger a landing jump");
            }

            Assert.AreEqual(0f, high.JumpBufferRemaining, 1e-6f, "jump buffer expired");
            Assert.IsTrue(high.IsGrounded, "landed on the floor");
            Assert.AreEqual(0f, high.Velocity.y, 1e-4f, "stays on the floor");
        }

        // ------------------------------------------------------------ input / history

        [UnityTest]
        public IEnumerator Player_InputGathering_History128_LookSensitivity_AndJoystickPriority()
        {
            SettingsService settings = GameServices.IsReady ? GameServices.Settings : SettingsService.Instance;
            Assert.IsNotNull(settings, "SettingsService must be available for look_sensitivity");
            _originalLookSensitivity = settings.LookSensitivity;
            _lookSensitivityRestored = false;
            settings.SetLookSensitivity(1f);

            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(2);

            // Defaults and look math (100 px * 0.0042 rad/px = 24.0642 deg).
            Assert.AreEqual(-15f, player.AimPitchDegrees, 1e-4f, "default pitch -15 deg");
            Assert.AreEqual(0f, player.AimYawDegrees, 1e-4f, "default yaw 0 deg");
            player.AddLookInput(new Vector2(100f, 0f));
            Assert.AreEqual(24.0642f, player.AimYawDegrees, 0.01f, "yaw += 100 px * 0.0042 rad");
            player.AddLookInput(new Vector2(0f, 50f));
            Assert.AreEqual(-2.9679f, player.AimPitchDegrees, 0.01f, "pitch += 50 px * 0.0042 rad (up is positive)");

            // Wrap and clamps.
            player.AddLookInput(new Vector2(100000f, 0f));
            Assert.GreaterOrEqual(player.AimYawDegrees, -180f);
            Assert.LessOrEqual(player.AimYawDegrees, 180f);
            player.AddLookInput(new Vector2(0f, 100000f));
            Assert.AreEqual(52f, player.AimPitchDegrees, 1e-4f, "pitch clamped at +52");
            player.AddLookInput(new Vector2(0f, -100000f));
            Assert.AreEqual(-62f, player.AimPitchDegrees, 1e-4f, "pitch clamped at -62");
            player.SetAimPitchDegrees(200f);
            Assert.AreEqual(52f, player.AimPitchDegrees, 1e-4f, "SetAimPitchDegrees clamps");
            player.SetAimPitchDegrees(-15f);

            // look_sensitivity scales pixel look.
            settings.SetLookSensitivity(2f);
            float yawBefore = player.AimYawDegrees;
            player.AddLookInput(new Vector2(10f, 0f));
            float expectedYaw = PlayerMovementMath.WrapYaw(yawBefore + 10f * 0.0042f * 2f * Mathf.Rad2Deg);
            Assert.AreEqual(expectedYaw, player.AimYawDegrees, 0.02f, "look_sensitivity 2x doubles the look delta");
            settings.SetLookSensitivity(1f);

            // One frame gathered per FixedUpdate; joystick > 0.05 has priority, <= 0.05 falls back to keyboard (disabled -> zero).
            player.SetMoveInput(new Vector2(0.2f, 0.2f));
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(new Vector2(0.2f, 0.2f), player.LastInputFrame.Move, "touch/joystick move gathered in FixedUpdate");
            Assert.AreEqual(player.AimYawDegrees, player.LastInputFrame.AimYawDegrees, 1e-5f, "frame carries current aim yaw");
            Assert.AreEqual(player.AimPitchDegrees, player.LastInputFrame.AimPitchDegrees, 1e-5f, "frame carries current aim pitch");

            player.SetMoveInput(new Vector2(0.02f, 0.02f));
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Vector2.zero, player.LastInputFrame.Move, "joystick length <= 0.05 falls back to keyboard");
            player.SetMoveInput(Vector2.zero);
            yield return new WaitForFixedUpdate();

            // Ring buffer keeps exactly the last 128 gathered frames.
            player.ClearHistory();
            Assert.AreEqual(0, player.InputHistoryCount);
            yield return WaitFixedTicks(135);
            Assert.AreEqual(128, player.InputHistoryCount, "history capped at 128 frames");
            Assert.IsTrue(player.TryGetHistoryFrame(0, out PlayerInputFrame oldest));
            Assert.IsTrue(player.TryGetHistoryFrame(127, out PlayerInputFrame newest));
            Assert.AreEqual(newest.Sequence, player.LastInputFrame.Sequence);
            Assert.AreEqual(newest.Sequence - 127, oldest.Sequence, "oldest stored frame is newest - 127");
            Assert.AreEqual(1, newest.Sequence - player.TryGetHistoryFrameSafe(player.InputHistoryCount - 2).Sequence, "sequences are consecutive");
            Assert.IsTrue(player.TryGetHistoryBySequence(oldest.Sequence, out _));

            // LocalController=false stops gathering (remote/server copies).
            int sequenceBefore = player.LastInputFrame.Sequence;
            player.LocalController = false;
            yield return WaitFixedTicks(3);
            Assert.AreEqual(sequenceBefore, player.LastInputFrame.Sequence, "no input gathered when localController is false");
            Assert.AreEqual(128, player.InputHistoryCount);
            player.LocalController = true;
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(sequenceBefore + 1, player.LastInputFrame.Sequence, "gathering resumes when localController is true again");

            // RequestJump becomes a single Jump edge in the next gathered frame.
            player.RequestJump();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(player.LastInputFrame.Jump, "RequestJump -> frame.Jump on the next gathered frame");
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(player.LastInputFrame.Jump, "Jump is an edge, not held");
        }

        [UnityTest]
        public IEnumerator Player_DeviceInput_MouseDragLook_KeyboardMoveSpaceJump_JoystickPriority()
        {
            SettingsService settings = GameServices.IsReady ? GameServices.Settings : SettingsService.Instance;
            Assert.IsNotNull(settings);
            _originalLookSensitivity = settings.LookSensitivity;
            _lookSensitivityRestored = false;
            settings.SetLookSensitivity(1f);

            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            PlayerInput input = player.GetComponent<PlayerInput>();
            input.enabled = true; // project-wide QBlasterControls Player map enabled by the component
            yield return null;
            yield return WaitFixedTicks(3);

            Mouse mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            try
            {
                // Mouse delta without holding LMB is ignored (Godot drag-to-look emulation).
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(100f, 100f), delta = new Vector2(80f, 0f), buttons = 0 });
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(100f, 100f), delta = Vector2.zero, buttons = 0 });
                yield return null;
                Assert.AreEqual(0f, player.AimYawDegrees, 0.1f, "mouse movement without LMB must not rotate the camera");

                // LMB held + 50 px right, 25 px up: yaw += 50*0.0042 rad, pitch += 25*0.0042 rad.
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(150f, 125f), delta = new Vector2(50f, 25f), buttons = 1 });
                yield return WaitUntil(() => Mathf.Abs(player.AimYawDegrees) > 0.5f, 0.5f, "LMB drag look applied");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(150f, 125f), delta = Vector2.zero, buttons = 0 });
                yield return null;
                float expectedYaw = 50f * 0.0042f * Mathf.Rad2Deg;
                float expectedPitch = -15f + 25f * 0.0042f * Mathf.Rad2Deg;
                Assert.AreEqual(expectedYaw, player.AimYawDegrees, 0.5f, "mouse drag right increases yaw");
                Assert.AreEqual(expectedPitch, player.AimPitchDegrees, 0.5f, "mouse drag up increases pitch (looks up)");

                // W -> Move.y positive (Unity forward) and the player accelerates along +Z.
                // WaitUntil instead of a single WaitForFixedUpdate: a queued keyboard event is applied on the
                // next dynamic input update, which can land after the next FixedUpdate on a slow frame.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return WaitUntil(() => player.LastInputFrame.Move.y > 0.9f, 0.5f, "W is gathered as forward (y > 0)");
                Assert.Greater(player.LastInputFrame.Move.y, 0.9f, "W is gathered as forward (y > 0)");
                yield return WaitUntil(() => player.Velocity.z > 1f, 1f, "keyboard W moves the player forward");

                // Joystick vector > 0.05 overrides the keyboard.
                player.SetMoveInput(new Vector2(-0.6f, 0f));
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(new Vector2(-0.6f, 0f), player.LastInputFrame.Move, "joystick > 0.05 has priority over keyboard");
                player.SetMoveInput(new Vector2(0.02f, 0.02f));
                yield return new WaitForFixedUpdate();
                Assert.Greater(player.LastInputFrame.Move.y, 0.9f, "joystick <= 0.05 falls back to keyboard in the real gather");
                player.SetMoveInput(Vector2.zero);

                // Release W, then Space -> jump edge is gathered and the player jumps.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return WaitUntil(() => !player.IsGrounded || player.Velocity.y > 1f, 0.8f, "Space triggers a jump through PlayerInput");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                player.SetMoveInput(Vector2.zero);
                if (mouse != null && mouse.added)
                {
                    InputSystem.RemoveDevice(mouse);
                }

                if (keyboard != null && keyboard.added)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        // ------------------------------------------------------------ animation

        [UnityTest]
        public IEnumerator Player_AutoAnimation_LocomotionStates_Blends_AndPhaseSync()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);

            PlayerAnimation animation = player.AnimationController;
            Animator animator = animation.Animator;
            Assert.IsNotNull(animation);
            Assert.IsNotNull(animator);
            yield return WaitUntil(() => animation.CurrentClip == "Idle_A" && animation.State == PlayerAnimState.Locomotion, 1f, "Idle_A at start");
            yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_A"), "Animator default state Idle_A");

            // Idle_A -> Walking_A while accelerating: shortened idle blend 0.12, no phase sync from idle.
            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => animation.CurrentClip == "Walking_A", 1.0f, "Walking_A while accelerating");
            Assert.AreEqual(0.12f, animation.LastBlendSeconds, 1e-4f, "idle -> walk blend 0.12");
            Assert.AreEqual(-1f, animation.LastSyncPhase, 1e-5f, "no phase sync from Idle_A");

            // Walking_A -> Running_A at 3.575 m/s: blend 0.30 and phase sync (non-idle -> non-idle).
            yield return WaitUntil(() => animation.CurrentClip == "Running_A", 1.5f, "Running_A forward");
            Assert.AreEqual(0.30f, animation.LastBlendSeconds, 1e-4f, "Running_A blend 0.30");
            Assert.GreaterOrEqual(animation.LastSyncPhase, 0f, "Walking_A -> Running_A is phase-synced");
            yield return WaitUntil(() => animation.CurrentPhase > 0.2f, 1.5f, "Running_A phase advances");

            // Running_A -> Walking_Backwards: non-idle -> non-idle, phase is preserved.
            player.SetMoveInput(Vector2.down);
            yield return WaitUntil(() => animation.CurrentClip == "Walking_Backwards", 1.5f, "Walking_Backwards");
            Assert.GreaterOrEqual(animation.LastSyncPhase, 0f, "phase sync enabled for non-idle -> non-idle");
            Assert.Greater(animation.LastSyncPhase, 0.1f, "phase did not reset to 0");
            Assert.Less(animation.LastSyncPhase, 1f);
            Assert.AreEqual(0.30f, animation.LastBlendSeconds, 1e-4f, "locomotion blend 0.30 for reverse");
            Assert.IsTrue(animation.CurrentPhase >= animation.LastSyncPhase - 1e-4f, "phase continues from the synced value");

            yield return new WaitForSeconds(0.45f);
            AnimatorStateInfo walkingInfo = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(walkingInfo.IsName("Walking_Backwards"), "Animator reached Walking_Backwards after crossfade");
            Assert.Less(CircularPhaseDistance(Mathf.Repeat(walkingInfo.normalizedTime, 1f), animation.CurrentPhase), 0.2f,
                "Animator normalized time matches the synced phase");

            // Diagonal forward-right -> forward-left: x crosses zero while forward speed stays > 0.15,
            // so StrafeRight -> StrafeLeft is a direct non-idle -> non-idle transition and phase-synced.
            player.SetMoveInput(new Vector2(1f, 0.4f));
            yield return WaitUntil(() => animation.CurrentClip == "Running_Strafe_Right", 1.5f, "Running_Strafe_Right");
            Assert.GreaterOrEqual(animation.LastSyncPhase, 0f, "phase sync Walking_Backwards -> StrafeRight");
            yield return WaitUntil(() => player.Velocity.z > 1.5f, 1.0f, "forward drift established before switching strafe direction");
            player.SetMoveInput(new Vector2(-1f, 0.4f));
            yield return WaitUntil(() => animation.CurrentClip == "Running_Strafe_Left", 1.5f, "Running_Strafe_Left");
            Assert.GreaterOrEqual(animation.LastSyncPhase, 0f, "phase sync StrafeRight -> StrafeLeft (direct, via nonzero forward speed)");

            // Slow analog forward: speed < runSpeed * 0.55 -> Walking_A.
            player.SetMoveInput(new Vector2(0f, 0.3f));
            yield return WaitUntil(() => animation.CurrentClip == "Walking_A", 2f, "Walking_A below 3.575 m/s");
            Assert.Less(player.Velocity.z, 2.1f);
            Assert.GreaterOrEqual(animation.LastSyncPhase, 0f, "phase sync StrafeLeft -> Walking_A");

            // Back to idle: shortened idle blend 0.12, no phase sync.
            player.SetMoveInput(Vector2.zero);
            yield return WaitUntil(() => animation.CurrentClip == "Idle_A", 1.5f, "Idle_A after stopping");
            Assert.AreEqual(-1f, animation.LastSyncPhase, 1e-5f, "no phase sync into Idle_A");
            Assert.AreEqual(0.12f, animation.LastBlendSeconds, 1e-4f, "walk -> idle blend 0.12");
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_A"));
        }

        [UnityTest]
        public IEnumerator Player_AutoAnimation_JumpStart_Airborne_LandIdle()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);
            PlayerAnimation animation = player.AnimationController;
            yield return WaitUntil(() => animation.CurrentClip == "Idle_A", 1f, "idle");

            player.RequestJump();
            yield return WaitUntil(() => animation.State == PlayerAnimState.JumpStart && animation.CurrentClip == "Jump_Start", 0.5f, "Jump_Start");
            Assert.AreEqual(0.10f, animation.LastBlendSeconds, 1e-4f, "jump start blend 0.10");
            double jumpStartTime = Time.timeAsDouble;

            yield return WaitUntil(() => animation.State == PlayerAnimState.Airborne && animation.CurrentClip == "Jump_Idle", 1.0f, "Jump_Idle after Jump_Start");
            double jumpStartDuration = Time.timeAsDouble - jumpStartTime;
            Assert.Greater(jumpStartDuration, 0.52, "Jump_Start plays for its clip length (0.6 s)");
            Assert.Less(jumpStartDuration, 0.72, "Jump_Start plays for its clip length (0.6 s)");
            Assert.AreEqual(0.20f, animation.LastBlendSeconds, 1e-4f, "air blend 0.20");

            yield return WaitUntil(() => animation.State == PlayerAnimState.Land && animation.CurrentClip == "Jump_Land", 1.2f, "Jump_Land on landing");
            Assert.AreEqual(0.12f, animation.LastBlendSeconds, 1e-4f, "land blend 0.12");
            double landingTime = Time.timeAsDouble;

            // Idle landing: full Jump_Land duration (0.6667 s) before Locomotion.
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(PlayerAnimState.Land, animation.State, "idle landing holds Jump_Land past 0.3 s");
            Assert.AreEqual("Jump_Land", animation.CurrentClip);

            yield return WaitUntil(() => animation.State == PlayerAnimState.Locomotion && animation.CurrentClip == "Idle_A", 0.8f, "Idle_A after full landing");
            double landHold = Time.timeAsDouble - landingTime;
            Assert.Greater(landHold, 0.55, "idle Jump_Land holds for ~0.667 s");
            Assert.Less(landHold, 0.85, "idle Jump_Land holds for ~0.667 s");
            Assert.AreEqual(0.30f, animation.LastBlendSeconds, 1e-4f, "idle landing exits with 0.30 blend");
            Assert.AreEqual(-1f, animation.LastSyncPhase, 1e-5f);
        }

        [UnityTest]
        public IEnumerator Player_AutoAnimation_MovingLanding_ExitsAfter008_WithBlend012()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);
            PlayerAnimation animation = player.AnimationController;
            yield return WaitUntil(() => animation.CurrentClip == "Idle_A", 1f, "idle");

            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => animation.CurrentClip == "Running_A", 1.5f, "Running_A");
            player.RequestJump();
            yield return WaitUntil(() => animation.State == PlayerAnimState.JumpStart, 0.5f, "Jump_Start");
            yield return WaitUntil(() => animation.State == PlayerAnimState.Airborne, 1.0f, "Jump_Idle");
            yield return WaitUntil(() => animation.State == PlayerAnimState.Land && animation.CurrentClip == "Jump_Land", 1.2f, "Jump_Land while moving");
            double landingTime = Time.timeAsDouble;
            Assert.Greater(player.PlanarSpeed, 0.75f, "landing while running");

            yield return WaitUntil(() => animation.State == PlayerAnimState.Locomotion && animation.CurrentClip == "Running_A", 0.5f, "Running_A right after the 0.08 s hold");
            double hold = Time.timeAsDouble - landingTime;
            Assert.Greater(hold, 0.05, "moving landing holds Jump_Land for ~0.08 s");
            Assert.Less(hold, 0.25, "moving landing exits Jump_Land quickly");
            Assert.AreEqual(0.12f, animation.LastBlendSeconds, 1e-4f, "moving landing exits with 0.12 blend");
            Assert.AreEqual(-1f, animation.LastSyncPhase, 1e-5f, "Land resets locomotion chain, so no phase sync into Running_A");
            player.SetMoveInput(Vector2.zero);
        }

        // ------------------------------------------------------------ team / selection

        [UnityTest]
        public IEnumerator Player_TeamSwitch_KeepsAnimatorClipPhaseAndSocket_AndSelectionHidden()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);
            PlayerAnimation animation = player.AnimationController;
            Animator animator = animation.Animator;
            Transform visualRoot = player.VisualRoot;
            Transform socket = player.WeaponSocket;
            Assert.IsNotNull(socket);
            Assert.AreEqual("hand.r", socket.parent.name, "WeaponSocket starts under hand.r");

            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => animation.CurrentClip == "Running_A" && animation.CurrentPhase > 0.15f, 2f, "running with phase");
            float phaseBefore = animation.CurrentPhase;
            Assert.AreEqual("blue", player.GetTeam());

            Dictionary<string, Mesh> blueMeshes = AssetDatabase.LoadAllAssetsAtPath("Assets/ThirdParty/KayKit_Animations/Models/Mannequin_Medium_Blue.fbx")
                .OfType<Mesh>().ToDictionary(m => m.name, m => m);
            Dictionary<string, Mesh> redMeshes = AssetDatabase.LoadAllAssetsAtPath("Assets/ThirdParty/KayKit_Animations/Models/Mannequin_Medium_Red.fbx")
                .OfType<Mesh>().ToDictionary(m => m.name, m => m);
            foreach (SkinnedMeshRenderer renderer in player.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.AreEqual(blueMeshes[renderer.name], renderer.sharedMesh, "default blue mesh variant: " + renderer.name);
                Assert.AreEqual("Mat_Mannequin_Blue", renderer.sharedMaterial.name);
            }

            // Switch to red while Running_A is playing.
            player.SetTeam("red");
            Assert.AreEqual("red", player.GetTeam());
            Assert.AreEqual("red", player.TeamVisual.AppliedTeam);
            foreach (SkinnedMeshRenderer renderer in player.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.AreEqual("Mat_Mannequin_Red", renderer.sharedMaterial.name, "all 6 renderers use the red material");
                Assert.AreEqual(redMeshes[renderer.name], renderer.sharedMesh, "red mesh variant: " + renderer.name);
                Assert.AreNotEqual(blueMeshes[renderer.name], renderer.sharedMesh, "red mesh is a different asset than blue");
            }

            // Same Animator, same clip, phase did not reset, socket untouched.
            Assert.AreSame(animator, animation.Animator, "Animator instance must not be recreated");
            Assert.IsTrue(animator.enabled);
            Assert.AreEqual("CharacterAnimator", animator.runtimeAnimatorController.name);
            Assert.AreEqual("Running_A", animation.CurrentClip, "clip is preserved by the team switch");
            Assert.GreaterOrEqual(animation.CurrentPhase, phaseBefore, "phase is not reset by the team switch");
            Assert.AreSame(socket, player.WeaponSocket, "WeaponSocket must stay the same object");
            Assert.AreEqual("hand.r", socket.parent.name, "WeaponSocket remains under hand.r");
            yield return new WaitForSeconds(0.12f);
            Assert.AreEqual("Running_A", animation.CurrentClip);
            Assert.Greater(animation.CurrentPhase, phaseBefore, "animation keeps advancing after the switch");

            // Invalid / repeated team changes.
            float phaseBeforeInvalid = animation.CurrentPhase;
            player.SetTeam("green");
            player.SetTeam("Blue");
            Assert.AreEqual("red", player.GetTeam(), "invalid team names are ignored");
            Assert.AreEqual("Running_A", animation.CurrentClip);
            player.SetTeam("red");
            Assert.AreEqual("red", player.GetTeam(), "same team is a no-op");
            Assert.GreaterOrEqual(animation.CurrentPhase, phaseBeforeInvalid);

            // Back to blue.
            player.SetTeam("blue");
            Assert.AreEqual("blue", player.GetTeam());
            foreach (SkinnedMeshRenderer renderer in player.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.AreEqual("Mat_Mannequin_Blue", renderer.sharedMaterial.name, "blue material restored");
                Assert.AreEqual(blueMeshes[renderer.name], renderer.sharedMesh, "blue mesh restored: " + renderer.name);
            }

            Assert.AreEqual("Running_A", animation.CurrentClip, "clip still preserved when switching back");
            Assert.AreEqual("hand.r", socket.parent.name);

            // SetSelectionHidden hides the visual and disables the collider but keeps camera/Update alive.
            player.SetMoveInput(Vector2.zero);
            player.SetSelectionHidden(true);
            Assert.IsFalse(visualRoot.gameObject.activeSelf, "VisualRoot hidden");
            Assert.IsFalse(player.CharacterController.enabled, "CharacterController disabled");
            Assert.IsTrue(player.gameObject.activeSelf, "Player object stays active");
            Assert.IsTrue(player.CameraRig.GameplayCamera.enabled, "gameplay camera keeps working");
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(player.gameObject.activeSelf);
            Assert.IsTrue(player.CameraRig.GameplayCamera.enabled);
            player.SetSelectionHidden(false);
            Assert.IsTrue(visualRoot.gameObject.activeSelf, "VisualRoot restored");
            Assert.IsTrue(player.CharacterController.enabled, "CharacterController restored");
            Assert.IsTrue(player.IsGrounded, "back on the floor");
        }

        // ------------------------------------------------------------ health / death / respawn

        [UnityTest]
        public IEnumerator Player_Lifecycle_DamageDeathRespawn5s_SingleListenerAndDeathCamera()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);

            // Death camera prototype with its own AudioListener (starts inactive).
            var deathObject = new GameObject("TestDeathCamera");
            _cleanup.Add(deathObject);
            deathObject.transform.position = new Vector3(5f, 4f, -8f);
            deathObject.transform.LookAt(new Vector3(0f, 1f, 0f));
            var deathCamera = deathObject.AddComponent<Camera>();
            deathCamera.fieldOfView = 60f;
            deathCamera.nearClipPlane = 0.05f;
            deathCamera.farClipPlane = 80f;
            var deathListener = deathObject.AddComponent<AudioListener>();
            deathCamera.enabled = false;
            deathListener.enabled = false;
            player.CameraRig.SetDeathCamera(deathCamera, deathListener);

            PlayerCamera rig = player.CameraRig;
            PlayerLifecycle lifecycle = player.Lifecycle;
            Assert.IsTrue(rig.GameplayCamera.enabled);
            Assert.IsTrue(rig.GameplayListener.enabled);
            Assert.IsFalse(rig.DeathCamera.enabled);
            Assert.IsFalse(rig.DeathListener.enabled);
            Assert.AreEqual(1, EnabledListenerCount(), "exactly one active AudioListener before death");

            // External spawn marker; SetSpawnTransform moves the player immediately.
            var spawn = new GameObject("TestSpawn");
            _cleanup.Add(spawn);
            spawn.transform.position = new Vector3(2f, 0f, 1.5f);
            spawn.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            player.SetSpawnTransform(spawn.transform);
            Assert.AreEqual(spawn.transform.position, player.transform.position, "SetSpawnTransform teleports immediately");
            yield return WaitFixedTicks(2);

            var healthEvents = new List<Vector2Int>();
            int diedCount = 0;
            int respawnedCount = 0;
            player.HealthChanged += (current, max) => healthEvents.Add(new Vector2Int(current, max));
            player.Died += () => diedCount++;
            player.Respawned += () => respawnedCount++;

            // Start running so the respawn must reset the animation to Idle_A.
            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => player.AnimationController.CurrentClip == "Running_A", 1.5f, "running before death");

            // Friendly fire and non-positive amounts are ignored (team is blue).
            player.TakeDamage(15, "blue");
            player.TakeDamage(0, "red");
            player.TakeDamage(-10, "red");
            player.TakeDamage(0, "");
            Assert.AreEqual(100, player.GetHealth());
            Assert.AreEqual(0, healthEvents.Count);
            Assert.IsTrue(player.IsAlive());

            // Real damage + camera shake.
            player.TakeDamage(30, "red");
            Assert.AreEqual(70, player.GetHealth());
            Assert.AreEqual(1, healthEvents.Count);
            Assert.AreEqual(new Vector2Int(70, 100), healthEvents[0], "HealthChanged(current, max)");
            Assert.Greater(rig.ShakeTimeRemaining, 0.15f, "damage starts the camera shake");
            Assert.AreEqual(0, diedCount);

            // Second hit kills (empty sourceTeam is allowed for environmental/debug damage).
            player.TakeDamage(70, "");
            Assert.AreEqual(0, player.GetHealth());
            Assert.AreEqual(2, healthEvents.Count);
            Assert.AreEqual(new Vector2Int(0, 100), healthEvents[1]);
            Assert.AreEqual(1, diedCount, "Died fires once");
            Assert.IsFalse(player.IsAlive());
            Assert.AreEqual(0, respawnedCount);

            // Death state: hidden, collider off, respawn timer 5 s, death camera + listener switched.
            Assert.IsFalse(player.VisualRoot.gameObject.activeSelf, "VisualRoot hidden on death");
            Assert.IsFalse(player.CharacterController.enabled, "CharacterController disabled on death");
            Assert.Greater(lifecycle.RespawnRemaining, 4.9f, "single respawn timer starts at 5 s");
            Assert.LessOrEqual(lifecycle.RespawnRemaining, 5.0f);
            Assert.AreEqual(lifecycle.RespawnRemaining, player.RespawnRemaining, "PlayerController exposes the same single timer");
            Assert.IsTrue(rig.DeathCameraActive, "death camera enabled");
            Assert.IsTrue(deathCamera.enabled);
            Assert.IsFalse(rig.GameplayCamera.enabled, "gameplay camera disabled");
            Assert.IsFalse(rig.GameplayListener.enabled, "gameplay listener disabled");
            Assert.IsTrue(rig.DeathListener.enabled, "death listener enabled");
            Assert.AreEqual(1, EnabledListenerCount(), "exactly one active AudioListener after death");
            double deathTime = Time.timeAsDouble;
            int historyAtDeath = player.LastInputFrame.Sequence;

            yield return new WaitForSeconds(0.35f);
            Assert.IsFalse(player.IsAlive(), "still dead after 0.35 s");
            Assert.Less(lifecycle.RespawnRemaining, 4.8f);
            Assert.Greater(lifecycle.RespawnRemaining, 4.3f, "timer counts down (single source)");
            Assert.AreEqual(historyAtDeath, player.LastInputFrame.Sequence, "no input frames gathered while dead");

            // Explicit Respawn and damage are ignored while dead.
            player.Respawn();
            player.TakeDamage(50, "red");
            Assert.IsFalse(player.IsAlive(), "Respawn() is ignored while dead");
            Assert.AreEqual(0, player.GetHealth());
            Assert.AreEqual(1, diedCount);
            Assert.AreEqual(0, respawnedCount);

            yield return new WaitForSeconds(1.0f);
            Assert.IsFalse(player.IsAlive(), "still dead after ~1.35 s");
            Assert.Less(lifecycle.RespawnRemaining, 3.9f);
            Assert.Greater(lifecycle.RespawnRemaining, 3.0f);

            yield return WaitUntil(() => player.IsAlive(), 4.5f, "respawn after 5 s");
            double elapsed = Time.timeAsDouble - deathTime;
            Assert.Greater(elapsed, 4.85, "respawn happens after 5 seconds");
            Assert.Less(elapsed, 5.5, "respawn happens after 5 seconds");
            Assert.AreEqual(100, player.GetHealth(), "respawn restores 100 HP");
            Assert.AreEqual(3, healthEvents.Count);
            Assert.AreEqual(new Vector2Int(100, 100), healthEvents[2]);
            Assert.AreEqual(1, respawnedCount, "Respawned fires once");
            Assert.AreEqual(0f, lifecycle.RespawnRemaining, 1e-5f, "timer reset after respawn");

            Assert.AreEqual(spawn.transform.position.x, player.transform.position.x, 0.05f, "respawned at spawn X");
            Assert.AreEqual(spawn.transform.position.y, player.transform.position.y, 0.05f, "respawned at spawn Y");
            Assert.AreEqual(spawn.transform.position.z, player.transform.position.z, 0.05f, "respawned at spawn Z");
            AssertVector(Vector3.zero, player.Velocity, 0.01f, "velocity cleared on respawn");
            Assert.IsTrue(player.VisualRoot.gameObject.activeSelf, "VisualRoot visible again");
            Assert.IsTrue(player.CharacterController.enabled, "CharacterController enabled again");
            Assert.IsTrue(rig.GameplayCamera.enabled, "gameplay camera active again");
            Assert.IsTrue(rig.GameplayListener.enabled, "gameplay listener active again");
            Assert.IsFalse(rig.DeathCamera.enabled, "death camera disabled again");
            Assert.IsFalse(rig.DeathListener.enabled, "death listener disabled again");
            Assert.AreEqual(1, EnabledListenerCount(), "exactly one active AudioListener after respawn");

            yield return WaitFixedTicks(2);
            Assert.AreEqual("Idle_A", player.AnimationController.CurrentClip, "animation reset to Idle_A after respawn");
            Assert.AreEqual(Vector2.zero, player.LastInputFrame.Move, "touch move input cleared on respawn");
            Assert.IsTrue(player.IsGrounded, "grounded at spawn");
        }

        [UnityTest]
        public IEnumerator Player_FallBelowMinus15_ForcedRespawn_RestoresHealthWithoutRespawnedEvent()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);
            yield return WaitUntil(() => player.IsGrounded, 1f, "grounded");

            var healthEvents = new List<Vector2Int>();
            int diedCount = 0;
            int respawnedCount = 0;
            player.HealthChanged += (current, max) => healthEvents.Add(new Vector2Int(current, max));
            player.Died += () => diedCount++;
            player.Respawned += () => respawnedCount++;

            player.TakeDamage(20, "red");
            Assert.AreEqual(80, player.GetHealth());
            Assert.AreEqual(1, healthEvents.Count);

            // Teleport below the kill plane while the controller is disabled, then let FixedUpdate simulate.
            player.CharacterController.enabled = false;
            player.transform.position = new Vector3(0f, -16f, 0f);
            player.CharacterController.enabled = true;
            yield return WaitUntil(() => player.transform.position.y > -1f && player.IsAlive(), 1f, "forced respawn from y < -15");
            Assert.AreEqual(0f, player.transform.position.x, 0.05f, "back at spawn X");
            Assert.AreEqual(0f, player.transform.position.z, 0.05f, "back at spawn Z");
            Assert.AreEqual(100, player.GetHealth(), "fall respawn restores 100 HP");
            Assert.AreEqual(2, healthEvents.Count, "HealthChanged emitted when health was restored");
            Assert.AreEqual(new Vector2Int(100, 100), healthEvents[1]);
            Assert.AreEqual(0, diedCount, "falling below -15 is not a death");
            Assert.AreEqual(0, respawnedCount, "Godot respawn() does not emit Respawned");
            yield return WaitFixedTicks(2);
            Assert.IsTrue(player.IsGrounded, "grounded at spawn after fall respawn");
            AssertVector(Vector3.zero, player.Velocity, 0.01f, "velocity cleared by fall respawn");

            // Explicit Respawn() with full health does not emit any extra event.
            player.Respawn();
            Assert.AreEqual(2, healthEvents.Count);
            Assert.AreEqual(0, respawnedCount);
        }

        // ------------------------------------------------------------ feet / camera

        [UnityTest]
        public IEnumerator Player_FeetSitOnFloor_InIdleAndRunning()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitUntil(() => player.AnimationController.CurrentClip == "Idle_A", 1f, "Idle_A");
            yield return new WaitForSeconds(0.4f);
            yield return new WaitForEndOfFrame();
            float idleLowest = LowestSkinnedVertexY(player);
            Assert.GreaterOrEqual(idleLowest, -0.03f, "feet do not sink into the floor in Idle_A");
            Assert.LessOrEqual(idleLowest, 0.02f, "feet touch the floor in Idle_A (no hover gap)");

            player.SetMoveInput(Vector2.up);
            yield return WaitUntil(() => player.AnimationController.CurrentClip == "Running_A", 1.5f, "Running_A");
            float runningLowest = float.MaxValue;
            double end = Time.timeAsDouble + 0.4;
            while (Time.timeAsDouble < end)
            {
                yield return new WaitForEndOfFrame();
                runningLowest = Mathf.Min(runningLowest, LowestSkinnedVertexY(player));
            }

            Assert.Greater(runningLowest, -0.08f, "feet stay near the floor while running");
            Assert.Less(runningLowest, 0.03f, "feet do not hover while running");
            player.SetMoveInput(Vector2.zero);
        }

        private static float LowestSkinnedVertexY(PlayerController player)
        {
            float minY = float.MaxValue;
            foreach (SkinnedMeshRenderer renderer in player.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null)
                {
                    continue;
                }

                Mesh baked = new Mesh();
                renderer.BakeMesh(baked, true);
                foreach (Vector3 vertex in baked.vertices)
                {
                    minY = Mathf.Min(minY, renderer.transform.TransformPoint(vertex).y);
                }

                UnityEngine.Object.Destroy(baked);
            }

            return minY;
        }

        [UnityTest]
        public IEnumerator Player_Camera_Collision_Hide_CameraCeiling_AndShake()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            yield return WaitFixedTicks(3);

            PlayerCamera rig = player.CameraRig;
            Camera cam = rig.GameplayCamera;
            Assert.IsNotNull(cam);
            Assert.IsNotNull(cam.GetComponent<CameraQualityApplier>(), "CameraQualityApplier on the gameplay camera");
            Assert.AreEqual(84f, cam.fieldOfView, 1e-3f, "FOV 84");
            Assert.AreEqual(0.05f, cam.nearClipPlane, 1e-4f, "near 0.05");
            Assert.AreEqual(80f, cam.farClipPlane, 1e-3f, "far 80");

            yield return WaitUntil(() => rig.CurrentDistance > 4.8f, 1f, "camera at full distance without obstacles");
            Assert.AreEqual(PlayerCameraMath.FullDesiredDistance, rig.CurrentDistance, 0.02f, "full camera distance ~4.998 m");
            Assert.AreEqual(1f, rig.CurrentSafeFraction, 1e-4f);
            Assert.IsFalse(rig.ModelHidden);
            AssertVector(new Vector3(1.3f, 0.5f, -4.8f), cam.transform.localPosition, 0.01f, "unobstructed camera local offset");
            AssertVector(new Vector3(1.3f, 0.5f, -4.8f), PlayerCameraMath.DesiredLocalOffset, 1e-6f, "camera offset is (1.3, 0.5, -4.8)");

            SkinnedMeshRenderer[] bodyRenderers = player.ModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.IsTrue(bodyRenderers.All(r => r.enabled), "model visible at full distance");

            // World wall right behind the player pushes the camera closer than 1.5 m and hides the body only.
            GameObject wall = CreateBox("CameraWall", new Vector3(0.5f, 2f, -1.4f), new Vector3(6f, 4f, 0.2f), GameLayers.World);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            yield return WaitUntil(() => rig.CurrentDistance < 1.5f, 0.6f, "wall pulls the camera inside 1.5 m");
            Assert.IsTrue(rig.ModelHidden, "model hidden below 1.5 m");
            Assert.IsTrue(bodyRenderers.All(r => !r.enabled), "only the SkinnedMeshRenderers are disabled");
            Assert.IsTrue(player.WeaponSocket.gameObject.activeInHierarchy, "skeleton and WeaponSocket stay active so a weapon can remain visible");
            Assert.Less(rig.CurrentDistance, 1.5f);
            Assert.Greater(cam.transform.position.z, wall.transform.position.z + wall.transform.localScale.z * 0.5f - 0.01f,
                "camera stays in front of the wall face");
            Vector3 expectedLocal = PlayerCameraMath.DesiredLocalOffset * rig.CurrentSafeFraction;
            AssertVector(expectedLocal, cam.transform.localPosition, 0.01f, "camera local position = desired offset * safeFraction");

            // Removing the wall restores the full camera distance and shows the model again.
            wall.SetActive(false);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            yield return WaitUntil(() => rig.CurrentDistance > 4.8f, 0.6f, "camera returns to full distance");
            Assert.IsFalse(rig.ModelHidden);
            Assert.IsTrue(bodyRenderers.All(r => r.enabled), "model visible again");

            // CameraBlocker layer is ignored by camera collision (only World geometry collides).
            GameObject blocker = CreateBox("CameraBlockerBox", new Vector3(0.5f, 2f, -2.2f), new Vector3(6f, 4f, 0.2f), GameLayers.CameraBlocker);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.Greater(rig.CurrentDistance, 4.8f, "CameraBlocker layer does not occlude the camera");
            Assert.IsFalse(rig.ModelHidden, "model stays visible with a CameraBlocker box behind it");
            blocker.SetActive(false);

            // Colliders on other layers (Player) are ignored by the camera queries.
            GameObject playerLayerBox = CreateBox("PlayerLayerBox", new Vector3(0.5f, 2f, -2.2f), new Vector3(6f, 4f, 0.2f), GameLayers.Player);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return WaitUntil(() => rig.CurrentDistance > 4.8f, 0.6f, "Player layer does not block the camera");
            playerLayerBox.SetActive(false);

            // CameraCeiling on CameraBlocker must not pull the camera into the player when looking down.
            GameObject ceiling = CreateBox("CameraCeilingBox", new Vector3(0f, 3.9f, 0f), new Vector3(60f, 0.2f, 60f), GameLayers.CameraBlocker);
            yield return new WaitForFixedUpdate();
            player.SetAimPitchDegrees(-62f);
            yield return null;
            yield return null;
            Assert.Greater(rig.CurrentDistance, 4.8f, "ceiling does not pull the camera towards the pivot");
            Assert.AreEqual(1f, rig.CurrentSafeFraction, 1e-4f, "camera stays at full safe fraction when looking down");
            Assert.IsFalse(rig.ModelHidden, "model stays visible when looking down");
            Assert.Greater(cam.transform.position.y, 4.5f, "camera rises over the 3.9 m ceiling instead of collapsing into the player");

            // Jumping while looking down keeps the full camera distance (never enters the player).
            player.RequestJump();
            float minJumpDistance = float.MaxValue;
            double jumpEnd = Time.timeAsDouble + 0.6;
            while (Time.timeAsDouble < jumpEnd)
            {
                yield return null;
                minJumpDistance = Mathf.Min(minJumpDistance, rig.CurrentDistance);
            }

            Assert.Greater(minJumpDistance, 4.8f, "jumping + looking down keeps the camera at full distance");
            Assert.IsFalse(rig.ModelHidden, "model remains visible during jump + look down");
            ceiling.SetActive(false);
            player.SetAimPitchDegrees(-15f);
            yield return WaitUntil(() => rig.CurrentDistance > 4.8f, 0.6f, "camera stays at full distance after lowering pitch");

            // Damage shake: 0.22 s, amplitude 0.0825, roll 0.75 deg, linear fade, FOV untouched.
            yield return new WaitForFixedUpdate();
            float fovBefore = cam.fieldOfView;
            player.TakeDamage(10, "red");
            Assert.Greater(rig.ShakeTimeRemaining, 0.2f, "shake starts at 0.22 s");
            Assert.LessOrEqual(rig.ShakeTimeRemaining, 0.22f + 1e-4f);
            float maxOffset = 0f;
            float maxRoll = 0f;
            double shakeEnd = Time.timeAsDouble + 0.18;
            while (Time.timeAsDouble < shakeEnd)
            {
                yield return null;
                maxOffset = Mathf.Max(maxOffset, rig.ShakeOffset.magnitude);
                maxRoll = Mathf.Max(maxRoll, Mathf.Abs(rig.ShakeRollDegrees));
                Assert.LessOrEqual(rig.ShakeOffset.magnitude, 0.0825f * Mathf.Sqrt(2f) + 1e-3f, "shake amplitude bounded by 0.0825 per axis");
                Assert.LessOrEqual(Mathf.Abs(rig.ShakeRollDegrees), 0.75f + 1e-3f, "roll bounded by 0.75 deg");
                Assert.AreEqual(fovBefore, cam.fieldOfView, 1e-4f, "shake never changes FOV");
            }

            Assert.Greater(maxOffset, 0.001f, "shake visibly offsets the camera");
            Assert.Greater(maxRoll, 0.001f, "shake visibly rolls the camera");

            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(0f, rig.ShakeTimeRemaining, 1e-5f, "shake finished after 0.22 s");
            Assert.AreEqual(Vector3.zero, rig.ShakeOffset, "shake offset reset to zero");
            Assert.AreEqual(0f, rig.ShakeRollDegrees, 1e-6f, "shake roll reset to zero");
            AssertVector(new Vector3(1.3f, 0.5f, -4.8f), cam.transform.localPosition, 1e-3f, "camera returns to the exact rig offset");
            Assert.AreEqual(84f, cam.fieldOfView, 1e-4f);
        }

        private static void AssertVector(Vector3 expected, Vector3 actual, float tolerance, string message)
        {
            Assert.AreEqual(expected.x, actual.x, tolerance, message + ".x");
            Assert.AreEqual(expected.y, actual.y, tolerance, message + ".y");
            Assert.AreEqual(expected.z, actual.z, tolerance, message + ".z");
        }
    }

    internal static class PlayerControllerTestExtensions
    {
        public static PlayerInputFrame TryGetHistoryFrameSafe(this PlayerController controller, int indexFromOldest)
        {
            Assert.IsTrue(controller.TryGetHistoryFrame(indexFromOldest, out PlayerInputFrame frame), "Missing history frame " + indexFromOldest);
            return frame;
        }
    }
}
