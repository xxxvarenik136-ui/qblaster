using System;
using System.Collections.Generic;
using System.Globalization;
using QBLASTER.Player;
using QBLASTER.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace QBLASTER.UI
{
    public static class MobileControlIds
    {
        public const string Joystick = "joystick";
        public const string Jump = "jump";
        public const string Fire = "fire";
    }

    public struct MobileControlsMetrics
    {
        public float Width;
        public float Height;
        public float JoystickRadius;
        public float KnobRadius;
        public float JumpRadius;
        public float FireRadius;
        public float Margin;
        public Vector2 JoystickCenter;
        public Vector2 JumpCenter;
        public Vector2 FireCenter;
    }

    /// <summary>Pure layout/touch math ported from Godot mobile_controls.gd.</summary>
    public static class MobileControlsMath
    {
        public const float CaptureRadiusFactor = 1.25f;
        public const float JoystickMaxDistanceFactor = 0.82f;
        public const float JoystickDeadzone = 0.12f;
        public const float ControlHitFactor = 1.15f;
        public static readonly Vector2 DefaultPosition = new Vector2(-1f, -1f);

        public static MobileControlsMetrics Compute(float width, float height, Func<string, Vector2> savedLookup = null)
        {
            float w = Mathf.Max(width, 1f);
            float h = Mathf.Max(height, 1f);
            float shortSide = Mathf.Min(w, h);
            var metrics = new MobileControlsMetrics
            {
                Width = w,
                Height = h,
                JoystickRadius = Mathf.Clamp(shortSide * 0.155f, 78f, 132f),
                JumpRadius = Mathf.Clamp(shortSide * 0.095f, 48f, 80f),
                FireRadius = Mathf.Clamp(shortSide * 0.085f, 46f, 72f),
                Margin = Mathf.Clamp(shortSide * 0.05f, 16f, 40f),
            };
            metrics.KnobRadius = metrics.JoystickRadius * 0.42f;
            Vector2 size = new Vector2(w, h);
            Vector2 joystickDefault = new Vector2(metrics.Margin + metrics.JoystickRadius, h - metrics.Margin - metrics.JoystickRadius);
            Vector2 jumpDefault = new Vector2(w - metrics.Margin - metrics.JumpRadius, h - metrics.Margin - metrics.JumpRadius);
            Vector2 fireDefault = new Vector2(w - metrics.Margin - metrics.JumpRadius, h - metrics.Margin - metrics.JumpRadius - metrics.FireRadius * 1.75f);

            metrics.JoystickCenter = ResolveCenter(ControlIds.Joystick, joystickDefault, Lookup(savedLookup, ControlIds.Joystick), size, metrics.JoystickRadius);
            metrics.JumpCenter = ResolveCenter(ControlIds.Jump, jumpDefault, Lookup(savedLookup, ControlIds.Jump), size, metrics.JumpRadius);
            metrics.FireCenter = ResolveCenter(ControlIds.Fire, fireDefault, Lookup(savedLookup, ControlIds.Fire), size, metrics.FireRadius);
            return metrics;
        }

        private static Vector2 Lookup(Func<string, Vector2> savedLookup, string id)
        {
            return savedLookup != null ? savedLookup(id) : DefaultPosition;
        }

        /// <summary>
        /// Normalized (-1,-1) keeps the responsive default. Saved positions are clamped to keep the
        /// whole control (radius + 8) inside the viewport, with half-size fallback on tiny screens.
        /// </summary>
        public static Vector2 ResolveCenter(string controlId, Vector2 defaultCenter, Vector2 normalized, Vector2 size, float radius)
        {
            if (normalized.x < 0f || normalized.y < 0f)
            {
                return defaultCenter;
            }

            Vector2 half = size * 0.5f;
            Vector2 minimum = new Vector2(Mathf.Min(radius + 8f, half.x), Mathf.Min(radius + 8f, half.y));
            Vector2 maximum = new Vector2(Mathf.Max(size.x - radius - 8f, half.x), Mathf.Max(size.y - radius - 8f, half.y));
            return new Vector2(
                Mathf.Clamp(normalized.x * size.x, minimum.x, maximum.x),
                Mathf.Clamp(normalized.y * size.y, minimum.y, maximum.y));
        }

        /// <summary>Clamps the joystick offset to 0.82*radius and applies the 0.12 deadzone normalization.</summary>
        public static Vector2 ResolveJoystick(Vector2 rawOffset, float joystickRadius, out Vector2 knobOffset, out Vector2 moveValue)
        {
            float maxDistance = joystickRadius * JoystickMaxDistanceFactor;
            knobOffset = rawOffset;
            if (knobOffset.magnitude > maxDistance)
            {
                knobOffset = knobOffset.normalized * maxDistance;
            }

            Vector2 raw = maxDistance > 0f
                ? new Vector2(knobOffset.x, -knobOffset.y) / maxDistance
                : Vector2.zero;
            if (raw.magnitude < JoystickDeadzone)
            {
                moveValue = Vector2.zero;
            }
            else
            {
                moveValue = raw.normalized * ((raw.magnitude - JoystickDeadzone) / (1f - JoystickDeadzone));
            }

            moveValue = Vector2.ClampMagnitude(moveValue, 1f);
            return knobOffset;
        }

        public static string ControlAt(Vector2 pointTopLeft, in MobileControlsMetrics metrics)
        {
            string closest = string.Empty;
            float closestDistance = float.PositiveInfinity;
            float joyDist = Vector2.Distance(pointTopLeft, metrics.JoystickCenter);
            if (joyDist <= metrics.JoystickRadius * ControlHitFactor && joyDist < closestDistance)
            {
                closest = ControlIds.Joystick;
                closestDistance = joyDist;
            }

            float jumpDist = Vector2.Distance(pointTopLeft, metrics.JumpCenter);
            if (jumpDist <= metrics.JumpRadius * ControlHitFactor && jumpDist < closestDistance)
            {
                closest = ControlIds.Jump;
                closestDistance = jumpDist;
            }

            float fireDist = Vector2.Distance(pointTopLeft, metrics.FireCenter);
            if (fireDist <= metrics.FireRadius * ControlHitFactor && fireDist < closestDistance)
            {
                closest = ControlIds.Fire;
            }

            return closest;
        }
    }

    /// <summary>
    /// Multi-touch HUD (Migration.md 7.5, Godot mobile_controls.gd): left joystick, JUMP above the
    /// right corner, FIRE above JUMP, drag-to-look and FIRE+drag. Touches are routed by finger id
    /// (up to three simultaneous fingers), UI blockers swallow gestures, saved normalized positions
    /// are restored/clamped, and mouse clicks emulate controls on desktop. Everything is drawn with
    /// VertexHelper; labels are TMP children.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MobileControlsView : MaskableGraphic
    {
        public static readonly Color ColorBase = new Color(0.55f, 0.85f, 1f, 0.13f);
        public static readonly Color ColorRing = new Color(0.65f, 0.92f, 1f, 0.48f);
        public static readonly Color ColorKnob = new Color(0.65f, 0.92f, 1f, 0.34f);
        public static readonly Color ColorKnobRing = new Color(0.85f, 0.98f, 1f, 0.75f);
        public static readonly Color ColorJump = new Color(1f, 0.62f, 0.25f, 0.16f);
        public static readonly Color ColorJumpRing = new Color(1f, 0.72f, 0.38f, 0.62f);
        public static readonly Color ColorFire = new Color(1f, 0.22f, 0.16f, 0.18f);
        public static readonly Color ColorFireRing = new Color(1f, 0.42f, 0.32f, 0.7f);

        private enum MouseControl
        {
            None = 0,
            Joystick = 1,
            Jump = 2,
            Fire = 3,
        }

        [SerializeField] private PlayerController player;
        [SerializeField] private RectTransform[] uiBlockers = Array.Empty<RectTransform>();
        [SerializeField] private TMP_Text jumpLabel;
        [SerializeField] private TMP_Text fireLabel;
        [SerializeField] private bool inputEnabled = true;

        private readonly Dictionary<string, Vector2> _layoutOverride = new Dictionary<string, Vector2>();
        private RectTransform _rectTransform;
        private SettingsService _settings;
        private bool _settingsSubscribed;
        private MobileControlsMetrics _metrics;
        private Vector2 _lastSize;
        private bool _layoutReady;

        private int _moveFinger = -1;
        private int _lookFinger = -1;
        private int _jumpFinger = -1;
        private int _fireFinger = -1;
        private MouseControl _mouseControl = MouseControl.None;

        private Vector2 _moveValue = Vector2.zero;
        private Vector2 _knobOffset = Vector2.zero;
        private float _jumpFlash;
        private float _fireFlash;

        public MobileControlsMetrics Metrics => _metrics;
        public Vector2 MoveValue => _moveValue;
        public Vector2 KnobOffset => _knobOffset;
        public bool InputEnabled => inputEnabled;
        public bool IsFireHeld => _fireFinger >= 0 || _mouseControl == MouseControl.Fire;
        public bool IsJoystickHeld => _moveFinger >= 0 || _mouseControl == MouseControl.Joystick;
        public float JumpFlash => _jumpFlash;
        public float FireFlash => _fireFlash;
        public int ActiveFingerCount => (_moveFinger >= 0 ? 1 : 0) + (_lookFinger >= 0 ? 1 : 0) + (_jumpFinger >= 0 ? 1 : 0) + (_fireFinger >= 0 ? 1 : 0);
        public PlayerController Player => player;
        public TMP_Text JumpLabel => jumpLabel;
        public TMP_Text FireLabel => fireLabel;
        public int BlockerCount => uiBlockers != null ? uiBlockers.Length : 0;

        public bool IsBlocker(RectTransform blocker)
        {
            if (blocker == null || uiBlockers == null)
            {
                return false;
            }

            for (int i = 0; i < uiBlockers.Length; i++)
            {
                if (uiBlockers[i] == blocker)
                {
                    return true;
                }
            }

            return false;
        }

        public void Configure(PlayerController targetPlayer, RectTransform[] blockers, TMP_Text jump, TMP_Text fire)
        {
            player = targetPlayer;
            uiBlockers = blockers ?? Array.Empty<RectTransform>();
            jumpLabel = jump;
            fireLabel = fire;
        }

        public void Bind(PlayerController targetPlayer)
        {
            Unbind();
            player = targetPlayer;
            if (player != null)
            {
                player.Died += HandlePlayerDied;
                player.Respawned += HandlePlayerRespawned;
            }
        }

        public void Unbind()
        {
            if (player != null)
            {
                player.Died -= HandlePlayerDied;
                player.Respawned -= HandlePlayerRespawned;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            _rectTransform = (RectTransform)transform;
            ResolveReferences();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            ResolveReferences();
            if (!Application.isPlaying)
            {
                return;
            }

            EnhancedTouchSupport.Enable();
            ResolveSettings();
            UpdateLayoutIfNeeded(true);
        }

        protected override void Start()
        {
            base.Start();
            if (!Application.isPlaying)
            {
                return;
            }

            ResolveReferences();
            ResolveSettings();
            UpdateLayoutIfNeeded(true);
        }

        protected override void OnDisable()
        {
            ResetInput();
            UnsubscribeSettings();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            Unbind();
            UnsubscribeSettings();
            base.OnDestroy();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!isActiveAndEnabled || _rectTransform == null)
            {
                return;
            }

            UpdateLayoutIfNeeded(true);
        }

        private void HandlePlayerDied()
        {
            ResetInput();
        }

        private void HandlePlayerRespawned()
        {
            ResetInput();
        }

        private void ResolveReferences()
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            if (jumpLabel == null)
            {
                Transform t = transform.Find("JumpLabel");
                jumpLabel = t != null ? t.GetComponent<TMP_Text>() : null;
            }

            if (fireLabel == null)
            {
                Transform t = transform.Find("FireLabel");
                fireLabel = t != null ? t.GetComponent<TMP_Text>() : null;
            }
        }

        private void ResolveSettings()
        {
            if (_settings == null)
            {
                _settings = SettingsService.Instance;
            }

            if (_settings != null && !_settingsSubscribed)
            {
                _settings.Changed += HandleSettingsChanged;
                _settingsSubscribed = true;
            }
        }

        private void UnsubscribeSettings()
        {
            if (_settings != null && _settingsSubscribed)
            {
                _settings.Changed -= HandleSettingsChanged;
                _settingsSubscribed = false;
            }
        }

        private void HandleSettingsChanged()
        {
            UpdateLayoutIfNeeded(true);
        }

        public void SetInputEnabled(bool value)
        {
            if (inputEnabled == value)
            {
                return;
            }

            inputEnabled = value;
            if (!value)
            {
                ResetInput();
            }
        }

        public void SetBlockers(RectTransform[] blockers)
        {
            uiBlockers = blockers ?? Array.Empty<RectTransform>();
        }

        public void AddBlocker(RectTransform blocker)
        {
            if (blocker == null)
            {
                return;
            }

            var list = new List<RectTransform>(uiBlockers ?? Array.Empty<RectTransform>());
            if (!list.Contains(blocker))
            {
                list.Add(blocker);
                uiBlockers = list.ToArray();
            }
        }

        /// <summary>Clears all touched controls and sends neutral move/fire state to the player.</summary>
        public void ResetInput()
        {
            bool ownFire = _fireFinger >= 0 || _mouseControl == MouseControl.Fire;
            bool ownMove = _moveFinger >= 0 || _mouseControl == MouseControl.Joystick || _moveValue != Vector2.zero;
            _moveFinger = -1;
            _lookFinger = -1;
            _jumpFinger = -1;
            _fireFinger = -1;
            _mouseControl = MouseControl.None;
            _moveValue = Vector2.zero;
            _knobOffset = Vector2.zero;
            if (player != null)
            {
                if (ownMove)
                {
                    player.SetMoveInput(Vector2.zero);
                }

                if (ownFire)
                {
                    player.StopFiring();
                }

                if (player.InputSource != null)
                {
                    player.InputSource.SuppressMouseLook = false;
                }
            }

            if (jumpLabel != null && !Mathf.Approximately(_jumpFlash, 0f))
            {
                _jumpFlash = Mathf.Max(_jumpFlash, 0f);
            }

            SetVerticesDirty();
        }

        // ---- layout override API (used by the Module 8 layout editor preview)

        public void SetLayoutOverride(IReadOnlyDictionary<string, Vector2> positions)
        {
            _layoutOverride.Clear();
            if (positions != null)
            {
                foreach (KeyValuePair<string, Vector2> pair in positions)
                {
                    _layoutOverride[pair.Key] = pair.Value;
                }
            }

            UpdateLayoutIfNeeded(true);
        }

        public void SetControlOverride(string controlId, Vector2 normalized)
        {
            _layoutOverride[controlId] = normalized;
            UpdateLayoutIfNeeded(true);
        }

        public void ClearLayoutOverride()
        {
            _layoutOverride.Clear();
            UpdateLayoutIfNeeded(true);
        }

        public bool HasLayoutOverride(string controlId)
        {
            return _layoutOverride.ContainsKey(controlId);
        }

        private Vector2 SavedOrOverride(string controlId)
        {
            if (_layoutOverride.TryGetValue(controlId, out Vector2 value))
            {
                return value;
            }

            if (_settings != null)
            {
                return _settings.GetControlPosition(controlId);
            }

            return MobileControlsMath.DefaultPosition;
        }

        // ---- geometry queries

        public Vector2 GetControlCenter(string controlId)
        {
            switch (controlId)
            {
                case MobileControlIds.Joystick: return _metrics.JoystickCenter;
                case MobileControlIds.Jump: return _metrics.JumpCenter;
                case MobileControlIds.Fire: return _metrics.FireCenter;
                default: return Vector2.zero;
            }
        }

        public float GetControlRadius(string controlId)
        {
            switch (controlId)
            {
                case MobileControlIds.Joystick: return _metrics.JoystickRadius;
                case MobileControlIds.Jump: return _metrics.JumpRadius;
                case MobileControlIds.Fire: return _metrics.FireRadius;
                default: return 0f;
            }
        }

        public string ControlAt(Vector2 topLeftPoint)
        {
            return MobileControlsMath.ControlAt(topLeftPoint, _metrics);
        }

        public void UpdateLayoutIfNeeded(bool force = false)
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            Vector2 size = _rectTransform.rect.size;
            if (size.x <= 0f || size.y <= 0f)
            {
                return;
            }

            if (!force && _layoutReady && size == _lastSize)
            {
                return;
            }

            _lastSize = size;
            _layoutReady = true;
            _metrics = MobileControlsMath.Compute(size.x, size.y, SavedOrOverride);
            LayoutLabels();
            SetVerticesDirty();
        }

        private void LayoutLabels()
        {
            ResolveReferences();
            if (jumpLabel != null)
            {
                float fontSize = Mathf.Round(Mathf.Clamp(_metrics.JumpRadius * 0.26f, 13f, 20f));
                jumpLabel.fontSize = fontSize;
                jumpLabel.color = new Color(1f, 0.9f, 0.72f, 0.62f);
                PlaceLabel(jumpLabel.rectTransform, _metrics.JumpCenter + new Vector2(0f, _metrics.JumpRadius * 0.55f), _metrics.JumpRadius * 1.8f, _metrics.JumpRadius * 0.8f);
            }

            if (fireLabel != null)
            {
                float fontSize = Mathf.Round(Mathf.Clamp(_metrics.FireRadius * 0.26f, 13f, 20f));
                fireLabel.fontSize = fontSize;
                fireLabel.color = new Color(1f, 0.9f, 0.72f, 0.7f);
                PlaceLabel(fireLabel.rectTransform, _metrics.FireCenter + new Vector2(0f, _metrics.FireRadius * 0.55f), _metrics.FireRadius * 1.8f, _metrics.FireRadius * 0.8f);
            }
        }

        private static void PlaceLabel(RectTransform label, Vector2 centerTopLeft, float width, float height)
        {
            label.anchorMin = new Vector2(0f, 1f);
            label.anchorMax = new Vector2(0f, 1f);
            label.pivot = new Vector2(0.5f, 0.5f);
            label.anchoredPosition = new Vector2(centerTopLeft.x, -centerTopLeft.y);
            label.sizeDelta = new Vector2(width, height);
        }

        // ---- update / input

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            UpdateLayoutIfNeeded();
            float dt = Time.deltaTime;
            if (_jumpFlash > 0f || _fireFlash > 0f)
            {
                _jumpFlash = Mathf.Max(_jumpFlash - dt * 4f, 0f);
                _fireFlash = Mathf.Max(_fireFlash - dt * 5f, 0f);
                SetVerticesDirty();
            }

            HandleInput();
        }

        private bool CanUseControls
        {
            get
            {
                if (!inputEnabled || player == null || !player.IsAlive() || !player.GameplayActive)
                {
                    return false;
                }

                return true;
            }
        }

        private void HandleInput()
        {
            if (!CanUseControls)
            {
                if (_moveFinger >= 0 || _lookFinger >= 0 || _jumpFinger >= 0 || _fireFinger >= 0 || _mouseControl != MouseControl.None || _moveValue != Vector2.zero)
                {
                    ResetInput();
                }

                return;
            }

            HandleTouches();
            HandleMouse();
        }

        private void HandleTouches()
        {
            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                Touch touch = touches[i];
                int finger = touch.finger.index;
                Vector2 screenPosition = touch.screenPosition;
                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        HandleTouchDown(finger, screenPosition);
                        break;
                    case TouchPhase.Moved:
                        HandleTouchMoved(finger, touch.delta, screenPosition);
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        HandleTouchUp(finger);
                        break;
                }
            }
        }

        private void HandleTouchDown(int finger, Vector2 screenPosition)
        {
            if (UiInputMath.IsOverAnyBlockers(uiBlockers, screenPosition))
            {
                return;
            }

            if (!UiInputMath.TryScreenToTopLeft(_rectTransform, screenPosition, out Vector2 point))
            {
                return;
            }

            if (_moveFinger < 0 && Vector2.Distance(point, _metrics.JoystickCenter) <= _metrics.JoystickRadius * MobileControlsMath.CaptureRadiusFactor)
            {
                _moveFinger = finger;
                UpdateMove(point);
                SetVerticesDirty();
                return;
            }

            if (_jumpFinger < 0 && Vector2.Distance(point, _metrics.JumpCenter) <= _metrics.JumpRadius * MobileControlsMath.CaptureRadiusFactor)
            {
                _jumpFinger = finger;
                _jumpFlash = 1f;
                player.RequestJump();
                SetVerticesDirty();
                return;
            }

            if (_fireFinger < 0 && Vector2.Distance(point, _metrics.FireCenter) <= _metrics.FireRadius * MobileControlsMath.CaptureRadiusFactor)
            {
                _fireFinger = finger;
                _fireFlash = 1f;
                player.StartFiring();
                SetVerticesDirty();
                return;
            }

            if (_lookFinger < 0)
            {
                _lookFinger = finger;
            }
        }

        private void HandleTouchMoved(int finger, Vector2 delta, Vector2 screenPosition)
        {
            if (finger == _moveFinger)
            {
                if (UiInputMath.TryScreenToTopLeft(_rectTransform, screenPosition, out Vector2 point))
                {
                    UpdateMove(point);
                    SetVerticesDirty();
                }
            }
            else if (finger == _lookFinger || finger == _fireFinger)
            {
                // FIRE + drag keeps shooting while rotating the camera with the same finger.
                if (delta.sqrMagnitude > 0f)
                {
                    player.AddLookInput(delta);
                }
            }
        }

        private void HandleTouchUp(int finger)
        {
            if (finger == _moveFinger)
            {
                _moveFinger = -1;
                _moveValue = Vector2.zero;
                _knobOffset = Vector2.zero;
                player.SetMoveInput(Vector2.zero);
                SetVerticesDirty();
            }
            else if (finger == _jumpFinger)
            {
                _jumpFinger = -1;
            }
            else if (finger == _fireFinger)
            {
                _fireFinger = -1;
                player.StopFiring();
            }
            else if (finger == _lookFinger)
            {
                _lookFinger = -1;
            }
        }

        private void UpdateMove(Vector2 topLeftPoint)
        {
            Vector2 rawOffset = topLeftPoint - _metrics.JoystickCenter;
            MobileControlsMath.ResolveJoystick(rawOffset, _metrics.JoystickRadius, out _knobOffset, out _moveValue);
            player.SetMoveInput(_moveValue);
        }

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 screenPosition = mouse.position.ReadValue();
                if (IsOverBlocker(screenPosition))
                {
                    return;
                }

                if (!UiInputMath.TryScreenToTopLeft(_rectTransform, screenPosition, out Vector2 point))
                {
                    return;
                }

                if (Vector2.Distance(point, _metrics.JoystickCenter) <= _metrics.JoystickRadius * MobileControlsMath.CaptureRadiusFactor)
                {
                    _mouseControl = MouseControl.Joystick;
                    if (player.InputSource != null)
                    {
                        player.InputSource.SuppressMouseLook = true;
                    }

                    UpdateMove(point);
                    SetVerticesDirty();
                }
                else if (Vector2.Distance(point, _metrics.JumpCenter) <= _metrics.JumpRadius * MobileControlsMath.CaptureRadiusFactor)
                {
                    _mouseControl = MouseControl.Jump;
                    _jumpFlash = 1f;
                    player.RequestJump();
                    SetVerticesDirty();
                }
                else if (Vector2.Distance(point, _metrics.FireCenter) <= _metrics.FireRadius * MobileControlsMath.CaptureRadiusFactor)
                {
                    _mouseControl = MouseControl.Fire;
                    _fireFlash = 1f;
                    player.StartFiring();
                    SetVerticesDirty();
                }

                return;
            }

            if (_mouseControl == MouseControl.None)
            {
                return;
            }

            if (!mouse.leftButton.isPressed)
            {
                ReleaseMouseControl();
                return;
            }

            if (_mouseControl == MouseControl.Joystick)
            {
                Vector2 screenPosition = mouse.position.ReadValue();
                if (UiInputMath.TryScreenToTopLeft(_rectTransform, screenPosition, out Vector2 point))
                {
                    UpdateMove(point);
                    SetVerticesDirty();
                }
            }
        }

        private void ReleaseMouseControl()
        {
            if (_mouseControl == MouseControl.Joystick)
            {
                if (_moveFinger < 0)
                {
                    _moveValue = Vector2.zero;
                    _knobOffset = Vector2.zero;
                    player.SetMoveInput(Vector2.zero);
                }

                if (player.InputSource != null)
                {
                    player.InputSource.SuppressMouseLook = false;
                }
            }
            else if (_mouseControl == MouseControl.Fire)
            {
                if (_fireFinger < 0)
                {
                    player.StopFiring();
                }
            }

            _mouseControl = MouseControl.None;
            SetVerticesDirty();
        }

        private bool IsOverBlocker(Vector2 screenPosition)
        {
            return UiInputMath.IsOverAnyBlockers(uiBlockers, screenPosition);
        }

        // ---- rendering

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!_layoutReady)
            {
                return;
            }

            Rect local = GetPixelAdjustedRect();
            DrawJoystick(vh, local);
            DrawJumpButton(vh, local);
            DrawFireButton(vh, local);
        }

        private static Vector2 MapDirection(Rect localHost, Vector2 topLeftDirection)
        {
            // Top-left coordinates are y-down; local UI coordinates are y-up.
            return new Vector2(topLeftDirection.x, -topLeftDirection.y);
        }

        private void DrawJoystick(VertexHelper vh, Rect local)
        {
            Vector2 center = UiDraw.MapPoint(local, _metrics.JoystickCenter);
            float radius = _metrics.JoystickRadius;

            UiDraw.AddDisc(vh, center, radius, ColorBase, 48);
            UiDraw.AddRing(vh, center, radius, 2.5f, ColorRing, 72);
            UiDraw.AddRing(vh, center, radius * 0.84f, 1.5f, new Color(0.65f, 0.92f, 1f, 0.13f), 56);

            float tick = radius * 0.88f;
            float tickLength = radius * 0.08f;
            Color tickColor = new Color(0.65f, 0.92f, 1f, 0.32f);
            Vector2[] directionsTopLeft =
            {
                new Vector2(0f, -1f),
                new Vector2(0f, 1f),
                new Vector2(-1f, 0f),
                new Vector2(1f, 0f),
            };
            foreach (Vector2 dir in directionsTopLeft)
            {
                Vector2 localDir = MapDirection(local, dir);
                UiDraw.AddLine(vh, center + localDir * (tick - tickLength), center + localDir * tick, 2.5f, tickColor);
            }

            Vector2 knobCenter = center + new Vector2(_knobOffset.x, -_knobOffset.y);
            float knobRadius = _metrics.KnobRadius;
            UiDraw.AddDisc(vh, knobCenter, knobRadius, ColorKnob, 36);
            UiDraw.AddRing(vh, knobCenter, knobRadius, 2f, ColorKnobRing, 48);
            UiDraw.AddDisc(vh, knobCenter, knobRadius * 0.18f, new Color(0.85f, 0.98f, 1f, 0.55f), 16);
        }

        private void DrawJumpButton(VertexHelper vh, Rect local)
        {
            Vector2 center = UiDraw.MapPoint(local, _metrics.JumpCenter);
            float radius = _metrics.JumpRadius;
            float flash = Mathf.Clamp01(_jumpFlash);
            Color fill = Color.Lerp(ColorJump, new Color(1f, 0.72f, 0.38f, 0.42f), flash);
            Color ring = Color.Lerp(ColorJumpRing, new Color(1f, 0.9f, 0.7f, 1f), flash);
            UiDraw.AddDisc(vh, center, radius, fill, 40);
            UiDraw.AddRing(vh, center, radius, 3f, ring, 56);

            Color arrow = new Color(1f, 0.9f, 0.72f, 0.9f);
            Vector2 tip = center + new Vector2(0f, radius * 0.38f);
            Vector2 left = center + new Vector2(-radius * 0.24f, radius * 0.04f);
            Vector2 right = center + new Vector2(radius * 0.24f, radius * 0.04f);
            Vector2 shaftBottom = center + new Vector2(0f, -radius * 0.32f);
            UiDraw.AddTriangle(vh, tip, left, right, arrow);
            UiDraw.AddLine(vh, center + new Vector2(0f, radius * 0.04f), shaftBottom, 7f, arrow);
        }

        private void DrawFireButton(VertexHelper vh, Rect local)
        {
            Vector2 center = UiDraw.MapPoint(local, _metrics.FireCenter);
            float radius = _metrics.FireRadius;
            float flash = Mathf.Clamp01(_fireFlash);
            Color fill = Color.Lerp(ColorFire, new Color(1f, 0.38f, 0.22f, 0.55f), flash);
            Color ring = Color.Lerp(ColorFireRing, new Color(1f, 0.85f, 0.65f, 1f), flash);
            UiDraw.AddDisc(vh, center, radius, fill, 40);
            UiDraw.AddRing(vh, center, radius, 3f, ring, 56);

            Vector2 icon = center + new Vector2(0f, radius * 0.08f);
            Color iconColor = new Color(1f, 0.86f, 0.7f, 0.95f);
            float iconRadius = radius * 0.23f;
            UiDraw.AddRing(vh, icon, iconRadius, 3f, iconColor, 32);
            UiDraw.AddDisc(vh, icon, radius * 0.05f, iconColor, 12);
            float gap = iconRadius + 3f;
            float arm = radius * 0.10f;
            UiDraw.AddLine(vh, icon + new Vector2(gap, 0f), icon + new Vector2(gap + arm, 0f), 3f, iconColor);
            UiDraw.AddLine(vh, icon - new Vector2(gap, 0f), icon - new Vector2(gap + arm, 0f), 3f, iconColor);
            UiDraw.AddLine(vh, icon + new Vector2(0f, gap), icon + new Vector2(0f, gap + arm), 3f, iconColor);
            UiDraw.AddLine(vh, icon - new Vector2(0f, gap), icon - new Vector2(0f, gap + arm), 3f, iconColor);
        }
    }
}
