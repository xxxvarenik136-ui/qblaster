using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using QBLASTER.Weapons;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using PlayerInput = QBLASTER.Player.PlayerInput;
using SettingsService = QBLASTER.Settings.SettingsService;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 7: crosshair settings/hit/headshot timers, health bar thresholds and
    /// single-source respawn countdown, death timer, hotbar states/baked icons/click selection, team
    /// select single-choice + raw mouse, vignette thresholds, performance overlay visibility/formatting,
    /// HudController death/respawn canvas switching, mobile multi-touch (3 fingers, FIRE+drag, deadzone,
    /// UI blockers, disabled state and saved/override positions).
    /// </summary>
    public sealed class Module7PlayModeTests
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Player.prefab";
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/HudRoot.prefab";
        private const string TestSceneName = "Module7PlayModeTestScene";

        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private Scene _testScene;
        private SettingsService _settings;
        private float _originalLookSensitivity;
        private float _originalCrosshairLength;
        private float _originalCrosshairThickness;
        private float _originalCrosshairGap;
        private Color _originalCrosshairColor;
        private bool _originalShowFps;
        private bool _originalDevPolygons;
        private bool _originalDevObjects;
        private Dictionary<string, Vector2> _originalControls;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            if (!GameServices.IsReady)
            {
                GameServices.EnsureInitialized();
            }

            _settings = GameServices.IsReady ? GameServices.Settings : SettingsService.Instance;
            Assert.IsNotNull(_settings, "SettingsService must exist");
            _originalLookSensitivity = _settings.LookSensitivity;
            _originalCrosshairLength = _settings.CrosshairLength;
            _originalCrosshairThickness = _settings.CrosshairThickness;
            _originalCrosshairGap = _settings.CrosshairGap;
            _originalCrosshairColor = _settings.CrosshairColor;
            _originalShowFps = _settings.ShowFps;
            _originalDevPolygons = _settings.DevShowPolygons;
            _originalDevObjects = _settings.DevShowObjects;
            _originalControls = new Dictionary<string, Vector2>();
            foreach (string id in ControlIds.All)
            {
                _originalControls[id] = _settings.GetControlPosition(id);
            }

            Scene existing = SceneManager.GetSceneByName(TestSceneName);
            _testScene = existing.IsValid() && existing.isLoaded
                ? existing
                : SceneManager.CreateScene(TestSceneName);
            SceneManager.SetActiveScene(_testScene);

            var leftovers = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene == _testScene || scene.name == "DontDestroyOnLoad" || scene.name.StartsWith("InitTestScene"))
                {
                    continue;
                }

                leftovers.Add(scene);
            }

            foreach (Scene scene in leftovers)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
                if (unload != null)
                {
                    while (!unload.isDone)
                    {
                        yield return null;
                    }
                }
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    UnityEngine.Object.Destroy(_cleanup[i]);
                }
            }

            _cleanup.Clear();
            yield return null;
            if (_settings != null)
            {
                _settings.SetLookSensitivity(_originalLookSensitivity);
                _settings.SetCrosshair(_originalCrosshairLength, _originalCrosshairThickness, _originalCrosshairColor, _originalCrosshairGap);
                _settings.SetShowFps(_originalShowFps);
                _settings.SetDevShowPolygons(_originalDevPolygons);
                _settings.SetDevShowObjects(_originalDevObjects);
                _settings.SetControlPositions(_originalControls);
            }

            Physics.SyncTransforms();
            yield return null;
        }

        // ------------------------------------------------------------ helpers

        private GameObject CreateFloor()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TestFloor";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            floor.layer = GameLayers.World;
            _cleanup.Add(floor);
            Physics.SyncTransforms();
            return floor;
        }

        private PlayerController SpawnPlayer(Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            Assert.IsNotNull(prefab, "Player.prefab missing");
            GameObject instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
            instance.name = "TestPlayer";
            _cleanup.Add(instance);
            var input = instance.GetComponent<PlayerInput>();
            if (input != null)
            {
                input.enabled = false;
            }

            return instance.GetComponent<PlayerController>();
        }

        private HudController SpawnHud(PlayerController player, bool hideTeamSelect = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            Assert.IsNotNull(prefab, "HudRoot.prefab missing");
            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            instance.name = "TestHud";
            _cleanup.Add(instance);
            var hud = instance.GetComponent<HudController>();
            Assert.IsNotNull(hud);
            if (hideTeamSelect && hud.TeamSelect != null)
            {
                hud.TeamSelect.Hide();
            }

            if (player != null)
            {
                hud.Bind(player);
            }

            return hud;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string description)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartupAsDouble > deadline)
                {
                    Assert.Fail("Timed out waiting for: " + description);
                }

                yield return null;
            }
        }

        private static IEnumerator PrepareCanvas()
        {
            Canvas.ForceUpdateCanvases();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static void AssertColor(Color expected, Color actual, float tolerance = 2e-2f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "color.r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "color.g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "color.b");
            Assert.AreEqual(expected.a, actual.a, tolerance, "color.a");
        }

        private static float ParseRespawnCountdown(string text)
        {
            const string prefix = "ВОЗРОЖДЕНИЕ  ";
            Assert.IsTrue(text.StartsWith(prefix, StringComparison.Ordinal), "unexpected countdown text: " + text);
            string value = text.Substring(prefix.Length);
            Assert.IsTrue(float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float result), "cannot parse countdown: " + text);
            return result;
        }

        private static void QueueTouch(Touchscreen screen, int touchId, TouchPhase phase, Vector2 screenPosition, Vector2 delta)
        {
            var state = new TouchState
            {
                touchId = touchId,
                position = screenPosition,
                delta = delta,
                phase = phase,
                pressure = 1f,
                displayIndex = 0,
                startPosition = screenPosition,
                startTime = Time.realtimeSinceStartupAsDouble,
            };
            InputSystem.QueueStateEvent(screen, state);
        }

        private static Vector2 ScreenForTopLeft(RectTransform rectTransform, Vector2 topLeft)
        {
            Assert.IsTrue(UiInputMath.TryTopLeftToScreen(rectTransform, topLeft, out Vector2 screen), "screen conversion");
            return screen;
        }

        // ------------------------------------------------------------ crosshair

        [UnityTest]
        public IEnumerator Crosshair_AppliesSettingsShowsHitMarkerAndHeadshotColorTimers()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            HudController hud = SpawnHud(player);
            yield return null;
            CrosshairView crosshair = hud.Crosshair;
            Assert.IsNotNull(crosshair);

            _settings.SetCrosshair(11f, 3f, new Color(0.5f, 0.25f, 0.75f, 0.6f), 9f);
            Assert.AreEqual(9f, crosshair.Gap, 1e-4f);
            Assert.AreEqual(11f, crosshair.Length, 1e-4f);
            Assert.AreEqual(3f, crosshair.Thickness, 1e-4f);
            AssertColor(new Color(0.5f, 0.25f, 0.75f, 0.6f), crosshair.BaseColor);

            crosshair.ShowHit(false);
            Assert.Greater(crosshair.HitMarkerRemaining, 0.15f);
            Assert.AreEqual(0f, crosshair.HeadshotRemaining, 1e-6f);
            AssertColor(crosshair.BaseColor, crosshair.CurrentColor);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(crosshair.IsHitMarkerVisible);
            Assert.AreEqual(0f, crosshair.HitMarkerRemaining, 1e-6f);

            crosshair.ShowHit(true);
            Assert.Greater(crosshair.HitMarkerRemaining, 0.15f);
            Assert.Greater(crosshair.HeadshotRemaining, 0.01f);
            AssertColor(CrosshairView.HeadshotColor, crosshair.CurrentColor);
            yield return new WaitForSeconds(0.06f);
            Assert.AreEqual(0f, crosshair.HeadshotRemaining, 1e-6f, "headshot colour lasts 0.03 s");
            AssertColor(crosshair.BaseColor, crosshair.CurrentColor);
            Assert.IsTrue(crosshair.IsHitMarkerVisible, "hit marker (0.2 s) outlives the headshot tint");
            yield return WaitUntil(() => !crosshair.IsHitMarkerVisible, 0.4f, "hit marker fades after 0.2 s");
        }

        // ------------------------------------------------------------ health bar

        [UnityTest]
        public IEnumerator HealthBar_UpdatesHealthTeamColorsAndSingleSourceRespawnCountdown()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            HudController hud = SpawnHud(player);
            yield return null;
            HealthBarView bar = hud.HealthBar;
            Assert.IsNotNull(bar);
            Assert.AreEqual("HP", bar.HeaderText);
            Assert.AreEqual("100 / 100", bar.ValueText);
            Assert.AreEqual("blue", bar.Team);
            AssertColor(HealthBarView.BlueColor, bar.BorderColor);
            Assert.AreEqual(1f, bar.FillRatio, 1e-4f);
            AssertColor(HealthBarView.HighColor, bar.FillColor);

            player.TakeDamage(45, "enemy");
            yield return null;
            Assert.AreEqual(55, player.GetHealth());
            Assert.AreEqual("55 / 100", bar.ValueText);
            Assert.AreEqual(0.55f, bar.FillRatio, 1e-4f);
            AssertColor(HealthBarView.MidColor, bar.FillColor);

            bar.SetTeam("red");
            AssertColor(HealthBarView.RedColor, bar.BorderColor);
            bar.SetTeam("blue");
            AssertColor(HealthBarView.BlueColor, bar.BorderColor);

            player.TakeDamage(30, "enemy");
            yield return null;
            Assert.AreEqual("25 / 100", bar.ValueText);
            Assert.AreEqual(0.25f, bar.FillRatio, 1e-4f);
            AssertColor(HealthBarView.LowColor, bar.FillColor);

            player.TakeDamage(1000, "enemy");
            Assert.IsFalse(player.IsAlive());
            Assert.IsTrue(bar.IsDead);
            Assert.AreEqual("ВОЗРОЖДЕНИЕ  5.0", bar.HeaderText);
            Assert.AreEqual(string.Empty, bar.ValueText);
            AssertColor(HealthBarView.DeadTextColor, bar.HeaderColorCurrent);

            Time.timeScale = 4f;
            yield return new WaitForSeconds(1.2f);
            yield return null;
            float countdown = ParseRespawnCountdown(bar.HeaderText);
            Assert.AreEqual(player.RespawnRemaining, countdown, 0.25f, "health bar reads PlayerLifecycle.RespawnRemaining");
            Assert.Less(countdown, 5f);
            Assert.AreEqual(1f - Mathf.Clamp01(player.RespawnRemaining / 5f), bar.FillRatio, 0.05f, "dead progress bar mirrors the timer");

            yield return WaitUntil(() => player.IsAlive() && player.GetHealth() == 100, 3f, "respawn after 5 s");
            yield return null;
            Time.timeScale = 1f;
            Assert.IsFalse(bar.IsDead);
            Assert.AreEqual("HP", bar.HeaderText);
            Assert.AreEqual("100 / 100", bar.ValueText);
            Assert.AreEqual(1f, bar.FillRatio, 1e-4f);
            AssertColor(HealthBarView.HighColor, bar.FillColor);
        }

        // ------------------------------------------------------------ death timer

        [UnityTest]
        public IEnumerator DeathTimer_ShowsPanelCountdownFromPlayerTimerAndHidesOnRespawn()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            HudController hud = SpawnHud(player);
            yield return null;
            DeathTimerView timer = hud.DeathTimer;
            Assert.IsNotNull(timer);
            Assert.IsFalse(timer.IsTimerActive);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);

            player.TakeDamage(1000, "enemy");
            yield return null;
            Assert.IsTrue(timer.IsTimerActive);
            Assert.IsTrue(hud.DeathOverlayCanvas.enabled);
            Assert.IsFalse(hud.HudCanvas.enabled);
            Assert.AreEqual(DeathTimerView.TitleTextValue, timer.TitleText);
            Assert.AreEqual("5", timer.NumberText);
            Assert.AreEqual(1f, timer.Progress, 0.05f);
            Assert.AreEqual(PlayerTuning.RespawnDelay, timer.Remaining, 0.15f);

            Time.timeScale = 4f;
            yield return new WaitForSeconds(1.2f);
            yield return null;
            int expectedSeconds = Mathf.CeilToInt(player.RespawnRemaining);
            Assert.AreEqual(expectedSeconds.ToString(CultureInfo.InvariantCulture), timer.NumberText, "ceil of the single respawn timer");
            Assert.AreEqual(player.RespawnRemaining, timer.Remaining, 0.2f);
            Assert.AreEqual(Mathf.Clamp01(player.RespawnRemaining / 5f), timer.Progress, 0.05f);

            yield return WaitUntil(() => player.IsAlive(), 3f, "respawn");
            yield return null;
            Time.timeScale = 1f;
            Assert.IsFalse(timer.IsTimerActive);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
            Assert.IsTrue(hud.HudCanvas.enabled);
            Assert.IsFalse(timer.TitleLabel.gameObject.activeSelf);
            Assert.IsFalse(timer.NumberLabel.gameObject.activeSelf);
        }

        // ------------------------------------------------------------ hotbar

        [UnityTest]
        public IEnumerator Hotbar_StatesBakedIconsClickSelectionAndLayout()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            WeaponIconBaker.ClearCacheForTests();
            HudController hud = SpawnHud(player);
            yield return PrepareCanvas();
            WeaponHotbarView hotbar = hud.Hotbar;
            hotbar.ApplyLayout(new Vector2(1280f, 720f));
            yield return null;

            Assert.AreEqual(8, hotbar.SlotCount);
            Assert.AreEqual(8, WeaponIconBaker.BakeCount, "all 8 icons baked on first setup");
            for (int i = 0; i < 8; i++)
            {
                Texture2D icon = hotbar.GetIconTexture(i);
                Assert.IsNotNull(icon, "icon " + i);
                Assert.AreEqual(192, icon.width);
                Assert.AreEqual(192, icon.height);
            }

            // Baked icon has both transparent background and opaque weapon pixels.
            Texture2D icon0 = hotbar.GetIconTexture(0);
            Color32[] pixels = icon0.GetPixels32();
            int transparent = pixels.Count(p => p.a < 16);
            int opaque = pixels.Count(p => p.a > 220);
            Assert.Greater(transparent, 1000, "transparent background pixels");
            Assert.Greater(opaque, 100, "weapon pixels rendered into the icon");

            // Regression: the C (triple-shot) slot must contain only Weapon_C, not previously baked guns.
            WeaponDefinition cDefinition = player.Inventory.Slots[2].Definition;
            Assert.IsNotNull(cDefinition);
            Assert.AreEqual("c", cDefinition.id);
            Texture2D cleanC = WeaponIconBaker.Bake(cDefinition.prefab);
            Assert.IsNotNull(cleanC);
            try
            {
                Color32[] hotbarC = hotbar.GetIconTexture(2).GetPixels32();
                Color32[] referenceC = cleanC.GetPixels32();
                int hotbarOpaque = hotbarC.Count(p => p.a > 128);
                int referenceOpaque = referenceC.Count(p => p.a > 128);
                Assert.AreEqual(referenceOpaque, hotbarOpaque, Mathf.Max(40, referenceOpaque / 10), "C hotbar icon matches a clean bake of Weapon_C");
            }
            finally
            {
                UnityEngine.Object.Destroy(cleanC);
            }

            HotbarSlotWidget slot0 = hotbar.GetSlotWidget(0);
            HotbarSlotWidget slot1 = hotbar.GetSlotWidget(1);
            Assert.AreEqual("∞", slot0.AmmoText);
            AssertColor(new Color(0.05f, 0.17f, 0.21f, 0.5f), slot0.BackgroundFill);
            AssertColor(new Color(0.4f, 0.95f, 1f, 0.9f), slot0.BorderColor);
            AssertColor(Color.white, slot0.IconTint);
            Assert.AreEqual("—", slot1.AmmoText);
            AssertColor(new Color(0.012f, 0.016f, 0.025f, 0.24f), slot1.BackgroundFill);
            Assert.AreEqual(0f, slot1.BorderColor.a, 1e-4f);
            AssertColor(new Color(0.13f, 0.15f, 0.19f, 1f), slot1.IconTint);

            player.CollectWeapon("a", 30);
            yield return null;
            Assert.AreEqual(1, player.Inventory.ActiveIndex);
            Assert.AreEqual("30", slot1.AmmoText);
            AssertColor(new Color(0.05f, 0.17f, 0.21f, 0.5f), slot1.BackgroundFill);
            AssertColor(new Color(0.4f, 0.95f, 1f, 0.9f), slot1.BorderColor);
            AssertColor(Color.white, slot1.IconTint);
            Assert.AreEqual("∞", slot0.AmmoText);
            AssertColor(new Color(0.02f, 0.03f, 0.045f, 0.38f), slot0.BackgroundFill);
            Assert.AreEqual(0f, slot0.BorderColor.a, 1e-4f);
            AssertColor(new Color(0.36f, 0.4f, 0.48f, 1f), slot0.IconTint);

            HotbarLayout layout = hotbar.Layout;
            Assert.AreEqual(96f, layout.IconSize, 1e-4f);
            Vector2 slot0Center = new Vector2(layout.IconSize * 0.5f, layout.IconSize * 0.5f);
            Vector2 slot1Center = new Vector2(layout.Stride + layout.IconSize * 0.5f, layout.IconSize * 0.5f);
            Assert.IsTrue(hotbar.TrySelectAtLocal(slot0Center));
            yield return null;
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "tap on slot B equips it");
            Assert.IsFalse(hotbar.TrySelectAtLocal(new Vector2(layout.IconSize + layout.SlotGap * 0.5f, layout.IconSize * 0.5f)), "gap between slots is not clickable");
            Assert.AreEqual(0, player.Inventory.ActiveIndex);
            Vector2 slot3Center = new Vector2(3f * layout.Stride + layout.IconSize * 0.5f, layout.IconSize * 0.5f);
            Assert.IsTrue(hotbar.TrySelectAtLocal(slot3Center), "click on an unowned slot is consumed but cannot equip");
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "unowned D cannot be equipped");
            Assert.IsTrue(hotbar.TrySelectAtLocal(new Vector2(slot1Center.x, layout.IconSize + layout.AmmoHeight * 0.5f)), "ammo strip belongs to the slot");
            yield return null;
            Assert.AreEqual(1, player.Inventory.ActiveIndex, "click in the ammo strip equips the owned slot");

            RectTransform hotbarRect = (RectTransform)hotbar.transform;
            Vector2 screenSlot0 = ScreenForTopLeft(hotbarRect, slot0Center);
            Assert.IsTrue(hotbar.TrySelectAtScreen(screenSlot0));
            yield return null;
            Assert.AreEqual(0, player.Inventory.ActiveIndex, "screen click maps to slot B");

            hotbar.ApplyLayout(new Vector2(1000f, 600f));
            HotbarLayout small = WeaponHotbarMath.Compute(1000f, 600f);
            Assert.AreEqual(small.IconSize, hotbar.Layout.IconSize, 1e-4f);
            Assert.AreEqual(small.RowLeft, hotbar.Layout.RowLeft, 1e-4f);
            Assert.Greater(hotbarRect.anchoredPosition.x, 0f);
            Assert.Less(hotbarRect.anchoredPosition.x + hotbarRect.sizeDelta.x, 1000f);
        }

        // ------------------------------------------------------------ team select

        [UnityTest]
        public IEnumerator TeamSelect_ChoosesOnceByButtonAndRawMouse_AndBlocksRepeats()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            HudController hud = SpawnHud(player, hideTeamSelect: false);
            yield return PrepareCanvas();
            TeamSelectView select = hud.TeamSelect;
            Assert.IsNotNull(select);
            select.Show();
            yield return null;

            var picked = new List<string>();
            select.TeamSelected += team => picked.Add(team);
            RectTransform rect = (RectTransform)select.transform;
            TeamSelectLayout layout = TeamSelectMath.Compute(rect.rect.width, rect.rect.height);
            Assert.Greater(rect.rect.width, 100f);

            Assert.IsFalse(select.TryChooseAtLocal(new Vector2(2f, 2f)), "outside both buttons");
            Assert.IsTrue(select.TryChooseAtLocal(layout.BlueButton.center));
            CollectionAssert.AreEqual(new[] { "blue" }, picked.ToArray());
            Assert.IsTrue(select.IsChosen);
            Assert.IsFalse(select.gameObject.activeSelf, "overlay hides after choosing");
            Assert.IsFalse(select.TryChooseAtLocal(layout.RedButton.center), "second choice is ignored");
            Assert.AreEqual(1, picked.Count);

            select.Show();
            yield return null;
            layout = TeamSelectMath.Compute(rect.rect.width, rect.rect.height);
            Mouse mouse = InputSystem.AddDevice<Mouse>("TestHudMouse");
            try
            {
                Vector2 screen = ScreenForTopLeft(rect, layout.BlueButton.center);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, delta = Vector2.zero, buttons = 1 });
                yield return WaitUntil(() => picked.Count == 2, 0.6f, "raw mouse click on BLUE button");
                Assert.AreEqual("blue", picked[1]);
                Assert.IsFalse(select.gameObject.activeSelf);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, delta = Vector2.zero, buttons = 0 });
                yield return null;
            }
            finally
            {
                if (mouse != null && mouse.added)
                {
                    InputSystem.RemoveDevice(mouse);
                }
            }

            select.Show();
            yield return null;
            layout = TeamSelectMath.Compute(rect.rect.width, rect.rect.height);
            Assert.IsTrue(select.TryChooseAtLocal(layout.RedButton.center));
            Assert.AreEqual("red", picked[2]);
            Assert.AreEqual(3, picked.Count);
        }

        // ------------------------------------------------------------ vignette

        [UnityTest]
        public IEnumerator Vignette_AppearsAt50HP_RampsTo082AndHidesOnDeathAndRespawn()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            HudController hud = SpawnHud(player);
            yield return null;
            LowHealthVignetteView vignette = hud.Vignette;
            Assert.IsNotNull(vignette);
            Assert.IsFalse(vignette.IsVisible);
            Assert.AreEqual(0f, vignette.Intensity, 1e-6f);

            player.TakeDamage(50, "enemy");
            yield return null;
            Assert.AreEqual(50, player.GetHealth());
            Assert.IsTrue(vignette.IsVisible, "vignette appears at 50 HP");
            Assert.AreEqual(0f, vignette.Strength, 1e-5f);
            Assert.AreEqual(0.09f, vignette.Intensity, 1e-4f);

            player.TakeDamage(25, "enemy");
            yield return null;
            Assert.AreEqual(25, player.GetHealth());
            Assert.IsTrue(vignette.IsVisible);
            Assert.AreEqual(25f / 49f, vignette.Strength, 1e-4f);
            Assert.AreEqual(0.09f + 0.73f * (25f / 49f), vignette.Intensity, 1e-4f);

            player.TakeDamage(24, "enemy");
            yield return null;
            Assert.AreEqual(1, player.GetHealth());
            Assert.AreEqual(1f, vignette.Strength, 1e-5f);
            Assert.AreEqual(0.82f, vignette.Intensity, 1e-4f);

            player.TakeDamage(1, "enemy");
            yield return null;
            Assert.IsFalse(player.IsAlive());
            Assert.IsFalse(vignette.IsVisible);
            Assert.AreEqual(0f, vignette.Intensity, 1e-6f);
            Assert.AreEqual(0, vignette.AppliedHealth);

            Time.timeScale = 4f;
            yield return WaitUntil(() => player.IsAlive(), 3f, "respawn");
            yield return null;
            Time.timeScale = 1f;
            Assert.IsFalse(vignette.IsVisible);
            Assert.AreEqual(0f, vignette.Intensity, 1e-6f);
        }

        // ------------------------------------------------------------ performance overlay

        [UnityTest]
        public IEnumerator PerformanceOverlay_VisibilityTiersFormattingAndLayout()
        {
            _settings.SetShowFps(false);
            _settings.SetDevShowPolygons(false);
            _settings.SetDevShowObjects(false);
            HudController hud = SpawnHud(null);
            yield return PrepareCanvas();
            PerformanceOverlayView overlay = hud.PerformanceOverlay;
            Assert.IsNotNull(overlay);
            Assert.AreEqual(0, overlay.VisibleLineCount);
            Assert.IsFalse(overlay.IsVisible);
            Assert.IsFalse(overlay.transform.Find("FpsLine").gameObject.activeSelf);

            _settings.SetShowFps(true);
            yield return null;
            Assert.AreEqual(1, overlay.VisibleLineCount);
            Assert.IsTrue(overlay.IsVisible);
            Assert.IsTrue(overlay.transform.Find("FpsLine").gameObject.activeSelf);
            Assert.AreEqual(38f, ((RectTransform)overlay.transform).sizeDelta.y, 0.5f);
            Assert.AreEqual(330f, ((RectTransform)overlay.transform).sizeDelta.x, 0.5f);
            Assert.AreEqual(new Vector2(20f, -84f), ((RectTransform)overlay.transform).anchoredPosition);
            overlay.ForceRefreshMetrics();
            StringAssert.StartsWith("FPS: ", overlay.FpsText);
            Assert.GreaterOrEqual(overlay.CurrentFps, 0);

            _settings.SetDevShowPolygons(true);
            yield return null;
            Assert.AreEqual(2, overlay.VisibleLineCount);
            Assert.AreEqual(60f, ((RectTransform)overlay.transform).sizeDelta.y, 0.5f);
            overlay.ForceRefreshMetrics();
            StringAssert.StartsWith("Полигоны: ", overlay.PolygonsText);

            _settings.SetDevShowObjects(true);
            yield return null;
            Assert.AreEqual(3, overlay.VisibleLineCount);
            Assert.AreEqual(82f, ((RectTransform)overlay.transform).sizeDelta.y, 0.5f);
            overlay.ForceRefreshMetrics();
            StringAssert.StartsWith("Объекты: ", overlay.ObjectsText);
            StringAssert.Contains(" в кадре / ", overlay.ObjectsText);
            StringAssert.Contains(" на карте", overlay.ObjectsText);
            Assert.GreaterOrEqual(overlay.Polygons, 0);
            Assert.Greater(overlay.ObjectsOnMap, 0);

            overlay.ApplyMetricsForTests(60, 1234567, 1000, 2000000);
            Assert.AreEqual("FPS: 60", overlay.FpsText);
            Assert.AreEqual("Полигоны: 1 234 567", overlay.PolygonsText);
            Assert.AreEqual("Объекты: 1 000 в кадре / 2 000 000 на карте", overlay.ObjectsText);

            _settings.SetShowFps(false);
            _settings.SetDevShowPolygons(false);
            _settings.SetDevShowObjects(false);
            yield return null;
            Assert.AreEqual(0, overlay.VisibleLineCount);
            Assert.IsFalse(overlay.IsVisible);
            Assert.IsFalse(overlay.transform.Find("FpsLine").gameObject.activeSelf);
            Assert.IsFalse(overlay.transform.Find("PolygonsLine").gameObject.activeSelf);
            Assert.IsFalse(overlay.transform.Find("ObjectsLine").gameObject.activeSelf);
        }

        // ------------------------------------------------------------ HUD death/respawn flow

        [UnityTest]
        public IEnumerator HudController_HidesHudOnDeath_ShowsDeathOverlay_AndRestoresOnRespawn()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            HudController hud = SpawnHud(player);
            yield return null;
            Assert.IsTrue(hud.HudCanvas.enabled);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
            Assert.IsTrue(hud.MobileControls.InputEnabled);
            Assert.IsTrue(hud.Hotbar.InputEnabled);

            player.TakeDamage(1000, "enemy");
            yield return null;
            Assert.IsFalse(hud.HudCanvas.enabled, "HUD hidden while dead");
            Assert.IsTrue(hud.DeathOverlayCanvas.enabled, "DeathOverlay shown while dead");
            Assert.IsTrue(hud.DeathTimer.IsTimerActive);
            Assert.IsFalse(hud.MobileControls.InputEnabled);
            Assert.IsFalse(hud.Hotbar.InputEnabled);

            Time.timeScale = 4f;
            yield return WaitUntil(() => player.IsAlive() && player.GetHealth() == 100, 3f, "respawn");
            yield return null;
            Time.timeScale = 1f;
            Assert.IsTrue(hud.HudCanvas.enabled);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
            Assert.IsFalse(hud.DeathTimer.IsTimerActive);
            Assert.IsTrue(hud.MobileControls.InputEnabled);
            Assert.IsTrue(hud.Hotbar.InputEnabled);
        }

        // ------------------------------------------------------------ mobile controls

        [UnityTest]
        public IEnumerator MobileControls_ThreeFingersJoystickFireDragJump_AndReleaseIndependently()
        {
            _settings.SetLookSensitivity(1f);
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            HudController hud = SpawnHud(player);
            yield return PrepareCanvas();
            MobileControlsView mobile = hud.MobileControls;
            Assert.IsNotNull(mobile);
            RequireComponent<PlayerInput>(player, "PlayerInput").enabled = false;
            player.SetAimPitchDegrees(0f);
            yield return new WaitForFixedUpdate();
            mobile.UpdateLayoutIfNeeded(true);
            Assert.Greater(mobile.Metrics.Width, 100f, "mobile controls laid out on the canvas");
            RectTransform rect = (RectTransform)mobile.transform;

            Touchscreen touchscreen = InputSystem.AddDevice<Touchscreen>("TestHudTouchscreen");
            try
            {
                MobileControlsMetrics metrics = mobile.Metrics;
                Vector2 joyOffset = new Vector2(metrics.JoystickRadius * MobileControlsMath.JoystickMaxDistanceFactor * 0.5f, 0f);
                Vector2 joyPoint = metrics.JoystickCenter + joyOffset;
                Vector2 joyScreen = ScreenForTopLeft(rect, joyPoint);
                QueueTouch(touchscreen, 1, TouchPhase.Began, joyScreen, Vector2.zero);
                yield return WaitUntil(() => mobile.IsJoystickHeld, 0.5f, "finger 1 grabs the joystick");
                float expectedMove = (0.5f - MobileControlsMath.JoystickDeadzone) / (1f - MobileControlsMath.JoystickDeadzone);
                Assert.AreEqual(expectedMove, mobile.MoveValue.x, 0.04f, "joystick value (0.12 deadzone)");
                Assert.AreEqual(0f, mobile.MoveValue.y, 0.04f);
                Assert.AreEqual(joyOffset.x, mobile.KnobOffset.x, 0.5f);
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(mobile.MoveValue.x, player.LastInputFrame.Move.x, 0.05f, "joystick value reaches PlayerInput/Simulate");

                // Dragging the stick upward (screen Y decreases) must walk forward, not backward.
                Vector2 upPoint = metrics.JoystickCenter + new Vector2(0f, -metrics.JoystickRadius * MobileControlsMath.JoystickMaxDistanceFactor);
                Vector2 upScreen = ScreenForTopLeft(rect, upPoint);
                QueueTouch(touchscreen, 1, TouchPhase.Moved, upScreen, upPoint - joyPoint);
                yield return WaitUntil(() => mobile.MoveValue.y > 0.9f && Mathf.Abs(mobile.MoveValue.x) < 0.05f, 0.5f, "joystick dragged up = forward");
                yield return new WaitForFixedUpdate();
                Assert.Greater(player.LastInputFrame.Move.y, 0.9f, "stick up reaches PlayerInput as forward (+Y)");
                Vector3 forwardStart = player.transform.position;
                for (int i = 0; i < 5; i++)
                {
                    yield return new WaitForFixedUpdate();
                }

                Assert.Greater(player.Velocity.z, 2f, "stick up moves the player forward along +Z");
                Assert.Greater(player.transform.position.z, forwardStart.z + 0.05f, "player position advances forward");
                QueueTouch(touchscreen, 1, TouchPhase.Moved, joyScreen, joyPoint - upPoint);
                yield return WaitUntil(() => mobile.MoveValue.x > 0.4f && Mathf.Abs(mobile.MoveValue.y) < 0.05f, 0.5f, "joystick returns to the right");

                Vector2 fireScreen = ScreenForTopLeft(rect, metrics.FireCenter);
                QueueTouch(touchscreen, 2, TouchPhase.Began, fireScreen, Vector2.zero);
                yield return WaitUntil(() => mobile.IsFireHeld, 0.5f, "finger 2 presses FIRE");
                Assert.IsTrue(player.Weapons.IsFiring, "FIRE starts continuous fire");

                float yawBefore = player.AimYawDegrees;
                float pitchBefore = player.AimPitchDegrees;
                Vector2 movedFire = fireScreen + new Vector2(50f, 25f);
                QueueTouch(touchscreen, 2, TouchPhase.Moved, movedFire, new Vector2(50f, 25f));
                yield return WaitUntil(() => Mathf.Abs(Mathf.DeltaAngle(yawBefore, player.AimYawDegrees)) > 1f, 0.5f, "FIRE+drag rotates the camera");
                Assert.IsTrue(mobile.IsFireHeld, "FIRE stays pressed while dragging to look");
                Assert.AreEqual(50f * 0.0042f * Mathf.Rad2Deg, Mathf.DeltaAngle(yawBefore, player.AimYawDegrees), 1.0f, "look delta in pixels");
                Assert.AreEqual(25f * 0.0042f * Mathf.Rad2Deg, Mathf.DeltaAngle(pitchBefore, player.AimPitchDegrees), 1.0f, "pitch delta");

                Vector2 jumpScreen = ScreenForTopLeft(rect, metrics.JumpCenter);
                QueueTouch(touchscreen, 3, TouchPhase.Began, jumpScreen, Vector2.zero);
                yield return WaitUntil(() => mobile.ActiveFingerCount == 3, 0.5f, "three simultaneous fingers tracked");
                yield return WaitUntil(() => !player.IsGrounded || player.Velocity.y > 1f, 0.8f, "third finger JUMP requests a jump");

                QueueTouch(touchscreen, 3, TouchPhase.Ended, jumpScreen, Vector2.zero);
                yield return WaitUntil(() => mobile.ActiveFingerCount == 2, 0.5f, "released jump finger");
                Assert.IsTrue(mobile.IsJoystickHeld);
                Assert.IsTrue(mobile.IsFireHeld);

                QueueTouch(touchscreen, 2, TouchPhase.Ended, movedFire, Vector2.zero);
                yield return WaitUntil(() => !mobile.IsFireHeld, 0.5f, "released fire finger");
                Assert.IsFalse(player.Weapons.IsFiring, "releasing FIRE stops firing");
                Assert.IsTrue(mobile.IsJoystickHeld, "joystick finger is unaffected");

                Vector2 centerScreen = ScreenForTopLeft(rect, metrics.JoystickCenter);
                QueueTouch(touchscreen, 1, TouchPhase.Moved, centerScreen, new Vector2(-joyOffset.x, 0f));
                yield return WaitUntil(() => mobile.MoveValue.sqrMagnitude < 1e-4f, 0.5f, "joystick back inside the deadzone");
                QueueTouch(touchscreen, 1, TouchPhase.Ended, centerScreen, Vector2.zero);
                yield return WaitUntil(() => !mobile.IsJoystickHeld && mobile.ActiveFingerCount == 0, 0.5f, "released joystick finger");
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(Vector2.zero, player.LastInputFrame.Move, "released joystick clears movement");
            }
            finally
            {
                if (touchscreen != null && touchscreen.added)
                {
                    InputSystem.RemoveDevice(touchscreen);
                }
            }
        }

        [UnityTest]
        public IEnumerator MobileControls_BlockersDeadzoneDisabledStateAndSavedPositions()
        {
            CreateFloor();
            PlayerController player = SpawnPlayer(Vector3.zero);
            yield return null;
            HudController hud = SpawnHud(player);
            yield return PrepareCanvas();
            MobileControlsView mobile = hud.MobileControls;
            WeaponHotbarView hotbar = hud.Hotbar;
            TeamSelectView select = hud.TeamSelect;
            mobile.UpdateLayoutIfNeeded(true);
            RectTransform mobileRect = (RectTransform)mobile.transform;
            RectTransform hotbarParent = (RectTransform)hotbar.transform.parent;
            hotbar.ApplyLayout(hotbarParent.rect.size);
            RectTransform hotbarRect = (RectTransform)hotbar.transform;
            MobileControlsMetrics metrics = mobile.Metrics;
            Assert.Greater(metrics.Width, 100f);

            player.CollectWeapon("a", 30);
            yield return null;
            Assert.AreEqual(1, player.Inventory.ActiveIndex);

            Touchscreen touchscreen = InputSystem.AddDevice<Touchscreen>("TestHudTouchscreenBlockers");
            try
            {
                // 1) Touch over the hotbar row selects the slot and never starts a look/joystick gesture.
                HotbarLayout hotbarLayout = hotbar.Layout;
                Vector2 slot0Local = new Vector2(hotbarLayout.IconSize * 0.5f, hotbarLayout.IconSize * 0.5f);
                Vector2 slot0Screen = ScreenForTopLeft(hotbarRect, slot0Local);
                QueueTouch(touchscreen, 10, TouchPhase.Began, slot0Screen, Vector2.zero);
                yield return WaitUntil(() => player.Inventory.ActiveIndex == 0, 0.5f, "tap on hotbar slot selects B");
                Assert.AreEqual(0, mobile.ActiveFingerCount, "touch over hotbar is swallowed by the UI blocker");
                Assert.AreEqual(0f, mobile.MoveValue.x, 1e-5f);
                QueueTouch(touchscreen, 10, TouchPhase.Ended, slot0Screen, Vector2.zero);
                yield return null;

                // 2) TeamSelect visible blocks both mobile controls and hotbar.
                select.Show();
                yield return null;
                RectTransform selectRect = (RectTransform)select.transform;
                Vector2 outsideButtons = ScreenForTopLeft(selectRect, new Vector2(8f, 8f));
                QueueTouch(touchscreen, 11, TouchPhase.Began, outsideButtons, Vector2.zero);
                yield return null;
                yield return null;
                Assert.AreEqual(0, mobile.ActiveFingerCount, "TeamSelect swallows touches");
                Assert.AreEqual(0, player.Inventory.ActiveIndex, "hotbar ignores input behind TeamSelect");
                float yawBefore = player.AimYawDegrees;
                QueueTouch(touchscreen, 11, TouchPhase.Moved, outsideButtons + new Vector2(40f, 0f), new Vector2(40f, 0f));
                yield return null;
                yield return null;
                Assert.AreEqual(yawBefore, player.AimYawDegrees, 0.01f, "blocked touch does not rotate the camera");
                QueueTouch(touchscreen, 11, TouchPhase.Ended, outsideButtons, Vector2.zero);
                yield return null;
                select.Hide();
                yield return null;

                // 3) Disabled controls ignore touches.
                mobile.SetInputEnabled(false);
                Vector2 joyPoint = metrics.JoystickCenter + new Vector2(metrics.JoystickRadius * 0.4f, 0f);
                Vector2 joyScreen = ScreenForTopLeft(mobileRect, joyPoint);
                QueueTouch(touchscreen, 12, TouchPhase.Began, joyScreen, Vector2.zero);
                yield return null;
                yield return null;
                Assert.IsFalse(mobile.IsJoystickHeld);
                Assert.AreEqual(Vector2.zero, mobile.MoveValue);
                QueueTouch(touchscreen, 12, TouchPhase.Ended, joyScreen, Vector2.zero);
                yield return null;
                mobile.SetInputEnabled(true);
                yield return null;

                // 4) Deadzone: center touch yields no movement; a tiny offset stays inside the 0.12 deadzone; a larger offset is normalized.
                Vector2 centerScreen = ScreenForTopLeft(mobileRect, metrics.JoystickCenter);
                QueueTouch(touchscreen, 13, TouchPhase.Began, centerScreen, Vector2.zero);
                yield return WaitUntil(() => mobile.IsJoystickHeld, 0.5f, "touch on joystick centre");
                Assert.AreEqual(Vector2.zero, mobile.MoveValue, "centre is inside the deadzone");
                Vector2 tinyPoint = metrics.JoystickCenter + new Vector2(metrics.JoystickRadius * 0.82f * 0.08f, 0f);
                QueueTouch(touchscreen, 13, TouchPhase.Moved, ScreenForTopLeft(mobileRect, tinyPoint), new Vector2(8f, 0f));
                yield return null;
                yield return null;
                Assert.AreEqual(0f, mobile.MoveValue.x, 1e-5f, "raw length 0.08 is inside the 0.12 deadzone");
                Vector2 midPoint = metrics.JoystickCenter + new Vector2(metrics.JoystickRadius * 0.82f * 0.5f, 0f);
                Vector2 midScreen = ScreenForTopLeft(mobileRect, midPoint);
                QueueTouch(touchscreen, 13, TouchPhase.Moved, midScreen, new Vector2(30f, 0f));
                yield return WaitUntil(() => mobile.MoveValue.x > 0.1f, 0.5f, "joystick leaves the deadzone");
                Assert.AreEqual((0.5f - 0.12f) / 0.88f, mobile.MoveValue.x, 0.05f);
                QueueTouch(touchscreen, 13, TouchPhase.Ended, midScreen, Vector2.zero);
                yield return WaitUntil(() => !mobile.IsJoystickHeld, 0.5f, "released deadzone test touch");

                // 5) Layout override preview and saved normalized positions.
                Vector2 size = mobileRect.rect.size;
                mobile.SetLayoutOverride(new Dictionary<string, Vector2>
                {
                    { ControlIds.Jump, new Vector2(0.25f, 0.25f) },
                });
                Vector2 expectedOverride = MobileControlsMath.Compute(size.x, size.y, id =>
                    id == ControlIds.Jump ? new Vector2(0.25f, 0.25f) : _settings.GetControlPosition(id)).JumpCenter;
                Assert.AreEqual(expectedOverride, mobile.Metrics.JumpCenter);
                Assert.AreEqual(size.x * 0.25f, mobile.Metrics.JumpCenter.x, 0.5f);
                Assert.AreEqual(size.y * 0.25f, mobile.Metrics.JumpCenter.y, 0.5f);
                mobile.ClearLayoutOverride();
                Assert.IsFalse(mobile.HasLayoutOverride(ControlIds.Jump));

                _settings.SetControlPosition(ControlIds.Jump, new Vector2(0.5f, 0.5f));
                _settings.SetControlPosition(ControlIds.Fire, new Vector2(0.01f, 0.99f));
                yield return null;
                MobileControlsMetrics expectedSaved = MobileControlsMath.Compute(size.x, size.y, id => _settings.GetControlPosition(id));
                Assert.AreEqual(expectedSaved.JumpCenter, mobile.Metrics.JumpCenter);
                Assert.AreEqual(new Vector2(size.x * 0.5f, size.y * 0.5f), mobile.Metrics.JumpCenter);
                Assert.AreEqual(expectedSaved.FireCenter, mobile.Metrics.FireCenter);
                Assert.AreEqual(expectedSaved.FireRadius + 8f, mobile.Metrics.FireCenter.x, 0.5f, "saved position clamps with radius+8");
                Assert.AreEqual(size.y - expectedSaved.FireRadius - 8f, mobile.Metrics.FireCenter.y, 0.5f);
            }
            finally
            {
                if (touchscreen != null && touchscreen.added)
                {
                    InputSystem.RemoveDevice(touchscreen);
                }
            }
        }

        private static T RequireComponent<T>(Component owner, string label) where T : Component
        {
            T component = owner.GetComponent<T>();
            Assert.IsNotNull(component, label);
            return component;
        }
    }
}
