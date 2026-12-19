using System;
using System.Collections.Generic;
using QBLASTER.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace QBLASTER.UI
{
    /// <summary>
    /// Module 8.5 fullscreen button layout editor: previews MobileControlsView without input, drags
    /// joystick/JUMP/FIRE with mouse or touch (clamp radius + 8), stores normalized positions and
    /// saves/resets/cancels through SettingsService.
    /// </summary>
    public sealed class ControlLayoutEditorView : MonoBehaviour
    {
        public static readonly Vector2 DefaultPosition = new Vector2(-1f, -1f);

        [SerializeField] private MobileControlsView preview;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button saveButton;

        private readonly Dictionary<string, Vector2> _positions = new Dictionary<string, Vector2>();
        private bool _initialized;
        private bool _open;
        private string _dragged = string.Empty;
        private Vector2 _dragOffset;
        private int _touchId = -1;
        private bool _mouseDragging;

        public event Action Closed;

        public bool IsOpen => _open;
        public MobileControlsView Preview => preview;
        public Button CancelButton => cancelButton;
        public Button ResetButton => resetButton;
        public Button SaveButton => saveButton;
        public string DraggedControl => _dragged;
        public IReadOnlyDictionary<string, Vector2> Positions => _positions;

        public void Configure(MobileControlsView previewView, Button cancel, Button reset, Button save)
        {
            preview = previewView;
            cancelButton = cancel;
            resetButton = reset;
            saveButton = save;
            _initialized = false;
            InitializeReferences();
        }

        private void Awake()
        {
            InitializeReferences();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnhancedTouchSupport.Enable();
        }

        public void InitializeReferences()
        {
            if (_initialized)
            {
                return;
            }

            preview ??= MenuUiRuntime.FindFirst<MobileControlsView>(transform);
            cancelButton ??= MenuUiRuntime.FindButton(transform, "CancelButton");
            resetButton ??= MenuUiRuntime.FindButton(transform, "ResetButton");
            saveButton ??= MenuUiRuntime.FindButton(transform, "SaveButton");

            if (cancelButton != null)
            {
                MenuUiRuntime.ApplyButtonStyle(cancelButton, MenuTheme.Muted, false);
                cancelButton.onClick.AddListener(CancelLayout);
            }

            if (resetButton != null)
            {
                MenuUiRuntime.ApplyButtonStyle(resetButton, MenuTheme.Cyan, false);
                resetButton.onClick.AddListener(ResetLayout);
            }

            if (saveButton != null)
            {
                MenuUiRuntime.ApplyButtonStyle(saveButton, MenuTheme.Cyan, true);
                saveButton.onClick.AddListener(SaveLayout);
            }

            if (preview != null)
            {
                preview.SetInputEnabled(false);
            }

            _initialized = true;
        }

        public void Open()
        {
            InitializeReferences();
            _open = true;
            EndDrag();
            var settings = SettingsService.Instance;
            _positions.Clear();
            foreach (string id in ControlIds.All)
            {
                _positions[id] = settings != null ? settings.GetControlPosition(id) : DefaultPosition;
            }

            gameObject.SetActive(true);
            if (preview != null)
            {
                preview.SetInputEnabled(false);
                preview.SetLayoutOverride(_positions);
                preview.UpdateLayoutIfNeeded(true);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || !_open || !isActiveAndEnabled)
            {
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
                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        if (_touchId < 0 && TryBeginDrag(touch.screenPosition))
                        {
                            _touchId = finger;
                        }

                        break;
                    case TouchPhase.Moved:
                        if (finger == _touchId)
                        {
                            UpdateDrag(touch.screenPosition);
                        }

                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        if (finger == _touchId)
                        {
                            EndDrag();
                        }

                        break;
                }
            }
        }

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || _touchId >= 0)
            {
                return;
            }

            if (_mouseDragging)
            {
                if (!mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                {
                    EndDrag();
                }
                else
                {
                    UpdateDrag(mouse.position.ReadValue());
                }

                return;
            }

            if (mouse.leftButton.wasPressedThisFrame && TryBeginDrag(mouse.position.ReadValue()))
            {
                _mouseDragging = true;
            }
        }

        public bool TryBeginDrag(Vector2 screenPosition)
        {
            if (preview == null || IsOverButtons(screenPosition))
            {
                return false;
            }

            preview.UpdateLayoutIfNeeded(true);
            if (!UiInputMath.TryScreenToTopLeft((RectTransform)preview.transform, screenPosition, out Vector2 point))
            {
                return false;
            }

            string control = preview.ControlAt(point);
            if (string.IsNullOrEmpty(control))
            {
                return false;
            }

            _dragged = control;
            _dragOffset = preview.GetControlCenter(control) - point;
            return true;
        }

        public void UpdateDrag(Vector2 screenPosition)
        {
            if (string.IsNullOrEmpty(_dragged) || preview == null)
            {
                return;
            }

            RectTransform rect = (RectTransform)preview.transform;
            if (!UiInputMath.TryScreenToTopLeft(rect, screenPosition, out Vector2 point))
            {
                return;
            }

            Vector2 size = rect.rect.size;
            if (size.x <= 0f || size.y <= 0f)
            {
                return;
            }

            float radius = preview.GetControlRadius(_dragged);
            Vector2 center = point + _dragOffset;
            float margin = radius + 8f;
            float minX = Mathf.Min(margin, size.x * 0.5f);
            float maxX = Mathf.Max(size.x - margin, size.x * 0.5f);
            float minY = Mathf.Min(margin, size.y * 0.5f);
            float maxY = Mathf.Max(size.y - margin, size.y * 0.5f);
            center.x = Mathf.Clamp(center.x, minX, maxX);
            center.y = Mathf.Clamp(center.y, minY, maxY);

            Vector2 normalized = new Vector2(center.x / size.x, center.y / size.y);
            _positions[_dragged] = normalized;
            preview.SetControlOverride(_dragged, normalized);
        }

        public void EndDrag()
        {
            _dragged = string.Empty;
            _dragOffset = Vector2.zero;
            _touchId = -1;
            _mouseDragging = false;
        }

        public void ResetLayout()
        {
            EndDrag();
            foreach (string id in ControlIds.All)
            {
                _positions[id] = DefaultPosition;
            }

            if (preview != null)
            {
                preview.SetLayoutOverride(_positions);
                preview.UpdateLayoutIfNeeded(true);
            }
        }

        public void SaveLayout()
        {
            EndDrag();
            SettingsService settings = SettingsService.Instance;
            settings?.SetControlPositions(_positions);
            Close();
        }

        public void CancelLayout()
        {
            EndDrag();
            Close();
        }

        private void Close()
        {
            _open = false;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private bool IsOverButtons(Vector2 screenPosition)
        {
            return IsOverButton(cancelButton, screenPosition)
                || IsOverButton(resetButton, screenPosition)
                || IsOverButton(saveButton, screenPosition);
        }

        private static bool IsOverButton(Button button, Vector2 screenPosition)
        {
            return button != null && UiInputMath.IsOverActiveRect((RectTransform)button.transform, screenPosition);
        }
    }
}
