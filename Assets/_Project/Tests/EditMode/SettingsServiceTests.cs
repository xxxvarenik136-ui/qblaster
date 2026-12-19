using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using QBLASTER.Settings;
using UnityEngine;

namespace QBLASTER.Tests
{
    public sealed class SettingsServiceTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();
        private string _folder;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "qblaster_tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "settings.json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            _objects.Clear();
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private SettingsService NewService(bool mobile, bool applyToEngine = false, string path = null)
        {
            var go = new GameObject("SettingsServiceTest");
            _objects.Add(go);
            var service = go.AddComponent<SettingsService>();
            service.InitializeForTests(mobile, path ?? _path, applyToEngine);
            return service;
        }

        [Test]
        public void DesktopDefaults_MatchGodotDefaults()
        {
            SettingsService s = NewService(mobile: false);
            Assert.AreEqual(1.0f, s.LookSensitivity);
            Assert.AreEqual(7.0f, s.CrosshairLength);
            Assert.AreEqual(2.0f, s.CrosshairThickness);
            Assert.AreEqual(7.0f, s.CrosshairGap);
            Assert.AreEqual(new Color(0.85f, 0.98f, 1.0f, 0.8f), s.CrosshairColor);
            Assert.AreEqual(2, s.ShadowQuality);
            Assert.AreEqual(1, s.Antialiasing);
            Assert.AreEqual(0, s.FpsLimit);
            Assert.AreEqual(1.0f, s.MasterVolume);
            Assert.IsFalse(s.ShowFps);
            Assert.IsFalse(s.DevShowPolygons);
            Assert.IsFalse(s.DevShowObjects);
            Assert.IsTrue(s.AdaptiveResolution);
            Assert.AreEqual(new Vector2(-1f, -1f), s.GetControlPosition("joystick"));
            Assert.AreEqual(new Vector2(-1f, -1f), s.GetControlPosition("fire"));
            Assert.AreEqual(s.DetectRecommendedQuality(), s.GraphicsQuality);
            Assert.IsFalse(File.Exists(_path), "Loading defaults must not create a file.");
        }

        [Test]
        public void MobileDefaults_MatchGodotDefaults()
        {
            SettingsService s = NewService(mobile: true);
            Assert.AreEqual(1, s.ShadowQuality);
            Assert.AreEqual(0, s.Antialiasing);
            Assert.AreEqual(60, s.FpsLimit);
        }

        [Test]
        public void Setters_ClampValues()
        {
            SettingsService s = NewService(mobile: false);
            s.SetLookSensitivity(99f);
            Assert.AreEqual(2.5f, s.LookSensitivity);
            s.SetLookSensitivity(-5f);
            Assert.AreEqual(0.25f, s.LookSensitivity);

            s.SetCrosshair(100f, 0f, Color.white, 100f);
            Assert.AreEqual(24f, s.CrosshairLength);
            Assert.AreEqual(1f, s.CrosshairThickness);
            Assert.AreEqual(24f, s.CrosshairGap);

            s.SetCrosshair(1f, 20f, Color.white);
            Assert.AreEqual(3f, s.CrosshairLength);
            Assert.AreEqual(8f, s.CrosshairThickness);
            Assert.AreEqual(24f, s.CrosshairGap, "gap < 0 must leave the previous gap untouched");

            s.SetMasterVolume(5f);
            Assert.AreEqual(1f, s.MasterVolume);
            s.SetMasterVolume(-1f);
            Assert.AreEqual(0f, s.MasterVolume);

            s.SetGraphicsQuality(99);
            Assert.AreEqual(3, s.GraphicsQuality);
            s.SetShadowQuality(-4);
            Assert.AreEqual(0, s.ShadowQuality);
            s.SetAntialiasing(4);
            Assert.AreEqual(3, s.Antialiasing);

            s.SetFpsLimit(45);
            Assert.AreEqual(0, s.FpsLimit, "Only 0/30/60/90 are valid FPS limits.");
            s.SetFpsLimit(90);
            Assert.AreEqual(90, s.FpsLimit);
        }

