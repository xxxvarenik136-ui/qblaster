using System;
using System.Globalization;
using QBLASTER.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Module 8.2 four-tab settings dialog (Godot settings_panel.gd): sound, game (FPS counter,
    /// developer panel, sensitivity, crosshair sliders/colour preview, layout editor), graphics
    /// (FPS limit, shadows, antialiasing, presets, quality resolution/device/auto) and empty network tab.
    /// Every change is saved immediately through SettingsService.
    /// </summary>
    public sealed class SettingsPanelView : MonoBehaviour
    {
        public static readonly string[] TabNames = { "ЗВУК", "ИГРА", "ГРАФИКА", "СЕТЕВОЙ РЕЖИМ" };
        public static readonly int[] FpsLimitValues = { 30, 60, 90, 0 };
        public static readonly string[] ShadowNames = { "ВЫКЛ", "НИЗКИЕ", "СРЕДНИЕ", "МАКС" };
        public static readonly string[] AntialiasingNames = { "ВЫКЛ", "FXAA", "MSAA 2x", "MSAA 4x" };
        public static readonly string[] PresetNames = { "МИН", "СРЕДНИЕ", "МАКС" };
        public const int GameTabIndex = 1;

        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private GameObject[] pages;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Slider lengthSlider;
        [SerializeField] private Slider thicknessSlider;
        [SerializeField] private Slider gapSlider;
        [SerializeField] private TMP_Text masterVolumeValue;
        [SerializeField] private TMP_Text fpsValue;
        [SerializeField] private TMP_Text sensitivityValue;
        [SerializeField] private TMP_Text lengthValue;
        [SerializeField] private TMP_Text thicknessValue;
        [SerializeField] private TMP_Text gapValue;
        [SerializeField] private TMP_Text qualityScaleLabel;
        [SerializeField] private TMP_Text deviceLabel;
        [SerializeField] private TMP_Text recommendedLabel;
        [SerializeField] private Button fpsToggle;
        [SerializeField] private Button developerButton;
        [SerializeField] private Button layoutButton;
        [SerializeField] private Button crosshairColorButton;
        [SerializeField] private Button autoQualityButton;
        [SerializeField] private Button[] fpsLimitButtons;
        [SerializeField] private Button[] shadowButtons;
        [SerializeField] private Button[] antialiasingButtons;
        [SerializeField] private Button[] presetButtons;
        [SerializeField] private Button[] qualityButtons;
        [SerializeField] private UiRectGraphic colorSwatch;
        [SerializeField] private CrosshairView crosshairPreview;
        [SerializeField] private DeveloperPanelView developerPanel;
        [SerializeField] private ControlLayoutEditorView layoutEditor;
        [SerializeField] private ColorPickerView colorPicker;

        private bool _initialized;
        private bool _open;
        private int _activeTab;
        private float _fpsTimer;
        private int _displayedFps;
        private SettingsService _settings;
        private bool _settingsSubscribed;
        private Color _colorBeforePicker = Color.white;

        public event Action BenchmarkRequested;

        public bool IsOpen => _open;
        public int ActiveTabIndex => _activeTab;
        public Button CloseButton => closeButton;
        public Button[] TabButtons => tabButtons;
        public GameObject[] Pages => pages;
        public Slider MasterVolumeSlider => masterVolumeSlider;
        public Slider SensitivitySlider => sensitivitySlider;
        public Slider LengthSlider => lengthSlider;
        public Slider ThicknessSlider => thicknessSlider;
        public Slider GapSlider => gapSlider;
        public TMP_Text MasterVolumeValueLabel => masterVolumeValue;
        public TMP_Text FpsValueLabel => fpsValue;
        public TMP_Text SensitivityValueLabel => sensitivityValue;
        public TMP_Text LengthValueLabel => lengthValue;
        public TMP_Text ThicknessValueLabel => thicknessValue;
        public TMP_Text GapValueLabel => gapValue;
        public TMP_Text QualityScaleLabel => qualityScaleLabel;
        public TMP_Text DeviceLabel => deviceLabel;
        public TMP_Text RecommendedLabel => recommendedLabel;
        public Button FpsToggle => fpsToggle;
        public Button DeveloperButton => developerButton;
        public Button LayoutButton => layoutButton;
        public Button CrosshairColorButton => crosshairColorButton;
        public Button AutoQualityButton => autoQualityButton;
        public Button[] FpsLimitButtons => fpsLimitButtons;
        public Button[] ShadowButtons => shadowButtons;
        public Button[] AntialiasingButtons => antialiasingButtons;
        public Button[] PresetButtons => presetButtons;
        public Button[] QualityButtons => qualityButtons;
        public UiRectGraphic ColorSwatch => colorSwatch;
        public CrosshairView CrosshairPreview => crosshairPreview;
        public DeveloperPanelView DeveloperPanel => developerPanel;
        public ControlLayoutEditorView LayoutEditor => layoutEditor;
        public ColorPickerView ColorPicker => colorPicker;
        public int DisplayedFps => _displayedFps;

        private void Awake()
        {
            InitializeReferences();
        }

        private void OnEnable()
        {
            InitializeReferences();
            if (Application.isPlaying && _open)
            {
                SyncAll();
            }
        }

        public void Configure(
            Button close,
            Button[] tabs,
            GameObject[] pageObjects,
            DeveloperPanelView developer,
            ControlLayoutEditorView layout,
            ColorPickerView picker)
        {
            closeButton = close;
            tabButtons = tabs;
            pages = pageObjects;
            developerPanel = developer;
            layoutEditor = layout;
            colorPicker = picker;
            _initialized = false;
            InitializeReferences();
        }

        public void InitializeReferences()
        {
            if (_initialized)
            {
                return;
            }

            closeButton ??= MenuUiRuntime.FindButton(transform, "CloseButton");

            if (tabButtons == null || tabButtons.Length != TabNames.Length)
            {
                tabButtons = new[]
                {
                    MenuUiRuntime.FindButton(transform, "TabSound"),
                    MenuUiRuntime.FindButton(transform, "TabGame"),
                    MenuUiRuntime.FindButton(transform, "TabGraphics"),
                    MenuUiRuntime.FindButton(transform, "TabNetwork"),
                };
            }

            if (pages == null || pages.Length != TabNames.Length)
            {
                pages = new[]
                {
                    FindObject("PageSound"),
                    FindObject("PageGame"),
                    FindObject("PageGraphics"),
                    FindObject("PageNetwork"),
                };
            }

            masterVolumeSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "MasterVolumeSlider");
            sensitivitySlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "SensitivitySlider");
            lengthSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "CrosshairLengthSlider");
            thicknessSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "CrosshairThicknessSlider");
            gapSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "CrosshairGapSlider");
            masterVolumeValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "MasterVolumeValue");
            fpsValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "FpsValue");
            sensitivityValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "SensitivityValue");
            lengthValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "CrosshairLengthValue");
            thicknessValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "CrosshairThicknessValue");
            gapValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "CrosshairGapValue");
            qualityScaleLabel ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "QualityScaleLabel");
            deviceLabel ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "DeviceLabel");
            recommendedLabel ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "RecommendedLabel");
            fpsToggle ??= MenuUiRuntime.FindButton(transform, "FpsToggle");
            developerButton ??= MenuUiRuntime.FindButton(transform, "DeveloperButton");
            layoutButton ??= MenuUiRuntime.FindButton(transform, "LayoutButton");
            crosshairColorButton ??= MenuUiRuntime.FindButton(transform, "CrosshairColorButton");
            autoQualityButton ??= MenuUiRuntime.FindButton(transform, "AutoQualityButton");
            colorSwatch ??= MenuUiRuntime.FindDeep<UiRectGraphic>(transform, "ColorSwatch");
            crosshairPreview ??= MenuUiRuntime.FindDeep<CrosshairView>(transform, "CrosshairPreview");

            if (fpsLimitButtons == null || fpsLimitButtons.Length != FpsLimitValues.Length)
            {
                fpsLimitButtons = new[]
                {
                    MenuUiRuntime.FindButton(transform, "FpsLimit_30"),
                    MenuUiRuntime.FindButton(transform, "FpsLimit_60"),
                    MenuUiRuntime.FindButton(transform, "FpsLimit_90"),
                    MenuUiRuntime.FindButton(transform, "FpsLimit_0"),
                };
            }

            if (shadowButtons == null || shadowButtons.Length != 4)
            {
                shadowButtons = new[]
                {
                    MenuUiRuntime.FindButton(transform, "Shadow_0"),
                    MenuUiRuntime.FindButton(transform, "Shadow_1"),
                    MenuUiRuntime.FindButton(transform, "Shadow_2"),
                    MenuUiRuntime.FindButton(transform, "Shadow_3"),
                };
            }

            if (antialiasingButtons == null || antialiasingButtons.Length != 4)
            {
                antialiasingButtons = new[]
                {
                    MenuUiRuntime.FindButton(transform, "AA_0"),
                    MenuUiRuntime.FindButton(transform, "AA_1"),
                    MenuUiRuntime.FindButton(transform, "AA_2"),
                    MenuUiRuntime.FindButton(transform, "AA_3"),
                };
            }

            if (presetButtons == null || presetButtons.Length != PresetNames.Length)
            {
                presetButtons = new[]
                {
                    MenuUiRuntime.FindButton(transform, "Preset_0"),
                    MenuUiRuntime.FindButton(transform, "Preset_1"),
                    MenuUiRuntime.FindButton(transform, "Preset_2"),
                };
            }

            if (qualityButtons == null || qualityButtons.Length != SettingsService.QualityNames.Length)
            {
                qualityButtons = new[]
                {
                    MenuUiRuntime.FindButton(transform, "Quality_0"),
                    MenuUiRuntime.FindButton(transform, "Quality_1"),
                    MenuUiRuntime.FindButton(transform, "Quality_2"),
                    MenuUiRuntime.FindButton(transform, "Quality_3"),
                };
            }

            developerPanel ??= MenuUiRuntime.FindDeep<DeveloperPanelView>(transform, "DeveloperPanel");
            layoutEditor ??= MenuUiRuntime.FindDeep<ControlLayoutEditorView>(transform, "LayoutEditor");
            colorPicker ??= MenuUiRuntime.FindDeep<ColorPickerView>(transform, "ColorPicker");

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    int index = i;
                    tabButtons[i]?.onClick.AddListener(() => SelectTab(index));
                }
            }

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.minValue = 0f;
                masterVolumeSlider.maxValue = 1f;
                masterVolumeSlider.wholeNumbers = false;
                masterVolumeSlider.onValueChanged.AddListener(HandleMasterVolumeChanged);
            }

            if (sensitivitySlider != null)
            {
                sensitivitySlider.minValue = SettingsService.MinLookSensitivity;
                sensitivitySlider.maxValue = SettingsService.MaxLookSensitivity;
                sensitivitySlider.wholeNumbers = false;
                sensitivitySlider.onValueChanged.AddListener(HandleSensitivityChanged);
            }

            if (lengthSlider != null)
            {
                lengthSlider.minValue = SettingsService.MinCrosshairLength;
                lengthSlider.maxValue = SettingsService.MaxCrosshairLength;
                lengthSlider.wholeNumbers = true;
                lengthSlider.onValueChanged.AddListener(HandleCrosshairSliderChanged);
            }

            if (thicknessSlider != null)
            {
                thicknessSlider.minValue = SettingsService.MinCrosshairThickness;
                thicknessSlider.maxValue = SettingsService.MaxCrosshairThickness;
                thicknessSlider.wholeNumbers = false;
                thicknessSlider.onValueChanged.AddListener(HandleCrosshairSliderChanged);
            }

            if (gapSlider != null)
            {
                gapSlider.minValue = SettingsService.MinCrosshairGap;
                gapSlider.maxValue = SettingsService.MaxCrosshairGap;
                gapSlider.wholeNumbers = true;
                gapSlider.onValueChanged.AddListener(HandleCrosshairSliderChanged);
            }

            fpsToggle?.onClick.AddListener(ToggleFpsCounter);
            developerButton?.onClick.AddListener(OpenDeveloperPanel);
            layoutButton?.onClick.AddListener(OpenLayoutEditor);
            crosshairColorButton?.onClick.AddListener(OpenColorPicker);
            autoQualityButton?.onClick.AddListener(SelectAutoQuality);

            if (fpsLimitButtons != null)
            {
                for (int i = 0; i < fpsLimitButtons.Length; i++)
                {
                    int value = FpsLimitValues[i];
                    fpsLimitButtons[i]?.onClick.AddListener(() => SelectFpsLimit(value));
                }
            }

            if (shadowButtons != null)
            {
                for (int i = 0; i < shadowButtons.Length; i++)
                {
                    int value = i;
                    shadowButtons[i]?.onClick.AddListener(() => SelectShadowQuality(value));
                }
            }

            if (antialiasingButtons != null)
            {
                for (int i = 0; i < antialiasingButtons.Length; i++)
                {
                    int value = i;
                    antialiasingButtons[i]?.onClick.AddListener(() => SelectAntialiasing(value));
                }
            }

            if (presetButtons != null)
            {
                for (int i = 0; i < presetButtons.Length; i++)
                {
                    int value = i;
                    presetButtons[i]?.onClick.AddListener(() => SelectGraphicsPreset(value));
                }
            }

            if (qualityButtons != null)
            {
                for (int i = 0; i < qualityButtons.Length; i++)
                {
                    int value = i;
                    qualityButtons[i]?.onClick.AddListener(() => SelectQuality(value));
                }
            }

            developerPanel?.InitializeReferences();
            layoutEditor?.InitializeReferences();
            colorPicker?.InitializeReferences();
            if (developerPanel != null)
            {
                developerPanel.Closed += HandleDeveloperClosed;
                developerPanel.BenchmarkRequested += HandleBenchmarkRequested;
            }

            if (layoutEditor != null)
            {
                layoutEditor.Closed += HandleLayoutClosed;
            }

            if (colorPicker != null)
            {
                colorPicker.ColorChanged += HandlePickerColorChanged;
                colorPicker.Closed += HandlePickerClosed;
            }

            _initialized = true;
        }

        private GameObject FindObject(string name)
        {
            Transform found = MenuUiRuntime.FindDeep(transform, name);
            return found != null ? found.gameObject : null;
        }

        public void Open()
        {
            InitializeReferences();
            _open = true;
            gameObject.SetActive(true);
            ResolveSettings();
            SubscribeSettings();
            SyncAll();
            SelectTab(GameTabIndex);
            UpdateFpsLabel();
            _fpsTimer = 0.25f;
        }

        public void Close()
        {
            if (layoutEditor != null && layoutEditor.IsOpen)
            {
                return;
            }

            if (developerPanel != null && developerPanel.IsOpen)
            {
                return;
            }

            if (colorPicker != null && colorPicker.IsOpen)
            {
                return;
            }

            _open = false;
            UnsubscribeSettings();
            gameObject.SetActive(false);
        }

        /// <summary>Used by the main menu when the benchmark or a scene transition closes everything.</summary>
        public void HideImmediate()
        {
            if (layoutEditor != null && layoutEditor.IsOpen)
            {
                layoutEditor.CancelLayout();
            }

            if (developerPanel != null && developerPanel.IsOpen)
            {
                developerPanel.Close();
            }

            if (colorPicker != null && colorPicker.IsOpen)
            {
                colorPicker.Cancel();
            }

            _open = false;
            UnsubscribeSettings();
            gameObject.SetActive(false);
        }

        public void HandleBack()
        {
            if (layoutEditor != null && layoutEditor.IsOpen)
            {
                layoutEditor.CancelLayout();
            }
            else if (developerPanel != null && developerPanel.IsOpen)
            {
                developerPanel.Close();
            }
            else if (colorPicker != null && colorPicker.IsOpen)
            {
                colorPicker.Cancel();
            }
            else
            {
                Close();
            }
        }

        public void SelectTab(int index)
        {
            index = Mathf.Clamp(index, 0, TabNames.Length - 1);
            _activeTab = index;
            if (pages != null)
            {
                for (int i = 0; i < pages.Length; i++)
                {
                    if (pages[i] != null)
                    {
                        pages[i].SetActive(i == index);
                    }
                }
            }

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    MenuUiRuntime.ApplyChoiceStyle(tabButtons[i], i == index, MenuTheme.Cyan);
                }
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || !_open)
            {
                return;
            }

            _fpsTimer -= Time.unscaledDeltaTime;
            if (_fpsTimer <= 0f)
            {
                UpdateFpsLabel();
            }
        }

        public void UpdateFpsLabel()
        {
            _fpsTimer = 0.25f;
            float dt = Time.smoothDeltaTime;
            if (dt <= 0f)
            {
                dt = Time.unscaledDeltaTime;
            }

            _displayedFps = dt > 0f ? Mathf.RoundToInt(1f / dt) : 0;
            if (fpsValue != null)
            {
                fpsValue.text = _displayedFps + " FPS";
            }
        }

        private void ResolveSettings()
        {
            SettingsService settings = SettingsService.Instance;
            if (_settings != settings)
            {
                if (_settingsSubscribed && _settings != null)
                {
                    _settings.Changed -= HandleSettingsChanged;
                }

                _settings = settings;
                _settingsSubscribed = false;
            }
        }

        private void SubscribeSettings()
        {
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
            if (_open && Application.isPlaying)
            {
                SyncAll();
            }
        }

        public void SyncAll()
        {
            ResolveSettings();
            if (_settings == null)
            {
                return;
            }

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.SetValueWithoutNotify(Mathf.Clamp01(_settings.MasterVolume));
            }

            SetText(masterVolumeValue, Mathf.RoundToInt(_settings.MasterVolume * 100f) + "%");
            MenuUiRuntime.ApplyToggleStyle(fpsToggle, _settings.ShowFps, MenuTheme.Cyan);

            if (sensitivitySlider != null)
            {
                sensitivitySlider.SetValueWithoutNotify(Mathf.Clamp(_settings.LookSensitivity, SettingsService.MinLookSensitivity, SettingsService.MaxLookSensitivity));
            }

            SetText(sensitivityValue, Mathf.RoundToInt(_settings.LookSensitivity * 100f) + "%");

            if (lengthSlider != null)
            {
                lengthSlider.SetValueWithoutNotify(Mathf.Clamp(_settings.CrosshairLength, SettingsService.MinCrosshairLength, SettingsService.MaxCrosshairLength));
            }

            if (thicknessSlider != null)
            {
                thicknessSlider.SetValueWithoutNotify(Mathf.Clamp(_settings.CrosshairThickness, SettingsService.MinCrosshairThickness, SettingsService.MaxCrosshairThickness));
            }

            if (gapSlider != null)
            {
                gapSlider.SetValueWithoutNotify(Mathf.Clamp(_settings.CrosshairGap, SettingsService.MinCrosshairGap, SettingsService.MaxCrosshairGap));
            }

            UpdateCrosshairTexts();
            UpdateColorSwatch(_settings.CrosshairColor);

            if (colorSwatch != null)
            {
                colorSwatch.FillColor = new Color(_settings.CrosshairColor.r, _settings.CrosshairColor.g, _settings.CrosshairColor.b, 1f);
            }

            SetChoiceArray(fpsLimitButtons, FpsLimitValues, _settings.FpsLimit);
            SetChoiceArray(shadowButtons, new[] { 0, 1, 2, 3 }, _settings.ShadowQuality);
            SetChoiceArray(antialiasingButtons, new[] { 0, 1, 2, 3 }, _settings.Antialiasing);
            SetChoiceArray(qualityButtons, new[] { 0, 1, 2, 3 }, _settings.GraphicsQuality);

            if (presetButtons != null)
            {
                for (int i = 0; i < presetButtons.Length; i++)
                {
                    MenuUiRuntime.ApplyButtonStyle(presetButtons[i], MenuTheme.Cyan, false);
                }
            }

            UpdateGraphicsLabels();
            if (developerPanel != null && developerPanel.IsOpen)
            {
                developerPanel.SyncFromSettings();
            }
        }

        private static void SetChoiceArray(Button[] buttons, int[] values, int current)
        {
            if (buttons == null)
            {
                return;
            }

            for (int i = 0; i < buttons.Length && i < values.Length; i++)
            {
                MenuUiRuntime.ApplyChoiceStyle(buttons[i], values[i] == current, MenuTheme.Cyan);
            }
        }

        private static void SetText(TMP_Text label, string text)
        {
            if (label != null)
            {
                label.text = text;
            }
        }

        private void UpdateCrosshairTexts()
        {
            if (lengthSlider != null)
            {
                SetText(lengthValue, FormatLength(lengthSlider.value));
            }

            if (thicknessSlider != null)
            {
                SetText(thicknessValue, FormatThickness(thicknessSlider.value));
            }

            if (gapSlider != null)
            {
                SetText(gapValue, FormatGap(gapSlider.value));
            }
        }

        private void UpdateGraphicsLabels()
        {
            if (_settings == null)
            {
                return;
            }

            if (qualityScaleLabel != null)
            {
                int percent = Mathf.RoundToInt(_settings.GetRenderScale() * 100f);
                Vector2Int size = _settings.GetRenderSize();
                qualityScaleLabel.text = $"Масштаб рендера: {percent}%   ·   3D: {size.x}×{size.y}";
            }

            SetText(deviceLabel, "Устройство: " + _settings.GetDeviceDescription());
            SetText(recommendedLabel, "Автовыбор для этого устройства: " + _settings.GetQualityName(_settings.DetectRecommendedQuality()));
        }

        private static string FormatLength(float value)
        {
            return Mathf.RoundToInt(value) + " px";
        }

        private static string FormatThickness(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture) + " px";
        }

        private static string FormatGap(float value)
        {
            return Mathf.RoundToInt(value) + " px";
        }

        private void HandleMasterVolumeChanged(float value)
        {
            value = Mathf.Round(Mathf.Clamp01(value) * 100f) / 100f;
            if (masterVolumeSlider != null && !Mathf.Approximately(masterVolumeSlider.value, value))
            {
                masterVolumeSlider.SetValueWithoutNotify(value);
            }

            SetText(masterVolumeValue, Mathf.RoundToInt(value * 100f) + "%");
            SettingsService.Instance?.SetMasterVolume(value);
        }

        private void HandleSensitivityChanged(float value)
        {
            value = Mathf.Round(Mathf.Clamp(value, SettingsService.MinLookSensitivity, SettingsService.MaxLookSensitivity) / 0.05f) * 0.05f;
            if (sensitivitySlider != null && !Mathf.Approximately(sensitivitySlider.value, value))
            {
                sensitivitySlider.SetValueWithoutNotify(value);
            }

            SetText(sensitivityValue, Mathf.RoundToInt(value * 100f) + "%");
            SettingsService.Instance?.SetLookSensitivity(value);
        }

        private void HandleCrosshairSliderChanged(float _)
        {
            SnapCrosshairSliders();
            ApplyCrosshair();
        }

        private void SnapCrosshairSliders()
        {
            if (lengthSlider != null)
            {
                float snapped = Mathf.Round(lengthSlider.value);
                if (!Mathf.Approximately(lengthSlider.value, snapped))
                {
                    lengthSlider.SetValueWithoutNotify(snapped);
                }
            }

            if (thicknessSlider != null)
            {
                float snapped = Mathf.Round(thicknessSlider.value * 2f) / 2f;
                if (!Mathf.Approximately(thicknessSlider.value, snapped))
                {
                    thicknessSlider.SetValueWithoutNotify(snapped);
                }
            }

            if (gapSlider != null)
            {
                float snapped = Mathf.Round(gapSlider.value);
                if (!Mathf.Approximately(gapSlider.value, snapped))
                {
                    gapSlider.SetValueWithoutNotify(snapped);
                }
            }
        }

        private void ApplyCrosshair()
        {
            SnapCrosshairSliders();
            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            Color color = settings.CrosshairColor;
            settings.SetCrosshair(
                lengthSlider != null ? lengthSlider.value : settings.CrosshairLength,
                thicknessSlider != null ? thicknessSlider.value : settings.CrosshairThickness,
                color,
                gapSlider != null ? gapSlider.value : settings.CrosshairGap);
            UpdateCrosshairTexts();
        }

        public void ToggleFpsCounter()
        {
            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            settings.SetShowFps(!settings.ShowFps);
            SyncAll();
        }

        public void OpenDeveloperPanel()
        {
            developerPanel?.Open();
        }

        public void OpenLayoutEditor()
        {
            if (_open)
            {
                layoutEditor?.Open();
            }
        }

        public void OpenColorPicker()
        {
            SettingsService settings = SettingsService.Instance;
            if (settings == null || colorPicker == null)
            {
                return;
            }

            _colorBeforePicker = settings.CrosshairColor;
            colorPicker.Open(_colorBeforePicker);
        }

        private void HandlePickerColorChanged(Color color)
        {
            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            settings.SetCrosshair(
                lengthSlider != null ? lengthSlider.value : settings.CrosshairLength,
                thicknessSlider != null ? thicknessSlider.value : settings.CrosshairThickness,
                color,
                gapSlider != null ? gapSlider.value : settings.CrosshairGap);
            UpdateColorSwatch(color);
        }

        private void HandlePickerClosed(bool applied)
        {
            if (applied)
            {
                return;
            }

            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            settings.SetCrosshair(
                lengthSlider != null ? lengthSlider.value : settings.CrosshairLength,
                thicknessSlider != null ? thicknessSlider.value : settings.CrosshairThickness,
                _colorBeforePicker,
                gapSlider != null ? gapSlider.value : settings.CrosshairGap);
            UpdateColorSwatch(_colorBeforePicker);
        }

        private void UpdateColorSwatch(Color color)
        {
            if (colorSwatch != null)
            {
                colorSwatch.FillColor = new Color(color.r, color.g, color.b, 1f);
            }
        }

        private void HandleDeveloperClosed()
        {
        }

        private void HandleLayoutClosed()
        {
        }

        private void HandleBenchmarkRequested()
        {
            if (developerPanel != null && developerPanel.IsOpen)
            {
                developerPanel.Close();
            }

            _open = false;
            UnsubscribeSettings();
            gameObject.SetActive(false);
            BenchmarkRequested?.Invoke();
        }

        public void SelectFpsLimit(int value)
        {
            SettingsService.Instance?.SetFpsLimit(value);
            SyncAll();
        }

        public void SelectShadowQuality(int value)
        {
            SettingsService.Instance?.SetShadowQuality(value);
            SyncAll();
        }

        public void SelectAntialiasing(int value)
        {
            SettingsService.Instance?.SetAntialiasing(value);
            SyncAll();
        }

        public void SelectGraphicsPreset(int index)
        {
            SettingsService.Instance?.SetGraphicsPreset(index);
            SyncAll();
        }

        public void SelectQuality(int index)
        {
            SettingsService.Instance?.SetGraphicsQuality(index);
            SyncAll();
        }

        public void SelectAutoQuality()
        {
            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            settings.SetGraphicsQuality(settings.DetectRecommendedQuality());
            SyncAll();
        }
    }
}
