using System;
using QBLASTER.Settings;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using SettingsService = QBLASTER.Settings.SettingsService;

namespace QBLASTER.EditorTools
{
    public static partial class Module8PrefabBuilder
    {
        private sealed class PageCursor
        {
            public RectTransform Content;
            public float Y;
            public const float Spacing = 10f;

            public void Advance(float height)
            {
                Y += height + Spacing;
            }

            public void Finish()
            {
                Content.sizeDelta = new Vector2(0f, Mathf.Max(0f, Y - Spacing));
            }
        }

        private static readonly Color DefaultCrosshairColor = new Color(0.85f, 0.98f, 1f, 0.8f);

        private static SettingsPanelView BuildSettingsPanel(Transform canvas)
        {
            TMP_FontAsset russo = Module2PrefabBuilder.LoadFont("RussoOne");
            RectTransform rootRect = MenuUiBuilder.NewRect("SettingsPanel", canvas);
            MenuUiBuilder.Stretch(rootRect);
            var settingsView = rootRect.gameObject.AddComponent<SettingsPanelView>();

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", new Color(0.003f, 0.009f, 0.017f, 0.76f), Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Fraction(panelRect, 0.035f, 0.045f, 0.965f, 0.955f);
            var panelGraphic = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panelGraphic.Configure(MenuTheme.PanelBackground, MenuTheme.PanelBorder, 2f);
            panelGraphic.raycastTarget = true;

            // Header
            RectTransform header = MenuUiBuilder.NewRect("Header", panelRect);
            MenuUiBuilder.TopLeftStretch(header, 22f, 16f, 22f, 46f);
            TMP_Text title = MenuUiBuilder.CreateLabel(header, "Title", "НАСТРОЙКИ", 34, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(title.rectTransform, 0f, 0f, 150f, 0f);
            Button closeButton = MenuUiBuilder.CreateButton(header, "CloseButton", "ЗАКРЫТЬ", MenuTheme.Muted, false, 16, russo, TextAlignmentOptions.Center, out _, out _, out _);
            RectTransform closeRect = (RectTransform)closeButton.transform;
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = Vector2.zero;
            closeRect.sizeDelta = new Vector2(132f, 44f);

            // Tabs
            RectTransform tabsRect = MenuUiBuilder.NewRect("Tabs", panelRect);
            MenuUiBuilder.TopLeftStretch(tabsRect, 22f, 74f, 22f, 50f);
            Button[] tabButtons = new Button[SettingsPanelView.TabNames.Length];
            for (int i = 0; i < tabButtons.Length; i++)
            {
                string name = i == 0 ? "TabSound" : i == 1 ? "TabGame" : i == 2 ? "TabGraphics" : "TabNetwork";
                tabButtons[i] = MenuUiBuilder.CreateButton(tabsRect, name, SettingsPanelView.TabNames[i], MenuTheme.Cyan, false, 17, russo, TextAlignmentOptions.Center, out _, out _, out _);
                RectTransform tabRect = (RectTransform)tabButtons[i].transform;
                float min = i * 0.25f;
                float max = (i + 1) * 0.25f;
                tabRect.anchorMin = new Vector2(min, 0f);
                tabRect.anchorMax = new Vector2(max, 1f);
                tabRect.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f);
                tabRect.offsetMax = new Vector2(i == tabButtons.Length - 1 ? 0f : -4f, 0f);
            }

            // Page host
            RectTransform pageHost = MenuUiBuilder.NewRect("PageHost", panelRect);
            MenuUiBuilder.Stretch(pageHost, 22f, 22f, 22f, 138f);
            var pageHostGraphic = pageHost.gameObject.AddComponent<UiRectGraphic>();
            pageHostGraphic.Configure(MenuTheme.PageBackground, MenuTheme.PageBorder, 1f);
            pageHostGraphic.raycastTarget = true;

            // --- Sound page
            RectTransform soundPage = CreateScrollPage(pageHost, "PageSound", out PageCursor soundCursor);
            AddSectionTitle(soundCursor, "ЗВУК", russo);
            Slider masterSlider = AddSliderRow(soundCursor, "MasterVolumeSlider", "Общая громкость", "MasterVolumeValue", 0f, 1f, 1f, false, "100%", 17, MenuTheme.Cyan, russo);
            AddWrappedLabel(soundCursor, "SoundDescription", "Громкость применяется ко всем звукам игры и сохраняется в настройках.", 16, MenuTheme.Muted, russo, 56f);
            soundCursor.Finish();

            // --- Game page
            RectTransform gamePage = CreateScrollPage(pageHost, "PageGame", out PageCursor gameCursor);
            AddSectionTitle(gameCursor, "УПРАВЛЕНИЕ И ПРИЦЕЛ", russo);
            RectTransform fpsRow = AddRow(gameCursor, "FpsRow", 42f);
            AddRowLabel(fpsRow, "Счётчик FPS", russo);
            TMP_Text fpsValue = MenuUiBuilder.CreateLabel(fpsRow, "FpsValue", "60 FPS", 18, MenuTheme.Cyan, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.TopLeft(fpsValue.rectTransform, 261f, 0f, 130f, 42f);
            Button fpsToggle = MenuUiBuilder.CreateButton(fpsRow, "FpsToggle", "ВЫКЛ", MenuTheme.Cyan, false, 16, russo, TextAlignmentOptions.Center, out _, out _, out _);
            AnchorRight(fpsToggle, 110f, 38f);
            MenuUiRuntime.ApplyToggleStyle(fpsToggle, false, MenuTheme.Cyan);

            Button developerButton = AddFullButton(gameCursor, "DeveloperButton", "РЕЖИМ РАЗРАБОТЧИКА", MenuTheme.Muted, false, 17, russo, 52f);

            Slider sensitivitySlider = AddSliderRow(gameCursor, "SensitivitySlider", "Чувствительность обзора", "SensitivityValue", 0.25f, 2.5f, 1f, false, "100%", 17, MenuTheme.Cyan, russo, 0.05f);
            Slider lengthSlider = AddSliderRow(gameCursor, "CrosshairLengthSlider", "Длина прицела", "CrosshairLengthValue", 3f, 24f, 7f, true, "7 px", 17, MenuTheme.Cyan, russo);
            Slider thicknessSlider = AddSliderRow(gameCursor, "CrosshairThicknessSlider", "Толщина прицела", "CrosshairThicknessValue", 1f, 8f, 2f, false, "2.0 px", 17, MenuTheme.Cyan, russo, 0.5f);
            Slider gapSlider = AddSliderRow(gameCursor, "CrosshairGapSlider", "Зазор прицела", "CrosshairGapValue", 0f, 24f, 7f, true, "7 px", 17, MenuTheme.Cyan, russo);

            RectTransform colorRow = AddRow(gameCursor, "ColorRow", 42f);
            AddRowLabel(colorRow, "Цвет прицела", russo);
            UiRectGraphic colorSwatch = MenuUiBuilder.CreateRect(colorRow, "ColorSwatch", new Color(0.85f, 0.98f, 1f, 1f), MenuTheme.Muted, 1f, false);
            RectTransform swatchRect = (RectTransform)colorSwatch.transform;
            swatchRect.anchorMin = new Vector2(1f, 0.5f);
            swatchRect.anchorMax = new Vector2(1f, 0.5f);
            swatchRect.pivot = new Vector2(1f, 0.5f);
            swatchRect.anchoredPosition = new Vector2(-196f, 0f);
            swatchRect.sizeDelta = new Vector2(28f, 28f);
            Button colorButton = MenuUiBuilder.CreateButton(colorRow, "CrosshairColorButton", "ИЗМЕНИТЬ", MenuTheme.Cyan, false, 16, russo, TextAlignmentOptions.Center, out _, out _, out _);
            AnchorRight(colorButton, 180f, 40f);

            RectTransform previewRect = AddRow(gameCursor, "PreviewPanel", 108f);
            var previewGraphic = previewRect.gameObject.AddComponent<UiRectGraphic>();
            previewGraphic.Configure(new Color(0.015f, 0.035f, 0.052f, 1f), new Color(0.11f, 0.27f, 0.35f, 1f), 1f);
            previewGraphic.raycastTarget = false;
            TMP_Text previewTitle = MenuUiBuilder.CreateLabel(previewRect, "PreviewTitle", "ПРЕДПРОСМОТР", 13, MenuTheme.Muted, russo, TextAlignmentOptions.Center);
            RectTransform previewTitleRect = previewTitle.rectTransform;
            previewTitleRect.anchorMin = new Vector2(0f, 1f);
            previewTitleRect.anchorMax = new Vector2(1f, 1f);
            previewTitleRect.pivot = new Vector2(0.5f, 1f);
            previewTitleRect.anchoredPosition = new Vector2(0f, -4f);
            previewTitleRect.sizeDelta = new Vector2(0f, 20f);
            RectTransform crosshairRect = MenuUiBuilder.NewRect("CrosshairPreview", previewRect);
            MenuUiBuilder.Stretch(crosshairRect, 0f, 4f, 0f, 24f);
            CrosshairView crosshairPreview = crosshairRect.gameObject.AddComponent<CrosshairView>();
            crosshairPreview.raycastTarget = false;

            AddWrappedLabel(gameCursor, "LayoutDescription", "Настрой отдельно положение джойстика и кнопок JUMP / FIRE.", 15, MenuTheme.Muted, russo, 44f);
            Button layoutButton = AddFullButton(gameCursor, "LayoutButton", "ПЕРЕМЕСТИТЬ КНОПКИ УПРАВЛЕНИЯ", MenuTheme.Cyan, false, 17, russo, 52f);
            gameCursor.Finish();

            // --- Graphics page
            RectTransform graphicsPage = CreateScrollPage(pageHost, "PageGraphics", out PageCursor graphicsCursor);
            AddSectionTitle(graphicsCursor, "ОГРАНИЧЕНИЕ FPS", russo);
            Button[] fpsLimitButtons = AddChoiceRow(
                graphicsCursor,
                "FpsLimitRow",
                new[] { "FpsLimit_30", "FpsLimit_60", "FpsLimit_90", "FpsLimit_0" },
                new[] { "30 FPS", "60 FPS", "90 FPS", "БЕЗ ОГРАНИЧЕНИЙ" },
                44f,
                russo,
                16,
                3);
            AddWrappedLabel(graphicsCursor, "FpsHint", "По умолчанию ограничение выключено; VSync отключён для точного лимита.", 15, MenuTheme.Muted, russo, 44f);

            AddSectionTitle(graphicsCursor, "ТЕНИ", russo);
            Button[] shadowButtons = AddChoiceRow(
                graphicsCursor,
                "ShadowRow",
                new[] { "Shadow_0", "Shadow_1", "Shadow_2", "Shadow_3" },
                SettingsPanelView.ShadowNames,
                44f,
                russo,
                15,
                2);

            AddSectionTitle(graphicsCursor, "СГЛАЖИВАНИЕ", russo);
            Button[] aaButtons = AddChoiceRow(
                graphicsCursor,
                "AARow",
                new[] { "AA_0", "AA_1", "AA_2", "AA_3" },
                SettingsPanelView.AntialiasingNames,
                44f,
                russo,
                15,
                1);

            AddSectionTitle(graphicsCursor, "ПРЕСЕТЫ", russo);
            RectTransform presetRow = AddRow(graphicsCursor, "PresetRow", 44f);
            Button[] presetButtons = new Button[SettingsPanelView.PresetNames.Length];
            for (int i = 0; i < presetButtons.Length; i++)
            {
                presetButtons[i] = MenuUiBuilder.CreateButton(presetRow, "Preset_" + i, SettingsPanelView.PresetNames[i], MenuTheme.Cyan, false, 16, russo, TextAlignmentOptions.Center, out _, out _, out _);
                RectTransform rect = (RectTransform)presetButtons[i].transform;
                rect.anchorMin = new Vector2(i / 3f, 0f);
                rect.anchorMax = new Vector2((i + 1) / 3f, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f);
                rect.offsetMax = new Vector2(i == 2 ? 0f : -4f, 0f);
            }

            AddSectionTitle(graphicsCursor, "РАЗРЕШЕНИЕ 3D-СЦЕНЫ", russo);
            RectTransform qualityRow = AddRow(graphicsCursor, "QualityRow", 48f);
            AddRowLabel(qualityRow, "Качество разрешения", russo);
            RectTransform qualityChoices = MenuUiBuilder.NewRect("QualityChoices", qualityRow);
            MenuUiBuilder.Stretch(qualityChoices, 261f, 0f, 0f, 0f);
            Button[] qualityButtons = new Button[SettingsService.QualityNames.Length];
            for (int i = 0; i < qualityButtons.Length; i++)
            {
                qualityButtons[i] = MenuUiBuilder.CreateButton(qualityChoices, "Quality_" + i, SettingsService.QualityNames[i], MenuTheme.Cyan, false, 15, russo, TextAlignmentOptions.Center, out _, out _, out _);
                RectTransform rect = (RectTransform)qualityButtons[i].transform;
                rect.anchorMin = new Vector2(i / 4f, 0f);
                rect.anchorMax = new Vector2((i + 1) / 4f, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f);
                rect.offsetMax = new Vector2(i == 3 ? 0f : -4f, 0f);
                MenuUiRuntime.ApplyChoiceStyle(qualityButtons[i], i == 2, MenuTheme.Cyan);
            }

            TMP_Text qualityScale = AddSingleLabel(graphicsCursor, "QualityScaleLabel", "Масштаб рендера: 85%   ·   3D: --×--", 20, MenuTheme.Cyan, russo, 32f);
            TMP_Text deviceLabel = AddWrappedLabel(graphicsCursor, "DeviceLabel", "Устройство: " + SystemInfo.graphicsDeviceName + "  ·  " + SystemInfo.processorCount + " потоков CPU", 16, MenuTheme.Text, russo, 44f);
            int recommended = SettingsService.DetectRecommendedQuality(SettingsService.CaptureDeviceProfile());
            TMP_Text recommendedLabel = AddWrappedLabel(graphicsCursor, "RecommendedLabel", "Автовыбор для этого устройства: " + SettingsService.QualityNames[Mathf.Clamp(recommended, 0, 3)], 16, MenuTheme.Muted, russo, 28f);
            AddWrappedLabel(
                graphicsCursor,
                "GraphicsExplanation",
                "Низкое разрешение снижает нагрузку на устройство, максимальное сохраняет полную чёткость. При первом запуске качество выбирается по возможностям устройства.",
                16,
                MenuTheme.Muted,
                russo,
                82f);
            Button autoButton = AddFullButton(graphicsCursor, "AutoQualityButton", "ВЫБРАТЬ АВТОМАТИЧЕСКИ", MenuTheme.Cyan, false, 17, russo, 52f);
            graphicsCursor.Finish();

            // --- Network page (empty, as in Godot)
            RectTransform networkPage = MenuUiBuilder.NewRect("PageNetwork", pageHost);
            MenuUiBuilder.Stretch(networkPage);

            // Sub-panels live under the settings root so they overlay the dialog and close with it.
            DeveloperPanelView developerPanel = BuildDeveloperPanel(rootRect, russo);
            ControlLayoutEditorView layoutEditor = BuildLayoutEditor(rootRect, russo);
            ColorPickerView colorPicker = BuildColorPicker(rootRect, russo);

            // Serialized wiring (runtime also auto-resolves by name if anything is missing).
            SerializedObject serialized = new SerializedObject(settingsView);
            SetSettingsRef(serialized, "closeButton", closeButton);
            SetRefArray(serialized, "tabButtons", tabButtons);
            SetRefArray(serialized, "pages", new GameObject[] { soundPage.gameObject, gamePage.gameObject, graphicsPage.gameObject, networkPage.gameObject });
            SetSettingsRef(serialized, "masterVolumeSlider", masterSlider);
            SetSettingsRef(serialized, "sensitivitySlider", sensitivitySlider);
            SetSettingsRef(serialized, "lengthSlider", lengthSlider);
            SetSettingsRef(serialized, "thicknessSlider", thicknessSlider);
            SetSettingsRef(serialized, "gapSlider", gapSlider);
            SetSettingsRef(serialized, "masterVolumeValue", MenuUiRuntime.FindDeep<TMP_Text>(soundPage, "MasterVolumeValue"));
            SetSettingsRef(serialized, "fpsValue", fpsValue);
            SetSettingsRef(serialized, "sensitivityValue", MenuUiRuntime.FindDeep<TMP_Text>(gamePage, "SensitivityValue"));
            SetSettingsRef(serialized, "lengthValue", MenuUiRuntime.FindDeep<TMP_Text>(gamePage, "CrosshairLengthValue"));
            SetSettingsRef(serialized, "thicknessValue", MenuUiRuntime.FindDeep<TMP_Text>(gamePage, "CrosshairThicknessValue"));
            SetSettingsRef(serialized, "gapValue", MenuUiRuntime.FindDeep<TMP_Text>(gamePage, "CrosshairGapValue"));
            SetSettingsRef(serialized, "qualityScaleLabel", qualityScale);
            SetSettingsRef(serialized, "deviceLabel", deviceLabel);
            SetSettingsRef(serialized, "recommendedLabel", recommendedLabel);
            SetSettingsRef(serialized, "fpsToggle", fpsToggle);
            SetSettingsRef(serialized, "developerButton", developerButton);
            SetSettingsRef(serialized, "layoutButton", layoutButton);
            SetSettingsRef(serialized, "crosshairColorButton", colorButton);
            SetSettingsRef(serialized, "autoQualityButton", autoButton);
            SetRefArray(serialized, "fpsLimitButtons", fpsLimitButtons);
            SetRefArray(serialized, "shadowButtons", shadowButtons);
            SetRefArray(serialized, "antialiasingButtons", aaButtons);
            SetRefArray(serialized, "presetButtons", presetButtons);
            SetRefArray(serialized, "qualityButtons", qualityButtons);
            SetSettingsRef(serialized, "colorSwatch", colorSwatch);
            SetSettingsRef(serialized, "crosshairPreview", crosshairPreview);
            SetSettingsRef(serialized, "developerPanel", developerPanel);
            SetSettingsRef(serialized, "layoutEditor", layoutEditor);
            SetSettingsRef(serialized, "colorPicker", colorPicker);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Initial prefab state mirrors the defaults; runtime SyncAll applies live settings on Open.
            soundPage.gameObject.SetActive(true);
            gamePage.gameObject.SetActive(false);
            graphicsPage.gameObject.SetActive(false);
            networkPage.gameObject.SetActive(false);
            MenuUiRuntime.ApplyChoiceStyle(tabButtons[0], true, MenuTheme.Cyan);

            rootRect.gameObject.SetActive(false);
            return settingsView;
        }

        private static void AnchorRight(Button button, float width, float height)
        {
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetSettingsRef(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.objectReferenceValue = value;
            }
        }

        private static void SetRefArray(SerializedObject serialized, string propertyName, UnityEngine.Object[] values)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                return;
            }

