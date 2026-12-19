using System.Collections.Generic;
using QBLASTER.Core;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Builds Assets/_Project/Prefabs/UI/HudRoot.prefab: HUD Canvas (overlay, sorting 0, CanvasScaler
    /// 1280x720 match 0.5) + DeathOverlay Canvas (sorting 10, initially disabled), SafeArea fitters on
    /// both, LowHealthVignette, MobileControls, Crosshair, WeaponHotbar (8 slots), HealthBar,
    /// PerformanceOverlay and TeamSelect, wired into HudController.
    /// </summary>
    public static class Module7PrefabBuilder
    {
        public const string HudPrefabPath = "Assets/_Project/Prefabs/UI/HudRoot.prefab";
        public const string VignetteMaterialPath = "Assets/_Project/Art/Materials/UI/LowHealthVignette.mat";

        public static GameObject BuildHudPrefab()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Prefabs/UI");

            TMP_FontAsset russo = Module2PrefabBuilder.LoadFont("RussoOne");
            TMP_FontAsset lilita = Module2PrefabBuilder.LoadFont("LilitaOne");
            Material vignetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(VignetteMaterialPath);
            if (vignetteMaterial == null)
            {
                Module2ImportConfigurator.CreateVignetteMaterial();
                vignetteMaterial = AssetDatabase.LoadAssetAtPath<Material>(VignetteMaterialPath);
            }

            var root = new GameObject("HudRoot");

            // ---- HUD canvas (Screen Space Overlay, sorting 0, 1280x720 reference, match 0.5)
            RectTransform hudCanvasRect = CreateCanvas("HudCanvas", root.transform, 0, true, out Canvas hudCanvas);

            // Low health vignette sits behind the widgets and covers the full canvas.
            RectTransform vignetteRect = CreateFullStretch(hudCanvasRect, "LowHealthVignette");
            var vignette = vignetteRect.gameObject.AddComponent<LowHealthVignetteView>();
            vignette.Configure(vignetteMaterial);
            vignette.material = vignetteMaterial;
            vignette.color = Color.white;
            vignette.raycastTarget = false;

            // SafeArea wrapper for the interactive HUD content.
            RectTransform safeArea = CreateFullStretch(hudCanvasRect, "SafeArea");
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            // Mobile controls (bottom layer inside safe area) + its TMP labels.
            RectTransform mobileRect = CreateFullStretch(safeArea, "MobileControls");
            var mobileControls = mobileRect.gameObject.AddComponent<MobileControlsView>();
            mobileControls.raycastTarget = false;
            TMP_Text jumpLabel = CreateLabel("JumpLabel", mobileRect, "JUMP", 16, new Color(1f, 0.9f, 0.72f, 0.62f), russo, TextAlignmentOptions.Center);
            TMP_Text fireLabel = CreateLabel("FireLabel", mobileRect, "FIRE", 14, new Color(1f, 0.9f, 0.72f, 0.7f), russo, TextAlignmentOptions.Center);

            // Crosshair.
            RectTransform crosshairRect = CreateFullStretch(safeArea, "Crosshair");
            var crosshair = crosshairRect.gameObject.AddComponent<CrosshairView>();
            crosshair.raycastTarget = false;

            // Weapon hotbar + 8 slot widgets.
            RectTransform hotbarRect = NewRect("WeaponHotbar", safeArea);
            var hotbar = hotbarRect.gameObject.AddComponent<WeaponHotbarView>();
            HotbarSlotWidget[] slotWidgets = new HotbarSlotWidget[WeaponHotbarMath.SlotCount];
            for (int i = 0; i < WeaponHotbarMath.SlotCount; i++)
            {
                RectTransform slotRect = NewRect("Slot_" + i, hotbarRect);
                HotbarSlotWidget widget = BuildHotbarSlot(slotRect, i, russo, out UiRectGraphic background, out RawImage icon, out TMP_Text ammo);
                slotWidgets[i] = widget;
            }

            // Health bar (270x56 at 20,20 inside SafeArea).
            RectTransform healthBarRect = NewRect("HealthBar", safeArea);
            SetTopLeft(healthBarRect, new Vector2(20f, 20f), new Vector2(HealthBarView.PanelWidth, HealthBarView.PanelHeight));
            var healthBar = healthBarRect.gameObject.AddComponent<HealthBarView>();
            healthBar.raycastTarget = false;
            TMP_Text healthHeader = CreateLabel("Header", healthBarRect, "HP", 19, HealthBarView.HeaderColor, russo, TextAlignmentOptions.MidlineLeft);
            TMP_Text healthValue = CreateLabel("Value", healthBarRect, "100 / 100", 19, HealthBarView.ValueColor, russo, TextAlignmentOptions.MidlineRight);
            SetTopLeft(healthHeader.rectTransform, new Vector2(12f, 6f), new Vector2(110f, 22f));
            SetTopLeft(healthValue.rectTransform, new Vector2(HealthBarView.PanelWidth - 12f - 160f, 6f), new Vector2(160f, 22f));
            healthBar.Configure(healthHeader, healthValue);

            // Performance overlay (20,84 inside SafeArea, width 330) + three line labels.
            RectTransform perfRect = NewRect("PerformanceOverlay", safeArea);
            var performanceOverlay = perfRect.gameObject.AddComponent<PerformanceOverlayView>();
            performanceOverlay.raycastTarget = false;
            TMP_Text fpsLine = CreateLabel("FpsLine", perfRect, string.Empty, PerformanceOverlayView.FontSize, PerformanceOverlayView.TextColor, russo, TextAlignmentOptions.MidlineLeft);
            TMP_Text polygonsLine = CreateLabel("PolygonsLine", perfRect, string.Empty, PerformanceOverlayView.FontSize, PerformanceOverlayView.TextColor, russo, TextAlignmentOptions.MidlineLeft);
            TMP_Text objectsLine = CreateLabel("ObjectsLine", perfRect, string.Empty, PerformanceOverlayView.FontSize, PerformanceOverlayView.TextColor, russo, TextAlignmentOptions.MidlineLeft);
            performanceOverlay.Configure(fpsLine, polygonsLine, objectsLine);
            SetTopLeft(perfRect, new Vector2(PerformanceOverlayView.PanelLeft, PerformanceOverlayView.PanelTop), new Vector2(PerformanceOverlayView.PanelWidth, 80f));

            // Team select overlay: full canvas (not clipped by safe area), last sibling => on top.
            RectTransform teamSelectRect = CreateFullStretch(hudCanvasRect, "TeamSelect");
            var teamSelect = teamSelectRect.gameObject.AddComponent<TeamSelectView>();
            teamSelect.raycastTarget = false;
            TMP_Text titleLabel = CreateLabel("Title", teamSelectRect, TeamSelectView.TitleTextValue, 44, TeamSelectView.TitleColor, russo, TextAlignmentOptions.Center);
            TMP_Text subtitleLabel = CreateLabel("Subtitle", teamSelectRect, TeamSelectView.SubtitleTextValue, 16, TeamSelectView.SubtitleColor, russo, TextAlignmentOptions.Center);
            TMP_Text blueLabel = CreateLabel("BlueLabel", teamSelectRect, "BLUE", 32, TeamSelectView.ButtonTextColor, russo, TextAlignmentOptions.Center);
            TMP_Text redLabel = CreateLabel("RedLabel", teamSelectRect, "RED", 32, TeamSelectView.ButtonTextColor, russo, TextAlignmentOptions.Center);
            TMP_Text hintLabel = CreateLabel("Hint", teamSelectRect, TeamSelectView.HintTextValue, 14, TeamSelectView.HintColor, russo, TextAlignmentOptions.Center);
            teamSelect.Configure(titleLabel, subtitleLabel, blueLabel, redLabel, hintLabel);

            // ---- DeathOverlay canvas (sorting 10, initially disabled)
            RectTransform deathCanvasRect = CreateCanvas("DeathOverlay", root.transform, 10, false, out Canvas deathCanvas);
            RectTransform deathSafeArea = CreateFullStretch(deathCanvasRect, "SafeArea");
            deathSafeArea.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform deathTimerRect = CreateFullStretch(deathSafeArea, "DeathTimer");
            var deathTimer = deathTimerRect.gameObject.AddComponent<DeathTimerView>();
            deathTimer.raycastTarget = false;
            TMP_Text deathTitle = CreateLabel("Title", deathTimerRect, DeathTimerView.TitleTextValue, DeathTimerView.TitleFontSize, DeathTimerView.TitleColor, russo, TextAlignmentOptions.Center);
            TMP_Text deathNumber = CreateLabel("Number", deathTimerRect, "5", DeathTimerView.NumberFontSize, DeathTimerView.NumberColor, lilita, TextAlignmentOptions.Center);
            deathTimer.Configure(deathTitle, deathNumber);

            // ---- wiring
            mobileControls.Configure(null, new[] { hotbarRect, teamSelectRect }, jumpLabel, fireLabel);
            hotbar.Configure(slotWidgets, teamSelect);
            hotbar.ApplyLayout(new Vector2(1280f, 720f));

            var controller = root.AddComponent<HudController>();
            controller.Configure(hudCanvas, deathCanvas, crosshair, healthBar, hotbar, mobileControls, vignette, performanceOverlay, deathTimer, teamSelect);

            GameObject prefab = Module2PrefabBuilder.SavePrefab(root, HudPrefabPath);
            if (prefab != null)
            {
                Debug.Log("[QBLASTER] Module 7 HUD prefab built: " + HudPrefabPath);
            }

            return prefab;
        }

        private static RectTransform CreateCanvas(string name, Transform parent, int sortingOrder, bool enabled, out Canvas canvas)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;
            canvas.enabled = enabled;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(GameConstants.ReferenceWidth, GameConstants.ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            rect.localScale = Vector3.one;
            return rect;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static RectTransform CreateFullStretch(Transform parent, string name)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        public static void SetTopLeft(RectTransform rect, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rect.sizeDelta = size;
        }

        public static TMP_Text CreateLabel(
            string name,
            Transform parent,
            string text,
            int fontSize,
            Color color,
            TMP_FontAsset font,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var label = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                label.font = font;
            }

            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.richText = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.margin = Vector4.zero;
            return label;
        }

        private static HotbarSlotWidget BuildHotbarSlot(RectTransform slotRect, int index, TMP_FontAsset font, out UiRectGraphic background, out RawImage icon, out TMP_Text ammo)
        {
            slotRect.anchorMin = new Vector2(0f, 1f);
            slotRect.anchorMax = new Vector2(0f, 1f);
            slotRect.pivot = new Vector2(0f, 1f);
            slotRect.sizeDelta = new Vector2(64f, 84f);

            RectTransform backgroundRect = CreateFullStretch(slotRect, "Background");
            background = backgroundRect.gameObject.AddComponent<UiRectGraphic>();
            background.raycastTarget = false;
            background.Configure(new Color(0.012f, 0.016f, 0.025f, 0.24f), Color.clear, 0f, 1f);

            RectTransform iconRect = NewRect("Icon", slotRect);
            icon = iconRect.gameObject.AddComponent<RawImage>();
            icon.raycastTarget = false;
            icon.color = new Color(0.13f, 0.15f, 0.19f, 1f);
            icon.enabled = false;

            ammo = CreateLabel("Ammo", slotRect, "—", 14, new Color(0.3f, 0.34f, 0.38f, 0.7f), font, TextAlignmentOptions.Center);

            var widget = slotRect.gameObject.AddComponent<HotbarSlotWidget>();
            widget.Configure(background, icon, ammo);
            return widget;
        }
    }
}
