using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// RGB colour modal opened by "Цвет прицела" (Godot ColorPickerButton with edit_alpha disabled).
    /// Sliders edit R/G/B live while preserving the original alpha; Cancel restores the caller's value.
    /// </summary>
    public sealed class ColorPickerView : MonoBehaviour
    {
        [SerializeField] private Slider redSlider;
        [SerializeField] private Slider greenSlider;
        [SerializeField] private Slider blueSlider;
        [SerializeField] private TMP_Text redValue;
        [SerializeField] private TMP_Text greenValue;
        [SerializeField] private TMP_Text blueValue;
        [SerializeField] private UiRectGraphic previewSwatch;
        [SerializeField] private Button applyButton;
        [SerializeField] private Button cancelButton;

        private bool _initialized;
        private bool _open;
        private Color _initialColor = Color.white;

        public event Action<Color> ColorChanged;
        public event Action<bool> Closed;

        public bool IsOpen => _open;
        public Slider RedSlider => redSlider;
        public Slider GreenSlider => greenSlider;
        public Slider BlueSlider => blueSlider;
        public TMP_Text RedValueLabel => redValue;
        public TMP_Text GreenValueLabel => greenValue;
        public TMP_Text BlueValueLabel => blueValue;
        public UiRectGraphic PreviewSwatch => previewSwatch;
        public Button ApplyButton => applyButton;
        public Button CancelButton => cancelButton;
        public Color CurrentColor => new Color(
            redSlider != null ? redSlider.value / 255f : 1f,
            greenSlider != null ? greenSlider.value / 255f : 1f,
            blueSlider != null ? blueSlider.value / 255f : 1f,
            _initialColor.a);

        public void Configure(
            Slider red,
            Slider green,
            Slider blue,
            TMP_Text redText,
            TMP_Text greenText,
            TMP_Text blueText,
            UiRectGraphic swatch,
            Button apply,
            Button cancel)
        {
            redSlider = red;
            greenSlider = green;
            blueSlider = blue;
            redValue = redText;
            greenValue = greenText;
            blueValue = blueText;
            previewSwatch = swatch;
            applyButton = apply;
            cancelButton = cancel;
            _initialized = false;
            InitializeReferences();
        }

        private void Awake()
        {
            InitializeReferences();
        }

        public void InitializeReferences()
        {
            if (_initialized)
            {
                return;
            }

            redSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "RedSlider");
            greenSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "GreenSlider");
            blueSlider ??= MenuUiRuntime.FindDeep<Slider>(transform, "BlueSlider");
            redValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "RedValue");
            greenValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "GreenValue");
            blueValue ??= MenuUiRuntime.FindDeep<TMP_Text>(transform, "BlueValue");
            previewSwatch ??= MenuUiRuntime.FindDeep<UiRectGraphic>(transform, "ColorPreview");
            applyButton ??= MenuUiRuntime.FindButton(transform, "ApplyButton");
            cancelButton ??= MenuUiRuntime.FindButton(transform, "CancelButton");

            if (redSlider != null)
            {
                redSlider.wholeNumbers = true;
                redSlider.minValue = 0f;
                redSlider.maxValue = 255f;
                redSlider.onValueChanged.AddListener(HandleSliderChanged);
            }

            if (greenSlider != null)
            {
                greenSlider.wholeNumbers = true;
                greenSlider.minValue = 0f;
                greenSlider.maxValue = 255f;
                greenSlider.onValueChanged.AddListener(HandleSliderChanged);
            }

            if (blueSlider != null)
            {
                blueSlider.wholeNumbers = true;
                blueSlider.minValue = 0f;
                blueSlider.maxValue = 255f;
                blueSlider.onValueChanged.AddListener(HandleSliderChanged);
            }

            if (applyButton != null)
            {
                MenuUiRuntime.ApplyButtonStyle(applyButton, MenuTheme.Cyan, true);
                applyButton.onClick.AddListener(Apply);
            }

            if (cancelButton != null)
            {
                MenuUiRuntime.ApplyButtonStyle(cancelButton, MenuTheme.Muted, false);
                cancelButton.onClick.AddListener(Cancel);
            }

            _initialized = true;
        }

        public void Open(Color color)
        {
            InitializeReferences();
            _initialColor = color;
            _open = true;
            gameObject.SetActive(true);
            SetSliders(color);
            UpdateDisplay();
        }

        private void SetSliders(Color color)
        {
            redSlider?.SetValueWithoutNotify(Mathf.Round(Mathf.Clamp01(color.r) * 255f));
            greenSlider?.SetValueWithoutNotify(Mathf.Round(Mathf.Clamp01(color.g) * 255f));
            blueSlider?.SetValueWithoutNotify(Mathf.Round(Mathf.Clamp01(color.b) * 255f));
        }

        private void HandleSliderChanged(float _)
        {
            UpdateDisplay();
            if (_open)
            {
                ColorChanged?.Invoke(CurrentColor);
            }
        }

        private void UpdateDisplay()
        {
            if (redValue != null)
            {
                redValue.text = Mathf.RoundToInt(redSlider != null ? redSlider.value : 0f).ToString();
            }

            if (greenValue != null)
            {
                greenValue.text = Mathf.RoundToInt(greenSlider != null ? greenSlider.value : 0f).ToString();
            }

            if (blueValue != null)
            {
                blueValue.text = Mathf.RoundToInt(blueSlider != null ? blueSlider.value : 0f).ToString();
            }

            if (previewSwatch != null)
            {
                previewSwatch.FillColor = CurrentColor;
            }
        }

        public void Apply()
        {
            if (!_open)
            {
                return;
            }

            Close(true);
        }

        public void Cancel()
        {
            if (!_open)
            {
                return;
            }

            Close(false);
        }

        private void Close(bool applied)
        {
            _open = false;
            gameObject.SetActive(false);
            Closed?.Invoke(applied);
        }
    }
}
