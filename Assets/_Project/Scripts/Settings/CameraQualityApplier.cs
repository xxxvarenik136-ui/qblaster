using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace QBLASTER.Settings
{
    /// <summary>
    /// Applies the per-camera part of the graphics settings (FXAA in URP is a camera setting,
    /// unlike Godot's viewport-wide screen_space_aa) and re-applies it whenever settings change.
    /// Attach to every gameplay / menu camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraQualityApplier : MonoBehaviour
    {
        private UniversalAdditionalCameraData _cameraData;

        private void OnEnable()
        {
            _cameraData = GetComponent<UniversalAdditionalCameraData>();
            if (_cameraData == null)
            {
                _cameraData = gameObject.AddComponent<UniversalAdditionalCameraData>();
            }

            if (SettingsService.Instance != null)
            {
                SettingsService.Instance.Changed += Apply;
            }

            Apply();
        }

        private void OnDisable()
        {
            if (SettingsService.Instance != null)
            {
                SettingsService.Instance.Changed -= Apply;
            }
        }

        public void Apply()
        {
            if (_cameraData == null)
            {
                _cameraData = GetComponent<UniversalAdditionalCameraData>();
            }

            SettingsService settings = SettingsService.Instance;
            if (_cameraData != null && settings != null)
            {
                GraphicsSettingsApplier.ApplyCameraAntialiasing(_cameraData, settings.Antialiasing);
            }
        }
    }
}
