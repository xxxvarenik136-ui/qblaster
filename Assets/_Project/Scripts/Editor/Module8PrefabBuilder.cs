using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds Assets/_Project/Prefabs/UI/MainMenuHud.prefab: live-menu Canvas (sorting 10) with
    /// MainMenuUI, SettingsPanel (four tabs + developer panel + layout editor + colour picker),
    /// FriendsDialog, BenchmarkOverlay and BenchmarkResults, wired to MainMenuView.
    /// </summary>
    public static partial class Module8PrefabBuilder
    {
        public const string MainMenuHudPrefabPath = "Assets/_Project/Prefabs/UI/MainMenuHud.prefab";

        public static GameObject BuildMainMenuHudPrefab()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Prefabs/UI");

            TMP_FontAsset russo = Module2PrefabBuilder.LoadFont("RussoOne");
            TMP_FontAsset lilita = Module2PrefabBuilder.LoadFont("LilitaOne");

            var root = new GameObject("MainMenuHud");
            RectTransform canvasRect = (RectTransform)MenuUiBuilder.CreateCanvas(root.transform, "MenuCanvas", 10, out _).transform;

            MainMenuView view = root.AddComponent<MainMenuView>();
            GameObject benchmarkMannequin = AssetDatabase.LoadAssetAtPath<GameObject>(Module2PrefabBuilder.PropPrefabRoot + "/Mannequin_Neutral.prefab");

            GameObject mainUi = BuildMainMenuUI(canvasRect, russo, lilita, out Button playButton, out Button arsenalButton, out Button settingsButton, out Button friendsButton, out Button quitButton);

            SettingsPanelView settingsPanel = BuildSettingsPanel(canvasRect);
            GameObject mapSelectDialog = BuildMapSelectDialog(
                canvasRect,
                russo,
                out Button mapSmallButton,
                out Button mapMediumButton,
                out Button mapBigButton,
                out Button mapSelectBackButton);
            GameObject friendsDialog = BuildFriendsDialog(canvasRect, russo, out Button friendsBackButton);
            GameObject benchmarkOverlay = BuildBenchmarkOverlay(canvasRect, russo, out TMP_Text benchmarkStatus);
            GameObject benchmarkResults = BuildBenchmarkResults(
                canvasRect,
                russo,
                out Button resultsCloseButton,
                out TMP_Text framesLabel,
                out GameObject statsContainer,
                out TMP_Text failedLabel,
                out TMP_Text statMax,
                out TMP_Text statMin,
                out TMP_Text statAvg,
                out TMP_Text statLow);

            view.Configure(null, null, null, benchmarkMannequin);

            SerializedObject viewSerialized = new SerializedObject(view);
            SetRef(viewSerialized, "mainUi", mainUi);
            SetRef(viewSerialized, "settingsPanel", settingsPanel);
            SetRef(viewSerialized, "mapSelectDialog", mapSelectDialog);
            SetRef(viewSerialized, "friendsDialog", friendsDialog);
            SetRef(viewSerialized, "benchmarkOverlay", benchmarkOverlay);
            SetRef(viewSerialized, "benchmarkResults", benchmarkResults);
            SetRef(viewSerialized, "playButton", playButton);
            SetRef(viewSerialized, "mapSmallButton", mapSmallButton);
            SetRef(viewSerialized, "mapMediumButton", mapMediumButton);
            SetRef(viewSerialized, "mapBigButton", mapBigButton);
            SetRef(viewSerialized, "mapSelectBackButton", mapSelectBackButton);
            SetRef(viewSerialized, "arsenalButton", arsenalButton);
            SetRef(viewSerialized, "settingsButton", settingsButton);
            SetRef(viewSerialized, "friendsButton", friendsButton);
            SetRef(viewSerialized, "quitButton", quitButton);
            SetRef(viewSerialized, "friendsBackButton", friendsBackButton);
            SetRef(viewSerialized, "resultsCloseButton", resultsCloseButton);
            SetRef(viewSerialized, "benchmarkStatusLabel", benchmarkStatus);
            SetRef(viewSerialized, "benchmarkFramesLabel", framesLabel);
            SetRef(viewSerialized, "benchmarkStatsContainer", statsContainer);
            SetRef(viewSerialized, "benchmarkFailedLabel", failedLabel);
            SetRef(viewSerialized, "statMaxValue", statMax);
            SetRef(viewSerialized, "statMinValue", statMin);
            SetRef(viewSerialized, "statAvgValue", statAvg);
            SetRef(viewSerialized, "statLowValue", statLow);
            SetRef(viewSerialized, "benchmarkMannequinPrefab", benchmarkMannequin);
            viewSerialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = Module2PrefabBuilder.SavePrefab(root, MainMenuHudPrefabPath);
            if (prefab != null)
            {
                Debug.Log("[QBLASTER] Module 8 main menu HUD prefab built: " + MainMenuHudPrefabPath);
            }

            return prefab;
        }

        private static void SetRef(SerializedObject serialized, string propertyName, Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.objectReferenceValue = value;
            }
        }

        private static GameObject BuildMainMenuUI(
            Transform canvas,
            TMP_FontAsset russo,
            TMP_FontAsset lilita,
            out Button playButton,
            out Button arsenalButton,
            out Button settingsButton,
            out Button friendsButton,
            out Button quitButton)
        {
            RectTransform mainUiRect = MenuUiBuilder.NewRect("MainMenuUI", canvas);
            MenuUiBuilder.Stretch(mainUiRect);

            UiRectGraphic shade = MenuUiBuilder.CreateRect(mainUiRect, "Shade", new Color(0.005f, 0.012f, 0.022f, 0.08f), Color.clear, 0f, false);
            MenuUiBuilder.Stretch((RectTransform)shade.transform);

            RectTransform gradientRect = MenuUiBuilder.NewRect("Gradient", mainUiRect);
            MenuUiBuilder.Stretch(gradientRect);
            var gradient = gradientRect.gameObject.AddComponent<MenuBackdropGraphic>();
            gradient.raycastTarget = false;

            TMP_Text eyebrow = MenuUiBuilder.CreateLabel(mainUiRect, "Eyebrow", "ARENA COMBAT PROTOCOL", 15, MenuTheme.Cyan, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Fraction(eyebrow.rectTransform, 0.10f, 0.06f, 0.43f, 0.095f);

            TMP_Text logo = MenuUiBuilder.CreateLabel(mainUiRect, "Logo", "QBLASTER", 82, MenuTheme.Gold, lilita, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Fraction(logo.rectTransform, 0.035f, 0.078f, 0.46f, 0.225f);
            MenuUiBuilder.AddOutline(logo, MenuTheme.Navy, 0.16f);
            MenuUiBuilder.AddShadow(logo, new Vector2(5f, 7f), new Color(0.015f, 0.045f, 0.09f, 0.9f));

            BuildTopBar(mainUiRect, russo);

            playButton = MenuUiBuilder.CreateButton(mainUiRect, "PlayButton", string.Empty, MenuTheme.PlayBorder, true, 17, russo, TextAlignmentOptions.Center, out Image playBg, out UiRectGraphic playBorder, out TMP_Text playLabel);
            MenuUiBuilder.Fraction((RectTransform)playButton.transform, 0.035f, 0.735f, 0.275f, 0.94f);
            MenuUiRuntime.SetPalette(playButton, MenuTheme.PlayNormal, MenuTheme.PlayHover, MenuTheme.PlayPressed, MenuTheme.PlayBorder, MenuTheme.PlayText);
            playBorder.BorderWidth = 3f;
            playBg.raycastTarget = true;
            playLabel.text = string.Empty;

            RectTransform playContent = MenuUiBuilder.NewRect("Content", playButton.transform);
            MenuUiBuilder.Stretch(playContent, 16f, 10f, 12f, 8f);

            TMP_Text triangle = MenuUiBuilder.CreateLabel(playContent, "Triangle", "▶", 46, new Color(1f, 0.97f, 0.83f, 1f), russo, TextAlignmentOptions.Center);
            RectTransform triangleRect = triangle.rectTransform;
            triangleRect.anchorMin = new Vector2(0f, 0f);
            triangleRect.anchorMax = new Vector2(0f, 1f);
            triangleRect.pivot = new Vector2(0f, 0.5f);
            triangleRect.anchoredPosition = Vector2.zero;
            triangleRect.sizeDelta = new Vector2(56f, 0f);
            MenuUiBuilder.AddShadow(triangle, new Vector2(0f, 3f), new Color(0.35f, 0.15f, 0.02f, 0.65f));

            RectTransform labelsArea = MenuUiBuilder.NewRect("Labels", playContent);
            MenuUiBuilder.Stretch(labelsArea, 66f, 0f, 0f, 0f);

            TMP_Text title = MenuUiBuilder.CreateLabel(labelsArea, "Title", "ИГРАТЬ", 34, MenuTheme.PlayText, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 0f, 0f, 0f, 46f);
            MenuUiBuilder.AddShadow(title, new Vector2(0f, 3f), new Color(0.35f, 0.15f, 0.02f, 0.7f));

            TMP_Text mode = MenuUiBuilder.CreateLabel(labelsArea, "Mode", "ВЫБОР КАРТЫ  →", 15, MenuTheme.PaleGold, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(mode.rectTransform, 0f, 46f, 0f, 24f);

            arsenalButton = MenuUiBuilder.CreateNavButton(mainUiRect, "ArsenalButton", "▶  АРСЕНАЛ", 17, russo, out _, out _, out _);
            MenuUiBuilder.Fraction((RectTransform)arsenalButton.transform, 0.282f, 0.735f, 0.435f, 0.795f);

            settingsButton = MenuUiBuilder.CreateNavButton(mainUiRect, "SettingsButton", "⚙  НАСТРОЙКИ", 17, russo, out _, out _, out _);
            MenuUiBuilder.Fraction((RectTransform)settingsButton.transform, 0.282f, 0.81f, 0.435f, 0.87f);

            friendsButton = MenuUiBuilder.CreateNavButton(mainUiRect, "FriendsButton", "••  ДРУЗЬЯ", 17, russo, out _, out _, out _);
            MenuUiBuilder.Fraction((RectTransform)friendsButton.transform, 0.282f, 0.885f, 0.393f, 0.945f);

            quitButton = MenuUiBuilder.CreateNavButton(mainUiRect, "QuitButton", "←", 24, russo, out _, out _, out TMP_Text quitLabel);
            MenuUiBuilder.Fraction((RectTransform)quitButton.transform, 0.401f, 0.885f, 0.435f, 0.945f);
            quitLabel.alignment = TextAlignmentOptions.Center;
            MenuUiBuilder.Stretch(quitLabel.rectTransform, 4f, 2f, 4f, 2f);

            TMP_Text footer = MenuUiBuilder.CreateLabel(mainUiRect, "Footer", "VERSION 2.0  //  READY TO BATTLE", 12, new Color(0.52f, 0.68f, 0.77f, 0.95f), russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Fraction(footer.rectTransform, 0.035f, 0.958f, 0.42f, 0.99f);

            return mainUiRect.gameObject;
        }

        private static void BuildTopBar(Transform parent, TMP_FontAsset russo)
        {
            RectTransform panelRect = MenuUiBuilder.NewRect("TopBar", parent);
            MenuUiBuilder.Fraction(panelRect, 0.65f, 0.03f, 0.985f, 0.118f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(new Color(0.018f, 0.065f, 0.115f, 0.94f), new Color(0.20f, 0.43f, 0.58f, 0.95f), 2f);
            panel.raycastTarget = false;

            TMP_Text emblem = MenuUiBuilder.CreateLabel(panelRect, "Emblem", "⚙", 34, MenuTheme.Cyan, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeft(emblem.rectTransform, 12f, 6f, 44f, 51f);

            TMP_Text unit = MenuUiBuilder.CreateLabel(panelRect, "UnitLabel", "[LV. 08] BLUE UNIT", 14, MenuTheme.Text, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.TopLeft(unit.rectTransform, 56f, 8f, 220f, 20f);

            UiRectGraphic xpTrack = MenuUiBuilder.CreateRect(panelRect, "XpTrack", new Color(0.015f, 0.04f, 0.075f, 1f), Color.clear, 0f, false);
            MenuUiBuilder.TopLeft((RectTransform)xpTrack.transform, 56f, 34f, 140f, 6f);
            RectTransform xpFillRect = MenuUiBuilder.NewRect("XpFill", xpTrack.transform);
            xpFillRect.anchorMin = new Vector2(0f, 0f);
            xpFillRect.anchorMax = new Vector2(0.72f, 1f);
            xpFillRect.offsetMin = Vector2.zero;
            xpFillRect.offsetMax = Vector2.zero;
            var xpFill = xpFillRect.gameObject.AddComponent<Image>();
            xpFill.color = MenuTheme.Cyan;
            xpFill.raycastTarget = false;

            TMP_Text coins = MenuUiBuilder.CreateLabel(panelRect, "CoinsLabel", "⚙  0", 19, MenuTheme.Gold, russo, TextAlignmentOptions.Center);
            RectTransform coinsRect = coins.rectTransform;
            coinsRect.anchorMin = new Vector2(1f, 0.5f);
            coinsRect.anchorMax = new Vector2(1f, 0.5f);
            coinsRect.pivot = new Vector2(1f, 0.5f);
            coinsRect.anchoredPosition = new Vector2(-78f, 0f);
            coinsRect.sizeDelta = new Vector2(64f, 44f);

            TMP_Text energy = MenuUiBuilder.CreateLabel(panelRect, "EnergyLabel", "∞  0", 23, MenuTheme.Cyan, russo, TextAlignmentOptions.Center);
            RectTransform energyRect = energy.rectTransform;
            energyRect.anchorMin = new Vector2(1f, 0.5f);
            energyRect.anchorMax = new Vector2(1f, 0.5f);
            energyRect.pivot = new Vector2(1f, 0.5f);
            energyRect.anchoredPosition = new Vector2(-12f, 0f);
            energyRect.sizeDelta = new Vector2(58f, 44f);
        }

        private static GameObject BuildMapSelectDialog(
            Transform canvas,
            TMP_FontAsset russo,
            out Button smallButton,
            out Button mediumButton,
            out Button bigButton,
            out Button backButton)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("MapSelectDialog", canvas);
            MenuUiBuilder.Stretch(rootRect);

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", MenuTheme.DimOverlay, Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Centered(panelRect, 0f, 0f, 780f, 540f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(MenuTheme.PanelBackground, MenuTheme.Cyan, 2f);
            panel.raycastTarget = true;

            TMP_Text title = MenuUiBuilder.CreateLabel(panelRect, "Title", MainMenuView.MapSelectTitle, 34, MenuTheme.Gold, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 20f, 18f, 20f, 44f);
            MenuUiBuilder.AddOutline(title, MenuTheme.Navy, 0.16f);

            TMP_Text subtitle = MenuUiBuilder.CreateLabel(panelRect, "Subtitle", "ПРОТОТИПНЫЕ АРЕНЫ · ВЫБЕРИ РАЗМЕР", 14, MenuTheme.Cyan, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(subtitle.rectTransform, 20f, 68f, 20f, 22f);

            smallButton = BuildMapRow(panelRect, "MapSmallButton", MapCatalog.Small.MenuLabel, MapCatalog.Small.Description, MenuTheme.Cyan, russo, 104f);
            mediumButton = BuildMapRow(panelRect, "MapMediumButton", MapCatalog.Medium.MenuLabel, MapCatalog.Medium.Description, MenuTheme.Gold, russo, 198f);
            bigButton = BuildMapRow(panelRect, "MapBigButton", MapCatalog.Big.MenuLabel, MapCatalog.Big.Description, MenuTheme.Danger, russo, 292f);

            backButton = MenuUiBuilder.CreateButton(panelRect, "MapSelectBackButton", "НАЗАД", MenuTheme.Cyan, true, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.TopLeftStretch((RectTransform)backButton.transform, 210f, 456f, 210f, 48f);

            rootRect.gameObject.SetActive(false);
            return rootRect.gameObject;
        }

        private static Button BuildMapRow(
            Transform panelRect,
            string name,
            string title,
            string description,
            Color accent,
            TMP_FontAsset russo,
            float top)
        {
            RectTransform row = MenuUiBuilder.NewRect(name + "Row", panelRect);
            MenuUiBuilder.TopLeftStretch(row, 36f, top, 36f, 82f);

            Button button = MenuUiBuilder.CreateButton(row, name, title, accent, true, 24, russo, TextAlignmentOptions.MidlineLeft, out Image background, out UiRectGraphic border, out TMP_Text label);
            MenuUiBuilder.Stretch((RectTransform)button.transform);
            border.BorderWidth = 2f;
            background.raycastTarget = true;
            label.color = MenuTheme.Text;
            MenuUiBuilder.Stretch(label.rectTransform, 24f, 6f, 24f, 40f);
            MenuUiBuilder.AddShadow(label, new Vector2(0f, 2f), new Color(0.01f, 0.03f, 0.06f, 0.8f));

            TMP_Text descriptionLabel = MenuUiBuilder.CreateLabel(row, "Description", description, 13, MenuTheme.Muted, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(descriptionLabel.rectTransform, 24f, 44f, 24f, 28f);

            button.onClick.RemoveAllListeners();
            return button;
        }

        private static GameObject BuildFriendsDialog(Transform canvas, TMP_FontAsset russo, out Button backButton)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("FriendsDialog", canvas);
            MenuUiBuilder.Stretch(rootRect);

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", MenuTheme.DimOverlay, Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Centered(panelRect, 0f, 0f, 520f, 290f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(MenuTheme.PanelBackground, MenuTheme.Cyan, 2f);
            panel.raycastTarget = true;

            TMP_Text title = MenuUiBuilder.CreateLabel(panelRect, "Title", "ДРУЗЬЯ", 34, MenuTheme.Text, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 20f, 18f, 20f, 44f);

            TMP_Text message = MenuUiBuilder.CreateLabel(panelRect, "Message", MainMenuView.FriendsMessage, 18, MenuTheme.Muted, russo, TextAlignmentOptions.Center, true);
            MenuUiBuilder.TopLeftStretch(message.rectTransform, 36f, 88f, 36f, 62f);

            backButton = MenuUiBuilder.CreateButton(panelRect, "BackButton", "НАЗАД", MenuTheme.Cyan, true, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            RectTransform backRect = (RectTransform)backButton.transform;
            backRect.anchorMin = new Vector2(0f, 0f);
            backRect.anchorMax = new Vector2(1f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.offsetMin = new Vector2(32f, 26f);
            backRect.offsetMax = new Vector2(-32f, 78f);

            rootRect.gameObject.SetActive(false);
            return rootRect.gameObject;
        }

        private static GameObject BuildBenchmarkOverlay(Transform canvas, TMP_FontAsset russo, out TMP_Text statusLabel)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("BenchmarkOverlay", canvas);
            MenuUiBuilder.Stretch(rootRect);

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", new Color(0.003f, 0.009f, 0.017f, 0.86f), Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Centered(panelRect, 0f, 0f, 640f, 280f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(MenuTheme.PanelBackground, MenuTheme.Cyan, 2f);
            panel.raycastTarget = true;

            TMP_Text title = MenuUiBuilder.CreateLabel(panelRect, "Title", "БЕНЧМАРК", 36, MenuTheme.Gold, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 20f, 20f, 20f, 44f);
            MenuUiBuilder.AddOutline(title, MenuTheme.Navy, 0.16f);

            TMP_Text subtitle = MenuUiBuilder.CreateLabel(panelRect, "Subtitle", "ПРОЛЁТ КАМЕРЫ · 12 СЕК · СТРЕЛЬБА ИЗ ПП", 15, MenuTheme.Cyan, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(subtitle.rectTransform, 20f, 68f, 20f, 24f);

            statusLabel = MenuUiBuilder.CreateLabel(panelRect, "BenchmarkStatus", MainMenuView.BenchmarkWarmupText, 24, MenuTheme.Text, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(statusLabel.rectTransform, 20f, 112f, 20f, 44f);

            TMP_Text hint = MenuUiBuilder.CreateLabel(panelRect, "Hint", "Не закрывайте окно игры.", 14, MenuTheme.Muted, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(hint.rectTransform, 20f, 198f, 20f, 24f);

            rootRect.gameObject.SetActive(false);
            return rootRect.gameObject;
        }

        private static GameObject BuildBenchmarkResults(
            Transform canvas,
            TMP_FontAsset russo,
            out Button closeButton,
            out TMP_Text framesLabel,
            out GameObject statsContainer,
            out TMP_Text failedLabel,
            out TMP_Text statMax,
            out TMP_Text statMin,
            out TMP_Text statAvg,
            out TMP_Text statLow)
        {
            RectTransform rootRect = MenuUiBuilder.NewRect("BenchmarkResults", canvas);
            MenuUiBuilder.Stretch(rootRect);

            UiRectGraphic dim = MenuUiBuilder.CreateRect(rootRect, "Dim", new Color(0.003f, 0.009f, 0.017f, 0.82f), Color.clear, 0f, true);
            MenuUiBuilder.Stretch((RectTransform)dim.transform);

            RectTransform panelRect = MenuUiBuilder.NewRect("Panel", rootRect);
            MenuUiBuilder.Centered(panelRect, 0f, 0f, 680f, 600f);
            var panel = panelRect.gameObject.AddComponent<UiRectGraphic>();
            panel.Configure(MenuTheme.PanelBackground, MenuTheme.Gold, 2f);
            panel.raycastTarget = true;

            TMP_Text title = MenuUiBuilder.CreateLabel(panelRect, "Title", "РЕЗУЛЬТАТЫ БЕНЧМАРКА", 32, MenuTheme.Gold, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(title.rectTransform, 20f, 20f, 20f, 44f);
            MenuUiBuilder.AddOutline(title, MenuTheme.Navy, 0.16f);

            TMP_Text subtitle = MenuUiBuilder.CreateLabel(panelRect, "Subtitle", "ARENA FLIGHT · ДОП. МАНЕКЕНЫ · НЕПРЕРЫВНЫЙ ОГОНЬ", 14, MenuTheme.Cyan, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(subtitle.rectTransform, 20f, 68f, 20f, 24f);

            RectTransform statsRect = MenuUiBuilder.NewRect("StatsContainer", panelRect);
            MenuUiBuilder.TopLeftStretch(statsRect, 24f, 100f, 24f, 270f);

            statMax = BuildStatRow(statsRect, "StatMaxRow", "МАКС FPS", MenuTheme.Gold, 0, russo, "StatMaxValue");
            statMin = BuildStatRow(statsRect, "StatMinRow", "МИН FPS", MenuTheme.Danger, 1, russo, "StatMinValue");
            statAvg = BuildStatRow(statsRect, "StatAvgRow", "СРЕДНИЙ FPS", MenuTheme.Cyan, 2, russo, "StatAvgValue");
            statLow = BuildStatRow(statsRect, "StatLowRow", "0.1% LOW FPS", MenuTheme.LowFpsAccent, 3, russo, "StatLowValue");

            failedLabel = MenuUiBuilder.CreateLabel(statsRect, "BenchmarkFailedLabel", MainMenuView.BenchmarkFailedText, 26, MenuTheme.Danger, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.Stretch(failedLabel.rectTransform);
            failedLabel.gameObject.SetActive(false);

            framesLabel = MenuUiBuilder.CreateLabel(panelRect, "BenchmarkFrames", string.Empty, 15, MenuTheme.Muted, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.TopLeftStretch(framesLabel.rectTransform, 16f, 390f, 16f, 28f);

            closeButton = MenuUiBuilder.CreateButton(panelRect, "CloseButton", "ЗАКРЫТЬ", MenuTheme.Cyan, true, 19, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.TopLeftStretch((RectTransform)closeButton.transform, 24f, 516f, 24f, 54f);

            statsContainer = statsRect.gameObject;
            rootRect.gameObject.SetActive(false);
            return rootRect.gameObject;
        }

        private static TMP_Text BuildStatRow(
            Transform parent,
            string rowName,
            string title,
            Color accent,
            int index,
            TMP_FontAsset russo,
            string valueName)
        {
            RectTransform row = MenuUiBuilder.NewRect(rowName, parent);
            MenuUiBuilder.TopLeftStretch(row, 0f, index * 60f, 0f, 48f);

            TMP_Text nameLabel = MenuUiBuilder.CreateLabel(row, "Name", title, 18, MenuTheme.Muted, russo, TextAlignmentOptions.MidlineLeft);
            MenuUiBuilder.Stretch(nameLabel.rectTransform, 0f, 0f, 160f, 0f);

            TMP_Text value = MenuUiBuilder.CreateLabel(row, valueName, "--", 34, accent, russo, TextAlignmentOptions.MidlineRight);
            RectTransform valueRect = value.rectTransform;
            valueRect.anchorMin = new Vector2(1f, 0f);
            valueRect.anchorMax = new Vector2(1f, 1f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.anchoredPosition = Vector2.zero;
            valueRect.sizeDelta = new Vector2(160f, 0f);
            MenuUiBuilder.AddOutline(value, MenuTheme.Navy, 0.16f);
            return value;
        }
    }
}