            property.arraySize = values != null ? values.Length : 0;
            for (int i = 0; i < property.arraySize; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static RectTransform CreateScrollPage(Transform pageHost, string name, out PageCursor cursor)
        {
            RectTransform page = MenuUiBuilder.NewRect(name, pageHost);
            MenuUiBuilder.Stretch(page);
            var scroll = page.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.elasticity = 0.1f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 30f;

            RectTransform viewport = MenuUiBuilder.NewRect("Viewport", page);
            MenuUiBuilder.Stretch(viewport, 22f, 18f, 22f, 18f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f);
            viewportImage.raycastTarget = true;

            RectTransform content = MenuUiBuilder.NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            scroll.viewport = viewport;
            scroll.content = content;
            cursor = new PageCursor { Content = content, Y = 0f };
            return page;
        }

        private static RectTransform AddRow(PageCursor page, string name, float height)
        {
            RectTransform row = MenuUiBuilder.NewRect(name, page.Content);
            MenuUiBuilder.TopLeftStretch(row, 0f, page.Y, 0f, height);
            page.Advance(height);
            return row;
        }

        private static void AddSectionTitle(PageCursor page, string text, TMP_FontAsset russo)
        {
            RectTransform row = AddRow(page, "Section_" + text, 26f);
            TMP_Text label = MenuUiBuilder.CreateLabel(row, "Title", text, 20, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(label.rectTransform);
        }

        private static TMP_Text AddSingleLabel(PageCursor page, string name, string text, int fontSize, Color color, TMP_FontAsset font, float height)
        {
            RectTransform row = AddRow(page, name + "Row", height);
            TMP_Text label = MenuUiBuilder.CreateLabel(row, name, text, fontSize, color, font, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(label.rectTransform);
            return label;
        }

        private static TMP_Text AddWrappedLabel(PageCursor page, string name, string text, int fontSize, Color color, TMP_FontAsset font, float height)
        {
            RectTransform row = AddRow(page, name + "Row", height);
            TMP_Text label = MenuUiBuilder.CreateLabel(row, name, text, fontSize, color, font, TextAlignmentOptions.MidlineLeft, true);
            MenuUiBuilder.Stretch(label.rectTransform);
            return label;
        }

        private static TMP_Text AddRowLabel(RectTransform row, string text, TMP_FontAsset russo)
        {
            TMP_Text label = MenuUiBuilder.CreateLabel(row, "Label", text, 17, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(245f, 0f);
            return label;
        }

        private static Slider AddSliderRow(
            PageCursor page,
            string sliderName,
            string labelText,
            string valueName,
            float min,
            float max,
            float initial,
            bool wholeNumbers,
            string initialValueText,
            int valueFontSize,
            Color valueColor,
            TMP_FontAsset russo,
            float step = 0f)
        {
            float height = 42f;
            RectTransform row = AddRow(page, sliderName + "Row", height);
            AddRowLabel(row, labelText, russo);
            Slider slider = MenuUiBuilder.CreateSlider(row, sliderName, min, max, initial, wholeNumbers, out RectTransform sliderRect);
            MenuUiBuilder.LayoutSliderRow(sliderRect, height);
            TMP_Text value = MenuUiBuilder.CreateLabel(row, valueName, initialValueText, valueFontSize, valueColor, russo, TextAlignmentOptions.MidlineRight);
            RectTransform valueRect = value.rectTransform;
            valueRect.anchorMin = new Vector2(1f, 0f);
            valueRect.anchorMax = new Vector2(1f, 1f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.anchoredPosition = Vector2.zero;
            valueRect.sizeDelta = new Vector2(82f, 0f);
            _ = step;
            return slider;
        }

        private static Button AddFullButton(PageCursor page, string name, string text, Color accent, bool primary, int fontSize, TMP_FontAsset russo, float height)
        {
            RectTransform row = AddRow(page, name + "Row", height);
            Button button = MenuUiBuilder.CreateButton(row, name, text, accent, primary, fontSize, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.Stretch((RectTransform)button.transform);
            return button;
        }

        private static Button[] AddChoiceRow(
            PageCursor page,
            string rowName,
            string[] buttonNames,
            string[] labels,
            float height,
            TMP_FontAsset russo,
            int fontSize,
            int initiallySelected)
        {
            RectTransform row = AddRow(page, rowName, height);
            int count = buttonNames.Length;
            Button[] buttons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                buttons[i] = MenuUiBuilder.CreateButton(row, buttonNames[i], labels[i], MenuTheme.Cyan, false, fontSize, russo, TextAlignmentOptions.Center, out _, out _, out _);
                RectTransform rect = (RectTransform)buttons[i].transform;
                rect.anchorMin = new Vector2(i / (float)count, 0f);
                rect.anchorMax = new Vector2((i + 1) / (float)count, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 0f : 4f, 0f);
                rect.offsetMax = new Vector2(i == count - 1 ? 0f : -4f, 0f);
                MenuUiRuntime.ApplyChoiceStyle(buttons[i], i == initiallySelected, MenuTheme.Cyan);
            }

            return buttons;
        }

        private static DeveloperPanelView BuildDeveloperPanel(Transform parent, TMP_FontAsset russo)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("DeveloperPanel", parent);
            MenuUiBuilder.Stretch(rootRect);
            var view = rootRect.gameObject.AddComponent<DeveloperPanelView>();

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", new Color(0.003f, 0.009f, 0.017f, 0.82f), Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Centered(panelRect, 0f, 0f, 600f, 470f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(MenuTheme.PanelBackground, MenuTheme.Cyan, 2f);
            panel.raycastTarget = true;

            TMP_Text title = MenuUiBuilder.CreateLabel(panelRect, "Title", "РЕЖИМ РАЗРАБОТЧИКА", 28, MenuTheme.Text, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 18f, 16f, 18f, 38f);

            TMP_Text hint = MenuUiBuilder.CreateLabel(panelRect, "Hint", "Диагностика отображается в HUD во время игры.", 15, MenuTheme.Muted, russo, TextAlignmentOptions.Center, true);
            MenuUiBuilder.TopLeftStretch(hint.rectTransform, 18f, 58f, 18f, 38f);

            RectTransform polygonsRow = MenuUiBuilder.NewRect("PolygonsRow", panelRect);
            MenuUiBuilder.TopLeftStretch(polygonsRow, 18f, 104f, 18f, 44f);
            TMP_Text polygonsLabel = MenuUiBuilder.CreateLabel(polygonsRow, "Label", "Полигоны в кадре", 17, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(polygonsLabel.rectTransform, 0f, 0f, 118f, 0f);
            Button polygonsToggle = MenuUiBuilder.CreateButton(polygonsRow, "PolygonsToggle", "ВЫКЛ", MenuTheme.Cyan, false, 16, russo, TextAlignmentOptions.Center, out _, out _, out _);
            AnchorRight(polygonsToggle, 110f, 38f);
            MenuUiRuntime.ApplyToggleStyle(polygonsToggle, false, MenuTheme.Cyan);

            RectTransform objectsRow = MenuUiBuilder.NewRect("ObjectsRow", panelRect);
            MenuUiBuilder.TopLeftStretch(objectsRow, 18f, 154f, 18f, 44f);
            TMP_Text objectsLabel = MenuUiBuilder.CreateLabel(objectsRow, "Label", "Объекты в кадре и на карте", 17, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(objectsLabel.rectTransform, 0f, 0f, 118f, 0f);
            Button objectsToggle = MenuUiBuilder.CreateButton(objectsRow, "ObjectsToggle", "ВЫКЛ", MenuTheme.Cyan, false, 16, russo, TextAlignmentOptions.Center, out _, out _, out _);
            AnchorRight(objectsToggle, 110f, 38f);
            MenuUiRuntime.ApplyToggleStyle(objectsToggle, false, MenuTheme.Cyan);

            TMP_Text benchHint = MenuUiBuilder.CreateLabel(panelRect, "BenchHint", "Бенчмарк: пролёт камеры, доп. манекены, стрельба из ПП.", 14, MenuTheme.Muted, russo, TextAlignmentOptions.Center, true);
            MenuUiBuilder.TopLeftStretch(benchHint.rectTransform, 18f, 208f, 18f, 44f);

            Button benchmarkButton = MenuUiBuilder.CreateButton(panelRect, "BenchmarkButton", DeveloperPanelView.BenchmarkButtonText, MenuTheme.Cyan, true, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.TopLeftStretch((RectTransform)benchmarkButton.transform, 18f, 262f, 18f, 52f);

            Button closeButton = MenuUiBuilder.CreateButton(panelRect, "CloseButton", "ЗАКРЫТЬ", MenuTheme.Cyan, true, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.TopLeftStretch((RectTransform)closeButton.transform, 18f, 326f, 18f, 48f);

            SerializedObject serialized = new SerializedObject(view);
            SetSettingsRef(serialized, "polygonsToggle", polygonsToggle);
            SetSettingsRef(serialized, "objectsToggle", objectsToggle);
            SetSettingsRef(serialized, "benchmarkButton", benchmarkButton);
            SetSettingsRef(serialized, "closeButton", closeButton);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            rootRect.gameObject.SetActive(false);
            return view;
        }

        private static ControlLayoutEditorView BuildLayoutEditor(Transform parent, TMP_FontAsset russo)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("LayoutEditor", parent);
            MenuUiBuilder.Stretch(rootRect);
            var view = rootRect.gameObject.AddComponent<ControlLayoutEditorView>();

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", MenuTheme.LayoutEditorDim, Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform previewRect = MenuUiBuilder.NewRect("Preview", rootRect);
            MenuUiBuilder.Stretch(previewRect);
            var preview = previewRect.gameObject.AddComponent<MobileControlsView>();
            preview.raycastTarget = false;
            TMP_Text jumpLabel = MenuUiBuilder.CreateLabel(previewRect, "JumpLabel", "JUMP", 16, new Color(1f, 0.9f, 0.72f, 0.62f), russo, TextAlignmentOptions.Center);
            TMP_Text fireLabel = MenuUiBuilder.CreateLabel(previewRect, "FireLabel", "FIRE", 14, new Color(1f, 0.9f, 0.72f, 0.7f), russo, TextAlignmentOptions.Center);
            var previewSerialized = new SerializedObject(preview);
            SetSettingsRef(previewSerialized, "player", null);
            SetSettingsRef(previewSerialized, "jumpLabel", jumpLabel);
            SetSettingsRef(previewSerialized, "fireLabel", fireLabel);
            SerializedProperty blockers = previewSerialized.FindProperty("uiBlockers");
            if (blockers != null)
            {
                blockers.arraySize = 0;
            }

            SerializedProperty inputEnabled = previewSerialized.FindProperty("inputEnabled");
            if (inputEnabled != null)
            {
                inputEnabled.boolValue = false;
            }

            previewSerialized.ApplyModifiedPropertiesWithoutUndo();

            TMP_Text title = MenuUiBuilder.CreateLabel(rootRect, "Title", "РАСПОЛОЖЕНИЕ КНОПОК", 30, MenuTheme.Text, russo, TextAlignmentOptions.Center);
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -22f);
            titleRect.sizeDelta = new Vector2(840f, 40f);

            TMP_Text hint = MenuUiBuilder.CreateLabel(rootRect, "Hint", "Перетаскивай джойстик, JUMP и FIRE в удобное место", 17, MenuTheme.Muted, russo, TextAlignmentOptions.Center);
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = new Vector2(0.5f, 1f);
            hintRect.anchorMax = new Vector2(0.5f, 1f);
            hintRect.pivot = new Vector2(0.5f, 1f);
            hintRect.anchoredPosition = new Vector2(0f, -64f);
            hintRect.sizeDelta = new Vector2(840f, 30f);

            RectTransform buttonsRect = MenuUiBuilder.NewRect("Buttons", rootRect);
            buttonsRect.anchorMin = new Vector2(0.5f, 0f);
            buttonsRect.anchorMax = new Vector2(0.5f, 0f);
            buttonsRect.pivot = new Vector2(0.5f, 0f);
            buttonsRect.anchoredPosition = new Vector2(0f, 24f);
            buttonsRect.sizeDelta = new Vector2(700f, 58f);

            Button cancel = MenuUiBuilder.CreateButton(buttonsRect, "CancelButton", "ОТМЕНА", MenuTheme.Muted, false, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            Button reset = MenuUiBuilder.CreateButton(buttonsRect, "ResetButton", "СБРОСИТЬ", MenuTheme.Cyan, false, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            Button save = MenuUiBuilder.CreateButton(buttonsRect, "SaveButton", "СОХРАНИТЬ", MenuTheme.Cyan, true, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            Button[] layoutButtons = { cancel, reset, save };
            for (int i = 0; i < layoutButtons.Length; i++)
            {
                RectTransform rect = (RectTransform)layoutButtons[i].transform;
                rect.anchorMin = new Vector2(i / 3f, 0f);
                rect.anchorMax = new Vector2((i + 1) / 3f, 1f);
                rect.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
                rect.offsetMax = new Vector2(i == 2 ? 0f : -6f, 0f);
            }

            SerializedObject serialized = new SerializedObject(view);
            SetSettingsRef(serialized, "preview", preview);
            SetSettingsRef(serialized, "cancelButton", cancel);
            SetSettingsRef(serialized, "resetButton", reset);
            SetSettingsRef(serialized, "saveButton", save);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            rootRect.gameObject.SetActive(false);
            return view;
        }

        private static ColorPickerView BuildColorPicker(Transform parent, TMP_FontAsset russo)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("ColorPicker", parent);
            MenuUiBuilder.Stretch(rootRect);
            var view = rootRect.gameObject.AddComponent<ColorPickerView>();

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", new Color(0.003f, 0.009f, 0.017f, 0.82f), Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Centered(panelRect, 0f, 0f, 440f, 380f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(MenuTheme.PanelBackground, MenuTheme.Cyan, 2f);
            panel.raycastTarget = true;

            TMP_Text title = MenuUiBuilder.CreateLabel(panelRect, "Title", "ЦВЕТ ПРИЦЕЛА", 26, MenuTheme.Text, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 18f, 16f, 18f, 36f);

            int[] initial = { Mathf.RoundToInt(DefaultCrosshairColor.r * 255f), Mathf.RoundToInt(DefaultCrosshairColor.g * 255f), Mathf.RoundToInt(DefaultCrosshairColor.b * 255f) };
            string[] prefixes = { "Red", "Green", "Blue" };
            string[] labels = { "КРАСНЫЙ", "ЗЕЛЁНЫЙ", "СИНИЙ" };
            Slider[] sliders = new Slider[3];
            TMP_Text[] values = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                float y = 64f + i * 52f;
                RectTransform row = MenuUiBuilder.NewRect(prefixes[i] + "Row", panelRect);
                MenuUiBuilder.TopLeftStretch(row, 18f, y, 18f, 42f);
                TMP_Text rowLabel = MenuUiBuilder.CreateLabel(row, "Label", labels[i], 15, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
                MenuUiBuilder.Stretch(rowLabel.rectTransform, 0f, 0f, 290f, 0f);
                sliders[i] = MenuUiBuilder.CreateSlider(row, prefixes[i] + "Slider", 0f, 255f, initial[i], true, out RectTransform sliderRect);
                sliderRect.anchorMin = new Vector2(0f, 0f);
                sliderRect.anchorMax = new Vector2(1f, 1f);
                sliderRect.offsetMin = new Vector2(140f, 5f);
                sliderRect.offsetMax = new Vector2(-52f, -5f);
                TMP_Text value = MenuUiBuilder.CreateLabel(row, prefixes[i] + "Value", initial[i].ToString(), 16, MenuTheme.Cyan, russo, TextAlignmentOptions.MidlineRight);
                RectTransform valueRect = value.rectTransform;
                valueRect.anchorMin = new Vector2(1f, 0f);
                valueRect.anchorMax = new Vector2(1f, 1f);
                valueRect.pivot = new Vector2(1f, 0.5f);
                valueRect.anchoredPosition = Vector2.zero;
                valueRect.sizeDelta = new Vector2(46f, 0f);
                values[i] = value;
            }

            TMP_Text previewLabel = MenuUiBuilder.CreateLabel(panelRect, "PreviewLabel", "ПРЕДПРОСМОТР", 13, MenuTheme.Muted, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(previewLabel.rectTransform, 18f, 222f, 18f, 20f);

            UiRectGraphic swatch = MenuUiBuilder.CreateRect(panelRect, "ColorPreview", new Color(DefaultCrosshairColor.r, DefaultCrosshairColor.g, DefaultCrosshairColor.b, 1f), MenuTheme.Muted, 1f, false);
            MenuUiBuilder.TopLeft((RectTransform)swatch.transform, 130f, 246f, 180f, 48f);

            Button cancel = MenuUiBuilder.CreateButton(panelRect, "CancelButton", "ОТМЕНА", MenuTheme.Muted, false, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.TopLeft((RectTransform)cancel.transform, 16f, 316f, 196f, 46f);
            Button apply = MenuUiBuilder.CreateButton(panelRect, "ApplyButton", "ГОТОВО", MenuTheme.Cyan, true, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.TopLeft((RectTransform)apply.transform, 228f, 316f, 196f, 46f);

            SerializedObject serialized = new SerializedObject(view);
            SetSettingsRef(serialized, "redSlider", sliders[0]);
            SetSettingsRef(serialized, "greenSlider", sliders[1]);
            SetSettingsRef(serialized, "blueSlider", sliders[2]);
            SetSettingsRef(serialized, "redValue", values[0]);
            SetSettingsRef(serialized, "greenValue", values[1]);
            SetSettingsRef(serialized, "blueValue", values[2]);
            SetSettingsRef(serialized, "previewSwatch", swatch);
            SetSettingsRef(serialized, "applyButton", apply);
            SetSettingsRef(serialized, "cancelButton", cancel);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            rootRect.gameObject.SetActive(false);
            return view;
        }
    }
}
