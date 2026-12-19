using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace QBLASTER.UI
{
    public struct TeamSelectLayout
    {
        public float ButtonWidth;
        public float ButtonHeight;
        public float Gap;
        public float Top;
        public float LeftX;
        public Rect BlueButton;
        public Rect RedButton;
        public int TitleSize;
        public int SubtitleSize;
        public int HintSize;
        public int ButtonFontSize;
    }

    /// <summary>Team select geometry from Godot team_select.gd.</summary>
    public static class TeamSelectMath
    {
        public const float TitleBaselineFraction = 0.3f;
        public const float SubtitleBaselineFraction = 0.37f;
        public const float ButtonsTopFraction = 0.48f;
        public const float HintBaselineFraction = 0.82f;

        public static TeamSelectLayout Compute(float width, float height)
        {
            float w = Mathf.Max(width, 1f);
            float h = Mathf.Max(height, 1f);
            float buttonWidth = Mathf.Clamp(w * 0.28f, 190f, 430f);
            float buttonHeight = Mathf.Clamp(h * 0.24f, 110f, 230f);
            float gap = Mathf.Clamp(w * 0.04f, 20f, 60f);
            float totalWidth = buttonWidth * 2f + gap;
            float top = h * ButtonsTopFraction;
            float leftX = (w - totalWidth) * 0.5f;
            return new TeamSelectLayout
            {
                ButtonWidth = buttonWidth,
                ButtonHeight = buttonHeight,
                Gap = gap,
                Top = top,
                LeftX = leftX,
                BlueButton = new Rect(leftX, top, buttonWidth, buttonHeight),
                RedButton = new Rect(leftX + buttonWidth + gap, top, buttonWidth, buttonHeight),
                TitleSize = Mathf.RoundToInt(Mathf.Clamp(h * 0.075f, 28f, 60f)),
                SubtitleSize = Mathf.RoundToInt(Mathf.Clamp(h * 0.025f, 14f, 24f)),
                HintSize = Mathf.RoundToInt(Mathf.Clamp(h * 0.022f, 13f, 20f)),
                ButtonFontSize = Mathf.RoundToInt(Mathf.Clamp(buttonHeight * 0.3f, 20f, 52f)),
            };
        }
    }

    /// <summary>
    /// Full-screen team picker (Migration.md 7.6, Godot team_select.gd). Click/tap BLUE or RED once,
    /// hide the overlay and raise TeamSelected. Raw pointer routing mirrors the Godot Control; the
    /// overlay also acts as a UI blocker for MobileControls and WeaponHotbar.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TeamSelectView : MaskableGraphic
    {
        public const string TeamBlue = "blue";
        public const string TeamRed = "red";
        public const string TitleTextValue = "ВЫБЕРИ КОМАНДУ";
        public const string SubtitleTextValue = "1 СОЮЗНИК  ·  2 ПРОТИВНИКА";
        public const string HintTextValue = "Цвет команды будет у игрока и союзника";

        public static readonly Color BlueColor = new Color(0.18f, 0.52f, 1f, 1f);
        public static readonly Color RedColor = new Color(1f, 0.24f, 0.16f, 1f);
        public static readonly Color TitleColor = new Color(0.86f, 0.97f, 1f, 1f);
        public static readonly Color SubtitleColor = new Color(0.55f, 0.72f, 0.82f, 0.9f);
        public static readonly Color HintColor = new Color(0.45f, 0.58f, 0.68f, 0.8f);
        public static readonly Color BackgroundColor = new Color(0.008f, 0.016f, 0.03f, 0.9f);
        public static readonly Color ButtonTextColor = new Color(0.96f, 0.99f, 1f, 0.98f);

        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text subtitleLabel;
        [SerializeField] private TMP_Text blueLabel;
        [SerializeField] private TMP_Text redLabel;
        [SerializeField] private TMP_Text hintLabel;

        private RectTransform _rectTransform;
        private TeamSelectLayout _layout;
        private bool _layoutReady;
        private Vector2 _lastSize;
        private bool _chosen;

        public event Action<string> TeamSelected;

        public bool IsChosen => _chosen;
        public bool BlocksInput => isActiveAndEnabled;
        public TeamSelectLayout Layout => _layout;
        public TMP_Text TitleLabel => titleLabel;
        public TMP_Text SubtitleLabel => subtitleLabel;
        public TMP_Text BlueLabel => blueLabel;
        public TMP_Text RedLabel => redLabel;
        public TMP_Text HintLabel => hintLabel;
        public string TitleText => titleLabel != null ? titleLabel.text : string.Empty;
        public string SubtitleText => subtitleLabel != null ? subtitleLabel.text : string.Empty;
        public string HintText => hintLabel != null ? hintLabel.text : string.Empty;

        public void Configure(TMP_Text title, TMP_Text subtitle, TMP_Text blue, TMP_Text red, TMP_Text hint)
        {
            titleLabel = title;
            subtitleLabel = subtitle;
            blueLabel = blue;
            redLabel = red;
            hintLabel = hint;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            _rectTransform = (RectTransform)transform;
            ResolveReferences();
            ApplyStaticTexts();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            ResolveReferences();
            ApplyStaticTexts();
            UpdateLayout(true);
            if (Application.isPlaying)
            {
                EnhancedTouchSupport.Enable();
            }
        }

        protected override void Start()
        {
            base.Start();
            if (!Application.isPlaying)
            {
                return;
            }

            ResolveReferences();
            ApplyStaticTexts();
            UpdateLayout(true);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!isActiveAndEnabled)
            {
                return;
            }

            UpdateLayout(true);
        }

        private void ResolveReferences()
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            titleLabel ??= FindLabel("Title");
            subtitleLabel ??= FindLabel("Subtitle");
            blueLabel ??= FindLabel("BlueLabel");
            redLabel ??= FindLabel("RedLabel");
            hintLabel ??= FindLabel("Hint");
        }

        private TMP_Text FindLabel(string name)
        {
            Transform t = transform.Find(name);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        private void ApplyStaticTexts()
        {
            if (titleLabel != null)
            {
                titleLabel.text = TitleTextValue;
                titleLabel.color = TitleColor;
                titleLabel.alignment = TextAlignmentOptions.Center;
            }

            if (subtitleLabel != null)
            {
                subtitleLabel.text = SubtitleTextValue;
                subtitleLabel.color = SubtitleColor;
                subtitleLabel.alignment = TextAlignmentOptions.Center;
            }

            if (blueLabel != null)
            {
                blueLabel.text = "BLUE";
                blueLabel.color = ButtonTextColor;
                blueLabel.alignment = TextAlignmentOptions.Center;
            }

            if (redLabel != null)
            {
                redLabel.text = "RED";
                redLabel.color = ButtonTextColor;
                redLabel.alignment = TextAlignmentOptions.Center;
            }

            if (hintLabel != null)
            {
                hintLabel.text = HintTextValue;
                hintLabel.color = HintColor;
                hintLabel.alignment = TextAlignmentOptions.Center;
            }
        }

        public void Show()
        {
            _chosen = false;
            gameObject.SetActive(true);
            enabled = true;
            ResolveReferences();
            ApplyStaticTexts();
            UpdateLayout(true);
            SetVerticesDirty();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void UpdateLayout(bool force = false)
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
            _layout = TeamSelectMath.Compute(size.x, size.y);
            LayoutLabels();
            SetVerticesDirty();
        }

        private void LayoutLabels()
        {
            float w = _lastSize.x;
            float h = _lastSize.y;
            PlaceCentered(titleLabel, new Vector2(w * 0.5f, h * TeamSelectMath.TitleBaselineFraction - _layout.TitleSize * 0.35f), new Vector2(w * 0.9f, _layout.TitleSize * 1.4f), _layout.TitleSize);
            PlaceCentered(subtitleLabel, new Vector2(w * 0.5f, h * TeamSelectMath.SubtitleBaselineFraction - _layout.SubtitleSize * 0.35f), new Vector2(w * 0.9f, _layout.SubtitleSize * 1.5f), _layout.SubtitleSize);
            PlaceCentered(blueLabel, new Vector2(_layout.BlueButton.center.x, _layout.BlueButton.center.y), new Vector2(_layout.BlueButton.width, _layout.BlueButton.height), _layout.ButtonFontSize);
            PlaceCentered(redLabel, new Vector2(_layout.RedButton.center.x, _layout.RedButton.center.y), new Vector2(_layout.RedButton.width, _layout.RedButton.height), _layout.ButtonFontSize);
            PlaceCentered(hintLabel, new Vector2(w * 0.5f, h * TeamSelectMath.HintBaselineFraction - _layout.HintSize * 0.35f), new Vector2(w * 0.9f, _layout.HintSize * 1.5f), _layout.HintSize);
        }

        private static void PlaceCentered(TMP_Text label, Vector2 centerTopLeft, Vector2 size, int fontSize)
        {
            if (label == null)
            {
                return;
            }

            RectTransform rt = label.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centerTopLeft.x, -centerTopLeft.y);
            rt.sizeDelta = size;
            label.fontSize = fontSize;
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            UpdateLayout();
            if (!_chosen)
            {
                HandleInput();
            }
        }

        private void HandleInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                if (TryChooseAtScreen(mouse.position.ReadValue()))
                {
                    return;
                }
            }

            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                Touch touch = touches[i];
                if (touch.phase == TouchPhase.Began)
                {
                    if (TryChooseAtScreen(touch.screenPosition))
                    {
                        return;
                    }
                }
            }
        }

        public bool TryChooseAtScreen(Vector2 screenPosition)
        {
            if (!UiInputMath.TryScreenToTopLeft(_rectTransform, screenPosition, out Vector2 topLeft))
            {
                return false;
            }

            return TryChooseAtLocal(topLeft);
        }

        public bool TryChooseAtLocal(Vector2 topLeftPoint)
        {
            if (_chosen || !isActiveAndEnabled)
            {
                return false;
            }

            if (!_layoutReady)
            {
                UpdateLayout(true);
            }

            TeamSelectLayout layout = TeamSelectMath.Compute(_lastSize.x > 0f ? _lastSize.x : 1280f, _lastSize.y > 0f ? _lastSize.y : 720f);
            if (layout.BlueButton.Contains(topLeftPoint))
            {
                Choose(TeamBlue);
                return true;
            }

            if (layout.RedButton.Contains(topLeftPoint))
            {
                Choose(TeamRed);
                return true;
            }

            return false;
        }

        public void Choose(string team)
        {
            if (_chosen || (team != TeamBlue && team != TeamRed))
            {
                return;
            }

            _chosen = true;
            gameObject.SetActive(false);
            TeamSelected?.Invoke(team);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!_layoutReady)
            {
                return;
            }

            Rect local = GetPixelAdjustedRect();
            Rect full = UiDraw.MapRect(local, new Rect(0f, 0f, local.width, local.height));
            UiDraw.AddRect(vh, full, BackgroundColor);

            DrawTeamButton(vh, local, TeamSelectMath.Compute(local.width, local.height).BlueButton, BlueColor);
            DrawTeamButton(vh, local, TeamSelectMath.Compute(local.width, local.height).RedButton, RedColor);
        }

        private static void DrawTeamButton(VertexHelper vh, Rect local, Rect topLeftRect, Color color)
        {
            Rect rect = UiDraw.MapRect(local, topLeftRect);
            Color fill = new Color(color.r, color.g, color.b, 0.2f);
            UiDraw.AddRect(vh, rect, fill);
            UiDraw.AddRectOutline(vh, rect, color, 3f);
            Rect inner = new Rect(rect.xMin + 7f, rect.yMin + 7f, rect.width - 14f, rect.height - 14f);
            UiDraw.AddRectOutline(vh, inner, new Color(1f, 1f, 1f, 0.08f), 1f);
        }
    }
}
