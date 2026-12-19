using QBLASTER.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Center crosshair with hit feedback (Migration.md 7.2, Godot crosshair.gd): dot + four lines,
    /// 0.2 s fading diagonal hit marker, 0.03 s dark-red headshot color. All values come from SettingsService.
    /// Drawn with VertexHelper (no OnGUI).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CrosshairView : MaskableGraphic
    {
        public const float HitMarkerTime = 0.2f;
        public const float HeadshotTime = 0.03f;
        public const float DotRadius = 1.8f;
        public const float DefaultGap = 7f;
        public const float DefaultLength = 7f;
        public const float DefaultThickness = 2f;
        public static readonly Color DefaultBaseColor = new Color(0.85f, 0.98f, 1f, 0.8f);
        public static readonly Color HeadshotColor = new Color(0.58f, 0.03f, 0.02f, 0.98f);

        [SerializeField] private float gap = DefaultGap;
        [SerializeField] private float length = DefaultLength;
        [SerializeField] private float thickness = DefaultThickness;
        [SerializeField] private Color baseColor = DefaultBaseColor;

        private SettingsService _settings;
        private float _markerLeft;
        private float _headshotLeft;
        private bool _subscribed;

        public float Gap => gap;
        public float Length => length;
        public float Thickness => thickness;
        public Color BaseColor => baseColor;
        public Color CurrentColor => _headshotLeft > 0f ? HeadshotColor : baseColor;
        public float HitMarkerRemaining => _markerLeft;
        public float HeadshotRemaining => _headshotLeft;
        public bool IsHitMarkerVisible => _markerLeft > 0f;
        public static float HitMarkerInner(float gapValue, float lengthValue) => gapValue + lengthValue + 2f;
        public static float HitMarkerOuter(float gapValue, float lengthValue) => HitMarkerInner(gapValue, lengthValue) + lengthValue * 1.25f;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            if (!Application.isPlaying)
            {
                return;
            }

            ResolveSettings();
            ApplySettings();
        }

        protected override void Start()
        {
            base.Start();
            if (!Application.isPlaying)
            {
                return;
            }

            ResolveSettings();
            ApplySettings();
        }

        protected override void OnDisable()
        {
            Unsubscribe();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            Unsubscribe();
            base.OnDestroy();
        }

        private void ResolveSettings()
        {
            if (_settings == null)
            {
                _settings = SettingsService.Instance;
            }

            if (_settings != null && !_subscribed)
            {
                _settings.Changed += ApplySettings;
                _subscribed = true;
            }
        }

        private void Unsubscribe()
        {
            if (_settings != null && _subscribed)
            {
                _settings.Changed -= ApplySettings;
                _subscribed = false;
            }
        }

        public void ApplySettings()
        {
            SettingsService settings = _settings != null ? _settings : SettingsService.Instance;
            if (settings != null)
            {
                gap = settings.CrosshairGap;
                length = settings.CrosshairLength;
                thickness = settings.CrosshairThickness;
                baseColor = settings.CrosshairColor;
            }
            else
            {
                gap = DefaultGap;
                length = DefaultLength;
                thickness = DefaultThickness;
                baseColor = DefaultBaseColor;
            }

            SetVerticesDirty();
        }

        public void ShowHit(bool headshot)
        {
            _markerLeft = HitMarkerTime;
            if (headshot)
            {
                _headshotLeft = HeadshotTime;
            }

            SetVerticesDirty();
        }

        private void Update()
        {
            if (!Application.isPlaying || (_markerLeft <= 0f && _headshotLeft <= 0f))
            {
                return;
            }

            float dt = Time.deltaTime;
            _markerLeft = Mathf.Max(_markerLeft - dt, 0f);
            _headshotLeft = Mathf.Max(_headshotLeft - dt, 0f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 centerTopLeft = new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            Vector2 center = UiDraw.MapPoint(rect, centerTopLeft);
            Color color = CurrentColor;

            UiDraw.AddDisc(vh, center, DotRadius, color, 20);

            Vector2 right = UiDraw.MapPoint(rect, centerTopLeft + new Vector2(1f, 0f)) - center;
            Vector2 up = UiDraw.MapPoint(rect, centerTopLeft - new Vector2(0f, 1f)) - center; // top-left y-down -> local +Y

            // Four base ticks: gap .. gap+length in each cardinal direction.
            UiDraw.AddLine(vh, center + right * gap, center + right * (gap + length), thickness, color);
            UiDraw.AddLine(vh, center - right * gap, center - right * (gap + length), thickness, color);
            UiDraw.AddLine(vh, center + up * gap, center + up * (gap + length), thickness, color);
            UiDraw.AddLine(vh, center - up * gap, center - up * (gap + length), thickness, color);

            if (_markerLeft <= 0f)
            {
                return;
            }

            Color markerColor = color;
            markerColor.a *= Mathf.Clamp01(_markerLeft / HitMarkerTime);
            float inner = HitMarkerInner(gap, length);
            float outer = HitMarkerOuter(gap, length);
            for (int i = 0; i < 4; i++)
            {
                float angle = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // top-left y-down angle: convert direction into local space (flip Y)
                Vector2 localDirection = new Vector2(direction.x, -direction.y);
                UiDraw.AddLine(vh, center + localDirection * inner, center + localDirection * outer, thickness * 1.15f, markerColor);
            }
        }
    }
}