        [Test]
        public void Setters_SaveAllOriginalKeysAsJson()
        {
            SettingsService s = NewService(mobile: false);
            s.SetLookSensitivity(1.5f);
            s.SetCrosshair(12f, 3f, new Color(1f, 0.5f, 0.25f, 0.9f), 4f);
            s.SetGraphicsQuality(1);
            s.SetShadowQuality(3);
            s.SetAntialiasing(2);
            s.SetFpsLimit(60);
            s.SetMasterVolume(0.4f);
            s.SetShowFps(true);
            s.SetDevShowPolygons(true);
            s.SetDevShowObjects(true);
            s.SetControlPosition("joystick", new Vector2(0.2f, 0.3f));

            Assert.IsTrue(File.Exists(_path));
            string json = File.ReadAllText(_path);
            foreach (string key in new[]
                     {
                         "\"schemaVersion\"", "\"lookSensitivity\"", "\"crosshairLength\"", "\"crosshairThickness\"",
                         "\"crosshairGap\"", "\"crosshairColor\"", "\"graphicsQuality\"", "\"shadowQuality\"",
                         "\"antialiasing\"", "\"fpsLimit\"", "\"masterVolume\"", "\"showFps\"", "\"devShowPolygons\"",
                         "\"devShowObjects\"", "\"controls\"", "\"joystick\"", "\"jump\"", "\"fire\"",
                     })
            {
                StringAssert.Contains(key, json, "Missing key " + key);
            }

            // Second instance loads everything back.
            SettingsService reloaded = NewService(mobile: false);
            Assert.AreEqual(1.5f, reloaded.LookSensitivity);
            Assert.AreEqual(12f, reloaded.CrosshairLength);
            Assert.AreEqual(3f, reloaded.CrosshairThickness);
            Assert.AreEqual(4f, reloaded.CrosshairGap);
            Assert.AreEqual(new Color(1f, 0.5f, 0.25f, 0.9f), reloaded.CrosshairColor);
            Assert.AreEqual(1, reloaded.GraphicsQuality);
            Assert.AreEqual(3, reloaded.ShadowQuality);
            Assert.AreEqual(2, reloaded.Antialiasing);
            Assert.AreEqual(60, reloaded.FpsLimit);
            Assert.AreEqual(0.4f, reloaded.MasterVolume);
            Assert.IsTrue(reloaded.ShowFps);
            Assert.IsTrue(reloaded.DevShowPolygons);
            Assert.IsTrue(reloaded.DevShowObjects);
            Assert.AreEqual(new Vector2(0.2f, 0.3f), reloaded.GetControlPosition("joystick"));
            Assert.AreEqual(new Vector2(-1f, -1f), reloaded.GetControlPosition("jump"));
        }

        [Test]
        public void MobileMigration_CapsOldDesktopGradeSettingsOnce()
        {
            SettingsService seed = NewService(mobile: false);
            seed.SetGraphicsQuality(3);
            seed.SetShadowQuality(3);
            seed.SetAntialiasing(3);
            seed.SetFpsLimit(90);

            SettingsService mobile = NewService(mobile: true);
            Assert.LessOrEqual(mobile.GraphicsQuality, mobile.DetectRecommendedQuality());
            Assert.AreEqual(1, mobile.ShadowQuality);
            Assert.AreEqual(0, mobile.Antialiasing);
            Assert.AreEqual(60, mobile.FpsLimit);
            StringAssert.Contains("\"mobileTuningVersion\": 1", File.ReadAllText(_path));

            // Explicit recommended preset (as in Godot tests that pass it): quality is capped to it.
            SettingsService explicitCap = NewService(mobile: true);
            Assert.IsTrue(explicitCap.CapMobileGraphics(1));
            Assert.AreEqual(1, explicitCap.GraphicsQuality);

            // Subsequent load must not cap again (user is allowed to raise quality manually).
            mobile.SetGraphicsQuality(3);
            mobile.SetShadowQuality(3);
            mobile.SetAntialiasing(2);
            mobile.SetFpsLimit(90);
            SettingsService again = NewService(mobile: true);
            Assert.AreEqual(3, again.GraphicsQuality);
            Assert.AreEqual(3, again.ShadowQuality);
            Assert.AreEqual(2, again.Antialiasing);
            Assert.AreEqual(90, again.FpsLimit);
        }

