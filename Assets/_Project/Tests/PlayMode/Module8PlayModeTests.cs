using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SettingsService = QBLASTER.Settings.SettingsService;
using PlayerInput = QBLASTER.Player.PlayerInput;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 8: live main menu hero/buttons, settings tabs and all controls,
    /// colour picker, layout editor, developer panel, graphic presets/FPS/shadows/AA/labels,
    /// uGUI pointer click via EventSystem, the real benchmark flow and the results plate.
    /// </summary>
    public sealed class Module8PlayModeTests
    {
        private const string TestSceneName = "Module8PlayModeTestScene";

        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private Scene _testScene;
        private SettingsService _settings;
        private float _originalLook;
        private float _originalLength;
        private float _originalThickness;
        private float _originalGap;
        private Color _originalColor;
        private bool _originalShowFps;
        private bool _originalPolys;
        private bool _originalObjects;
        private float _originalMaster;
        private int _originalFpsLimit;
        private int _originalShadow;
        private int _originalAa;
        private int _originalQuality;
        private bool _originalAdaptive;
        private Dictionary<string, Vector2> _originalControls;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            if (!GameServices.IsReady)
            {
                GameServices.EnsureInitialized();
            }

            _settings = GameServices.Settings;
            Assert.IsNotNull(_settings);
            _originalLook = _settings.LookSensitivity;
            _originalLength = _settings.CrosshairLength;
            _originalThickness = _settings.CrosshairThickness;
            _originalGap = _settings.CrosshairGap;
            _originalColor = _settings.CrosshairColor;
            _originalShowFps = _settings.ShowFps;
            _originalPolys = _settings.DevShowPolygons;
            _originalObjects = _settings.DevShowObjects;
            _originalMaster = _settings.MasterVolume;
            _originalFpsLimit = _settings.FpsLimit;
            _originalShadow = _settings.ShadowQuality;
            _originalAa = _settings.Antialiasing;
            _originalQuality = _settings.GraphicsQuality;
            _originalAdaptive = _settings.AdaptiveResolution;
            _originalControls = new Dictionary<string, Vector2>();
            foreach (string id in ControlIds.All)
            {
                _originalControls[id] = _settings.GetControlPosition(id);
            }

            Scene existing = SceneManager.GetSceneByName(TestSceneName);
            _testScene = existing.IsValid() && existing.isLoaded ? existing : SceneManager.CreateScene(TestSceneName);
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
                    Object.Destroy(_cleanup[i]);
                }
            }

            _cleanup.Clear();
            yield return null;

            foreach (string sceneName in new[] { "MainMenu", "Map_Small", "Map_Medium", "Map_Big", "Arsenal" })
            {
                Scene scene = SceneManager.GetSceneByName(sceneName);
                if (scene.IsValid() && scene.isLoaded)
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
            }

            if (_settings != null)
            {
                _settings.SetLookSensitivity(_originalLook);
                _settings.SetCrosshair(_originalLength, _originalThickness, _originalColor, _originalGap);
                _settings.SetShowFps(_originalShowFps);
                _settings.SetDevShowPolygons(_originalPolys);
                _settings.SetDevShowObjects(_originalObjects);
                _settings.SetMasterVolume(_originalMaster);
                _settings.SetFpsLimit(_originalFpsLimit);
                _settings.SetShadowQuality(_originalShadow);
                _settings.SetAntialiasing(_originalAa);
                _settings.SetGraphicsQuality(_originalQuality);
                _settings.SetAdaptiveResolution(_originalAdaptive);
                _settings.SetControlPositions(_originalControls);
            }

            Physics.SyncTransforms();
            yield return null;
        }

        private IEnumerator LoadAdditive(string sceneName)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            Assert.IsNotNull(operation, "Failed to start loading " + sceneName);
            while (!operation.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return null;
        }

        private static MainMenuView FindMenu()
        {
            MainMenuView view = Object.FindAnyObjectByType<MainMenuView>();
            Assert.IsNotNull(view, "MainMenuView missing");
            return view;
        }

        private static void AssertColor(Color expected, Color actual, float tolerance = 1e-3f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, "r");
            Assert.AreEqual(expected.g, actual.g, tolerance, "g");
            Assert.AreEqual(expected.b, actual.b, tolerance, "b");
            Assert.AreEqual(expected.a, actual.a, tolerance, "a");
        }

        // ------------------------------------------------------------ hero + menu buttons

        [UnityTest]
        public IEnumerator MainMenu_HeroIsAnimatedInFirePose_AndButtonsWork()
        {
            yield return LoadAdditive("MainMenu");
            yield return null;
            MainMenuView view = FindMenu();
            PlayerController hero = view.Hero;
            Assert.IsNotNull(hero);
            Assert.IsFalse(hero.LocalController);
            Assert.IsFalse(hero.GameplayActive);
            Assert.IsFalse(hero.CharacterController.enabled, "hero collision is off");
            Assert.IsFalse(hero.CameraRig.enabled, "hero camera rig replaced by MenuCamera");
            Assert.IsFalse(hero.AnimationController.enabled);
            Assert.IsFalse(hero.InputSource.enabled);
            Assert.AreEqual("blue", hero.GetTeam());
            Assert.AreEqual("a", hero.Inventory.ActiveSlot.Id, "hero showcases weapon A");
            Assert.AreEqual(30, hero.Inventory.ActiveSlot.Ammo);
            Assert.AreEqual(1f, hero.Weapons.FireWeight, 1e-3f);
            Assert.AreEqual(1f, hero.Weapons.FirePoseWeight, 1e-3f);
            Assert.IsNotNull(hero.Weapons.Mount);
            Assert.AreEqual(1.35f, hero.Weapons.Mount.CurrentView.transform.localScale.x, 1e-3f);
            Assert.IsNotNull(hero.Animator);
            Assert.IsTrue(hero.Animator.enabled);
            yield return new WaitForSeconds(0.15f);
            AnimatorStateInfo state = hero.Animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(state.IsName("Idle_A"), "hero animates Idle_A");
            float t1 = state.normalizedTime;
            yield return new WaitForSeconds(0.15f);
            AnimatorStateInfo state2 = hero.Animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(state2.IsName("Idle_A"));
            Assert.AreNotEqual(t1, state2.normalizedTime, "hero animation advances");
            Assert.IsTrue(hero.GetComponentsInChildren<Camera>(true).All(c => !c.enabled));
            Assert.IsTrue(hero.GetComponentsInChildren<AudioListener>(true).All(l => !l.enabled));

            // No pickup drones in the menu arena.
            Assert.IsNull(GameObject.Find("WeaponPickupA"));
            Assert.IsNull(GameObject.Find("WeaponPickupC"));

            // Menu camera + single active listener.
            Assert.IsTrue(view.MenuCamera.enabled);
            Assert.IsTrue(view.MenuListener.enabled);
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, listeners.Count(l => l.enabled && l.gameObject.activeInHierarchy), "exactly one active AudioListener");

            // Button click handlers (without performing scene switches).
            view.SceneTransitionsEnabled = false;
            view.QuitEnabled = false;
            var requests = new List<string>();
            int quits = 0;
            view.SceneChangeRequested += name => requests.Add(name);
            view.QuitRequested += () => quits++;

            view.PlayButton.onClick.Invoke();
            Assert.IsTrue(view.MapSelectDialog.activeSelf, "PLAY opens the map picker");
            Assert.AreEqual(0, requests.Count, "PLAY alone does not load a map scene");
            view.MapSelectBackButton.onClick.Invoke();
            Assert.IsFalse(view.MapSelectDialog.activeSelf, "Back closes the map picker");
            view.PlayButton.onClick.Invoke();
            view.HandleEscape();
            Assert.IsFalse(view.MapSelectDialog.activeSelf, "Esc closes the map picker");

            view.PlayButton.onClick.Invoke();
            view.MapSmallButton.onClick.Invoke();
            Assert.IsFalse(view.MapSelectDialog.activeSelf);
            view.PlayButton.onClick.Invoke();
            view.MapMediumButton.onClick.Invoke();
            view.PlayButton.onClick.Invoke();
            view.MapBigButton.onClick.Invoke();
            view.ArsenalButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "Map_Small", "Map_Medium", "Map_Big", "Arsenal" }, requests.ToArray());

            view.FriendsButton.onClick.Invoke();
            Assert.IsTrue(view.FriendsDialog.activeSelf);
            view.FriendsBackButton.onClick.Invoke();
            Assert.IsFalse(view.FriendsDialog.activeSelf);

            view.FriendsButton.onClick.Invoke();
            Assert.IsTrue(view.FriendsDialog.activeSelf);
            view.HandleEscape();
            Assert.IsFalse(view.FriendsDialog.activeSelf, "Esc closes friends dialog");

            view.SettingsButton.onClick.Invoke();
            Assert.IsTrue(view.Settings.IsOpen);
            Assert.AreEqual(1, view.Settings.ActiveTabIndex, "settings opens on ИГРА");
            Assert.IsTrue(view.Settings.Pages[1].activeSelf);
            view.HandleEscape();
            Assert.IsFalse(view.Settings.IsOpen);

            view.QuitButton.onClick.Invoke();
            Assert.AreEqual(1, quits);
            Assert.IsTrue(hero.Animator.enabled);
        }

        [UnityTest]
        public IEnumerator MainMenu_UguiPointerClick_WorksThroughEventSystem()
        {
            yield return LoadAdditive("MainMenu");
            yield return null;
            MainMenuView view = FindMenu();
            Assert.IsNotNull(UnityEngine.EventSystems.EventSystem.current);
            Assert.IsNotNull(UnityEngine.EventSystems.EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>());

            RectTransform rect = (RectTransform)view.FriendsButton.transform;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            bool addedMouse = Mouse.current == null;
            Mouse mouse = addedMouse ? InputSystem.AddDevice<Mouse>() : Mouse.current;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, buttons = 0 });
            yield return null;
            yield return null;

            Assert.IsTrue(view.FriendsDialog.activeSelf, "uGUI pointer click must open the friends dialog");

            Vector2 backScreen = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)view.FriendsBackButton.transform).TransformPoint(((RectTransform)view.FriendsBackButton.transform).rect.center));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = backScreen });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = backScreen, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = backScreen, buttons = 0 });
            yield return null;
            yield return null;
            Assert.IsFalse(view.FriendsDialog.activeSelf, "uGUI pointer click on НАЗАД closes the dialog");
            if (addedMouse && mouse.added)
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        // ------------------------------------------------------------ settings

        [UnityTest]
        public IEnumerator SettingsFlow_TabsControlsColorPickerLayoutDeveloperAndPersistence()
        {
            yield return LoadAdditive("MainMenu");
            yield return null;
            MainMenuView view = FindMenu();
            view.SceneTransitionsEnabled = false;
            SettingsPanelView settings = view.Settings;
            view.SettingsButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(settings.IsOpen);
            Assert.AreEqual(SettingsPanelView.GameTabIndex, settings.ActiveTabIndex);

            // All four tabs open; network page is empty.
            for (int i = 0; i < 4; i++)
            {
                settings.TabButtons[i].onClick.Invoke();
                Assert.AreEqual(i, settings.ActiveTabIndex);
                for (int p = 0; p < 4; p++)
                {
                    Assert.AreEqual(p == i, settings.Pages[p].activeSelf, $"page {p} at tab {i}");
                }
            }

            Assert.AreEqual(0, settings.Pages[3].GetComponentsInChildren<Button>(true).Length);
            Assert.AreEqual(0, settings.Pages[3].GetComponentsInChildren<Slider>(true).Length);

            // Sound tab: master volume step 0.01 + immediate save.
            settings.TabButtons[0].onClick.Invoke();
            settings.MasterVolumeSlider.value = 0.376f;
            Assert.AreEqual(0.38f, _settings.MasterVolume, 1e-4f);
            Assert.AreEqual("38%", settings.MasterVolumeValueLabel.text);
            settings.MasterVolumeSlider.value = 0.5f;
            Assert.AreEqual(0.5f, _settings.MasterVolume, 1e-4f);
            StringAssert.Contains("\"masterVolume\"", File.ReadAllText(_settings.SettingsFilePath));

            // Game tab: FPS toggle, sensitivity, crosshair sliders + preview.
            settings.TabButtons[1].onClick.Invoke();
            Assert.AreEqual("ВЫКЛ", MenuUiRuntime.LabelOf(settings.FpsToggle).text);
            settings.FpsToggle.onClick.Invoke();
            Assert.IsTrue(_settings.ShowFps);
            Assert.AreEqual("ВКЛ", MenuUiRuntime.LabelOf(settings.FpsToggle).text);
            settings.FpsToggle.onClick.Invoke();
            Assert.IsFalse(_settings.ShowFps);
            Assert.AreEqual("ВЫКЛ", MenuUiRuntime.LabelOf(settings.FpsToggle).text);

            settings.SensitivitySlider.value = 1.36f;
            Assert.AreEqual(1.35f, _settings.LookSensitivity, 1e-4f, "sensitivity snaps to 0.05");
            Assert.AreEqual("135%", settings.SensitivityValueLabel.text);

            settings.LengthSlider.value = 12f;
            settings.ThicknessSlider.value = 3.5f;
            settings.GapSlider.value = 11f;
            Assert.AreEqual(12f, _settings.CrosshairLength, 1e-4f);
            Assert.AreEqual(3.5f, _settings.CrosshairThickness, 1e-4f);
            Assert.AreEqual(11f, _settings.CrosshairGap, 1e-4f);
            Assert.AreEqual("12 px", settings.LengthValueLabel.text);
            Assert.AreEqual("3.5 px", settings.ThicknessValueLabel.text);
            Assert.AreEqual("11 px", settings.GapValueLabel.text);
            Assert.AreEqual(12f, settings.CrosshairPreview.Length, 1e-4f);
            Assert.AreEqual(3.5f, settings.CrosshairPreview.Thickness, 1e-4f);
            Assert.AreEqual(11f, settings.CrosshairPreview.Gap, 1e-4f);

            // Crosshair colour modal: live preview + cancel restores.
            Color beforeColor = _settings.CrosshairColor;
            settings.CrosshairColorButton.onClick.Invoke();
            ColorPickerView picker = settings.ColorPicker;
            Assert.IsTrue(picker.IsOpen);
            picker.RedSlider.value = 10f;
            Assert.AreEqual(10f / 255f, _settings.CrosshairColor.r, 0.001f);
            Assert.AreEqual(beforeColor.g, _settings.CrosshairColor.g, 0.001f);
            Assert.AreEqual(beforeColor.b, _settings.CrosshairColor.b, 0.001f);
            Assert.AreEqual(beforeColor.a, _settings.CrosshairColor.a, 0.001f, "alpha is preserved (edit_alpha off)");
            Assert.AreEqual("10", picker.RedValueLabel.text);
            AssertColor(new Color(10f / 255f, beforeColor.g, beforeColor.b, 1f), settings.ColorSwatch.FillColor, 0.002f);
            Assert.AreEqual(10f / 255f, settings.CrosshairPreview.BaseColor.r, 0.002f);
            picker.ApplyButton.onClick.Invoke();
            Assert.IsFalse(picker.IsOpen);
            Color appliedColor = _settings.CrosshairColor;

            settings.CrosshairColorButton.onClick.Invoke();
            Assert.IsTrue(picker.IsOpen);
            picker.GreenSlider.value = 20f;
            Assert.AreEqual(20f / 255f, _settings.CrosshairColor.g, 0.001f);
            picker.CancelButton.onClick.Invoke();
            Assert.IsFalse(picker.IsOpen);
            AssertColor(appliedColor, _settings.CrosshairColor, 0.001f);

            // Settings close is blocked while a child panel is open; Esc closes children first.
            // Ensure a deterministic starting state for the developer-panel toggles.
            _settings.SetDevShowPolygons(false);
            _settings.SetDevShowObjects(false);
            settings.DeveloperButton.onClick.Invoke();
            DeveloperPanelView dev = settings.DeveloperPanel;
            Assert.IsTrue(dev.IsOpen);
            dev.PolygonsToggle.onClick.Invoke();
            Assert.IsTrue(_settings.DevShowPolygons);
            Assert.AreEqual("ВКЛ", MenuUiRuntime.LabelOf(dev.PolygonsToggle).text);
            dev.ObjectsToggle.onClick.Invoke();
            Assert.IsTrue(_settings.DevShowObjects);
            Assert.AreEqual("ВКЛ", MenuUiRuntime.LabelOf(dev.ObjectsToggle).text);
            dev.ObjectsToggle.onClick.Invoke();
            Assert.IsFalse(_settings.DevShowObjects);
            Assert.AreEqual("ВЫКЛ", MenuUiRuntime.LabelOf(dev.ObjectsToggle).text);
            settings.Close();
            Assert.IsTrue(settings.IsOpen, "close is blocked while developer panel is open");
            settings.HandleBack();
            Assert.IsFalse(dev.IsOpen);
            Assert.IsTrue(settings.IsOpen);

            // Layout editor: drag, reset, save, cancel; preview has no gameplay input.
            settings.LayoutButton.onClick.Invoke();
            ControlLayoutEditorView layout = settings.LayoutEditor;
            Assert.IsTrue(layout.IsOpen);
            Assert.IsFalse(layout.Preview.InputEnabled);
            yield return null;
            settings.Close();
            Assert.IsTrue(settings.IsOpen, "close is blocked while layout editor is open");

            layout.Preview.UpdateLayoutIfNeeded(true);
            RectTransform previewRect = (RectTransform)layout.Preview.transform;
            Vector2 jumpPoint = layout.Preview.GetControlCenter(MobileControlIds.Jump);
            Assert.IsTrue(UiInputMath.TryTopLeftToScreen(previewRect, jumpPoint, out Vector2 screenPoint));
            Assert.IsTrue(layout.TryBeginDrag(screenPoint), "tap on JUMP begins drag");
            Assert.AreEqual(MobileControlIds.Jump, layout.DraggedControl);
            Vector2 movedPoint = jumpPoint + new Vector2(-80f, -50f);
            Assert.IsTrue(UiInputMath.TryTopLeftToScreen(previewRect, movedPoint, out Vector2 movedScreen));
            layout.UpdateDrag(movedScreen);
            layout.EndDrag();
            Vector2 movedNormalized = layout.Positions[MobileControlIds.Jump];
            Assert.Greater(movedNormalized.x, 0f);
            Assert.Less(movedNormalized.x, 1f);
            Assert.Greater(movedNormalized.y, 0f);
            Assert.Less(movedNormalized.y, 1f);
            layout.SaveButton.onClick.Invoke();
            Assert.IsFalse(layout.IsOpen);
            Assert.IsTrue(settings.IsOpen);
            Assert.AreEqual(movedNormalized.x, _settings.GetControlPosition(MobileControlIds.Jump).x, 1e-4f);
            Assert.AreEqual(movedNormalized.y, _settings.GetControlPosition(MobileControlIds.Jump).y, 1e-4f);

            settings.LayoutButton.onClick.Invoke();
            yield return null;
            layout.Preview.UpdateLayoutIfNeeded(true);
            Vector2 resetJumpPoint = layout.Preview.GetControlCenter(MobileControlIds.Jump);
            Assert.IsTrue(UiInputMath.TryTopLeftToScreen(previewRect, resetJumpPoint, out Vector2 resetScreen));
            Assert.IsTrue(layout.TryBeginDrag(resetScreen));
            layout.UpdateDrag(resetScreen + new Vector2(60f, 0f));
            layout.EndDrag();
            layout.CancelButton.onClick.Invoke();
            Assert.IsFalse(layout.IsOpen);
            Assert.AreEqual(movedNormalized.x, _settings.GetControlPosition(MobileControlIds.Jump).x, 1e-4f, "cancel does not save");

            settings.LayoutButton.onClick.Invoke();
            yield return null;
            layout.ResetButton.onClick.Invoke();
            Assert.AreEqual(new Vector2(-1f, -1f), layout.Positions[MobileControlIds.Jump]);
            Assert.AreEqual(new Vector2(-1f, -1f), layout.Positions[MobileControlIds.Joystick]);
            layout.SaveButton.onClick.Invoke();
            Assert.AreEqual(new Vector2(-1f, -1f), _settings.GetControlPosition(MobileControlIds.Jump));
            Assert.AreEqual(new Vector2(-1f, -1f), _settings.GetControlPosition(MobileControlIds.Fire));
            Assert.IsTrue(settings.IsOpen);

            // Colour picker modal also blocks close and is cancelled by handle_back.
            settings.CrosshairColorButton.onClick.Invoke();
            Assert.IsTrue(picker.IsOpen);
            settings.Close();
            Assert.IsTrue(settings.IsOpen);
            settings.HandleBack();
            Assert.IsFalse(picker.IsOpen);
            Assert.IsTrue(settings.IsOpen);

            // Graphics tab.
            settings.TabButtons[2].onClick.Invoke();
            Assert.AreEqual(2, settings.ActiveTabIndex);

            settings.FpsLimitButtons[1].onClick.Invoke();
            Assert.AreEqual(60, _settings.FpsLimit);
            Assert.AreEqual(60, Application.targetFrameRate);
            Assert.AreEqual(0, QualitySettings.vSyncCount);
            settings.FpsLimitButtons[3].onClick.Invoke();
            Assert.AreEqual(0, _settings.FpsLimit);
            Assert.AreEqual(-1, Application.targetFrameRate);

            Light sun = GameObject.Find("Sun").GetComponent<Light>();
            Assert.IsNotNull(sun);
            settings.ShadowButtons[0].onClick.Invoke();
            Assert.AreEqual(0, _settings.ShadowQuality);
            Assert.AreEqual(LightShadows.None, sun.shadows);
            settings.ShadowButtons[3].onClick.Invoke();
            Assert.AreEqual(3, _settings.ShadowQuality);
            Assert.AreEqual(LightShadows.Soft, sun.shadows);

            settings.AntialiasingButtons[0].onClick.Invoke();
            Assert.AreEqual(0, _settings.Antialiasing);
            settings.AntialiasingButtons[2].onClick.Invoke();
            Assert.AreEqual(2, _settings.Antialiasing);
            settings.AntialiasingButtons[1].onClick.Invoke();
            Assert.AreEqual(1, _settings.Antialiasing);

            settings.PresetButtons[0].onClick.Invoke();
            Assert.AreEqual(0, _settings.GraphicsQuality);
            Assert.AreEqual(0, _settings.ShadowQuality);
            Assert.AreEqual(0, _settings.Antialiasing);
            settings.PresetButtons[1].onClick.Invoke();
            Assert.AreEqual(2, _settings.GraphicsQuality);
            Assert.AreEqual(2, _settings.ShadowQuality);
            Assert.AreEqual(1, _settings.Antialiasing);
            settings.PresetButtons[2].onClick.Invoke();
            Assert.AreEqual(3, _settings.GraphicsQuality);
            Assert.AreEqual(3, _settings.ShadowQuality);
            Assert.AreEqual(3, _settings.Antialiasing);

            settings.QualityButtons[1].onClick.Invoke();
            Assert.AreEqual(1, _settings.GraphicsQuality);
            AssertScaleLabel(settings, _settings);
            int recommended = _settings.DetectRecommendedQuality();
            settings.AutoQualityButton.onClick.Invoke();
            Assert.AreEqual(recommended, _settings.GraphicsQuality);
            AssertScaleLabel(settings, _settings);
            Assert.AreEqual("Автовыбор для этого устройства: " + _settings.GetQualityName(recommended), settings.RecommendedLabel.text);
            Assert.AreEqual("Устройство: " + _settings.GetDeviceDescription(), settings.DeviceLabel.text);

            // Settings persisted to JSON and reload into a fresh service instance.
            settings.TabButtons[0].onClick.Invoke();
            settings.MasterVolumeSlider.value = 0.42f;
            Assert.AreEqual("42%", settings.MasterVolumeValueLabel.text);
            yield return null;
            var probeObject = new GameObject("SettingsReloadProbe");
            _cleanup.Add(probeObject);
            probeObject.SetActive(false);
            SettingsService probe = probeObject.AddComponent<SettingsService>();
            probe.InitializeForTests(false, _settings.SettingsFilePath, false);
            Assert.AreEqual(_settings.MasterVolume, probe.MasterVolume, 1e-4f);
            Assert.AreEqual(_settings.LookSensitivity, probe.LookSensitivity, 1e-4f);
            Assert.AreEqual(_settings.CrosshairLength, probe.CrosshairLength, 1e-4f);
            Assert.AreEqual(_settings.CrosshairThickness, probe.CrosshairThickness, 1e-4f);
            Assert.AreEqual(_settings.CrosshairGap, probe.CrosshairGap, 1e-4f);
            AssertColor(_settings.CrosshairColor, probe.CrosshairColor, 1e-4f);
            Assert.AreEqual(_settings.FpsLimit, probe.FpsLimit);
            Assert.AreEqual(_settings.ShadowQuality, probe.ShadowQuality);
            Assert.AreEqual(_settings.Antialiasing, probe.Antialiasing);
            Assert.AreEqual(_settings.GraphicsQuality, probe.GraphicsQuality);
            Assert.AreEqual(_settings.GetControlPosition(MobileControlIds.Jump), probe.GetControlPosition(MobileControlIds.Jump));
            Assert.IsTrue(probe.DevShowPolygons);

            // Close settings normally.
            settings.Close();
            Assert.IsFalse(settings.IsOpen);
            Assert.IsFalse(settings.gameObject.activeSelf);
        }

        private static void AssertScaleLabel(SettingsPanelView settings, SettingsService service)
        {
            int percent = Mathf.RoundToInt(service.GetRenderScale() * 100f);
            Vector2Int size = service.GetRenderSize();
            Assert.AreEqual($"Масштаб рендера: {percent}%   ·   3D: {size.x}×{size.y}", settings.QualityScaleLabel.text);
        }

        // ------------------------------------------------------------ benchmark

        [UnityTest]
        public IEnumerator MainMenu_BenchmarkFlow_FromDeveloperPanel_AndResultsPlate()
        {
            yield return LoadAdditive("MainMenu");
            yield return null;
            MainMenuView view = FindMenu();
            _settings.SetFpsLimit(0);
            view.BenchmarkWarmupSeconds = 0.1f;
            view.BenchmarkDurationSeconds = 0.65f;
            Assert.IsNotNull(view.BenchmarkMannequinPrefab);

            bool completed = false;
            BenchmarkStats result = default;
            view.BenchmarkCompleted += stats =>
            {
                result = stats;
                completed = true;
            };

            view.SettingsButton.onClick.Invoke();
            SettingsPanelView settings = view.Settings;
            settings.DeveloperButton.onClick.Invoke();
            DeveloperPanelView dev = settings.DeveloperPanel;
            Assert.IsTrue(dev.IsOpen);
            dev.BenchmarkButton.onClick.Invoke();
            yield return null;

            Assert.IsTrue(view.IsBenchmarkRunning, "benchmark starts from the developer panel");
            Assert.IsFalse(settings.IsOpen, "settings closed for benchmark");
            Assert.IsFalse(dev.IsOpen, "developer panel closed for benchmark");
            Assert.IsFalse(view.MainUI.activeSelf);
            Assert.IsTrue(view.BenchmarkOverlay.activeSelf);
            Assert.IsFalse(view.MenuCamera.enabled);
            Assert.IsFalse(view.MenuListener.enabled);

            // Benchmark scene loads additively with 12 extra neutral mannequins, hidden HUD and firing player.
            float timeout = 4f;
            while (SceneManager.GetSceneByName("Map_Medium").isLoaded == false && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Scene mainScene = SceneManager.GetSceneByName("Map_Medium");
            Assert.IsTrue(mainScene.isLoaded, "benchmark loads Map_Medium additively");
            timeout = 3f;
            while (GameObject.Find("BenchmarkMannequin_00") == null && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(12, Object.FindObjectsByType<Mannequin>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(m => m.name.StartsWith("BenchmarkMannequin_")));
            MainSceneFlow mainFlow = Object.FindAnyObjectByType<MainSceneFlow>();
            Assert.IsNotNull(mainFlow);
            Assert.IsTrue(mainFlow.HasSelectedTeam);
            Assert.AreEqual("blue", mainFlow.SelectedTeam);
            Assert.IsTrue(mainFlow.Player.GameplayActive);
            Assert.IsFalse(mainFlow.Hud.gameObject.activeSelf, "benchmark hides HUD");
            Assert.IsTrue(mainFlow.WallGun.Player == mainFlow.Player, "benchmark hands the player to the wall gun");
            GameObject benchmarkCameraObject = GameObject.Find("BenchmarkCamera");
            Assert.IsNotNull(benchmarkCameraObject, "benchmark camera exists");
            Camera benchmarkCamera = benchmarkCameraObject.GetComponent<Camera>();
            Assert.IsNotNull(benchmarkCamera);
            Assert.IsTrue(benchmarkCamera.enabled);
            Assert.AreEqual(78f, benchmarkCamera.fieldOfView, 1e-3f);
            Assert.AreEqual(0.05f, benchmarkCamera.nearClipPlane, 1e-3f);
            Assert.AreEqual(80f, benchmarkCamera.farClipPlane, 1e-3f);
            Assert.IsFalse(mainFlow.Player.CameraRig.GameplayCamera.enabled, "benchmark camera replaces gameplay camera");

            // Live status shows warmup / FPS once sampling starts.
            timeout = 5f;
            bool sawLiveStatus = false;
            while (!completed && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                if (view.BenchmarkStatusLabel.text.StartsWith("FPS: "))
                {
                    sawLiveStatus = true;
                }

                yield return null;
            }

            Assert.IsTrue(completed, "benchmark finishes and raises BenchmarkCompleted");
            Assert.IsTrue(result.HasResult, "benchmark produced samples");
            Assert.Greater(result.Frames, 5);
            Assert.Greater(result.FpsMax, 0f);
            Assert.Greater(result.FpsMin, 0f);
            Assert.GreaterOrEqual(result.FpsMax, result.FpsAvg);
            Assert.LessOrEqual(result.FpsMin, result.FpsAvg);
            Assert.GreaterOrEqual(result.FpsAvg, result.FpsLow);
            Assert.AreEqual(1, result.Seconds);
            Assert.IsTrue(sawLiveStatus, "progress overlay updated with live FPS");
            yield return null;
            yield return null;

            Assert.IsFalse(view.IsBenchmarkRunning);
            Assert.IsFalse(view.BenchmarkOverlay.activeSelf);
            Assert.IsTrue(view.BenchmarkResults.activeSelf);
            Assert.IsTrue(view.MainUI.activeSelf);
            Assert.IsTrue(view.MenuCamera.enabled);
            Assert.IsTrue(view.MenuListener.enabled);
            Assert.IsTrue(view.StatMaxValueLabel.gameObject.activeInHierarchy);
            Assert.AreEqual(result.FpsMax.ToString("0.0", CultureInfo.InvariantCulture), view.StatMaxValueLabel.text);
            Assert.AreEqual(result.FpsMin.ToString("0.0", CultureInfo.InvariantCulture), view.StatMinValueLabel.text);
            Assert.AreEqual(result.FpsAvg.ToString("0.0", CultureInfo.InvariantCulture), view.StatAvgValueLabel.text);
            Assert.AreEqual(result.FpsLow.ToString("0.0", CultureInfo.InvariantCulture), view.StatLowValueLabel.text);
            StringAssert.Contains("КАДРОВ: " + result.Frames, view.BenchmarkFramesLabel.text);
            StringAssert.Contains("ДЛИТЕЛЬНОСТЬ: 1 СЕК", view.BenchmarkFramesLabel.text);
            StringAssert.Contains("FPS-ЛИМИТ: ВЫКЛ", view.BenchmarkFramesLabel.text);
            Assert.IsFalse(SceneManager.GetSceneByName("Map_Medium").isLoaded, "benchmark unloads the temporary Map_Medium scene");
            Assert.AreEqual(_originalAdaptive, _settings.AdaptiveResolution, "adaptive resolution restored");
            Assert.AreEqual(-1, Application.targetFrameRate, "unlimited FPS restored");

            // Menu scene remains the only one with a single active listener.
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, listeners.Count(l => l.enabled && l.gameObject.activeInHierarchy));

            view.ResultsCloseButton.onClick.Invoke();
            Assert.IsFalse(view.BenchmarkResults.activeSelf);

            // Empty/failed results plate path.
            view.ShowBenchmarkResults(default);
            Assert.IsTrue(view.BenchmarkResults.activeSelf);
            TMP_Text failedLabel = MenuUiRuntime.FindDeep<TMP_Text>(view.BenchmarkResults.transform, "BenchmarkFailedLabel");
            Assert.IsNotNull(failedLabel);
            Assert.IsTrue(failedLabel.gameObject.activeSelf, "failed results plate shows the failure text");
            Assert.AreEqual(string.Empty, view.BenchmarkFramesLabel.text);
            Transform statsContainer = MenuUiRuntime.FindDeep(view.BenchmarkResults.transform, "StatsContainer");
            Assert.IsNotNull(statsContainer);
            Assert.IsFalse(statsContainer.gameObject.activeSelf, "empty result hides the four stat rows");
            view.ResultsCloseButton.onClick.Invoke();
            Assert.IsFalse(view.BenchmarkResults.activeSelf);
        }
    }
}
