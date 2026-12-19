using System;
using System.Collections.Generic;
using System.IO;
using QBLASTER.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.Settings
{
    public enum GpuClass
    {
        Unknown = 0,
        Software = 1,
        Discrete = 2,
        Integrated = 3,
    }

    public readonly struct DeviceProfile
    {
        public readonly string AdapterName;
        public readonly int ProcessorCount;
        public readonly int MemoryMegabytes;
        public readonly bool IsMobile;
        public readonly GpuClass AdapterClass;

        public DeviceProfile(string adapterName, int processorCount, int memoryMegabytes, bool isMobile, GpuClass adapterClass)
        {
            AdapterName = adapterName ?? string.Empty;
            ProcessorCount = processorCount;
            MemoryMegabytes = memoryMegabytes;
            IsMobile = isMobile;
            AdapterClass = adapterClass;
        }
    }

    /// <summary>
    /// Persistent settings service. Unity replacement for the Godot autoload GameSettings.
    /// Stores every original key in JSON with a schemaVersion, clamps on every write,
    /// applies graphics/audio/FPS and exposes the same operations the settings UI needs.
    /// </summary>
    [DefaultExecutionOrder(-950)]
    public sealed class SettingsService : MonoBehaviour
    {
        public const string FileName = "settings.json";
        public const string GameplayBusName = "Gameplay";
        public const int SchemaVersion = SettingsData.CurrentSchemaVersion;
        public const int MobileTuningVersion = SettingsData.CurrentMobileTuningVersion;

        public const float MinLookSensitivity = 0.25f;
        public const float MaxLookSensitivity = 2.5f;
        public const float MinCrosshairLength = 3f;
        public const float MaxCrosshairLength = 24f;
        public const float MinCrosshairThickness = 1f;
        public const float MaxCrosshairThickness = 8f;
        public const float MinCrosshairGap = 0f;
        public const float MaxCrosshairGap = 24f;

        public const float AdaptiveMinFactor = 0.75f;
        public const float AdaptiveStep = 0.05f;
        public const float AdaptiveLowFps = 50f;
        public const float AdaptiveHighFps = 58f;
        public const float AdaptiveInterval = 1f;

        public static readonly string[] QualityNames = { "Низкое", "Среднее", "Высокое", "Максимальное" };
        public static readonly float[] QualityScales = { 0.55f, 0.70f, 0.85f, 1.0f };
        // Render height caps for mobile presets; 0 means no height cap (Maximum uses native 100%).
        public static readonly float[] MobileMaxHeights = { 540f, 640f, 720f, 0f };
        public static readonly int[] FpsLimits = { 0, 30, 60, 90 };

        public static SettingsService Instance { get; private set; }

        /// <summary>Raised after any preference changed (Godot signal "changed").</summary>
        public event Action Changed;

        private SettingsData _data = new SettingsData();
        private readonly Dictionary<string, Vector2> _controlPositions = new Dictionary<string, Vector2>();
        private AudioService _audio;
        private string _filePath = string.Empty;
        private bool _initialized;
        private bool _applyToEngine;
        private bool _isMobile;
        private float _adaptiveFactor = 1f;
        private float _adaptiveTimer;
        private bool _subscribedToScenes;

        // ---------------------------------------------------------------- state

        public bool IsMobile => _isMobile;
        public float LookSensitivity => _data.lookSensitivity;
        public float CrosshairLength => _data.crosshairLength;
        public float CrosshairThickness => _data.crosshairThickness;
        public float CrosshairGap => _data.crosshairGap;
        public Color CrosshairColor => _data.crosshairColor;
        public int GraphicsQuality => _data.graphicsQuality;
        public int ShadowQuality => _data.shadowQuality;
        public int Antialiasing => _data.antialiasing;
        public int FpsLimit => _data.fpsLimit;
        public float MasterVolume => _data.masterVolume;
        public bool ShowFps => _data.showFps;
        public bool DevShowPolygons => _data.devShowPolygons;
        public bool DevShowObjects => _data.devShowObjects;
        public bool AdaptiveResolution { get; private set; } = true;
        public float AdaptiveFactor => _adaptiveFactor;
        public string SettingsFilePath => _filePath;

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (!_initialized)
            {
                Initialize();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                if (_subscribedToScenes)
                {
                    SceneManager.sceneLoaded -= OnSceneLoaded;
                }

                Instance = null;
            }
        }

        /// <summary>Loads preferences, applies them and starts listening for scene changes.</summary>
        public void Initialize()
        {
            InitializeInternal(Application.isMobilePlatform, Path.Combine(Application.persistentDataPath, FileName), true);
        }

        /// <summary>
        /// Deterministic entry point for tests: explicit platform, settings path and whether engine
        /// APIs (URP asset, audio mixer, Application.targetFrameRate) should be touched.
        /// </summary>
        public void InitializeForTests(bool isMobile, string filePath, bool applyToEngine = false)
        {
            InitializeInternal(isMobile, filePath, applyToEngine);
        }

        private void InitializeInternal(bool isMobile, string filePath, bool applyToEngine)
        {
            _initialized = true;
            _isMobile = isMobile;
            _filePath = filePath ?? string.Empty;
            _applyToEngine = applyToEngine;
            _audio = AudioService.Instance;

            if (applyToEngine)
            {
                QualitySettings.vSyncCount = 0;
                UnityEngine.Input.simulateMouseWithTouches = false;
            }

            LoadSettings();

            if (applyToEngine)
            {
                ApplyGraphics();
                ApplyAudio();
                ApplyFpsLimit();
                ApplyShadowSettings();
                if (!_subscribedToScenes)
                {
                    SceneManager.sceneLoaded += OnSceneLoaded;
                    _subscribedToScenes = true;
                }
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyShadowSettings();
        }

        // ---------------------------------------------------------------- persistence

        /// <summary>
        /// Godot load_settings(): platform defaults first, then file values clamped to valid ranges.
        /// On mobile, settings saved before the mobile tuning revision are capped once.
        /// </summary>
        public void LoadSettings()
        {
            var data = new SettingsData
            {
                graphicsQuality = DetectRecommendedQuality(),
                shadowQuality = _isMobile ? 1 : 2,
                antialiasing = _isMobile ? 0 : 1,
                fpsLimit = _isMobile ? 60 : 0,
                mobileTuningVersion = 0,
            };

            bool loadedFromFile = false;
            if (!string.IsNullOrEmpty(_filePath) && File.Exists(_filePath))
            {
                try
                {
                    string json = File.ReadAllText(_filePath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var parsed = JsonUtility.FromJson<SettingsData>(json);
                        if (parsed != null)
                        {
                            // Fields missing in the JSON keep the platform defaults above.
                            if (parsed.graphicsQuality < 0)
                            {
                                parsed.graphicsQuality = data.graphicsQuality;
                            }

                            data = parsed;
                            loadedFromFile = true;
                        }
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[SettingsService] Could not read settings '{_filePath}': {exception.Message}");
                }
            }

            _data = Sanitize(data);
            _controlPositions.Clear();
            foreach (string id in ControlIds.All)
            {
                _controlPositions[id] = _data.controls.Get(id);
            }

            _adaptiveFactor = 1f;
            _adaptiveTimer = 0f;

            if (loadedFromFile && _isMobile && _data.mobileTuningVersion < MobileTuningVersion)
            {
                if (CapMobileGraphics())
                {
                    _data.mobileTuningVersion = MobileTuningVersion;
                    SaveSettings();
                }
            }
        }

        private SettingsData Sanitize(SettingsData source)
        {
            var clean = new SettingsData
            {
                schemaVersion = SchemaVersion,
                lookSensitivity = Mathf.Clamp(source.lookSensitivity, MinLookSensitivity, MaxLookSensitivity),
                crosshairLength = Mathf.Clamp(source.crosshairLength, MinCrosshairLength, MaxCrosshairLength),
                crosshairThickness = Mathf.Clamp(source.crosshairThickness, MinCrosshairThickness, MaxCrosshairThickness),
                crosshairGap = Mathf.Clamp(source.crosshairGap, MinCrosshairGap, MaxCrosshairGap),
                crosshairColor = SanitizeColor(source.crosshairColor),
                graphicsQuality = Mathf.Clamp(source.graphicsQuality, 0, QualityScales.Length - 1),
                shadowQuality = Mathf.Clamp(source.shadowQuality, 0, 3),
                antialiasing = Mathf.Clamp(source.antialiasing, 0, 3),
                fpsLimit = IsValidFpsLimit(source.fpsLimit) ? source.fpsLimit : 0,
                mobileTuningVersion = Mathf.Max(source.mobileTuningVersion, 0),
                masterVolume = Mathf.Clamp01(source.masterVolume),
                showFps = source.showFps,
                devShowPolygons = source.devShowPolygons,
                devShowObjects = source.devShowObjects,
                controls = new ControlPositionsData(),
            };

            foreach (string id in ControlIds.All)
            {
                Vector2 value = source.controls != null ? source.controls.Get(id) : new Vector2(-1f, -1f);
                clean.controls.Set(id, value);
            }

            return clean;
        }

        private static Color SanitizeColor(Color color)
        {
            if (float.IsNaN(color.r) || float.IsNaN(color.g) || float.IsNaN(color.b) || float.IsNaN(color.a))
            {
                return new Color(0.85f, 0.98f, 1.0f, 0.8f);
            }

            return new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), Mathf.Clamp01(color.a));
        }

        public static bool IsValidFpsLimit(int value)
        {
            foreach (int limit in FpsLimits)
            {
                if (limit == value)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Writes the full settings document (all original keys) as JSON.</summary>
        public void SaveSettings()
        {
            if (string.IsNullOrEmpty(_filePath))
            {
                return;
            }

            _data.schemaVersion = SchemaVersion;
            _data.controls ??= new ControlPositionsData();
            foreach (string id in ControlIds.All)
            {
                _data.controls.Set(id, _controlPositions.TryGetValue(id, out Vector2 value) ? value : new Vector2(-1f, -1f));
            }

            try
            {
                string directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(_data, true);
                string tempPath = _filePath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(_filePath))
                {
                    File.Delete(_filePath);
                }

                File.Move(tempPath, _filePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SettingsService] Could not save game settings: {exception.Message}");
            }
        }

        // ---------------------------------------------------------------- setters

        public void SetLookSensitivity(float value)
        {
            _data.lookSensitivity = Mathf.Clamp(value, MinLookSensitivity, MaxLookSensitivity);
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetCrosshair(float length, float thickness, Color color, float gap = -1f)
        {
            _data.crosshairLength = Mathf.Clamp(length, MinCrosshairLength, MaxCrosshairLength);
            _data.crosshairThickness = Mathf.Clamp(thickness, MinCrosshairThickness, MaxCrosshairThickness);
            if (gap >= 0f)
            {
                _data.crosshairGap = Mathf.Clamp(gap, MinCrosshairGap, MaxCrosshairGap);
            }

            _data.crosshairColor = SanitizeColor(color);
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetShowFps(bool value)
        {
            _data.showFps = value;
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetDevShowPolygons(bool value)
        {
            _data.devShowPolygons = value;
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetDevShowObjects(bool value)
        {
            _data.devShowObjects = value;
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetGraphicsQuality(int value)
        {
            _data.graphicsQuality = Mathf.Clamp(value, 0, QualityScales.Length - 1);
            _adaptiveFactor = 1f;
            ApplyGraphics();
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetShadowQuality(int value)
        {
            _data.shadowQuality = Mathf.Clamp(value, 0, 3);
            ApplyShadowSettings();
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetAntialiasing(int value)
        {
            _data.antialiasing = Mathf.Clamp(value, 0, 3);
            ApplyAntialiasing();
            SaveSettings();
            Changed?.Invoke();
        }

        /// <summary>0 = low, 1 = high, 2 = maximum (same presets as the Godot settings panel).</summary>
        public void SetGraphicsPreset(int index)
        {
            switch (index)
            {
                case 0:
                    _data.graphicsQuality = 0;
                    _data.shadowQuality = 0;
                    _data.antialiasing = 0;
                    break;
                case 1:
                    _data.graphicsQuality = 2;
                    _data.shadowQuality = 2;
                    _data.antialiasing = 1;
                    break;
                case 2:
                    _data.graphicsQuality = 3;
                    _data.shadowQuality = 3;
                    _data.antialiasing = 3;
                    break;
                default:
                    return;
            }

            _adaptiveFactor = 1f;
            ApplyGraphics();
            ApplyShadowSettings();
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetFpsLimit(int value)
        {
            _data.fpsLimit = IsValidFpsLimit(value) ? value : 0;
            ApplyFpsLimit();
            SaveSettings();
            Changed?.Invoke();
        }

        public void SetMasterVolume(float value)
        {
            _data.masterVolume = Mathf.Clamp01(value);
            ApplyAudio();
            SaveSettings();
            Changed?.Invoke();
        }

        public Vector2 GetControlPosition(string controlId)
        {
            if (controlId != null && _controlPositions.TryGetValue(controlId, out Vector2 value))
            {
                return value;
            }

            return new Vector2(-1f, -1f);
        }

        public void SetControlPositions(IReadOnlyDictionary<string, Vector2> positions)
        {
            if (positions != null)
            {
                foreach (string id in ControlIds.All)
                {
                    _controlPositions[id] = positions.TryGetValue(id, out Vector2 value) ? value : new Vector2(-1f, -1f);
                }
            }

            SaveSettings();
            Changed?.Invoke();
        }

        public void SetControlPosition(string controlId, Vector2 position)
        {
            if (Array.IndexOf(ControlIds.All, controlId) < 0)
            {
                return;
            }

            _controlPositions[controlId] = position;
            SaveSettings();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- graphics

        /// <summary>Effective 3D render scale including mobile resolution cap and adaptive factor.</summary>
        public float GetRenderScale()
        {
            return ComputeRenderScale(GraphicsQuality, _isMobile, Screen.height, _adaptiveFactor);
        }

        public static float ComputeRenderScale(int graphicsQuality, bool isMobile, float screenHeight, float adaptiveFactor)
        {
            int quality = Mathf.Clamp(graphicsQuality, 0, QualityScales.Length - 1);
            float scale = QualityScales[quality];
            if (isMobile)
            {
                float maxHeight = MobileMaxHeights[quality];
                if (screenHeight > 1f && maxHeight > 0f)
                {
                    scale = Mathf.Min(scale, maxHeight / screenHeight);
                }

                scale *= adaptiveFactor;
            }

            return Mathf.Clamp(scale, 0.25f, 1f);
        }

        /// <summary>Actual 3D buffer size in pixels.</summary>
        public Vector2Int GetRenderSize()
        {
            return ComputeRenderSize(Screen.width, Screen.height, GetRenderScale());
        }

        public static Vector2Int ComputeRenderSize(float screenWidth, float screenHeight, float renderScale)
        {
            float width = screenWidth * renderScale;
            float height = screenHeight * renderScale;
            return new Vector2Int(Mathf.Max(Mathf.RoundToInt(width), 1), Mathf.Max(Mathf.RoundToInt(height), 1));
        }

        public void ApplyGraphics()
        {
            if (_applyToEngine)
            {
                GraphicsSettingsApplier.SetRenderScale(GetRenderScale());
            }

            ApplyAntialiasing();
        }

        public void ApplyAntialiasing()
        {
            if (_applyToEngine)
            {
                GraphicsSettingsApplier.SetMsaa(_data.antialiasing);
            }
        }

        public void ApplyShadowSettings()
        {
            if (!_applyToEngine)
            {
                return;
            }

            GraphicsSettingsApplier.SetShadowQuality(_data.shadowQuality, _isMobile);

            var lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Light light in lights)
            {
                if (light != null && light.type == LightType.Directional)
                {
                    light.shadows = _data.shadowQuality > 0 ? LightShadows.Soft : LightShadows.None;
                }
            }
        }

        public void SetAdaptiveResolution(bool enabled)
        {
            AdaptiveResolution = enabled;
            _adaptiveFactor = 1f;
            if (_applyToEngine)
            {
                GraphicsSettingsApplier.SetRenderScale(GetRenderScale());
            }
        }

        private void Update()
        {
            // Dynamically trade resolution for frame rate on phones (Godot GameSettings._process).
            if (!_applyToEngine || !_isMobile || !AdaptiveResolution)
            {
                return;
            }

            if (_data.fpsLimit == 30)
            {
                return;
            }

            _adaptiveTimer -= Time.deltaTime;
            if (_adaptiveTimer > 0f)
            {
                return;
            }

            _adaptiveTimer = AdaptiveInterval;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float fps = 1f / dt;
            float next = _adaptiveFactor;
            if (fps < AdaptiveLowFps)
            {
                next = Mathf.Max(_adaptiveFactor - AdaptiveStep, AdaptiveMinFactor);
            }
            else if (fps > AdaptiveHighFps)
            {
                next = Mathf.Min(_adaptiveFactor + AdaptiveStep, 1f);
            }

            if (!Mathf.Approximately(next, _adaptiveFactor))
            {
                _adaptiveFactor = next;
                GraphicsSettingsApplier.SetRenderScale(GetRenderScale());
            }
        }

        // ---------------------------------------------------------------- audio / fps

        public void ApplyAudio()
        {
            if (_audio == null)
            {
                _audio = AudioService.Instance;
            }

            if (_applyToEngine && _audio != null)
            {
                _audio.SetMasterVolume(_data.masterVolume);
            }
        }

        public void ApplyFpsLimit()
        {
            if (!_applyToEngine)
            {
                return;
            }

            Application.targetFrameRate = _data.fpsLimit == 0 ? -1 : _data.fpsLimit;
            // VSync would cap 30/60/90 to the display refresh rate; keep the limit exact.
            QualitySettings.vSyncCount = 0;
        }

        // ---------------------------------------------------------------- mobile cap / detection

        /// <summary>
        /// Caps loaded preferences to what a mobile GPU sustains. Returns true when something changed.
        /// </summary>
        public bool CapMobileGraphics(int recommended = -1)
        {
            int target = recommended < 0 ? DetectRecommendedQuality() : Mathf.Clamp(recommended, 0, 3);
            bool changed = false;

            int capped = Mathf.Min(_data.graphicsQuality, target);
            if (capped != _data.graphicsQuality)
            {
                _data.graphicsQuality = capped;
                changed = true;
            }

            if (_data.shadowQuality > 1)
            {
                _data.shadowQuality = 1;
                changed = true;
            }

            if (_data.antialiasing != 0)
            {
                _data.antialiasing = 0;
                changed = true;
            }

            if (_data.fpsLimit == 0 || _data.fpsLimit > 60)
            {
                _data.fpsLimit = 60;
                changed = true;
            }

            return changed;
        }

        public string GetQualityName(int index = -1)
        {
            int quality = index < 0 ? _data.graphicsQuality : Mathf.Clamp(index, 0, QualityNames.Length - 1);
            return QualityNames[Mathf.Clamp(quality, 0, QualityNames.Length - 1)];
        }

        public string GetDeviceDescription()
        {
            string adapter = (SystemInfo.graphicsDeviceName ?? string.Empty).Trim();
            if (adapter.Length == 0)
            {
                adapter = Application.platform.ToString();
            }

            return $"{adapter}  ·  {SystemInfo.processorCount} потоков CPU";
        }

        public int DetectRecommendedQuality()
        {
            return DetectRecommendedQuality(CaptureDeviceProfile());
        }

        public static DeviceProfile CaptureDeviceProfile()
        {
            string name = SystemInfo.graphicsDeviceName ?? string.Empty;
            return new DeviceProfile(
                name,
                SystemInfo.processorCount,
                SystemInfo.systemMemorySize,
                Application.isMobilePlatform,
                ClassifyAdapter(name));
        }

        /// <summary>
        /// Unity does not expose the adapter type (discrete/integrated), so it is derived from the
        /// device name. Unknown adapters fall through to the conservative preset 1 like in Godot.
        /// </summary>
        public static GpuClass ClassifyAdapter(string adapterName)
        {
            string adapter = (adapterName ?? string.Empty).ToLowerInvariant();
            if (adapter.Length == 0)
            {
                return GpuClass.Unknown;
            }

            if (IsSoftwareAdapter(adapter))
            {
                return GpuClass.Software;
            }

            if (adapter.Contains("mali") || adapter.Contains("powervr") || adapter.Contains("adreno"))
            {
                return GpuClass.Unknown; // mobile GPUs are handled by name in DetectRecommendedQuality
            }

            if (adapter.Contains("intel"))
            {
                if (adapter.Contains("arc"))
                {
                    return GpuClass.Discrete;
                }

                return GpuClass.Integrated;
            }

            if (adapter.Contains("nvidia") || adapter.Contains("geforce") || adapter.Contains("rtx") ||
                adapter.Contains("gtx") || adapter.Contains("quadro") || adapter.Contains("tesla"))
            {
                return GpuClass.Discrete;
            }

            if (adapter.Contains("radeon"))
            {
                if (adapter.Contains("rx ") || adapter.Contains("rx-") || adapter.Contains("pro ") || adapter.Contains("vii"))
                {
                    return GpuClass.Discrete;
                }

                return GpuClass.Integrated;
            }

            return GpuClass.Unknown;
        }

        private static bool IsSoftwareAdapter(string adapter)
        {
            return adapter.Contains("llvmpipe") || adapter.Contains("softpipe") ||
                   adapter.Contains("software") || adapter.Contains("swiftshader") ||
                   adapter.Contains("basic render");
        }

        /// <summary>Ported Godot detect_recommended_quality() using an explicit device profile.</summary>
        public static int DetectRecommendedQuality(DeviceProfile profile)
        {
            string adapter = (profile.AdapterName ?? string.Empty).ToLowerInvariant();

            if (IsSoftwareAdapter(adapter) || profile.AdapterClass == GpuClass.Software)
            {
                return 0;
            }

            // Mali-G52/G51 class GPUs are fill-rate limited parts: start on medium.
            if (adapter.Contains("mali-g52") || adapter.Contains("mali-g51"))
            {
                return 1;
            }

            if (adapter.Contains("mali-g31") || adapter.Contains("mali-t") || adapter.Contains("powervr"))
            {
                return 0;
            }

            if (adapter.Contains("mali"))
            {
                return 1;
            }

            if (profile.IsMobile)
            {
                if (profile.MemoryMegabytes > 0 && profile.MemoryMegabytes < 4096)
                {
                    return 0;
                }

                if (profile.ProcessorCount >= 8 && profile.MemoryMegabytes >= 8192)
                {
                    return 2;
                }

                return 1;
            }

            if (profile.AdapterClass == GpuClass.Discrete)
            {
                if (profile.ProcessorCount >= 8 && (profile.MemoryMegabytes <= 0 || profile.MemoryMegabytes >= 8192))
                {
                    return 3;
                }

                return 2;
            }

            if (profile.AdapterClass == GpuClass.Integrated)
            {
                return profile.MemoryMegabytes >= 8192 ? 2 : 1;
            }

            return 1;
        }
    }
}