        [Test]
        public void DesktopLoad_DoesNotApplyMobileCap()
        {
            SettingsService seed = NewService(mobile: false);
            seed.SetGraphicsQuality(3);
            seed.SetShadowQuality(3);
            seed.SetAntialiasing(3);
            seed.SetFpsLimit(90);
            SettingsService desktop = NewService(mobile: false);
            Assert.AreEqual(3, desktop.GraphicsQuality);
            Assert.AreEqual(3, desktop.ShadowQuality);
            Assert.AreEqual(3, desktop.Antialiasing);
            Assert.AreEqual(90, desktop.FpsLimit);
        }

        [Test]
        public void CorruptedFile_FallsBackToDefaults()
        {
            File.WriteAllText(_path, "{ not valid json !!!");
            SettingsService s = NewService(mobile: false);
            Assert.AreEqual(1f, s.LookSensitivity);
            Assert.AreEqual(2, s.ShadowQuality);
            s.SetLookSensitivity(2f);
            Assert.AreEqual(2f, s.LookSensitivity);
        }

        [Test]
        public void ChangedEvent_FiresForSetters_NotForAdaptiveToggle()
        {
            SettingsService s = NewService(mobile: false);
            int count = 0;
            s.Changed += () => count++;

            s.SetLookSensitivity(1.2f);
            s.SetCrosshair(8f, 2f, Color.white);
            s.SetShowFps(true);
            s.SetDevShowPolygons(true);
            s.SetDevShowObjects(true);
            s.SetGraphicsQuality(2);
            s.SetShadowQuality(2);
            s.SetAntialiasing(1);
            s.SetGraphicsPreset(1);
            s.SetFpsLimit(30);
            s.SetMasterVolume(0.5f);
            s.SetControlPositions(new Dictionary<string, Vector2> { { "jump", new Vector2(0.1f, 0.2f) } });
            Assert.AreEqual(12, count);

            s.SetAdaptiveResolution(false);
            Assert.AreEqual(12, count);
            Assert.IsFalse(s.AdaptiveResolution);
        }

        [Test]
        public void GraphicsPresets_MatchGodotMapping()
        {
            SettingsService s = NewService(mobile: false);
            s.SetGraphicsPreset(0);
            Assert.AreEqual(0, s.GraphicsQuality);
            Assert.AreEqual(0, s.ShadowQuality);
            Assert.AreEqual(0, s.Antialiasing);

            s.SetGraphicsPreset(1);
            Assert.AreEqual(2, s.GraphicsQuality);
            Assert.AreEqual(2, s.ShadowQuality);
            Assert.AreEqual(1, s.Antialiasing);

            s.SetGraphicsPreset(2);
            Assert.AreEqual(3, s.GraphicsQuality);
            Assert.AreEqual(3, s.ShadowQuality);
            Assert.AreEqual(3, s.Antialiasing);

            s.SetGraphicsPreset(7);
            Assert.AreEqual(3, s.GraphicsQuality, "Unknown preset index must not change anything.");
        }

