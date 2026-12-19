using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Core;
using QBLASTER.EditorTools;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SettingsService = QBLASTER.Settings.SettingsService;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode checks for Module 8: menu theme/backdrop/benchmark math, MainMenuHud prefab
    /// (main menu, four-tab settings, developer panel, layout editor, colour picker, friends,
    /// benchmark overlays, fonts/symbols, wiring) and the MainMenu scene (arena background without
    /// pickups, platform/hero/menu camera/lights, EventSystem, single active listener).
    /// </summary>
    public sealed class Module8Tests
    {
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/MainMenuHud.prefab";
        private const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";

        private static void AssertColor(Color expected, Color actual, float tolerance = 1e-4f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "b");
            Assert.AreEqual(expected.a, actual.a, tolerance, "a");
        }

        private static T Find<T>(Transform root, string name) where T : Component
        {
            Transform t = MenuUiRuntime.FindDeep(root, name);
            Assert.IsNotNull(t, "Missing child " + name);
            T component = t.GetComponent<T>();
            Assert.IsNotNull(component, name + " needs " + typeof(T).Name);
            return component;
        }

        // ------------------------------------------------------------ constants / math

        [Test]
        public void MenuTheme_Backdrop_AndBenchmarkMath_MatchGodot()
        {
            AssertColor(new Color(0.28f, 0.88f, 1f, 1f), MenuTheme.Cyan);
            AssertColor(new Color(0.90f, 0.97f, 1f, 1f), MenuTheme.Text);
            AssertColor(new Color(0.48f, 0.65f, 0.74f, 1f), MenuTheme.Muted);
            AssertColor(new Color(1f, 0.34f, 0.27f, 1f), MenuTheme.Danger);
            AssertColor(new Color(1f, 0.67f, 0.08f, 1f), MenuTheme.Gold);
            AssertColor(new Color(1f, 0.91f, 0.64f, 1f), MenuTheme.PaleGold);
            AssertColor(new Color(0.018f, 0.055f, 0.105f, 1f), MenuTheme.Navy);
            AssertColor(new Color(0.96f, 0.43f, 0.055f, 1f), MenuTheme.PlayNormal);
            AssertColor(new Color(1f, 0.55f, 0.09f, 1f), MenuTheme.PlayHover);
            AssertColor(new Color(0.82f, 0.31f, 0.035f, 0.98f), MenuTheme.PlayPressed);

            CollectionAssert.AreEqual(new[] { 0f, 0.32f, 0.64f, 1f }, MenuBackdropGraphic.StopOffsets);
            Assert.AreEqual(4, MenuBackdropGraphic.StopColors.Length);
            AssertColor(new Color(0.008f, 0.022f, 0.045f, 0.68f), MenuBackdropGraphic.StopColors[0]);
            AssertColor(new Color(0.008f, 0.022f, 0.045f, 0.34f), MenuBackdropGraphic.StopColors[1]);
            AssertColor(new Color(0.008f, 0.022f, 0.045f, 0.06f), MenuBackdropGraphic.StopColors[2]);
            AssertColor(new Color(0.008f, 0.022f, 0.045f, 0f), MenuBackdropGraphic.StopColors[3]);

            Assert.AreEqual("Список друзей появится в следующем обновлении.", MainMenuView.FriendsMessage);
            Assert.AreEqual("ВЫБЕРИ КОМАНДУ", TeamSelectView.TitleTextValue);
            CollectionAssert.AreEqual(new[] { "ЗВУК", "ИГРА", "ГРАФИКА", "СЕТЕВОЙ РЕЖИМ" }, SettingsPanelView.TabNames);
            CollectionAssert.AreEqual(new[] { 0, 30, 60, 90 }, SettingsService.FpsLimits);
            CollectionAssert.AreEqual(new[] { 30, 60, 90, 0 }, SettingsPanelView.FpsLimitValues);
            CollectionAssert.AreEqual(new[] { "ВЫКЛ", "НИЗКИЕ", "СРЕДНИЕ", "МАКС" }, SettingsPanelView.ShadowNames);
            CollectionAssert.AreEqual(new[] { "ВЫКЛ", "FXAA", "MSAA 2x", "MSAA 4x" }, SettingsPanelView.AntialiasingNames);
            CollectionAssert.AreEqual(new[] { "МИН", "СРЕДНИЕ", "МАКС" }, SettingsPanelView.PresetNames);

            // Benchmark constants + orbit.
            Assert.AreEqual(2f, BenchmarkRunner.WarmupSecondsDefault);
            Assert.AreEqual(12f, BenchmarkRunner.DurationSecondsDefault);
            Assert.AreEqual(12, BenchmarkRunner.ExtraMannequins);
            Assert.AreEqual(78f, BenchmarkRunner.CameraFov);
            Vector3 atZero = BenchmarkRunner.OrbitPosition(0f);
            Assert.AreEqual(9f, atZero.x, 1e-4f);
            Assert.AreEqual(3.6f, atZero.y, 1e-4f);
            Assert.AreEqual(0f, atZero.z, 1e-4f);
            Vector3 atQuarter = BenchmarkRunner.OrbitPosition((Mathf.PI * 0.5f) / BenchmarkRunner.OrbitSpeed);
            Assert.AreEqual(0f, atQuarter.x, 1e-3f);
            Assert.AreEqual(3.6f, atQuarter.y, 1e-4f);
            Assert.AreEqual(-9f, atQuarter.z, 1e-3f);

            // Statistics: max/min/avg and 0.1% low (low_count = max(1, ceil(n * 0.001))).
            var samples = new List<float>();
            for (int i = 1; i <= 2000; i++)
            {
                samples.Add(i);
            }

            samples.Reverse();
            BenchmarkStats stats = BenchmarkMath.Calculate(samples, 12);
            Assert.AreEqual(2000f, stats.FpsMax, 1e-4f);
            Assert.AreEqual(1f, stats.FpsMin, 1e-4f);
            Assert.AreEqual(1000.5f, stats.FpsAvg, 1e-4f);
            Assert.AreEqual(1.5f, stats.FpsLow, 1e-4f, "0.1% low averages the lowest two of 2000 samples");
            Assert.AreEqual(2000, stats.Frames);
            Assert.AreEqual(12, stats.Seconds);
            Assert.IsTrue(stats.HasResult);

            var four = new List<float> { 10f, 30f, 20f, 40f };
            BenchmarkStats small = BenchmarkMath.Calculate(four, 12);
            Assert.AreEqual(10f, small.FpsLow, 1e-4f, "ceil(4 * 0.001) still clamps to one sample");
            Assert.AreEqual(25f, small.FpsAvg, 1e-4f);
            BenchmarkStats empty = BenchmarkMath.Calculate(new List<float>(), 12);
            Assert.IsFalse(empty.HasResult);
            Assert.AreEqual(0, empty.Frames);
            Assert.AreEqual(12, empty.Seconds);
        }

        // ------------------------------------------------------------ prefab

        [Test]
        public void MainMenuHudPrefab_HasCanvasMainMenuAndAllButtons()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            Assert.IsNotNull(prefab, "MainMenuHud.prefab missing");

            Canvas canvas = prefab.GetComponentInChildren<Canvas>(true);
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.AreEqual(10, canvas.sortingOrder);
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(new Vector2(1280f, 720f), scaler.referenceResolution);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, scaler.screenMatchMode);
            Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 1e-5f);
            Assert.IsNotNull(canvas.GetComponent<GraphicRaycaster>());

            MainMenuView view = prefab.GetComponent<MainMenuView>();
            Assert.IsNotNull(view);
            Assert.IsNotNull(view.PlayButton);
            Assert.IsNotNull(view.ArsenalButton);
            Assert.IsNotNull(view.SettingsButton);
            Assert.IsNotNull(view.FriendsButton);
            Assert.IsNotNull(view.QuitButton);
            Assert.IsNotNull(view.FriendsBackButton);
            Assert.IsNotNull(view.ResultsCloseButton);
            Assert.IsNotNull(view.MapSelectDialog);
            Assert.IsNotNull(view.MapSmallButton);
            Assert.IsNotNull(view.MapMediumButton);
            Assert.IsNotNull(view.MapBigButton);
            Assert.IsNotNull(view.MapSelectBackButton);
            Assert.IsNotNull(view.Settings);
            Assert.IsNotNull(view.FriendsDialog);
            Assert.IsNotNull(view.BenchmarkOverlay);
            Assert.IsNotNull(view.BenchmarkResults);
            Assert.IsNotNull(view.BenchmarkMannequinPrefab);
            Assert.AreEqual("Mannequin_Neutral", view.BenchmarkMannequinPrefab.name);
            Assert.IsNotNull(view.MainUI);
            Assert.IsNotNull(view.BenchmarkStatusLabel);
            Assert.IsNotNull(view.BenchmarkFramesLabel);
            Assert.IsNotNull(view.StatMaxValueLabel);
            Assert.IsNotNull(view.StatMinValueLabel);
            Assert.IsNotNull(view.StatAvgValueLabel);
            Assert.IsNotNull(view.StatLowValueLabel);
            Assert.IsNull(view.Hero, "hero is wired per scene");
            Assert.IsNull(view.MenuCamera, "menu camera is wired per scene");

            // Main menu texts and available glyphs (▶ ⚙ ← → • ∞ are in fallback fonts).
            Assert.AreEqual("ARENA COMBAT PROTOCOL", Find<TMP_Text>(prefab.transform, "Eyebrow").text);
            Assert.AreEqual("QBLASTER", Find<TMP_Text>(prefab.transform, "Logo").text);
            Assert.AreEqual("▶  АРСЕНАЛ", MenuUiRuntime.LabelOf(view.ArsenalButton).text);
            Assert.AreEqual("⚙  НАСТРОЙКИ", MenuUiRuntime.LabelOf(view.SettingsButton).text);
            Assert.AreEqual("••  ДРУЗЬЯ", MenuUiRuntime.LabelOf(view.FriendsButton).text);
            Assert.AreEqual("←", MenuUiRuntime.LabelOf(view.QuitButton).text);
            Assert.AreEqual("▶", Find<TMP_Text>(prefab.transform, "Triangle").text);
            Assert.AreEqual("ИГРАТЬ", view.PlayButton.transform.Find("Content/Labels/Title").GetComponent<TMP_Text>().text);
            Assert.AreEqual("ВЫБОР КАРТЫ  →", Find<TMP_Text>(prefab.transform, "Mode").text);
            Assert.AreEqual("VERSION 2.0  //  READY TO BATTLE", Find<TMP_Text>(prefab.transform, "Footer").text);
            Assert.AreEqual("[LV. 08] BLUE UNIT", Find<TMP_Text>(prefab.transform, "UnitLabel").text);
            Assert.AreEqual("⚙  0", Find<TMP_Text>(prefab.transform, "CoinsLabel").text);
            Assert.AreEqual("∞  0", Find<TMP_Text>(prefab.transform, "EnergyLabel").text);
            Assert.AreEqual("⚙", Find<TMP_Text>(prefab.transform, "Emblem").text);
            Assert.AreEqual(MainMenuView.FriendsMessage, Find<TMP_Text>(prefab.transform, "Message").text);
            TMP_Text logo = Find<TMP_Text>(prefab.transform, "Logo");
            Assert.AreEqual("LilitaOne SDF", logo.font.name);
            Assert.AreEqual("RussoOne SDF", Find<TMP_Text>(prefab.transform, "Eyebrow").font.name);
            AssertColor(MenuTheme.Navy, logo.outlineColor, 0.01f);
            Assert.IsNotNull(logo.fontSharedMaterial);
            Assert.IsTrue(logo.fontSharedMaterial.HasProperty("_OutlineWidth"));
            Assert.Greater(logo.fontSharedMaterial.GetFloat("_OutlineWidth"), 0.05f);
            Assert.Greater(logo.fontSize, 80f);
            Assert.IsNotNull(logo.GetComponent<UnityEngine.UI.Shadow>());
            Assert.IsNotNull(MenuUiRuntime.FindDeep<MenuBackdropGraphic>(prefab.transform, "Gradient"));

            // Every visible label must be renderable with its font fallback chain (no tofu squares).
            foreach (TMP_Text label in prefab.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.font == null || string.IsNullOrEmpty(label.text))
                {
                    continue;
                }

                foreach (char c in label.text)
                {
                    if (char.IsWhiteSpace(c))
                    {
                        continue;
                    }

                    Assert.IsTrue(label.font.HasCharacter(c, true, false), $"{label.name} cannot render '{c}' (font {label.font.name})");
                }
            }

            // Top bar panel + XP bar.
            GameObject topBar = MenuUiRuntime.FindDeep(prefab.transform, "TopBar").gameObject;
            Assert.IsNotNull(topBar.GetComponent<UiRectGraphic>());
            Assert.IsNotNull(MenuUiRuntime.FindDeep<UiRectGraphic>(prefab.transform, "XpTrack"));
            Transform xpFillTransform = MenuUiRuntime.FindDeep(prefab.transform, "XpFill");
            Assert.IsNotNull(xpFillTransform);
            Image xpFillImage = xpFillTransform.GetComponent<Image>();
            Assert.IsNotNull(xpFillImage);
            AssertColor(MenuTheme.Cyan, xpFillImage.color);
            Assert.Less(xpFillTransform.GetComponent<RectTransform>().anchorMax.x, 0.8f, "XP bar at 72%");

            // Dialogs/overlays start hidden.
            Assert.IsFalse(view.MapSelectDialog.activeSelf);
            Assert.IsFalse(view.FriendsDialog.activeSelf);
            Assert.IsFalse(view.BenchmarkOverlay.activeSelf);
            Assert.IsFalse(view.BenchmarkResults.activeSelf);
            Assert.AreEqual(MainMenuView.MapSelectTitle, Find<TMP_Text>(view.MapSelectDialog.transform, "Title").text);
            Assert.AreEqual(MapCatalog.Small.MenuLabel, MenuUiRuntime.LabelOf(view.MapSmallButton).text);
            Assert.AreEqual(MapCatalog.Medium.MenuLabel, MenuUiRuntime.LabelOf(view.MapMediumButton).text);
            Assert.AreEqual(MapCatalog.Big.MenuLabel, MenuUiRuntime.LabelOf(view.MapBigButton).text);
            Assert.AreEqual("НАЗАД", MenuUiRuntime.LabelOf(view.MapSelectBackButton).text);
            Assert.AreEqual("НАЗАД", MenuUiRuntime.LabelOf(view.FriendsBackButton).text);
            Assert.AreEqual("Список друзей появится в следующем обновлении.", Find<TMP_Text>(view.FriendsDialog.transform, "Message").text);
            Assert.AreEqual("БЕНЧМАРК", Find<TMP_Text>(view.BenchmarkOverlay.transform, "Title").text);
            Assert.AreEqual("ПРОГРЕВ СЦЕНЫ...", view.BenchmarkStatusLabel.text);
            Assert.AreEqual("РЕЗУЛЬТАТЫ БЕНЧМАРКА", Find<TMP_Text>(view.BenchmarkResults.transform, "Title").text);
            Assert.AreEqual("--", view.StatMaxValueLabel.text);
            Assert.AreEqual("--", view.StatMinValueLabel.text);
            Assert.AreEqual("--", view.StatAvgValueLabel.text);
            Assert.AreEqual("--", view.StatLowValueLabel.text);
            Assert.AreEqual(string.Empty, view.BenchmarkFramesLabel.text);
            Assert.IsFalse(Find<TMP_Text>(view.BenchmarkResults.transform, "BenchmarkFailedLabel").gameObject.activeSelf);

            // Buttons are raycast targets; labels/borders are not.
            foreach (Button button in prefab.GetComponentsInChildren<Button>(true))
            {
                Assert.IsTrue(button.targetGraphic != null, button.name + " targetGraphic");
                Assert.IsTrue(button.targetGraphic.raycastTarget, button.name + " background raycastTarget");
                TMP_Text label = MenuUiRuntime.LabelOf(button);
                if (label != null)
                {
                    Assert.IsFalse(label.raycastTarget, button.name + " label must not block clicks");
                }
                UiRectGraphic border = MenuUiRuntime.BorderOf(button);
                if (border != null)
                {
                    Assert.IsFalse(border.raycastTarget);
                }
            }

            // No zero scales except Canvas roots (driven by CanvasScaler at runtime).
            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                Assert.IsNotNull(t.localScale, t.name + " localScale");
                if (t.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                Assert.Greater(t.localScale.x, 0f, t.name + " scale.x");
                Assert.Greater(t.localScale.y, 0f, t.name + " scale.y");
                Assert.Greater(t.localScale.z, 0f, t.name + " scale.z");
            }

            // 49 buttons built for the whole HUD (main menu + map picker + settings + subpanels).
            Assert.AreEqual(49, prefab.GetComponentsInChildren<Button>(true).Length);
        }

        [Test]
        public void MainMenuHudPrefab_SettingsTabsPagesAndControls()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            MainMenuView view = prefab.GetComponent<MainMenuView>();
            SettingsPanelView settings = view.Settings;
            Assert.IsNotNull(settings);
            Assert.IsFalse(settings.gameObject.activeSelf, "settings dialog starts hidden");

            Assert.AreEqual(4, settings.TabButtons.Length);
            Assert.AreEqual(4, settings.Pages.Length);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(SettingsPanelView.TabNames[i], MenuUiRuntime.LabelOf(settings.TabButtons[i]).text);
                Assert.IsNotNull(settings.Pages[i]);
            }

            CollectionAssert.AreEqual(
                new[] { "PageSound", "PageGame", "PageGraphics", "PageNetwork" },
                settings.Pages.Select(p => p.name).ToArray());
            Assert.IsTrue(settings.Pages[0].activeSelf);
            Assert.IsFalse(settings.Pages[1].activeSelf);
            Assert.IsFalse(settings.Pages[2].activeSelf);
            Assert.IsFalse(settings.Pages[3].activeSelf);
            Assert.AreEqual(0, settings.Pages[3].GetComponentsInChildren<Button>(true).Length, "network tab is empty");
            Assert.AreEqual(0, settings.Pages[3].GetComponentsInChildren<Slider>(true).Length, "network tab is empty");

            // Sliders: ranges, whole-number flags and initial labels.
            Assert.AreEqual(0f, settings.MasterVolumeSlider.minValue);
            Assert.AreEqual(1f, settings.MasterVolumeSlider.maxValue);
            Assert.IsFalse(settings.MasterVolumeSlider.wholeNumbers);
            Assert.AreEqual(1f, settings.MasterVolumeSlider.value, 1e-4f);
            Assert.AreEqual("100%", settings.MasterVolumeValueLabel.text);

            Assert.AreEqual(0.25f, settings.SensitivitySlider.minValue, 1e-4f);
            Assert.AreEqual(2.5f, settings.SensitivitySlider.maxValue, 1e-4f);
            Assert.AreEqual(1f, settings.SensitivitySlider.value, 1e-4f);
            Assert.AreEqual("100%", settings.SensitivityValueLabel.text);

            Assert.AreEqual(3f, settings.LengthSlider.minValue, 1e-4f);
            Assert.AreEqual(24f, settings.LengthSlider.maxValue, 1e-4f);
            Assert.AreEqual(7f, settings.LengthSlider.value, 1e-4f);
            Assert.IsTrue(settings.LengthSlider.wholeNumbers);
            Assert.AreEqual("7 px", settings.LengthValueLabel.text);

            Assert.AreEqual(1f, settings.ThicknessSlider.minValue, 1e-4f);
            Assert.AreEqual(8f, settings.ThicknessSlider.maxValue, 1e-4f);
            Assert.AreEqual(2f, settings.ThicknessSlider.value, 1e-4f);
            Assert.IsFalse(settings.ThicknessSlider.wholeNumbers);
            Assert.AreEqual("2.0 px", settings.ThicknessValueLabel.text);

            Assert.AreEqual(0f, settings.GapSlider.minValue, 1e-4f);
            Assert.AreEqual(24f, settings.GapSlider.maxValue, 1e-4f);
            Assert.AreEqual(7f, settings.GapSlider.value, 1e-4f);
            Assert.IsTrue(settings.GapSlider.wholeNumbers);
            Assert.AreEqual("7 px", settings.GapValueLabel.text);
            Assert.AreEqual("60 FPS", settings.FpsValueLabel.text);

            Assert.IsNotNull(settings.CrosshairPreview);
            Assert.AreEqual(7f, settings.CrosshairPreview.Gap, 1e-4f);
            Assert.AreEqual(7f, settings.CrosshairPreview.Length, 1e-4f);
            Assert.AreEqual(2f, settings.CrosshairPreview.Thickness, 1e-4f);
            Assert.IsNotNull(settings.ColorSwatch);
            AssertColor(new Color(0.85f, 0.98f, 1f, 1f), settings.ColorSwatch.FillColor);
            Assert.AreEqual("ИЗМЕНИТЬ", MenuUiRuntime.LabelOf(settings.CrosshairColorButton).text);
            Assert.AreEqual("РЕЖИМ РАЗРАБОТЧИКА", MenuUiRuntime.LabelOf(settings.DeveloperButton).text);
            Assert.AreEqual("ПЕРЕМЕСТИТЬ КНОПКИ УПРАВЛЕНИЯ", MenuUiRuntime.LabelOf(settings.LayoutButton).text);
            Assert.AreEqual("ВЫКЛ", MenuUiRuntime.LabelOf(settings.FpsToggle).text);
            Assert.AreEqual("ЗАКРЫТЬ", MenuUiRuntime.LabelOf(settings.CloseButton).text);
            Assert.AreEqual("Header", settings.CloseButton.transform.parent.name);

            // FPS limit / shadow / AA / preset / quality rows.
            CollectionAssert.AreEqual(new[] { 30, 60, 90, 0 }, SettingsPanelView.FpsLimitValues);
            Assert.AreEqual(4, settings.FpsLimitButtons.Length);
            CollectionAssert.AreEqual(new[] { "30 FPS", "60 FPS", "90 FPS", "БЕЗ ОГРАНИЧЕНИЙ" }, settings.FpsLimitButtons.Select(b => MenuUiRuntime.LabelOf(b).text).ToArray());
            Assert.AreEqual(4, settings.ShadowButtons.Length);
            Assert.AreEqual(4, settings.AntialiasingButtons.Length);
            Assert.AreEqual(3, settings.PresetButtons.Length);
            Assert.AreEqual(4, settings.QualityButtons.Length);
            CollectionAssert.AreEqual(SettingsService.QualityNames, settings.QualityButtons.Select(b => MenuUiRuntime.LabelOf(b).text).ToArray());
            AssertStringEscaped(settings.QualityScaleLabel.text, "Масштаб рендера:");
            Assert.IsTrue(settings.DeviceLabel.text.StartsWith("Устройство: "));
            Assert.IsTrue(settings.RecommendedLabel.text.StartsWith("Автовыбор для этого устройства: "));
            Assert.IsNotNull(settings.AutoQualityButton);

            // Initial choice highlight: fps limit 0, shadows 2 (desktop default), AA 1 (FXAA), quality 2.
            AssertColor(MenuTheme.SelectedBackground(MenuTheme.Cyan), settings.FpsLimitButtons[3].colors.normalColor);
            AssertColor(MenuTheme.ButtonBackground, settings.FpsLimitButtons[0].colors.normalColor);
            AssertColor(MenuTheme.SelectedBackground(MenuTheme.Cyan), settings.ShadowButtons[2].colors.normalColor);
            AssertColor(MenuTheme.SelectedBackground(MenuTheme.Cyan), settings.AntialiasingButtons[1].colors.normalColor);
            AssertColor(MenuTheme.SelectedBackground(MenuTheme.Cyan), settings.QualityButtons[2].colors.normalColor);
            Assert.AreEqual(0, settings.Pages[2].GetComponentsInChildren<Slider>(true).Length, "graphics tab uses choice buttons, not sliders");
        }

        private static void AssertStringEscaped(string text, string expectedPrefix)
        {
            StringAssert.StartsWith(expectedPrefix, text);
            StringAssert.Contains("3D:", text);
        }

        [Test]
        public void MainMenuHudPrefab_DeveloperPanelLayoutEditorAndColorPicker()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/MainMenuHud.prefab");
            SettingsPanelView settings = prefab.GetComponent<MainMenuView>().Settings;

            DeveloperPanelView dev = settings.DeveloperPanel;
            Assert.IsNotNull(dev);
            Assert.IsFalse(dev.gameObject.activeSelf);
            Assert.IsNotNull(dev.PolygonsToggle);
            Assert.IsNotNull(dev.ObjectsToggle);
            Assert.IsNotNull(dev.BenchmarkButton);
            Assert.IsNotNull(dev.CloseButton);
            Assert.AreEqual("ВЫКЛ", MenuUiRuntime.LabelOf(dev.PolygonsToggle).text);
            Assert.AreEqual("ВЫКЛ", MenuUiRuntime.LabelOf(dev.ObjectsToggle).text);
            Assert.AreEqual(DeveloperPanelView.BenchmarkButtonText, MenuUiRuntime.LabelOf(dev.BenchmarkButton).text);
            Assert.AreEqual("▶  ЗАПУСТИТЬ БЕНЧМАРК", MenuUiRuntime.LabelOf(dev.BenchmarkButton).text);
            Assert.AreEqual("ЗАКРЫТЬ", MenuUiRuntime.LabelOf(dev.CloseButton).text);
            var devPanelRect = (RectTransform)MenuUiRuntime.FindDeep(dev.transform, "Panel");
            Assert.AreEqual(new Vector2(600f, 470f), panelSize(devPanelRect));

            ControlLayoutEditorView layout = settings.LayoutEditor;
            Assert.IsNotNull(layout);
            Assert.IsFalse(layout.gameObject.activeSelf);
            Assert.IsNotNull(layout.Preview);
            Assert.IsFalse(layout.Preview.raycastTarget);
            var previewSerialized = new SerializedObject(layout.Preview);
            Assert.IsFalse(previewSerialized.FindProperty("inputEnabled").boolValue, "layout preview must not accept gameplay input");
            Assert.AreEqual(0, previewSerialized.FindProperty("uiBlockers").arraySize);
            Assert.IsNotNull(layout.CancelButton);
            Assert.IsNotNull(layout.ResetButton);
            Assert.IsNotNull(layout.SaveButton);
            Assert.AreEqual("ОТМЕНА", MenuUiRuntime.LabelOf(layout.CancelButton).text);
            Assert.AreEqual("СБРОСИТЬ", MenuUiRuntime.LabelOf(layout.ResetButton).text);
            Assert.AreEqual("СОХРАНИТЬ", MenuUiRuntime.LabelOf(layout.SaveButton).text);
            Assert.AreEqual("РАСПОЛОЖЕНИЕ КНОПОК", Find<TMP_Text>(layout.transform, "Title").text);
            Assert.AreEqual("Перетаскивай джойстик, JUMP и FIRE в удобное место", Find<TMP_Text>(layout.transform, "Hint").text);

            ColorPickerView picker = settings.ColorPicker;
            Assert.IsNotNull(picker);
            Assert.IsFalse(picker.gameObject.activeSelf);
            Assert.IsNotNull(picker.RedSlider);
            Assert.IsNotNull(picker.GreenSlider);
            Assert.IsNotNull(picker.BlueSlider);
            Assert.AreEqual(255f, picker.RedSlider.maxValue, 1f);
            Assert.IsTrue(picker.RedSlider.wholeNumbers);
            Assert.AreEqual(217f, picker.RedSlider.value, 1.5f);
            Assert.AreEqual(250f, picker.GreenSlider.value, 1.5f);
            Assert.AreEqual(255f, picker.BlueSlider.value, 1.5f);
            Assert.AreEqual("217", picker.RedValueLabel.text);
            Assert.AreEqual("250", picker.GreenValueLabel.text);
            Assert.AreEqual("255", picker.BlueValueLabel.text);
            Assert.IsNotNull(picker.PreviewSwatch);
            Assert.AreEqual("ОТМЕНА", MenuUiRuntime.LabelOf(picker.CancelButton).text);
            Assert.AreEqual("ГОТОВО", MenuUiRuntime.LabelOf(picker.ApplyButton).text);
            Assert.AreEqual("ЦВЕТ ПРИЦЕЛА", Find<TMP_Text>(picker.transform, "Title").text);
        }

        private static Vector2 panelSize(RectTransform rect)
        {
            return rect.sizeDelta;
        }

        // ------------------------------------------------------------ scene

        [Test]
        public void MainMenuScene_HasSkyboxFloorHeroPlatformCameraAndEventSystem()
        {
            Assert.IsTrue(System.IO.File.Exists(MenuScenePath));
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.path == MenuScenePath && s.enabled), "MainMenu must be in the final build scene list");

            bool openedHere = false;
            Scene scene = SceneManager.GetSceneByPath(MenuScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Transform root = roots.Select(r => r.transform).FirstOrDefault(t => t.name == "MainMenu");
                Assert.IsNotNull(root, "MainMenu root missing");
                GameObject FindGo(string name)
                {
                    Transform t = MenuUiRuntime.FindDeep(root, name);
                    Assert.IsNotNull(t, "Missing MainMenu child " + name);
                    return t.gameObject;
                }

                // Old arena diorama and roof are gone; the menu stands on the ProBuilder floor under the day skybox.
                Assert.IsNull(root.Find("Arena"), "old arena background must not be used in the main menu");
                Assert.IsNull(MenuUiRuntime.FindDeep(root, "MenuCeiling"), "menu roof must be removed");
                Transform menuFloor = root.Find("MenuFloor");
                Assert.IsNotNull(menuFloor);
                Assert.IsNull(menuFloor.GetComponent<Collider>());
                Assert.AreEqual("ProBuilderDefault", menuFloor.GetComponent<MeshRenderer>().sharedMaterial.name);
                string sceneYaml = System.IO.File.ReadAllText(MenuScenePath);
                System.Text.RegularExpressions.Match menuSkybox = System.Text.RegularExpressions.Regex.Match(sceneYaml, @"m_SkyboxMaterial: \{fileID: 2100000, guid: ([0-9a-f]+)");
                Assert.IsTrue(menuSkybox.Success, "MainMenu needs a serialized daytime skybox");
                StringAssert.StartsWith("Assets/Fantasy Skybox FREE/Cubemaps/Classic/FS000_Day_", AssetDatabase.GUIDToAssetPath(menuSkybox.Groups[1].Value));
                Camera sceneMenuCamera = root.GetComponentInChildren<Camera>(true);
                Assert.IsNotNull(sceneMenuCamera);
                Assert.AreEqual(CameraClearFlags.Skybox, sceneMenuCamera.clearFlags);

                // Hero platform.
                GameObject platform = FindGo("HeroPlatform");
                Assert.AreEqual(new Vector3(2.8f, 0f, -1.35f), platform.transform.localPosition);
                Assert.IsNotNull(platform.transform.Find("Base"));
                Assert.IsNotNull(platform.transform.Find("Ring"));
                Assert.IsNotNull(platform.transform.Find("Base").GetComponent<MeshRenderer>());
                Assert.IsNotNull(platform.transform.Find("Ring").GetComponent<MeshRenderer>());
                Light platformLight = platform.transform.Find("PlatformLight").GetComponent<Light>();
                Assert.AreEqual(LightType.Point, platformLight.type);
                AssertColor(new Color(0.12f, 0.82f, 1f), platformLight.color);
                Assert.AreEqual(1.8f, platformLight.intensity, 1e-4f);
                Assert.AreEqual(3.2f, platformLight.range, 1e-4f);
                Assert.AreEqual(new Vector3(0f, 0.4f, 0f), platformLight.transform.localPosition);

                // Hero.
                GameObject heroGo = FindGo("Hero");
                Assert.AreEqual(new Vector3(2.8f, 0.16f, -1.35f), heroGo.transform.position);
                Assert.AreEqual(1.08f, heroGo.transform.localScale.x, 1e-4f);
                Assert.Less(Quaternion.Angle(heroGo.transform.rotation, Quaternion.Euler(0f, 180f, 0f)), 1f);
                Assert.AreEqual(0, heroGo.layer);
                PlayerController hero = heroGo.GetComponent<PlayerController>();
                Assert.IsNotNull(hero);
                Assert.IsFalse(hero.LocalController);
                Assert.IsFalse(hero.GameplayActive);
                Assert.AreEqual("blue", hero.GetTeam());
                Assert.IsFalse(hero.CharacterController.enabled, "hero collision removed");
                Assert.IsNotNull(hero.CameraRig);
                Assert.IsFalse(hero.CameraRig.enabled, "hero camera rig disabled");
                Assert.IsFalse(hero.AnimationController.enabled, "hero animation state machine replaced by Idle_A + display pose");
                Assert.IsNotNull(hero.InputSource);
                Assert.IsFalse(hero.InputSource.enabled);
                Assert.IsNotNull(hero.Animator);
                Assert.IsTrue(hero.Animator.enabled);
                Assert.IsNotNull(hero.Weapons);
                Assert.IsNotNull(hero.Inventory);
                Assert.IsTrue(hero.GetComponentsInChildren<Camera>(true).All(c => !c.enabled), "all hero cameras off");
                Assert.IsTrue(hero.GetComponentsInChildren<AudioListener>(true).All(l => !l.enabled), "hero listener off");
                Transform visualRoot = heroGo.transform.Find("VisualRoot");
                Assert.IsNotNull(visualRoot);
                Assert.AreEqual(0f, visualRoot.localPosition.y, 0.025f, "hero feet rest on the platform top with the prefab's -skinWidth VisualRoot");

                // Lights.
                Light key = FindGo("HeroKeyLight").GetComponent<Light>();
                Assert.AreEqual(LightType.Point, key.type);
                Assert.AreEqual(new Vector3(4.2f, 3.1f, -3.5f), key.transform.position);
                AssertColor(new Color(0.72f, 0.9f, 1f), key.color);
                Assert.AreEqual(2.2f, key.intensity, 1e-4f);
                Assert.AreEqual(5.5f, key.range, 1e-4f);
                Assert.AreEqual(LightShadows.Soft, key.shadows);
                Light rim = FindGo("HeroRimLight").GetComponent<Light>();
                Assert.AreEqual(new Vector3(1.2f, 2.2f, 0.4f), rim.transform.position);
                AssertColor(new Color(0.16f, 0.68f, 1f), rim.color);
                Assert.AreEqual(2.6f, rim.intensity, 1e-4f);
                Assert.AreEqual(4.5f, rim.range, 1e-4f);
                Assert.AreEqual(LightShadows.None, rim.shadows);

                // Menu camera.
                GameObject cameraGo = FindGo("MenuCamera");
                Camera menuCamera = cameraGo.GetComponent<Camera>();
                Assert.IsTrue(menuCamera.enabled);
                Assert.AreEqual(46f, menuCamera.fieldOfView, 1e-4f);
                Assert.AreEqual(0.05f, menuCamera.nearClipPlane, 1e-4f);
                Assert.AreEqual(60f, menuCamera.farClipPlane, 1e-4f);
                Assert.AreEqual(CameraClearFlags.Skybox, menuCamera.clearFlags);
                Assert.AreEqual(new Vector3(5.8f, 1.8f, -5.3f), cameraGo.transform.position);
                Vector3 look = (new Vector3(1.85f, 1.15f, -1.35f) - cameraGo.transform.position).normalized;
                Assert.Greater(Vector3.Dot(menuCamera.transform.forward, look), 0.999f);
                Assert.AreEqual("MainCamera", cameraGo.tag);
                Assert.IsTrue(cameraGo.GetComponent<AudioListener>().enabled);
                Assert.IsNotNull(cameraGo.GetComponent<CameraQualityApplier>());

                // Menu layer prefab + wiring.
                GameObject menuLayer = FindGo("MenuLayer");
                MainMenuView view = menuLayer.GetComponentInChildren<MainMenuView>(true);
                Assert.IsNotNull(view);
                Assert.AreSame(hero, view.Hero);
                Assert.AreSame(menuCamera, view.MenuCamera);
                Assert.AreSame(cameraGo.GetComponent<AudioListener>(), view.MenuListener);
                Assert.IsNotNull(view.BenchmarkMannequinPrefab);
                Assert.IsNotNull(view.Settings);
                Assert.IsNotNull(view.Settings.DeveloperPanel);
                Assert.IsNotNull(view.Settings.LayoutEditor);
                Assert.IsNotNull(view.Settings.ColorPicker);
                Assert.IsNotNull(view.MapSelectDialog);
                Assert.IsNotNull(view.MapSmallButton);
                Assert.IsNotNull(view.MapMediumButton);
                Assert.IsNotNull(view.MapBigButton);

                // Exactly one EventSystem (uGUI buttons need it) and one active AudioListener.
                EventSystem[] systems = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).ToArray();
                Assert.AreEqual(1, systems.Length);
                Assert.IsNotNull(systems[0].GetComponent<InputSystemUIInputModule>());
                Assert.IsTrue(systems[0].gameObject.activeSelf);

                int listeners = roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count();
                int activeListeners = roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(l => l.enabled && l.gameObject.activeInHierarchy);
                Assert.AreEqual(2, listeners, "hero listener (disabled) + menu camera listener");
                Assert.AreEqual(1, activeListeners, "exactly one active AudioListener in MainMenu");
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
