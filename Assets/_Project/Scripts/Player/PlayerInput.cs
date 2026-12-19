using QBLASTER.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace QBLASTER.Player
{
    /// <summary>
    /// Reads project-wide QBlasterControls (Player map) and forwards device input to PlayerController.
    /// Move is read during PlayerController's FixedUpdate gather; look (per-frame pixels, gated by LMB
    /// for mouse like the Godot drag-to-look) and jump edge are forwarded immediately.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class PlayerInput : MonoBehaviour
    {
        private PlayerController _player;
        private QBlasterInput _controls;
        private bool _mapEnabledByMe;

        public QBlasterInput Controls => _controls;
        /// <summary>Set by the mobile joystick while a mouse pointer drags it, so LMB does not also turn the camera.</summary>
        public bool SuppressMouseLook { get; set; }

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
        }

        private void OnEnable()
        {
            if (_player == null)
            {
                _player = GetComponent<PlayerController>();
            }

            if (QBlasterInput.TryFromProjectWideActions(out _controls))
            {
                if (!_controls.PlayerMap.enabled)
                {
                    _controls.PlayerMap.Enable();
                    _mapEnabledByMe = true;
                }
            }
            else
            {
                Debug.LogError("[PlayerInput] Project-wide Input Actions are missing.");
            }
        }

        private void OnDisable()
        {
            if (_player != null)
            {
                _player.StopFiring();
            }

            if (_controls != null && _mapEnabledByMe)
            {
                _controls.PlayerMap.Disable();
                _mapEnabledByMe = false;
            }
        }

        private void Update()
        {
            if (_controls == null || _player == null || !_player.LocalController || !_player.IsAlive())
            {
                return;
            }

            Vector2 look = _controls.Look.ReadValue<Vector2>();
            if (look.sqrMagnitude > 0f && AcceptLook(look))
            {
                _player.AddLookInput(look);
            }

            if (_controls.Jump.WasPressedThisFrame())
            {
                _player.RequestJump();
            }

            if (_controls.Fire.WasPressedThisFrame())
            {
                _player.StartFiring();
            }

            if (_controls.Fire.WasReleasedThisFrame())
            {
                _player.StopFiring();
            }

#if UNITY_EDITOR
            // Debug-only F key in the editor; the Fire action asset and desktop builds stay unbound.
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.fKey.wasPressedThisFrame)
                {
                    _player.StartFiring();
                }

                if (keyboard.fKey.wasReleasedThisFrame)
                {
                    _player.StopFiring();
                }
            }
#endif
        }

        private bool AcceptLook(Vector2 look)
        {
            InputControl control = _controls.Look.activeControl;
            if (control == null)
            {
                return false;
            }

            // Mouse look emulates the Godot touch drag: only while LMB is held on the same mouse
            // that produced the delta (Mouse.current may be another device when several exist).
            if (control.device is Mouse mouse)
            {
                return mouse.leftButton.isPressed && !SuppressMouseLook;
            }

            return true;
        }

        /// <summary>Current keyboard/arrow Move vector (x = right, y = forward).</summary>
        public Vector2 ReadMove()
        {
            if (_controls == null)
            {
                return Vector2.zero;
            }

            return _controls.Move.ReadValue<Vector2>();
        }
    }
}