        [Test]
        public void RenderScale_DesktopAndMobile()
        {
            Assert.AreEqual(0.55f, SettingsService.ComputeRenderScale(0, false, 1080f, 1f));
            Assert.AreEqual(0.70f, SettingsService.ComputeRenderScale(1, false, 1080f, 1f));
            Assert.AreEqual(0.85f, SettingsService.ComputeRenderScale(2, false, 1080f, 1f));
            Assert.AreEqual(1.0f, SettingsService.ComputeRenderScale(3, false, 1080f, 1f));

            // Mobile caps the render height: 1080p screen, quality 1 -> 640/1080.
            Assert.AreEqual(640f / 1080f, SettingsService.ComputeRenderScale(1, true, 1080f, 1f), 1e-5f);
            // Adaptive factor multiplies after the height cap: (720/1080) * 0.75 = 0.5.
            Assert.AreEqual(0.5f, SettingsService.ComputeRenderScale(2, true, 1080f, 0.75f), 1e-5f);
            // 900p at maximum quality fits under the height cap: scale 1.
            Assert.AreEqual(1f, SettingsService.ComputeRenderScale(3, true, 900f, 1f), 1e-5f);
            // Maximum quality has no mobile height cap: native 100% even on 1080p and taller screens.
            Assert.AreEqual(1f, SettingsService.ComputeRenderScale(3, true, 1080f, 1f), 1e-5f, "1080p phone maximum = 100%");
            Assert.AreEqual(1f, SettingsService.ComputeRenderScale(3, true, 2400f, 1f), 1e-5f, "tall phone maximum = 100%");
            Assert.AreEqual(0.8f, SettingsService.ComputeRenderScale(3, true, 1080f, 0.8f), 1e-5f, "adaptive factor still applies at maximum");
            // Never below 0.25.
            Assert.AreEqual(0.25f, SettingsService.ComputeRenderScale(0, true, 4000f, 0.75f), 1e-5f);
        }

        [Test]
        public void RenderSize_RoundsToPixels()
        {
            Assert.AreEqual(new Vector2Int(960, 540), SettingsService.ComputeRenderSize(1920, 1080, 0.5f));
            Assert.AreEqual(new Vector2Int(1, 1), SettingsService.ComputeRenderSize(1, 1, 0.25f));
        }

        [Test]
        public void QualityDetection_MatchesGodotRules()
        {
            Assert.AreEqual(0, SettingsService.DetectRecommendedQuality(new DeviceProfile("llvmpipe (LLVM 15)", 8, 16000, false, GpuClass.Software)));
            Assert.AreEqual(0, SettingsService.DetectRecommendedQuality(new DeviceProfile("SwiftShader Device", 4, 8000, false, GpuClass.Software)));
            Assert.AreEqual(1, SettingsService.DetectRecommendedQuality(new DeviceProfile("Mali-G52 MC2", 8, 6000, true, GpuClass.Unknown)));
            Assert.AreEqual(0, SettingsService.DetectRecommendedQuality(new DeviceProfile("Mali-G31 MP2", 4, 2000, true, GpuClass.Unknown)));
            Assert.AreEqual(1, SettingsService.DetectRecommendedQuality(new DeviceProfile("Mali-G57", 8, 8000, true, GpuClass.Unknown)));
            Assert.AreEqual(0, SettingsService.DetectRecommendedQuality(new DeviceProfile("Adreno 610", 8, 3000, true, GpuClass.Unknown)));
            Assert.AreEqual(2, SettingsService.DetectRecommendedQuality(new DeviceProfile("Adreno 730", 8, 8192, true, GpuClass.Unknown)));
            Assert.AreEqual(1, SettingsService.DetectRecommendedQuality(new DeviceProfile("Adreno 730", 8, 6144, true, GpuClass.Unknown)));
            Assert.AreEqual(1, SettingsService.DetectRecommendedQuality(new DeviceProfile("Adreno 642L", 6, 6144, true, GpuClass.Unknown)));
            Assert.AreEqual(3, SettingsService.DetectRecommendedQuality(new DeviceProfile("NVIDIA GeForce RTX 4060", 12, 32000, false, GpuClass.Discrete)));
            Assert.AreEqual(2, SettingsService.DetectRecommendedQuality(new DeviceProfile("NVIDIA GeForce GTX 1050", 4, 16000, false, GpuClass.Discrete)));
            Assert.AreEqual(2, SettingsService.DetectRecommendedQuality(new DeviceProfile("Intel Iris Xe", 8, 16000, false, GpuClass.Integrated)));
            Assert.AreEqual(1, SettingsService.DetectRecommendedQuality(new DeviceProfile("Intel UHD Graphics 620", 4, 8000, false, GpuClass.Integrated)));
            Assert.AreEqual(1, SettingsService.DetectRecommendedQuality(new DeviceProfile("Some Unknown GPU", 8, 16000, false, GpuClass.Unknown)));
        }

