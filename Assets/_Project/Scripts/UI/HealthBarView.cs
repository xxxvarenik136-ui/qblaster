using System.Globalization;
using QBLASTER.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Top-left health readout (Migration.md 7.3, Godot health_bar.gd): 270x56 panel at (20,20) inside
    /// the safe area, team-colored border, HP value and a bottom bar; on death it switches to a respawn
    /// countdown driven by PlayerLifecycle.RespawnRemaining (single timer source, decision 13.12).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HealthBarView : MaskableGraphic
    {
        public const float PanelWidth = 270f;
        public const float PanelHeight = 56f;
        public const float PanelPadding = 12f;
        public const float BarHeight = 11f;
        public const float BarBottom = 22f;
        public const float HeaderFontSize = 19f;
        public const float RespawnTime = 5f;

        public static readonly Color PanelBackground = new Color(0.012f, 0.025f, 0.045f, 0.62f);
        public static readonly Color BlueColor = new Color(0.25f, 0.62f, 1f, 1f);
        public static readonly Color RedColor = new Color(1f, 0.32f, 0.22f, 1f);
        public static readonly Color LowColor = new Color(1f, 0.28f, 0.2f, 1f);
        public static readonly Color MidColor = new Color(1f, 0.78f, 0.2f, 1f);
        public static readonly Color HighColor = new Color(0.35f, 0.95f, 0.45f, 1f);
        public static readonly Color HeaderColor = new Color(0.72f, 0.86f, 0.94f, 0.95f);
        public static readonly Color ValueColor = new Color(0.9f, 0.97f, 1f, 0.96f);
        public static readonly Color DeadTextColor = new Color(1f, 0.42f, 0.34f, 0.98f);
        public static readonly Color BarBackgroundAlive = new Color(0.07f, 0.09f, 0.12f, 0.92f);
        public static readonly Color BarBackgroundDead = new Color(0.09f, 0.11f, 0.14f, 0.95f);
        public static readonly Color DeadProgressColor = new Color(1f, 0.32f, 0.22f, 0.9f);

        [SerializeField] private TMP_Text headerLabel;
        [SerializeField] private TMP_Text valueLabel;

        private PlayerController _player;
        private int _health = 100;
        private int _maxHealth = 100;
        private bool _dead;
        private string _team = PlayerTuning.TeamBlue;
        private float _fillRatio = 1f;
        private Color _fillColor = HighColor;

        public TMP_Text HeaderLabel => headerLabel;
        public TMP_Text ValueLabel => valueLabel;
        public string HeaderText => headerLabel != null ? headerLabel.text : string.Empty;
        public string ValueText => valueLabel != null ? valueLabel.text : string.Empty;
        public int Health => _health;
        public int MaxHealth => _maxHealth;
        public bool IsDead => _dead;
        public string Team => _team;
        public float FillRatio => _fillRatio;
        public Color FillColor => _fillColor;
        public Color BorderColor => _team == PlayerTuning.TeamRed ? RedColor : BlueColor;
        public float RespawnRemaining => _player != null ? _player.RespawnRemaining : 0f;
        public Color HeaderColorCurrent => headerLabel != null ? headerLabel.color : Color.clear;
        public Color ValueColorCurrent => valueLabel != null ? valueLabel.color : Color.clear;

        public void Configure(TMP_Text header, TMP_Text value)
        {
            headerLabel = header;
            valueLabel = value;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            ResolveLabels();
            if (Application.isPlaying)
            {
                enabled = false;
            }
        }

        private void ResolveLabels()
        {
            if (headerLabel == null)
            {
                Transform header = transform.Find("Header");
                headerLabel = header != null ? header.GetComponent<TMP_Text>() : null;
            }

            if (valueLabel == null)
            {
                Transform value = transform.Find("Value");
                valueLabel = value != null ? value.GetComponent<TMP_Text>() : null;
            }
        }

        public void Bind(PlayerController player)
        {
            Unbind();
            ResolveLabels();
            _player = player;
            enabled = true;
            gameObject.SetActive(true);
            if (player == null)
            {
                return;
            }

            _maxHealth = Mathf.Max(1, Mathf.RoundToInt(player.MaxHealth));
            _health = Mathf.Clamp(player.GetHealth(), 0, _maxHealth);
            _dead = !player.IsAlive();
            SetTeam(player.GetTeam());
            player.HealthChanged += HandleHealthChanged;
            player.Died += HandleDied;
            player.Respawned += HandleRespawned;
            RefreshAlive();
            if (_dead)
            {
                HandleDied();
            }
        }

        public void Unbind()
        {
            if (_player != null)
            {
                _player.HealthChanged -= HandleHealthChanged;
                _player.Died -= HandleDied;
                _player.Respawned -= HandleRespawned;
                _player = null;
            }
        }

        protected override void OnDestroy()
        {
            Unbind();
            base.OnDestroy();
        }

        public void SetTeam(string team)
        {
            _team = team == PlayerTuning.TeamRed ? PlayerTuning.TeamRed : PlayerTuning.TeamBlue;
            SetVerticesDirty();
        }

        private void HandleHealthChanged(int current, int max)
        {
            _health = Mathf.Clamp(current, 0, Mathf.Max(1, max));
            _maxHealth = Mathf.Max(1, max);
            if (!_dead)
            {
                RefreshAlive();
            }
        }

        private void HandleDied()
        {
            _dead = true;
            enabled = true;
            UpdateDeadDisplay();
        }

        private void HandleRespawned()
        {
            _dead = false;
            if (_player != null)
            {
                _maxHealth = Mathf.Max(1, Mathf.RoundToInt(_player.MaxHealth));
                _health = Mathf.Clamp(_player.GetHealth(), 0, _maxHealth);
            }

            RefreshAlive();
        }

        private void RefreshAlive()
        {
            if (headerLabel != null)
            {
                headerLabel.text = "HP";
                headerLabel.color = HeaderColor;
            }

            if (valueLabel != null)
            {
                valueLabel.text = $"{_health} / {_maxHealth}";
                valueLabel.color = ValueColor;
            }

            _fillRatio = Mathf.Clamp01(_health / (float)Mathf.Max(1, _maxHealth));
            if (_fillRatio <= 0.3f)
            {
                _fillColor = LowColor;
            }
            else if (_fillRatio <= 0.6f)
            {
                _fillColor = MidColor;
            }
            else
            {
                _fillColor = HighColor;
            }

            SetVerticesDirty();
        }

        public static string FormatCountdown(float remaining)
        {
            return "ВОЗРОЖДЕНИЕ  " + Mathf.Max(remaining, 0f).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private void UpdateDeadDisplay()
        {
            float remaining = _player != null ? _player.RespawnRemaining : 0f;
            if (headerLabel != null)
            {
                headerLabel.text = FormatCountdown(remaining);
                headerLabel.color = DeadTextColor;
            }

            if (valueLabel != null)
            {
                valueLabel.text = string.Empty;
            }

            _fillRatio = 1f - Mathf.Clamp01(remaining / RespawnTime);
            _fillColor = DeadProgressColor;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (!Application.isPlaying || !_dead)
            {
                return;
            }

            UpdateDeadDisplay();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect local = GetPixelAdjustedRect();
            Rect panel = UiDraw.MapRect(local, new Rect(0f, 0f, PanelWidth, PanelHeight));
            UiDraw.AddRect(vh, panel, PanelBackground);

            Color border = BorderColor;
            border.a = 0.75f;
            UiDraw.AddRectOutline(vh, panel, border, 2f);

            float barX = PanelPadding;
            float barY = PanelHeight - BarBottom;
            float barW = PanelWidth - PanelPadding * 2f;
            Rect barTopLeft = new Rect(barX, barY, barW, BarHeight);

            if (_dead)
            {
                Rect bar = UiDraw.MapRect(local, barTopLeft);
                UiDraw.AddRect(vh, bar, BarBackgroundDead);
                float progress = Mathf.Clamp01(_fillRatio);
                Rect fill = UiDraw.MapRect(local, new Rect(barX, barY, barW * progress, BarHeight));
                UiDraw.AddRect(vh, fill, DeadProgressColor);
            }
            else
            {
                Rect bar = UiDraw.MapRect(local, barTopLeft);
                UiDraw.AddRect(vh, bar, BarBackgroundAlive);
                Rect fill = UiDraw.MapRect(local, new Rect(barX, barY, barW * Mathf.Clamp01(_fillRatio), BarHeight));
                UiDraw.AddRect(vh, fill, _fillColor);
                Color outline = new Color(1f, 1f, 1f, 0.18f);
                UiDraw.AddRectOutline(vh, bar, outline, 1f);
            }
        }
    }
}
