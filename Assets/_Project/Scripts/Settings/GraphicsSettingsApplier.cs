using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace QBLASTER.Settings
{
    /// <summary>
    /// Applies graphics preferences to the active URP asset and cameras.
    /// Values mirror Godot GameSettings: render scale, MSAA/FXAA, shadow distance/cascades/atlas.
    /// </summary>
    public static class GraphicsSettingsApplier
    {
        public static UniversalRenderPipelineAsset CurrentAsset
        {
            get
            {
                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset == null)
                {
                    asset = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                }

                return asset;
            }
        }

        public static void SetRenderScale(float scale)
        {
            var asset = CurrentAsset;
            if (asset == null)
            {
                return;
            }

            asset.renderScale = Mathf.Clamp(scale, 0.25f, 1f);
        }

        /// <summary>Godot mapping: 0 = off, 1 = FXAA, 2 = MSAA 2x, 3 = MSAA 4x.</summary>
        public static int MsaaSampleCountFor(int antialiasing)
        {
            switch (antialiasing)
            {
                case 2: return 2;
                case 3: return 4;
                default: return 1;
            }
        }

        public static void SetMsaa(int antialiasing)
        {
            var asset = CurrentAsset;
            if (asset == null)
            {
                return;
            }

            asset.msaaSampleCount = MsaaSampleCountFor(antialiasing);
        }

        public static float ShadowDistanceFor(int shadowQuality)
        {
            switch (Mathf.Clamp(shadowQuality, 1, 3))
            {
                case 1: return 30f;
                case 2: return 60f;
                default: return 120f;
            }
        }

        public static int ShadowCascadesFor(int shadowQuality)
        {
            return shadowQuality >= 3 ? 4 : 2;
        }

        public static int ShadowAtlasFor(int shadowQuality, bool isMobile)
        {
            if (shadowQuality <= 0)
            {
                return 0;
            }

            if (shadowQuality == 1)
            {
                return 1024;
            }

            return isMobile ? 2048 : 4096;
        }

        public static void SetShadowQuality(int shadowQuality, bool isMobile)
        {
            var asset = CurrentAsset;
            if (asset == null)
            {
                return;
            }

            int quality = Mathf.Clamp(shadowQuality, 0, 3);
            if (quality <= 0)
            {
                // Global main-light shadows stay enabled in the URP asset (the property is read-only
                // at runtime); SettingsService disables Light.shadows on every directional light instead.
                return;
            }

            asset.shadowDistance = ShadowDistanceFor(quality);
            asset.shadowCascadeCount = ShadowCascadesFor(quality);
            asset.mainLightShadowmapResolution = ShadowAtlasFor(quality, isMobile);
        }

        /// <summary>
        /// FXAA in URP is a per-camera setting, so every active camera must call this
        /// (and re-call it when SettingsService.Changed fires).
        /// </summary>
        public static void ApplyCameraAntialiasing(UniversalAdditionalCameraData cameraData, int antialiasing)
        {
            if (cameraData == null)
            {
                return;
            }

            if (antialiasing == 1)
            {
                cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
            }
            else if (cameraData.antialiasing == AntialiasingMode.FastApproximateAntialiasing)
            {
                cameraData.antialiasing = AntialiasingMode.None;
            }
        }
    }
}
