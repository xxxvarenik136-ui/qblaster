using System.Linq;
using NUnit.Framework;
using QBLASTER.Core;
using QBLASTER.EditorTools;
using QBLASTER.Player;
using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace QBLASTER.Tests
{
    /// <summary>
    /// EditMode checks for Module 7: HUD/control constants and responsive layout math, the HudRoot
    /// prefab (two canvases, scaler, safe area, crosshair, health bar, hotbar slots, mobile controls,
    /// team select, death timer, vignette, performance overlay, HudController wiring) and Module7Debug.
    /// </summary>
    public sealed class Module7Tests
    {
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/HudRoot.prefab";
        private const string DebugScenePath = "Assets/_Project/Scenes/Dev/Module7Debug.unity";

        private static void AssertColor(Color expected, Color actual, float tolerance = 1e-4f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "b");
            Assert.AreEqual(expected.a, actual.a, tolerance, "a");
        }

        // ------------------------------------------------------------ pure math/constants

        [Test]
        public void Crosshair_AndHealthBar_ConstantsMatchGodot()
        {
            Assert.AreEqual(0.2f, CrosshairView.HitMarkerTime, 1e-6f);
            Assert.AreEqual(0.03f, CrosshairView.HeadshotTime, 1e-6f);
            Assert.AreEqual(1.8f, CrosshairView.DotRadius, 1e-6f);
            Assert.AreEqual(7f, CrosshairView.DefaultGap, 1e-6f);
            Assert.AreEqual(7f, CrosshairView.DefaultLength, 1e-6f);
            Assert.AreEqual(2f, CrosshairView.DefaultThickness, 1e-6f);
            AssertColor(new Color(0.85f, 0.98f, 1f, 0.8f), CrosshairView.DefaultBaseColor);
            AssertColor(new Color(0.58f, 0.03f, 0.02f, 0.98f), CrosshairView.HeadshotColor);
            Assert.AreEqual(16f, CrosshairView.HitMarkerInner(7f, 7f), 1e-5f);
            Assert.AreEqual(24.75f, CrosshairView.HitMarkerOuter(7f, 7f), 1e-5f);

            Assert.AreEqual(270f, HealthBarView.PanelWidth, 1e-5f);
            Assert.AreEqual(56f, HealthBarView.PanelHeight, 1e-5f);
            Assert.AreEqual(11f, HealthBarView.BarHeight, 0f);
            AssertColor(new Color(0.012f, 0.025f, 0.045f, 0.62f), HealthBarView.PanelBackground);
            AssertColor(new Color(0.25f, 0.62f, 1f, 1f), HealthBarView.BlueColor);
            AssertColor(new Color(1f, 0.32f, 0.22f, 1f), HealthBarView.RedColor);
            AssertColor(new Color(0.35f, 0.95f, 0.45f, 1f), HealthBarView.HighColor);
            AssertColor(new Color(1f, 0.78f, 0.2f, 1f), HealthBarView.MidColor);
            AssertColor(new Color(1f, 0.28f, 0.2f, 1f), HealthBarView.LowColor);
            Assert.AreEqual("ВОЗРОЖДЕНИЕ  5.0", HealthBarView.FormatCountdown(5f));
            Assert.AreEqual("ВОЗРОЖДЕНИЕ  2.4", HealthBarView.FormatCountdown(2.44f));
            Assert.AreEqual("ВОЗРОЖДЕНИЕ  0.0", HealthBarView.FormatCountdown(-1f));
        }

        [Test]
        public void HotbarLayout_MatchesGodotFormulasAcrossAspectRatios()
        {
            HotbarLayout layout = WeaponHotbarMath.Compute(1280f, 720f);
            Assert.AreEqual(96f, layout.IconSize, 1e-4f);
            Assert.AreEqual(5.76f, layout.SlotGap, 1e-4f);
            Assert.AreEqual(23.04f, layout.AmmoHeight, 1e-4f);
            Assert.AreEqual(271.2f, layout.RowLeft, 1e-4f);
            Assert.AreEqual(564.96f, layout.RowTop, 1e-4f);
            Assert.AreEqual(808.32f, layout.RowWidth, 1e-4f);
            Assert.AreEqual(119.04f, layout.RowHeight, 1e-4f);
            Assert.AreEqual(20f, layout.AmmoFontSize, 1e-4f);
            Assert.AreEqual(101.76f, layout.Stride, 1e-4f);
            Assert.AreEqual(8, WeaponHotbarMath.SlotCount);

            // Narrow 4:3 screen: icon size is clamped to the 34 px minimum when space is tight.
            HotbarLayout narrow = WeaponHotbarMath.Compute(640f, 480f);
            Assert.GreaterOrEqual(narrow.IconSize, 34f);
            Assert.LessOrEqual(narrow.IconSize, 96f);
            Assert.GreaterOrEqual(narrow.AmmoHeight, 18f);
            Assert.LessOrEqual(narrow.AmmoHeight, 26f);
            Assert.GreaterOrEqual(narrow.SlotGap, 4f);
            Assert.LessOrEqual(narrow.SlotGap, 8f);

            // Ultrawide 20:9-ish: icon size caps at 96.
            HotbarLayout wide = WeaponHotbarMath.Compute(1600f, 720f);
            Assert.AreEqual(96f, wide.IconSize, 1e-4f);
            Assert.Greater(wide.RowLeft, 0f);
            Assert.Less(wide.RowLeft + wide.RowWidth, 1600f);
        }

        [Test]
        public void MobileControlsLayout_MatchesGodotFormulasAndSavedOverrides()
        {
            MobileControlsMetrics m = MobileControlsMath.Compute(1280f, 720f, null);
            Assert.AreEqual(111.6f, m.JoystickRadius, 1e-4f);
            Assert.AreEqual(46.872f, m.KnobRadius, 1e-4f);
            Assert.AreEqual(68.4f, m.JumpRadius, 1e-4f);
            Assert.AreEqual(61.2f, m.FireRadius, 1e-4f);
            Assert.AreEqual(36f, m.Margin, 1e-4f);
            Assert.AreEqual(147.6f, m.JoystickCenter.x, 1e-4f);
            Assert.AreEqual(572.4f, m.JoystickCenter.y, 1e-4f);
            Assert.AreEqual(1175.6f, m.JumpCenter.x, 1e-4f);
            Assert.AreEqual(615.6f, m.JumpCenter.y, 1e-4f);
            Assert.AreEqual(1175.6f, m.FireCenter.x, 1e-4f);
            Assert.AreEqual(508.5f, m.FireCenter.y, 1e-4f);
            Assert.Less(m.FireCenter.y, m.JumpCenter.y, "FIRE sits above JUMP");

            // Saved normalized position overrides the default and clamps to radius+8.
            MobileControlsMetrics saved = MobileControlsMath.Compute(1280f, 720f, id =>
                id == MobileControlIds.Jump ? new Vector2(0.5f, 0.5f) : new Vector2(-1f, -1f));
            Assert.AreEqual(new Vector2(640f, 360f), saved.JumpCenter);
            Assert.AreEqual(m.JoystickCenter, saved.JoystickCenter);

            Vector2 clamped = MobileControlsMath.ResolveCenter(MobileControlIds.Jump, new Vector2(9f, 9f), new Vector2(0.01f, 0.99f), new Vector2(1280f, 720f), 68.4f);
            Assert.AreEqual(68.4f + 8f, clamped.x, 1e-4f);
            Assert.AreEqual(720f - 68.4f - 8f, clamped.y, 1e-4f);

            // Tiny viewport falls back to the viewport half-size.
            Vector2 tiny = MobileControlsMath.ResolveCenter(MobileControlIds.Joystick, Vector2.zero, Vector2.one, new Vector2(100f, 100f), 78f);
            Assert.AreEqual(new Vector2(50f, 50f), tiny);

            // Deadzone + 0.82*radius clamp.
            Vector2 knob = MobileControlsMath.ResolveJoystick(new Vector2(100f, 0f), 100f, out Vector2 knobOffset, out Vector2 value);
            Assert.AreEqual(82f, knob.x, 1e-4f);
            Assert.AreEqual(82f, knobOffset.x, 1e-4f);
            Assert.AreEqual(1f, value.x, 1e-4f);
            Vector2 deadKnob = MobileControlsMath.ResolveJoystick(new Vector2(8f, 0f), 100f, out Vector2 deadKnobOffset, out Vector2 deadValue);
            Assert.AreEqual(8f, deadKnob.x, 1e-4f);
            Assert.AreEqual(8f, deadKnobOffset.x, 1e-4f);
            Assert.AreEqual(Vector2.zero, deadValue, "raw length 0.1 is inside the 0.12 deadzone");
            MobileControlsMath.ResolveJoystick(new Vector2(16.4f, 0f), 100f, out _, out Vector2 analog);
            Assert.AreEqual((0.2f - 0.12f) / 0.88f, analog.x, 1e-4f);

            // Screen Y is top-left (down = +Y); pushing the stick up must produce forward (+Y) movement.
            MobileControlsMath.ResolveJoystick(new Vector2(0f, -100f), 100f, out Vector2 upKnobOffset, out Vector2 upValue);
            Assert.AreEqual(-82f, upKnobOffset.y, 1e-4f, "knob follows the finger upward");
            Assert.AreEqual(1f, upValue.y, 1e-4f, "stick up = forward (+Y)");
            Vector3 upWish = PlayerMovementMath.ComputeWishVelocity(Vector3.right, Vector3.forward, upValue, PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            Assert.Greater(upWish.z, 6f, "stick up walks forward along +Z");
            MobileControlsMath.ResolveJoystick(new Vector2(0f, 82f), 100f, out _, out Vector2 downValue);
            Assert.AreEqual(-1f, downValue.y, 1e-4f, "stick down = backward (-Y)");
            Vector3 downWish = PlayerMovementMath.ComputeWishVelocity(Vector3.right, Vector3.forward, downValue, PlayerTuning.RunSpeed, PlayerTuning.BackwardSpeedMultiplier);
            Assert.Less(downWish.z, -3f, "stick down walks backward along -Z");

            Assert.AreEqual(MobileControlIds.Joystick, MobileControlsMath.ControlAt(m.JoystickCenter, m));
            Assert.AreEqual(MobileControlIds.Jump, MobileControlsMath.ControlAt(m.JumpCenter, m));
            Assert.AreEqual(MobileControlIds.Fire, MobileControlsMath.ControlAt(m.FireCenter + new Vector2(0f, -30f), m));
            Assert.AreEqual(string.Empty, MobileControlsMath.ControlAt(new Vector2(640f, 200f), m));
        }

        [Test]
        public void TeamSelect_DeathTimer_PerformanceOverlay_Vignette_Math()
        {
            TeamSelectLayout layout = TeamSelectMath.Compute(1280f, 720f);
            Assert.AreEqual(358.4f, layout.ButtonWidth, 1e-4f);
            Assert.AreEqual(172.8f, layout.ButtonHeight, 1e-4f);
            Assert.AreEqual(51.2f, layout.Gap, 1e-4f);
            Assert.AreEqual(345.6f, layout.Top, 1e-4f);
            Assert.AreEqual(256f, layout.LeftX, 1e-4f);
            Assert.AreEqual(435.2f, layout.BlueButton.center.x, 1e-3f);
            Assert.AreEqual(844.8f, layout.RedButton.center.x, 1e-3f);
            Assert.AreEqual(54, layout.TitleSize);
            Assert.AreEqual(18, layout.SubtitleSize);
            Assert.AreEqual(16, layout.HintSize);
            Assert.AreEqual(52, layout.ButtonFontSize);

            Rect panel = DeathTimerView.ComputePanelTopLeft(1280f, 720f);
            Assert.AreEqual(450f, panel.x, 1e-4f);
            Assert.AreEqual(518.4f, panel.y, 1e-4f);
            Assert.AreEqual(380f, panel.width, 1e-4f);
            Assert.AreEqual(132f, panel.height, 1e-4f);

            Assert.AreEqual("0", PerformanceOverlayView.FormatNumber(0));
            Assert.AreEqual("999", PerformanceOverlayView.FormatNumber(999));
            Assert.AreEqual("1 000", PerformanceOverlayView.FormatNumber(1000));
            Assert.AreEqual("1 234 567", PerformanceOverlayView.FormatNumber(1234567));
            Assert.AreEqual("-1 234", PerformanceOverlayView.FormatNumber(-1234));
            Assert.AreEqual(330f, PerformanceOverlayView.PanelWidth, 0f);
            Assert.AreEqual(22f, PerformanceOverlayView.LineHeight, 0f);

            Assert.AreEqual(0f, LowHealthVignetteView.ComputeStrength(51), 1e-6f);
            Assert.AreEqual(0f, LowHealthVignetteView.ComputeIntensity(51), 1e-6f);
            Assert.AreEqual(0f, LowHealthVignetteView.ComputeIntensity(0), 1e-6f);
            Assert.AreEqual(0f, LowHealthVignetteView.ComputeStrength(50), 1e-6f);
            Assert.AreEqual(0.09f, LowHealthVignetteView.ComputeIntensity(50), 1e-5f);
            Assert.AreEqual(25f / 49f, LowHealthVignetteView.ComputeStrength(25), 1e-5f);
            Assert.AreEqual(0.09f + 0.73f * (25f / 49f), LowHealthVignetteView.ComputeIntensity(25), 1e-4f);
            Assert.AreEqual(0.82f, LowHealthVignetteView.ComputeIntensity(1), 1e-5f);

            Vector2 anchorMin = SafeAreaFitter.ComputeAnchorMin(new Rect(40f, 0f, 1200f, 720f), new Vector2(1280f, 720f));
            Vector2 anchorMax = SafeAreaFitter.ComputeAnchorMax(new Rect(40f, 0f, 1200f, 720f), new Vector2(1280f, 720f));
            Assert.AreEqual(40f / 1280f, anchorMin.x, 1e-5f);
            Assert.AreEqual(0f, anchorMin.y, 1e-5f);
            Assert.AreEqual(1240f / 1280f, anchorMax.x, 1e-5f);
            Assert.AreEqual(1f, anchorMax.y, 1e-5f);
        }

        // ------------------------------------------------------------ prefab structure

        [Test]
        public void HudRootPrefab_ContainsCanvasesSafeAreaAndAllWidgets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            Assert.IsNotNull(prefab, "HudRoot.prefab missing");

            Canvas[] canvases = prefab.GetComponentsInChildren<Canvas>(true);
            Canvas hudCanvas = canvases.FirstOrDefault(c => c.name == "HudCanvas");
            Canvas deathCanvas = canvases.FirstOrDefault(c => c.name == "DeathOverlay");
            Assert.IsNotNull(hudCanvas);
            Assert.IsNotNull(deathCanvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, hudCanvas.renderMode);
            Assert.AreEqual(0, hudCanvas.sortingOrder);
            Assert.IsTrue(hudCanvas.enabled);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, deathCanvas.renderMode);
            Assert.AreEqual(10, deathCanvas.sortingOrder);
            Assert.IsFalse(deathCanvas.enabled, "DeathOverlay is hidden until the player dies");

            foreach (Canvas canvas in new[] { hudCanvas, deathCanvas })
            {
                var scaler = canvas.GetComponent<CanvasScaler>();
                Assert.IsNotNull(scaler);
                Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
                Assert.AreEqual(new Vector2(1280f, 720f), scaler.referenceResolution);
                Assert.AreEqual(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, scaler.screenMatchMode);
                Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 1e-5f);
                Assert.IsNotNull(canvas.transform.Find("SafeArea"), canvas.name + " needs a SafeArea child");
                Assert.IsNotNull(canvas.transform.Find("SafeArea").GetComponent<SafeAreaFitter>(), canvas.name + " SafeArea needs SafeAreaFitter");
            }

            // Crosshair.
            CrosshairView crosshair = prefab.GetComponentInChildren<CrosshairView>(true);
            Assert.IsNotNull(crosshair);
            Assert.IsFalse(crosshair.raycastTarget);
            Assert.IsNotNull(prefab.GetComponentInChildren<HealthBarView>(true));

            // Health bar: 270x56 at (20,20), header/value labels present.
            RectTransform healthRect = prefab.GetComponentsInChildren<Transform>(true)
                .Select(t => t.name == "HealthBar" ? t as RectTransform : null)
                .FirstOrDefault(r => r != null);
            Assert.IsNotNull(healthRect);
            Assert.AreEqual(new Vector2(270f, 56f), healthRect.sizeDelta);
            Assert.AreEqual(new Vector2(0f, 1f), healthRect.anchorMin);
            Assert.AreEqual(new Vector2(0f, 1f), healthRect.anchorMax);
            Assert.AreEqual(new Vector2(20f, -20f), healthRect.anchoredPosition);
            HealthBarView healthBar = healthRect.GetComponent<HealthBarView>();
            Assert.IsNotNull(healthBar);
            Assert.IsFalse(healthBar.raycastTarget);
            Assert.IsNotNull(healthBar.HeaderLabel);
            Assert.IsNotNull(healthBar.ValueLabel);
            Assert.AreEqual("HP", healthBar.HeaderLabel.text);
            Assert.AreEqual("100 / 100", healthBar.ValueLabel.text);

            // Hotbar: 8 slots with background/icon/ammo + initial 1280x720 layout.
            WeaponHotbarView hotbar = prefab.GetComponentInChildren<WeaponHotbarView>(true);
            Assert.IsNotNull(hotbar);
            Assert.AreEqual(8, hotbar.SlotCount);
            for (int i = 0; i < 8; i++)
            {
                HotbarSlotWidget slot = hotbar.GetSlotWidget(i);
                Assert.IsNotNull(slot, "slot " + i);
                Assert.AreEqual("Slot_" + i, slot.name);
                Assert.IsNotNull(slot.Background);
                Assert.IsNotNull(slot.Icon);
                Assert.IsNotNull(slot.AmmoLabel);
                Assert.AreEqual("—", slot.AmmoText);
                Assert.IsFalse(slot.Icon.raycastTarget);
            }

            HotbarLayout layout = WeaponHotbarMath.Compute(1280f, 720f);
            RectTransform hotbarRect = (RectTransform)hotbar.transform;
            Assert.AreEqual(new Vector2(layout.RowLeft, -layout.RowTop), hotbarRect.anchoredPosition);
            Assert.AreEqual(new Vector2(layout.RowWidth, layout.RowHeight), hotbarRect.sizeDelta);
            HotbarSlotWidget slot7 = hotbar.GetSlotWidget(7);
            Assert.AreEqual(7f * layout.Stride, ((RectTransform)slot7.transform).anchoredPosition.x, 1e-3f);
            Assert.AreEqual(layout.IconSize, ((RectTransform)slot7.transform).sizeDelta.x, 1e-3f);

            // Mobile controls.
            MobileControlsView mobile = prefab.GetComponentInChildren<MobileControlsView>(true);
            Assert.IsNotNull(mobile);
            Assert.IsFalse(mobile.raycastTarget);
            Assert.IsNotNull(mobile.JumpLabel);
            Assert.IsNotNull(mobile.FireLabel);
            Assert.AreEqual("JUMP", mobile.JumpLabel.text);
            Assert.AreEqual("FIRE", mobile.FireLabel.text);
            var mobileSerialized = new SerializedObject(mobile);
            SerializedProperty blockers = mobileSerialized.FindProperty("uiBlockers");
            Assert.AreEqual(2, blockers.arraySize, "hotbar + team select blockers");
            Assert.IsNotNull(blockers.GetArrayElementAtIndex(0).objectReferenceValue);
            Assert.IsNotNull(blockers.GetArrayElementAtIndex(1).objectReferenceValue);

            // Team select.
            TeamSelectView teamSelect = prefab.GetComponentInChildren<TeamSelectView>(true);
            Assert.IsNotNull(teamSelect);
            Assert.IsFalse(teamSelect.raycastTarget);
            Assert.AreEqual(TeamSelectView.TitleTextValue, teamSelect.TitleText);
            Assert.AreEqual(TeamSelectView.SubtitleTextValue, teamSelect.SubtitleText);
            Assert.AreEqual(TeamSelectView.HintTextValue, teamSelect.HintText);
            Assert.AreEqual("BLUE", teamSelect.BlueLabel.text);
            Assert.AreEqual("RED", teamSelect.RedLabel.text);
            Assert.IsTrue(teamSelect.gameObject.activeSelf);

            // Vignette.
            LowHealthVignetteView vignette = prefab.GetComponentInChildren<LowHealthVignetteView>(true);
            Assert.IsNotNull(vignette);
            Assert.IsFalse(vignette.raycastTarget);
            var vignetteSerialized = new SerializedObject(vignette);
            Material vignetteMaterial = vignetteSerialized.FindProperty("vignetteMaterial").objectReferenceValue as Material;
            Assert.IsNotNull(vignetteMaterial, "LowHealthVignette material reference");
            Assert.AreEqual("LowHealthVignette", vignetteMaterial.name);
            Assert.AreEqual("QBLASTER/UI/LowHealthVignette", vignetteMaterial.shader.name);
            AssertColor(new Color(0.72f, 0.015f, 0.01f, 1f), vignetteMaterial.GetColor("_TintColor"));

            // Performance overlay.
            PerformanceOverlayView perf = prefab.GetComponentInChildren<PerformanceOverlayView>(true);
            Assert.IsNotNull(perf);
            Assert.IsFalse(perf.raycastTarget);
            SerializedObject perfSerialized = new SerializedObject(perf);
            Assert.IsNotNull(perfSerialized.FindProperty("fpsLabel").objectReferenceValue);
            Assert.IsNotNull(perfSerialized.FindProperty("polygonsLabel").objectReferenceValue);
            Assert.IsNotNull(perfSerialized.FindProperty("objectsLabel").objectReferenceValue);

            // Death timer.
            DeathTimerView deathTimer = prefab.GetComponentInChildren<DeathTimerView>(true);
            Assert.IsNotNull(deathTimer);
            Assert.IsFalse(deathTimer.raycastTarget);
            Assert.AreEqual(DeathTimerView.TitleTextValue, deathTimer.TitleText);
            Assert.AreEqual("5", deathTimer.NumberText);
            Assert.IsNotNull(deathTimer.TitleLabel);
            Assert.IsNotNull(deathTimer.NumberLabel);

            // HudController wiring.
            HudController controller = prefab.GetComponent<HudController>();
            Assert.IsNotNull(controller);
            Assert.AreSame(hudCanvas, controller.HudCanvas);
            Assert.AreSame(deathCanvas, controller.DeathOverlayCanvas);
            Assert.AreSame(crosshair, controller.Crosshair);
            Assert.AreSame(healthBar, controller.HealthBar);
            Assert.AreSame(hotbar, controller.Hotbar);
            Assert.AreSame(mobile, controller.MobileControls);
            Assert.AreSame(vignette, controller.Vignette);
            Assert.AreSame(perf, controller.PerformanceOverlay);
            Assert.AreSame(deathTimer, controller.DeathTimer);
            Assert.AreSame(teamSelect, controller.TeamSelect);
            Assert.IsNull(controller.Player, "player is wired per scene or via Bind");

            Assert.IsNull(prefab.GetComponentInChildren<QBLASTER.Dev.Module45DebugHud>(true), "Module 7 HUD is not the temporary 4-5 debug HUD");
            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponent<Canvas>() != null)
                {
                    // Canvas root RectTransforms are driven by CanvasScaler on load (prefab asset stores 0, runtime 1/scaleFactor).
                    continue;
                }

                Assert.Greater(t.localScale.x, 0f, t.name + " scale.x");
                Assert.Greater(t.localScale.y, 0f, t.name + " scale.y");
                Assert.Greater(t.localScale.z, 0f, t.name + " scale.z");
            }
        }

        // ------------------------------------------------------------ debug scene

        [Test]
        public void Module7DebugScene_HasPlayerHudTeamSelectAndFlow()
        {
            Assert.IsTrue(System.IO.File.Exists(DebugScenePath));
            Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == DebugScenePath && s.enabled), "Module7Debug is excluded from the final player build");
            Assert.IsTrue(System.IO.File.Exists("Assets/_Project/Scenes/Dev/Module45Debug.unity"), "legacy Module45Debug scene asset is kept");
            Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == "Assets/_Project/Scenes/Dev/Module45Debug.unity" && s.enabled), "legacy Module45Debug is excluded from the final player build");

            bool openedHere = false;
            Scene scene = SceneManager.GetSceneByPath(DebugScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(DebugScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }

            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Transform root = roots.Select(r => r.transform).FirstOrDefault(t => t.name == "Module7Debug");
                Assert.IsNotNull(root);
                var player = roots.SelectMany(r => r.GetComponentsInChildren<QBLASTER.Player.PlayerController>(true)).FirstOrDefault();
                var manager = roots.SelectMany(r => r.GetComponentsInChildren<QBLASTER.Level.MannequinManager>(true)).FirstOrDefault();
                var wallGun = roots.SelectMany(r => r.GetComponentsInChildren<QBLASTER.Level.WallGun>(true)).FirstOrDefault();
                var hud = roots.SelectMany(r => r.GetComponentsInChildren<HudController>(true)).FirstOrDefault();
                var flow = roots.SelectMany(r => r.GetComponentsInChildren<QBLASTER.Dev.Module7DebugFlow>(true)).FirstOrDefault();
                Assert.IsNotNull(player);
                Assert.IsNotNull(manager);
                Assert.IsNotNull(wallGun);
                Assert.IsNotNull(hud);
                Assert.IsNotNull(flow);
                Assert.AreEqual(new Vector3(0f, 0f, -6f), player.transform.position);
                Assert.AreSame(player, hud.Player, "HudController's serialized player");
                Assert.IsTrue(hud.HudCanvas.enabled);
                Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
                Assert.IsTrue(hud.TeamSelect.gameObject.activeSelf, "TeamSelect is visible at the start");
                Assert.IsTrue(player.VisualRoot.gameObject.activeSelf, "player visual is not hidden in the saved scene");
                Assert.IsTrue(player.CharacterController.enabled, "player collider is enabled in the saved scene (flow disables it in Start)");
                Assert.AreEqual(8, roots.SelectMany(r => r.GetComponentsInChildren<QBLASTER.Combat.ArsenalTarget>(true)).Count());
                Assert.IsNotNull(root.Find("Pedestal_Empty"));
                Assert.IsNotNull(root.Find("WeaponPickup_A"));
                Assert.IsNotNull(root.Find("WeaponPickup_C"));
                Assert.IsNotNull(root.Find("CameraCeiling"));
                Assert.AreEqual(GameLayers.CameraBlocker, root.Find("CameraCeiling").gameObject.layer);

                var flowSerialized = new SerializedObject(flow);
                Assert.AreSame(player, flowSerialized.FindProperty("player").objectReferenceValue);
                Assert.AreSame(manager, flowSerialized.FindProperty("mannequinManager").objectReferenceValue);
                Assert.AreSame(hud.HealthBar, flowSerialized.FindProperty("healthBar").objectReferenceValue);
                Assert.AreSame(hud.MobileControls, flowSerialized.FindProperty("mobileControls").objectReferenceValue);
                Assert.AreSame(hud.TeamSelect, flowSerialized.FindProperty("teamSelect").objectReferenceValue);
                Assert.AreSame(hud.Hotbar, flowSerialized.FindProperty("hotbar").objectReferenceValue);

                int listeners = roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(l => l.enabled);
                Assert.AreEqual(1, listeners, "exactly one active AudioListener in Module7Debug");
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
