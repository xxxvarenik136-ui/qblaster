using System.Collections.Generic;
using System.Globalization;
using QBLASTER.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace QBLASTER.UI
{
    public struct HotbarLayout
    {
        public float IconSize;
        public float SlotGap;
        public float AmmoHeight;
        public float RowLeft;
        public float RowTop;
        public float RowWidth;
        public float RowHeight;
        public float AmmoFontSize;

        public float Stride => IconSize + SlotGap;

        public Rect SlotRect(int index)
        {
            return new Rect(index * Stride, 0f, IconSize, RowHeight);
        }
    }

    /// <summary>Hotbar layout formulas from Godot weapon_hotbar.gd _update_layout.</summary>
    public static class WeaponHotbarMath
    {
        public const int SlotCount = 8;
        public const float MinIconSize = 34f;
        public const float MaxIconSize = 96f;
        public const float MinGap = 4f;
        public const float MaxGap = 8f;
        public const float MinAmmoHeight = 18f;
        public const float MaxAmmoHeight = 26f;

        public static HotbarLayout Compute(float viewportWidth, float viewportHeight)
        {
            float w = Mathf.Max(viewportWidth, 1f);
            float h = Mathf.Max(viewportHeight, 1f);
            float shortSide = Mathf.Min(w, h);
            float joystickRadius = Mathf.Clamp(shortSide * 0.155f, 78f, 132f);
            float margin = Mathf.Clamp(shortSide * 0.05f, 16f, 40f);
            float jumpRadius = Mathf.Clamp(shortSide * 0.095f, 48f, 80f);
            float slotGap = Mathf.Clamp(shortSide * 0.008f, MinGap, MaxGap);

            float startX = margin + joystickRadius * 2f + 12f;
            float endX = w - margin - jumpRadius * 2f - 12f;
            float available = Mathf.Max(endX - startX, SlotCount * MinIconSize + (SlotCount - 1) * slotGap);
            float iconSize = Mathf.Clamp((available - (SlotCount - 1) * slotGap) / SlotCount, MinIconSize, MaxIconSize);
            float ammoHeight = Mathf.Clamp(shortSide * 0.032f, MinAmmoHeight, MaxAmmoHeight);
            float rowWidth = SlotCount * iconSize + (SlotCount - 1) * slotGap;
            float rowTop = h - margin - iconSize - ammoHeight;
            float ammoFontSize = Mathf.Clamp(iconSize * 0.24f, 13f, 20f);

            return new HotbarLayout
            {
                IconSize = iconSize,
                SlotGap = slotGap,
                AmmoHeight = ammoHeight,
                RowLeft = startX,
                RowTop = rowTop,
                RowWidth = rowWidth,
                RowHeight = iconSize + ammoHeight,
                AmmoFontSize = ammoFontSize,
            };
        }
    }

    /// <summary>
    /// Bottom weapon bar (Migration.md 7.4, Godot weapon_hotbar.gd): 8 slots B..H with baked 192x192
    /// icons, active/owned/unowned backgrounds and tints, infinite/number/dash ammo labels and tap/click
    /// selection. Positioned between the joystick and JUMP with the same responsive formulas.
    /// </summary>
    public sealed class WeaponHotbarView : MonoBehaviour
    {
        [SerializeField] private HotbarSlotWidget[] slotWidgets = new HotbarSlotWidget[WeaponHotbarMath.SlotCount];
        [SerializeField] private TeamSelectView teamSelectBlocker;

        private RectTransform _rectTransform;
        private WeaponInventory _inventory;
        private Texture2D[] _iconTextures;
        private HotbarLayout _layout;
        private Vector2 _lastParentSize;
        private bool _inputEnabled = true;
        private bool _layoutInitialized;
        private RectTransform _parentRect;

        public HotbarLayout Layout => _layout;
        public bool InputEnabled => _inputEnabled;
        public int IconBakeCount => WeaponIconBaker.BakeCount;
        public WeaponInventory Inventory => _inventory;
        public TeamSelectView TeamSelectBlocker => teamSelectBlocker;
        public int SlotCount => slotWidgets != null ? slotWidgets.Length : 0;

        public void Configure(HotbarSlotWidget[] widgets, TeamSelectView teamSelect)
        {
            slotWidgets = widgets;
            teamSelectBlocker = teamSelect;
        }

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
            EnhancedTouchSupport.Enable();
            UpdateLayoutIfNeeded();
        }

        private void ResolveReferences()
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            if (slotWidgets == null || slotWidgets.Length == 0)
            {
                var found = new List<HotbarSlotWidget>();
                for (int i = 0; i < WeaponHotbarMath.SlotCount; i++)
                {
                    Transform slot = transform.Find("Slot_" + i);
                    HotbarSlotWidget widget = slot != null ? slot.GetComponent<HotbarSlotWidget>() : null;
                    if (widget != null)
                    {
                        found.Add(widget);
                    }
                }

                slotWidgets = found.ToArray();
            }

            if (teamSelectBlocker == null)
            {
                teamSelectBlocker = FindAnyObjectByType<TeamSelectView>(FindObjectsInactive.Include);
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(WeaponInventory inventory)
        {
            Unbind();
            ResolveReferences();
            _inventory = inventory;
            if (inventory != null)
            {
                inventory.Changed += Refresh;
                inventory.ActiveChanged += HandleActiveChanged;
                EnsureIcons();
            }

            Refresh();
        }

        public void Unbind()
        {
            if (_inventory != null)
            {
                _inventory.Changed -= Refresh;
                _inventory.ActiveChanged -= HandleActiveChanged;
                _inventory = null;
            }
        }

        private void HandleActiveChanged(int index)
        {
            Refresh();
        }

        private void EnsureIcons()
        {
            if (_iconTextures == null && _inventory != null)
            {
                _iconTextures = WeaponIconBaker.BakeAll(_inventory);
            }
        }

        public void Refresh()
        {
            ResolveReferences();
            if (_inventory != null)
            {
                EnsureIcons();
            }

            for (int i = 0; i < WeaponHotbarMath.SlotCount; i++)
            {
                HotbarSlotWidget widget = i < slotWidgets.Length ? slotWidgets[i] : null;
                if (widget == null)
                {
                    continue;
                }

                bool owned = false;
                bool active = false;
                bool infinite = false;
                int ammo = 0;
                if (_inventory != null && i < _inventory.SlotCount)
                {
                    WeaponSlot slot = _inventory.Slots[i];
                    owned = slot.Owned;
                    active = owned && i == _inventory.ActiveIndex;
                    infinite = slot.Infinite;
                    ammo = slot.Ammo;
                }

                Texture2D texture = _iconTextures != null && i < _iconTextures.Length ? _iconTextures[i] : null;
                widget.ApplyState(owned, active, infinite, ammo, texture);
            }
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
        }

        public void SetTeamSelectBlocker(TeamSelectView blocker)
        {
            teamSelectBlocker = blocker;
        }

        public Texture2D GetIconTexture(int index)
        {
            return _iconTextures != null && index >= 0 && index < _iconTextures.Length ? _iconTextures[index] : null;
        }

        public string GetAmmoText(int index)
        {
            return index >= 0 && index < slotWidgets.Length && slotWidgets[index] != null ? slotWidgets[index].AmmoText : string.Empty;
        }

        public HotbarSlotWidget GetSlotWidget(int index)
        {
            return index >= 0 && index < slotWidgets.Length ? slotWidgets[index] : null;
        }

        public void ApplyLayout(Vector2 parentSize)
        {
            if (parentSize.x <= 0f || parentSize.y <= 0f)
            {
                return;
            }

            _parentSizeCache = parentSize;
            _layout = WeaponHotbarMath.Compute(parentSize.x, parentSize.y);
            _layoutInitialized = true;
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            _rectTransform.anchorMin = new Vector2(0f, 1f);
            _rectTransform.anchorMax = new Vector2(0f, 1f);
            _rectTransform.pivot = new Vector2(0f, 1f);
            _rectTransform.anchoredPosition = new Vector2(_layout.RowLeft, -_layout.RowTop);
            _rectTransform.sizeDelta = new Vector2(_layout.RowWidth, _layout.RowHeight);

            for (int i = 0; i < slotWidgets.Length && i < WeaponHotbarMath.SlotCount; i++)
            {
                if (slotWidgets[i] != null)
                {
                    slotWidgets[i].ApplyLayout(_layout, i);
                }
            }
        }

        private Vector2 _parentSizeCache;

        private void UpdateLayoutIfNeeded()
        {
            if (_parentRect == null)
            {
                _parentRect = _rectTransform != null ? _rectTransform.parent as RectTransform : null;
            }

            if (_parentRect == null)
            {
                return;
            }

            Vector2 size = _parentRect.rect.size;
            if (size.x > 0f && size.y > 0f && (!_layoutInitialized || size != _parentSizeCache))
            {
                ApplyLayout(size);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            UpdateLayoutIfNeeded();
            HandleInput();
        }

        private bool CanAcceptInput
        {
            get
            {
                if (!_inputEnabled || _inventory == null)
                {
                    return false;
                }

                return teamSelectBlocker == null || !teamSelectBlocker.isActiveAndEnabled;
            }
        }

        private void HandleInput()
        {
            if (!CanAcceptInput)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 screenPosition = mouse.position.ReadValue();
                if (RectTransformUtility.RectangleContainsScreenPoint(_rectTransform, screenPosition, null))
                {
                    TrySelectAtScreen(screenPosition);
                }
            }

            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                Touch touch = touches[i];
                if (touch.phase != TouchPhase.Began)
                {
                    continue;
                }

                Vector2 screenPosition = touch.screenPosition;
                if (RectTransformUtility.RectangleContainsScreenPoint(_rectTransform, screenPosition, null))
                {
                    TrySelectAtScreen(screenPosition);
                }
            }
        }

        public bool TrySelectAtScreen(Vector2 screenPosition)
        {
            if (_inputEnabled == false || _inventory == null)
            {
                return false;
            }

            if (!UiInputMath.TryScreenToTopLeft(_rectTransform, screenPosition, out Vector2 topLeft))
            {
                return false;
            }

            return TrySelectAtLocal(topLeft);
        }

        public bool TrySelectAtLocal(Vector2 topLeftPoint)
        {
            if (!_layoutInitialized)
            {
                ApplyLayout(new Vector2(1280f, 720f));
            }

            if (_inventory == null)
            {
                return false;
            }

            if (topLeftPoint.y < 0f || topLeftPoint.y > _layout.RowHeight)
            {
                return false;
            }

            if (topLeftPoint.x < 0f || topLeftPoint.x > _layout.RowWidth)
            {
                return false;
            }

            float stride = _layout.Stride;
            int index = Mathf.FloorToInt(topLeftPoint.x / stride);
            if (index < 0 || index >= WeaponHotbarMath.SlotCount)
            {
                return false;
            }

            if (topLeftPoint.x - index * stride > _layout.IconSize)
            {
                return false;
            }

            _inventory.EquipSlot(index);
            return true;
        }
    }
}
