using System.Globalization;
using QBLASTER.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Centered respawn countdown shown on the DeathOverlay Canvas (Migration.md 7.7, Godot death_timer.gd).
    /// Reads the single PlayerLifecycle.RespawnRemaining timer source instead of counting down separately.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DeathTimerView : MaskableGraphic
    {
        public const float PanelWidth = 380f;
        public const float PanelHeight = 132f;
        public const float PanelHeightFraction = 0.72f;
        public const float BarInset = 24f;
        public const float BarHeight = 6f;
        public const int TitleFontSize = 20;
        public const int NumberFontSize = 54;
        public const string TitleTextValue = "ВОЗРОЖДЕНИЕ ЧЕРЕЗ";
        public const float RespawnTime = 5f;

        public static readonly Color PanelBackground = new Color(0.012f, 0.022f, 0.038f, 0.84f);
        public static readonly Color PanelBorder = new Color(1f, 0.3f, 0.2f, 0.85f);
        public static readonly Color InnerBorder = new Color(1f, 1f, 1f, 0.07f);
        public static readonly Color TitleColor = new Color(1f, 0.56f, 0.46f, 0.96f);
        public static readonly Color NumberColor = new Color(0.97f, 0.99f, 1f, 1f);
        public static readonly Color BarBackground = new Color(0.08f, 0.09f, 0.12f, 0.95f);
        public static readonly Color BarFill = new Color(1f, 0.3f, 0.2f, 0.92f);

        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text numberLabel;

        private RectTransform _rectTransform;
        private PlayerController _player;
        private bool _active;
        private float _remaining;
        private float _progress;
        private int _secondsDisplayed = -1;
        private Vector2 _lastSize;

        public event System.Action Closed;

        public bool IsTimerActive => _active;
        public float Remaining => _remaining;
        public float Progress => _progress;
        public int SecondsDisplayed => _secondsDisplayed;
        public TMP_Text TitleLabel => titleLabel;
        public TMP_Text NumberLabel => numberLabel;
        public string TitleText => titleLabel != null ? titleLabel.text : string.Empty;
        public string NumberText => numberLabel != null ? numberLabel.text : string.Empty;
        public Rect PanelRect => ComputePanelTopLeft(_lastSize.x > 0f ? _lastSize.x : 1280f, _lastSize.y > 0f ? _lastSize.y : 720f);

        public void Configure(TMP_Text title, TMP_Text number)
        {
            titleLabel = title;
            numberLabel = number;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            _rectTransform = (RectTransform)transform;
            ResolveReferences();
            ApplyStaticTexts();
            if (Application.isPlaying)
            {
                enabled = false;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            ResolveReferences();
            ApplyStaticTexts();
            UpdateLayout(true);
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

        protected override void OnDestroy()
        {
            Unbind();
            base.OnDestroy();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!isActiveAndEnabled || _rectTransform == null)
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

            if (titleLabel == null)
            {
                Transform t = transform.Find("Title");
                titleLabel = t != null ? t.GetComponent<TMP_Text>() : null;
            }

            if (numberLabel == null)
            {
                Transform t = transform.Find("Number");
                numberLabel = t != null ? t.GetComponent<TMP_Text>() : null;
            }
        }

        private void ApplyStaticTexts()
        {
            if (titleLabel != null)
            {
                titleLabel.text = TitleTextValue;
                titleLabel.fontSize = TitleFontSize;
                titleLabel.color = TitleColor;
                titleLabel.alignment = TextAlignmentOptions.Center;
            }

            if (numberLabel != null)
            {
                numberLabel.fontSize = NumberFontSize;
                numberLabel.color = NumberColor;
                numberLabel.alignment = TextAlignmentOptions.Center;
            }
        }

        public void Bind(PlayerController player)
        {
            Unbind();
            _player = player;
            if (player != null)
            {
                player.Died += HandleDied;
                player.Respawned += HandleRespawned;
                if (!player.IsAlive())
                {
                    HandleDied();
                }
                else
                {
                    HideTimer();
                }
            }
            else
            {
                HideTimer();
            }
        }

        public void Unbind()
        {
            if (_player != null)
            {
                _player.Died -= HandleDied;
                _player.Respawned -= HandleRespawned;
                _player = null;
            }
        }

        private void HandleDied()
        {
            _active = true;
            enabled = true;
            _secondsDisplayed = -1;
            _remaining = _player != null ? _player.RespawnRemaining : RespawnTime;
            ShowLabels(true);
            UpdateLayout(true);
            RefreshFromPlayer();
        }

        private void HandleRespawned()
        {
            HideTimer();
            Closed?.Invoke();
        }

        public void HideTimer()
        {
            _active = false;
            _remaining = 0f;
            _progress = 0f;
            _secondsDisplayed = 0;
            ShowLabels(false);
            enabled = false;
        }

        private void ShowLabels(bool visible)
        {
            if (titleLabel != null)
            {
                titleLabel.gameObject.SetActive(visible);
            }

            if (numberLabel != null)
            {
                numberLabel.gameObject.SetActive(visible);
            }
        }

        private void UpdateLayout(bool force)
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

            if (!force && size == _lastSize)
            {
                return;
            }

            _lastSize = size;
            Rect panel = ComputePanelTopLeft(size.x, size.y);
            PlaceLabel(titleLabel, new Vector2(panel.center.x, panel.y + 10f + TitleFontSize * 0.5f), new Vector2(panel.width - 40f, TitleFontSize * 1.5f));
            PlaceLabel(numberLabel, new Vector2(panel.center.x, panel.y + 62f), new Vector2(panel.width - 40f, 64f));
        }

        private static void PlaceLabel(TMP_Text label, Vector2 centerTopLeft, Vector2 size)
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
        }

        public static Rect ComputePanelTopLeft(float width, float height)
        {
            return new Rect((width - PanelWidth) * 0.5f, height * PanelHeightFraction, PanelWidth, PanelHeight);
        }

        private void RefreshFromPlayer()
        {
            _remaining = _player != null ? Mathf.Max(_player.RespawnRemaining, 0f) : 0f;
            _progress = Mathf.Clamp01(_remaining / RespawnTime);
            int seconds = Mathf.CeilToInt(_remaining);
            if (numberLabel != null && seconds != _secondsDisplayed)
            {
                _secondsDisplayed = seconds;
                numberLabel.text = seconds.ToString(CultureInfo.InvariantCulture);
            }

            SetVerticesDirty();
        }

        private void Update()
        {
            if (!Application.isPlaying || !_active)
            {
                enabled = false;
                return;
            }

            UpdateLayout(false);
            RefreshFromPlayer();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!_active)
            {
                return;
            }

            Rect local = GetPixelAdjustedRect();
            float w = local.width;
            float h = local.height;
            if (w <= 0f || h <= 0f)
            {
                return;
            }

            Rect panelTopLeft = ComputePanelTopLeft(w, h);
            Rect panel = UiDraw.MapRect(local, panelTopLeft);
            UiDraw.AddRect(vh, panel, PanelBackground);
            UiDraw.AddRectOutline(vh, panel, PanelBorder, 2f);
            Rect inner = new Rect(panel.xMin + 6f, panel.yMin + 6f, panel.width - 12f, panel.height - 12f);
            UiDraw.AddRectOutline(vh, inner, InnerBorder, 1f);

            float barX = panelTopLeft.x + BarInset;
            float barY = panelTopLeft.y + PanelHeight - 18f;
            float barWidth = PanelWidth - BarInset * 2f;
            Rect bar = UiDraw.MapRect(local, new Rect(barX, barY, barWidth, BarHeight));
            UiDraw.AddRect(vh, bar, BarBackground);
            Rect fill = UiDraw.MapRect(local, new Rect(barX, barY, barWidth * Mathf.Clamp01(_progress), BarHeight));
            UiDraw.AddRect(vh, fill, BarFill);
        }
    }
}