        [Test]
        public void AdapterClassification_UsesNameHeuristics()
        {
            Assert.AreEqual(GpuClass.Software, SettingsService.ClassifyAdapter("Microsoft Basic Render Driver"));
            Assert.AreEqual(GpuClass.Discrete, SettingsService.ClassifyAdapter("NVIDIA GeForce RTX 4060"));
            Assert.AreEqual(GpuClass.Discrete, SettingsService.ClassifyAdapter("AMD Radeon RX 6700 XT"));
            Assert.AreEqual(GpuClass.Discrete, SettingsService.ClassifyAdapter("Intel(R) Arc(TM) A750 Graphics"));
            Assert.AreEqual(GpuClass.Integrated, SettingsService.ClassifyAdapter("Intel(R) UHD Graphics 630"));
            Assert.AreEqual(GpuClass.Integrated, SettingsService.ClassifyAdapter("AMD Radeon(TM) Graphics"));
            Assert.AreEqual(GpuClass.Unknown, SettingsService.ClassifyAdapter(""));
        }

        [Test]
        public void ShadowAndMsaaMappings_MatchGodot()
        {
            Assert.AreEqual(30f, GraphicsSettingsApplier.ShadowDistanceFor(1));
            Assert.AreEqual(60f, GraphicsSettingsApplier.ShadowDistanceFor(2));
            Assert.AreEqual(120f, GraphicsSettingsApplier.ShadowDistanceFor(3));
            Assert.AreEqual(2, GraphicsSettingsApplier.ShadowCascadesFor(1));
            Assert.AreEqual(2, GraphicsSettingsApplier.ShadowCascadesFor(2));
            Assert.AreEqual(4, GraphicsSettingsApplier.ShadowCascadesFor(3));
            Assert.AreEqual(1024, GraphicsSettingsApplier.ShadowAtlasFor(1, true));
            Assert.AreEqual(2048, GraphicsSettingsApplier.ShadowAtlasFor(2, true));
            Assert.AreEqual(4096, GraphicsSettingsApplier.ShadowAtlasFor(2, false));
            Assert.AreEqual(0, GraphicsSettingsApplier.ShadowAtlasFor(0, false));
            Assert.AreEqual(1, GraphicsSettingsApplier.MsaaSampleCountFor(0));
            Assert.AreEqual(1, GraphicsSettingsApplier.MsaaSampleCountFor(1));
            Assert.AreEqual(2, GraphicsSettingsApplier.MsaaSampleCountFor(2));
            Assert.AreEqual(4, GraphicsSettingsApplier.MsaaSampleCountFor(3));
        }

        [Test]
        public void QualityNames_MatchOriginal()
        {
            SettingsService s = NewService(mobile: false);
            CollectionAssert.AreEqual(new[] { "Низкое", "Среднее", "Высокое", "Максимальное" }, SettingsService.QualityNames);
            s.SetGraphicsQuality(3);
            Assert.AreEqual("Максимальное", s.GetQualityName());
            Assert.AreEqual("Низкое", s.GetQualityName(0));
        }
    }
}
