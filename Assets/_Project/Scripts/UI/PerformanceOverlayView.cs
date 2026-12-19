using System.Collections.Generic;
using System.Globalization;
using System.Text;
using QBLASTER.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Compact HUD performance readout (Migration.md 7.9, Godot performance_overlay.gd):
    /// position (20,84), width 330, 22 px rows, refreshed every 0.25 s. Visible only when at least
    /// one of show_fps / dev_show_polygons / dev_show_objects is enabled. Uses cached renderers and
    /// transforms rather than FindObjectsOfType every frame.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PerformanceOverlayView : MaskableGraphic
    {
        public const float PanelWidth = 330f;
        public const float LineHeight = 22f;
        public const float Padding = 8f;
        public const float PanelLeft = 20f;
        public const float PanelTop = 84f;
        public const float RefreshInterval = 0.25f;
        public const int FontSize = 14;

        public static readonly Color PanelBackground = new Color(0.008f, 0.02f, 0.035f, 0.78f);
        public static readonly Color PanelBorder = new Color(0.18f, 0.48f, 0.6f, 0.75f);
        public static readonly Color TextColor = new Color(0.68f, 0.94f, 1f, 0.95f);

        [SerializeField] private TMP_Text fpsLabel;
        [SerializeField] private TMP_Text polygonsLabel;
        [SerializeField] private TMP_Text objectsLabel;

        private SettingsService _settings;
        private bool _settingsSubscribed;
        private RectTransform _rectTransform;
        private Vector2 _lastParentSize;
        private bool _layoutReady;

        private bool _showFps;
        private bool _showPolygons;
        private bool _showObjects;
        private int _lineCount;

        private float _timer;
        private float _sampleElapsed;
        private int _sampleFrames;
        private int _fps;
        private int _polygons;
        private int _objectsInFrame;
        private int _objectsOnMap;

        private Renderer[] _rendererCache;
        private Transform[] _transformCache;
        private Dictionary<Mesh, int> _meshTriangleCache = new Dictionary<Mesh, int>();
        private float _nextCacheRefresh;
        private float _nextMeshCacheClear;

        public int VisibleLineCount => _lineCount;
        public bool IsVisible => _lineCount > 0;
        public int CurrentFps => _fps;
        public int Polygons => _polygons;
        public int ObjectsInFrame => _objectsInFrame;
        public int ObjectsOnMap => _objectsOnMap;
        public string FpsText => fpsLabel != null ? fpsLabel.text : string.Empty;
        public string PolygonsText => polygonsLabel != null ? polygonsLabel.text : string.Empty;
        public string ObjectsText => objectsLabel != null ? objectsLabel.text : string.Empty;

        public void Configure(TMP_Text fps, TMP_Text polygons, TMP_Text objects)
        {
            fpsLabel = fps;
            polygonsLabel = polygons;
            objectsLabel = objects;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            _rectTransform = (RectTransform)transform;
            ResolveReferences();
            StyleLabel(fpsLabel);
            StyleLabel(polygonsLabel);
            StyleLabel(objectsLabel);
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

            ResolveSettings();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            ApplySettings();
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
            ApplySettings();
            UpdateLayout(true);
        }

        protected override void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeSettings();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            UnsubscribeSettings();
            base.OnDestroy();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!isActiveAndEnabled || _rectTransform == null || _layoutReady == false)
            {
                return;
            }

            UpdateLayout(true);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _rendererCache = null;
            _transformCache = null;
            _meshTriangleCache.Clear();
            _nextCacheRefresh = 0f;
        }

        private void ResolveReferences()
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            fpsLabel ??= FindLabel("FpsLine");
            polygonsLabel ??= FindLabel("PolygonsLine");
            objectsLabel ??= FindLabel("ObjectsLine");
        }

        private TMP_Text FindLabel(string name)
        {
            Transform t = transform.Find(name);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        private static void StyleLabel(TMP_Text label)
        {
            if (label == null)
            {
                return;
            }

            label.fontSize = FontSize;
            label.color = TextColor;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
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
            ApplySettings();
        }

        public void ApplySettings()
        {
            SettingsService settings = _settings != null ? _settings : SettingsService.Instance;
            _showFps = settings != null && settings.ShowFps;
            _showPolygons = settings != null && settings.DevShowPolygons;
            _showObjects = settings != null && settings.DevShowObjects;
            _lineCount = (_showFps ? 1 : 0) + (_showPolygons ? 1 : 0) + (_showObjects ? 1 : 0);

            if (fpsLabel != null)
            {
                fpsLabel.gameObject.SetActive(_showFps && _lineCount > 0);
            }

            if (polygonsLabel != null)
            {
                polygonsLabel.gameObject.SetActive(_showPolygons && _lineCount > 0);
            }

            if (objectsLabel != null)
            {
                objectsLabel.gameObject.SetActive(_showObjects && _lineCount > 0);
            }

            _sampleElapsed = 0f;
            _sampleFrames = 0;
            _timer = 0f;
            UpdateLayout(true);
            SetVerticesDirty();
        }

        public void UpdateLayout(bool force)
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            RectTransform parent = _rectTransform.parent as RectTransform;
            Vector2 parentSize = parent != null ? parent.rect.size : Vector2.zero;
            if (!force && _layoutReady && parentSize == _lastParentSize)
            {
                return;
            }

            _lastParentSize = parentSize;
            _layoutReady = true;
            float panelHeight = _lineCount > 0 ? Padding * 2f + LineHeight * _lineCount : 0f;
            _rectTransform.anchorMin = new Vector2(0f, 1f);
            _rectTransform.anchorMax = new Vector2(0f, 1f);
            _rectTransform.pivot = new Vector2(0f, 1f);
            _rectTransform.anchoredPosition = new Vector2(PanelLeft, -PanelTop);
            _rectTransform.sizeDelta = new Vector2(PanelWidth, panelHeight);

            int lineIndex = 0;
            if (_showFps)
            {
                PlaceLine(fpsLabel, lineIndex++);
            }

            if (_showPolygons)
            {
                PlaceLine(polygonsLabel, lineIndex++);
            }

            if (_showObjects)
            {
                PlaceLine(objectsLabel, lineIndex);
            }
        }

        private static void PlaceLine(TMP_Text label, int lineIndex)
        {
            if (label == null)
            {
                return;
            }

            RectTransform rt = label.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(Padding, -(Padding + LineHeight * lineIndex));
            rt.sizeDelta = new Vector2(PanelWidth - Padding * 2f, LineHeight);
        }

        private void Update()
        {
            if (!Application.isPlaying || _lineCount <= 0)
            {
                return;
            }

            UpdateLayout(false);
            float dt = Time.unscaledDeltaTime;
            _sampleElapsed += dt;
            _sampleFrames++;
            _timer -= dt;
            if (_timer <= 0f)
            {
                _timer = RefreshInterval;
                if (_sampleElapsed > 0f)
                {
                    _fps = Mathf.RoundToInt(_sampleFrames / _sampleElapsed);
                }

                _sampleFrames = 0;
                _sampleElapsed = 0f;
                RefreshMetrics();
                RefreshLabels();
                SetVerticesDirty();
            }
        }

        private void RefreshLabels()
        {
            if (fpsLabel != null && _showFps)
            {
                fpsLabel.text = "FPS: " + _fps.ToString(CultureInfo.InvariantCulture);
            }

            if (polygonsLabel != null && _showPolygons)
            {
                polygonsLabel.text = "Полигоны: " + FormatNumber(_polygons);
            }

            if (objectsLabel != null && _showObjects)
            {
                objectsLabel.text = "Объекты: " + FormatNumber(_objectsInFrame) + " в кадре / " + FormatNumber(_objectsOnMap) + " на карте";
            }
        }

        /// <summary>Immediate metric recompute (tests/debug).</summary>
        public void ForceRefreshMetrics()
        {
            EnsureCache(true);
            RefreshMetrics();
            RefreshLabels();
            SetVerticesDirty();
        }

        /// <summary>Deterministic label check for tests.</summary>
        public void ApplyMetricsForTests(int fps, int polygons, int objectsInFrame, int objectsOnMap)
        {
            _fps = fps;
            _polygons = polygons;
            _objectsInFrame = objectsInFrame;
            _objectsOnMap = objectsOnMap;
            RefreshLabels();
        }

        public static string FormatNumber(int value)
        {
            string text = Mathf.Abs(value).ToString(CultureInfo.InvariantCulture);
            var builder = new StringBuilder();
            int digits = 0;
            for (int i = text.Length - 1; i >= 0; i--)
            {
                builder.Insert(0, text[i]);
                digits++;
                if (digits % 3 == 0 && i > 0)
                {
                    builder.Insert(0, ' ');
                }
            }

            if (value < 0)
            {
                builder.Insert(0, '-');
            }

            return builder.ToString();
        }

        private void EnsureCache(bool force)
        {
            float now = Time.unscaledTime;
            if (!force && _rendererCache != null && _transformCache != null && now < _nextCacheRefresh)
            {
                return;
            }

            _rendererCache = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            _transformCache = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            _nextCacheRefresh = now + 1f;
            if (force || now >= _nextMeshCacheClear)
            {
                _meshTriangleCache.Clear();
                _nextMeshCacheClear = now + 2f;
            }
        }

        private void RefreshMetrics()
        {
            EnsureCache(false);
            _objectsOnMap = _transformCache != null ? _transformCache.Length : 0;

            Camera cam = Camera.main;
            Plane[] planes = cam != null ? GeometryUtility.CalculateFrustumPlanes(cam) : null;
            int inFrame = 0;
            int triangles = 0;
            if (_rendererCache != null)
            {
                for (int i = 0; i < _rendererCache.Length; i++)
                {
                    Renderer renderer = _rendererCache[i];
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    if (planes != null && !GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                    {
                        continue;
                    }

                    inFrame++;
                    triangles += CountRendererTriangles(renderer);
                }
            }

            _objectsInFrame = inFrame;
            _polygons = triangles;
        }

        private int CountRendererTriangles(Renderer renderer)
        {
            Mesh mesh = null;
            if (renderer is SkinnedMeshRenderer skinned)
            {
                mesh = skinned.sharedMesh;
            }
            else
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null)
                {
                    mesh = filter.sharedMesh;
                }
            }

            if (mesh == null)
            {
                return 0;
            }

            if (_meshTriangleCache.TryGetValue(mesh, out int cached))
            {
                return cached;
            }

            int count = 0;
            int subMeshes = Mathf.Max(1, mesh.subMeshCount);
            for (int s = 0; s < subMeshes; s++)
            {
                count += (int)(mesh.GetIndexCount(s) / 3);
            }

            _meshTriangleCache[mesh] = count;
            return count;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_lineCount <= 0)
            {
                return;
            }

            Rect local = GetPixelAdjustedRect();
            Rect panel = UiDraw.MapRect(local, new Rect(0f, 0f, PanelWidth, Padding * 2f + LineHeight * _lineCount));
            UiDraw.AddRect(vh, panel, PanelBackground);
            UiDraw.AddRectOutline(vh, panel, PanelBorder, 1f);
        }
    }
}
