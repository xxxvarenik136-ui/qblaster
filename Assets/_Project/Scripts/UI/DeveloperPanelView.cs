using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QBLASTER.Settings;

namespace QBLASTER.UI
{
    /// <summary>
    /// Module 8.4 developer panel: two diagnostic toggles (persisted in SettingsService) and the
    /// benchmark launcher. The benchmark request is forwarded to the settings panel / main menu.
    /// </summary>
    public sealed class DeveloperPanelView : MonoBehaviour
    {
        public const string BenchmarkButtonText = "▶  ЗАПУСТИТЬ БЕНЧМАРК";
        public const string BenchmarkBusyText = "ЗАПУСК...";

        [SerializeField] private Button polygonsToggle;
        [SerializeField] private Button objectsToggle;
        [SerializeField] private Button benchmarkButton;
        [SerializeField] private Button closeButton;

        private bool _initialized;
        private bool _open;

        public event Action Closed;
        public event Action BenchmarkRequested;

        public bool IsOpen => _open;
        public Button PolygonsToggle => polygonsToggle;
        public Button ObjectsToggle => objectsToggle;
        public Button BenchmarkButton => benchmarkButton;
        public Button CloseButton => closeButton;

        public void Configure(Button polygons, Button objects, Button benchmark, Button close)
        {
            polygonsToggle = polygons;
            objectsToggle = objects;
            benchmarkButton = benchmark;
            closeButton = close;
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

            polygonsToggle ??= MenuUiRuntime.FindButton(transform, "PolygonsToggle");
            objectsToggle ??= MenuUiRuntime.FindButton(transform, "ObjectsToggle");
            benchmarkButton ??= MenuUiRuntime.FindButton(transform, "BenchmarkButton");
            closeButton ??= MenuUiRuntime.FindButton(transform, "CloseButton");

            if (polygonsToggle != null)
            {
                polygonsToggle.onClick.AddListener(TogglePolygons);
            }

            if (objectsToggle != null)
            {
                objectsToggle.onClick.AddListener(ToggleObjects);
            }

            if (benchmarkButton != null)
            {
                benchmarkButton.onClick.AddListener(RequestBenchmark);
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }

            _initialized = true;
        }

        public void Open()
        {
            InitializeReferences();
            _open = true;
            gameObject.SetActive(true);
            if (benchmarkButton != null)
            {
                benchmarkButton.interactable = true;
                MenuUiRuntime.SetInteractable(benchmarkButton, true);
                MenuUiRuntime.ApplyButtonStyle(benchmarkButton, MenuTheme.Cyan, true);
                MenuUiRuntime.SetLabel(benchmarkButton, BenchmarkButtonText);
            }

            SyncFromSettings();
        }

        public void SyncFromSettings()
        {
            SettingsService settings = SettingsService.Instance;
            bool polygons = settings != null && settings.DevShowPolygons;
            bool objects = settings != null && settings.DevShowObjects;
            MenuUiRuntime.ApplyToggleStyle(polygonsToggle, polygons, MenuTheme.Cyan);
            MenuUiRuntime.ApplyToggleStyle(objectsToggle, objects, MenuTheme.Cyan);
        }

        private void TogglePolygons()
        {
            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            settings.SetDevShowPolygons(!settings.DevShowPolygons);
            SyncFromSettings();
        }

        private void ToggleObjects()
        {
            SettingsService settings = SettingsService.Instance;
            if (settings == null)
            {
                return;
            }

            settings.SetDevShowObjects(!settings.DevShowObjects);
            SyncFromSettings();
        }

        public void RequestBenchmark()
        {
            if (!_open)
            {
                return;
            }

            if (benchmarkButton != null)
            {
                MenuUiRuntime.SetInteractable(benchmarkButton, false);
                MenuUiRuntime.SetLabel(benchmarkButton, BenchmarkBusyText);
            }

            BenchmarkRequested?.Invoke();
        }

        public void Close()
        {
            if (!_open && !gameObject.activeSelf)
            {
                return;
            }

            _open = false;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
