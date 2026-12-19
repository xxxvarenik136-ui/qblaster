using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.UI;
using QBLASTER.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SettingsService = QBLASTER.Settings.SettingsService;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 9: Main startup/team selection/spawn, all three weapon families,
    /// WallGun, death/respawn HUD + DeathCamera + single listener, Esc quit; Arsenal immediate active
    /// state, back button/ESC, death wiring, blockers; and the full Boot → MainMenu → Main → MainMenu
    /// → Arsenal → MainMenu scene cycle with SceneLoader.
    /// </summary>
    public sealed class Module9PlayModeTests
    {
        private const string TestSceneName = "Module9PlayModeTestScene";

        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private Scene _testScene;
        private SettingsService _settings;
        private float _originalLook;
        private float _originalLength;
        private float _originalThickness;
        private float _originalGap;
        private Color _originalColor;
        private bool _originalShowFps;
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

            Scene active = SceneManager.GetActiveScene();
            if (_testScene.IsValid() && _testScene.isLoaded && active != _testScene)
            {
                SceneManager.SetActiveScene(_testScene);
            }

            foreach (string sceneName in new[] { "MainMenu", "Map_Small", "Map_Medium", "Map_Big", "Arsenal" })
            {
                Scene scene = SceneManager.GetSceneByName(sceneName);
                if (scene.IsValid() && scene.isLoaded && scene != SceneManager.GetActiveScene())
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

        private IEnumerator WaitForActiveScene(string sceneName, float timeoutSeconds)
        {
            float remaining = timeoutSeconds;
            while (SceneManager.GetActiveScene().name != sceneName && remaining > 0f)
            {
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static int CountActiveListeners()
        {
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return listeners.Count(l => l.enabled && l.gameObject.activeInHierarchy);
        }

        private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 0.02f)
        {
            Assert.Less(Vector3.Distance(expected, actual), tolerance, $"Expected {expected}, got {actual}");
        }

        // ------------------------------------------------------------ Main scene flow

        [UnityTest]
        public IEnumerator WeaponMap_TeamSelectSpawnWeaponsWallGunDeathRespawnAndQuit()
        {
            yield return LoadAdditive("Map_Small");
            yield return null;

            MainSceneFlow flow = Object.FindAnyObjectByType<MainSceneFlow>();
            Assert.IsNotNull(flow);
            PlayerController player = flow.Player;
            MannequinManager manager = flow.Mannequins;
            HudController hud = flow.Hud;
            TeamSelectView select = flow.TeamSelect;
            WallGun wallGun = flow.WallGun;
            PlayerCamera cameraRig = player.CameraRig;

            // Start state: player hidden/physics off, TeamSelect up, HUD bound, mannequins waiting.
            Assert.IsFalse(flow.HasSelectedTeam);
            Assert.AreEqual(0, manager.Count);
            Assert.IsFalse(player.GameplayActive);
            Assert.IsTrue(player.IsSelectionHidden);
            Assert.IsFalse(player.CharacterController.enabled);
            Assert.IsFalse(player.InputSource.enabled);
            Assert.IsTrue(select.gameObject.activeSelf);
            Assert.IsTrue(hud.IsBound);
            Assert.IsTrue(hud.HudCanvas.enabled);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
            Assert.IsFalse(hud.MobileControls.InputEnabled);
            Assert.IsFalse(hud.Hotbar.InputEnabled);
            Assert.AreSame(player, wallGun.Player);
            AssertNear(new Vector3(0f, 0f, -3.5f), player.transform.position, 0.05f);
            Assert.AreEqual(1, CountActiveListeners());
            yield return null;
            Assert.AreEqual(0, wallGun.FireCount, "wall gun stays silent before team selection");

            // TeamSelect raw choice (same path as clicking BLUE).
            select.Choose(PlayerTuning.TeamBlue);
            yield return null;
            Assert.IsTrue(flow.HasSelectedTeam);
            Assert.AreEqual("blue", flow.SelectedTeam);
            Assert.IsFalse(select.gameObject.activeSelf);
            Assert.AreEqual("blue", player.GetTeam());
            Assert.IsTrue(player.GameplayActive);
            Assert.IsFalse(player.IsSelectionHidden);
            Assert.IsTrue(player.CharacterController.enabled);
            Assert.IsTrue(player.InputSource.enabled);
            Assert.AreEqual(3, manager.Count, "mannequin manager spawns 3 after team selection");
            Assert.AreEqual("blue", manager.PlayerTeam);
            Assert.AreEqual("Mannequin_red_0", manager.GetMannequin(0).name);
            Assert.AreEqual("Mannequin_blue_1", manager.GetMannequin(1).name);
            Assert.AreEqual("Mannequin_red_2", manager.GetMannequin(2).name);
            Assert.IsTrue(hud.MobileControls.InputEnabled);
            Assert.IsTrue(hud.Hotbar.InputEnabled);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.GreaterOrEqual(player.transform.position.y, 0f, "player stays on the arena floor");
            Assert.Less(player.transform.position.y, 0.2f);
            Assert.AreEqual(0f, player.transform.position.x, 0.05f);
            Assert.AreEqual(-3.5f, player.transform.position.z, 0.05f);

            // All three weapons work in Main (B starter, A and C collected like pickups do).
            WeaponInventory inventory = player.Inventory;
            PlayerWeaponController weapons = player.Weapons;
            var shots = new List<string>();
            weapons.ShotFired += definition => shots.Add(definition.id);
            player.CollectWeapon("a", 30);
            Assert.AreEqual("a", inventory.ActiveSlot.Id);
            player.StartFiring();
            yield return new WaitForSeconds(0.35f);
            player.StopFiring();
            yield return null;
            Assert.IsTrue(shots.Contains("a"), "A fires in Main");

            inventory.Collect("c", 30);
            Assert.AreEqual("c", inventory.ActiveSlot.Id);
            player.StartFiring();
            yield return new WaitForSeconds(0.45f);
            player.StopFiring();
            yield return null;
            Assert.IsTrue(shots.Contains("c"), "C fires in Main");

            inventory.EquipSlot(0);
            Assert.AreEqual("b", inventory.ActiveSlot.Id);
            player.StartFiring();
            yield return new WaitForSeconds(0.35f);
            player.StopFiring();
            yield return null;
            Assert.IsTrue(shots.Contains("b"), "B fires in Main");

            // Wall gun fires after its 3 s cooldown.
            float wait = 4f;
            while (wallGun.FireCount == 0 && wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Greater(wallGun.FireCount, 0, "wall gun fires in Main once the player is active");

            // Death: HUD hides, DeathOverlay shows, DeathCamera/listener take over, input disabled.
            int ammoA = inventory.Slots[1].Ammo;
            int ammoC = inventory.Slots[2].Ammo;
            Assert.IsTrue(inventory.Slots[1].Owned);
            Assert.IsTrue(inventory.Slots[2].Owned);
            player.TakeDamage(PlayerLifecycle.MaxHealth, "test");
            yield return null;
            Assert.IsFalse(player.IsAlive());
            Assert.IsFalse(hud.HudCanvas.enabled);
            Assert.IsTrue(hud.DeathOverlayCanvas.enabled);
            Assert.IsTrue(hud.DeathTimer.IsTimerActive);
            Assert.IsFalse(hud.MobileControls.InputEnabled);
            Assert.IsFalse(hud.Hotbar.InputEnabled);
            Assert.IsTrue(cameraRig.DeathCameraActive);
            Assert.IsTrue(cameraRig.DeathCamera.enabled);
            Assert.IsFalse(cameraRig.GameplayCamera.enabled);
            Assert.AreEqual(1, CountActiveListeners(), "death swaps to exactly one active listener");

            // Wait ~5 s for respawn.
            wait = 6.5f;
            while (!player.IsAlive() && wait > 0f)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(player.IsAlive(), "player respawns after 5 s");
            yield return null;
            Assert.AreEqual(PlayerLifecycle.MaxHealth, player.Health);
            Assert.IsTrue(hud.HudCanvas.enabled);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
            Assert.IsFalse(hud.DeathTimer.IsTimerActive);
            Assert.IsFalse(cameraRig.DeathCameraActive);
            Assert.IsTrue(cameraRig.GameplayCamera.enabled);
            Assert.IsTrue(hud.MobileControls.InputEnabled);
            Assert.IsTrue(hud.Hotbar.InputEnabled);
            Assert.AreEqual(ammoA, inventory.Slots[1].Ammo, "respawn keeps A ammo");
            Assert.AreEqual(ammoC, inventory.Slots[2].Ammo, "respawn keeps C ammo");
            Assert.Greater(inventory.Slots[0].Ammo, 0, "starter B remains owned");
            AssertNear(new Vector3(0f, 0f, -3.5f), player.transform.position, 0.3f);
            Assert.AreEqual(1, CountActiveListeners());

            // Esc requests quit (QuitEnabled=false keeps the test alive).
            flow.QuitEnabled = false;
            int quitEvents = 0;
            flow.QuitRequested += () => quitEvents++;
            flow.RequestQuit();
            Assert.AreEqual(1, quitEvents);

            bool addedKeyboard = Keyboard.current == null;
            Keyboard keyboard = addedKeyboard ? InputSystem.AddDevice<Keyboard>() : Keyboard.current;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
            Assert.AreEqual(2, quitEvents, "Esc in Main requests quit");
            if (addedKeyboard && keyboard.added)
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        // ------------------------------------------------------------ Arsenal flow

        [UnityTest]
        public IEnumerator ArsenalScene_StartsActiveWithoutTeamSelect_BackButtonAndDeathWiring()
        {
            yield return LoadAdditive("Arsenal");
            yield return null;

            ArsenalSceneFlow flow = Object.FindAnyObjectByType<ArsenalSceneFlow>();
            Assert.IsNotNull(flow);
            PlayerController player = flow.Player;
            HudController hud = flow.Hud;
            Assert.IsNotNull(player);
            Assert.IsNotNull(hud);
            Assert.IsNotNull(hud.TeamSelect);
            Assert.IsFalse(hud.TeamSelect.gameObject.activeSelf, "Arsenal hides TeamSelect");
            Assert.AreEqual("blue", player.GetTeam());
            Assert.IsTrue(player.GameplayActive);
            Assert.IsFalse(player.IsSelectionHidden);
            Assert.IsTrue(player.CharacterController.enabled);
            Assert.IsTrue(player.InputSource.enabled);
            Assert.AreEqual(2f, player.AimPitchDegrees, 1e-3f);
            Assert.IsTrue(hud.IsBound);
            Assert.IsTrue(hud.HudCanvas.enabled);
            Assert.IsFalse(hud.DeathOverlayCanvas.enabled);
            Assert.IsTrue(hud.MobileControls.InputEnabled);
            Assert.IsTrue(hud.Hotbar.InputEnabled);
            Assert.AreSame(player, flow.WallGun.Player);
            AssertNear(new Vector3(0f, 0f, -4.5f), player.transform.position, 0.1f);
            Assert.AreEqual(1, CountActiveListeners());

            // Back button blocker registered on mobile controls (hotbar, hidden TeamSelect, back button).
            Assert.IsNotNull(flow.BackButton);
            Assert.IsTrue(hud.MobileControls.IsBlocker((RectTransform)flow.BackButton.transform), "back button is a UI blocker");
            Assert.AreEqual(3, hud.MobileControls.BlockerCount);

            Assert.AreEqual(8, Object.FindObjectsByType<ArsenalTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length);
            string[] pickupIds = Object.FindObjectsByType<ArsenalPickup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Select(p => p.WeaponId)
                .OrderBy(id => id)
                .ToArray();
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, pickupIds);

            // Back button requests transition to MainMenu (transitions disabled for the test).
            flow.SceneTransitionsEnabled = false;
            var requests = new List<string>();
            flow.SceneChangeRequested += name => requests.Add(name);
            flow.BackButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "MainMenu" }, requests.ToArray());

            // Death switches HUD/DeathOverlay/DeathCamera and input exactly like Main.
            player.TakeDamage(PlayerLifecycle.MaxHealth, "test");
            yield return null;
            Assert.IsFalse(player.IsAlive());
            Assert.IsFalse(hud.HudCanvas.enabled);
            Assert.IsTrue(hud.DeathOverlayCanvas.enabled);
            Assert.IsTrue(hud.DeathTimer.IsTimerActive);
            Assert.IsFalse(hud.MobileControls.InputEnabled);
            Assert.IsFalse(hud.Hotbar.InputEnabled);
            Assert.IsTrue(player.CameraRig.DeathCameraActive);
            Assert.IsTrue(flow.DeathCamera.enabled);
            Assert.IsFalse(player.CameraRig.GameplayCamera.enabled);
            Assert.AreEqual(1, CountActiveListeners());
        }

        // ------------------------------------------------------------ full scene cycle

        [UnityTest]
        public IEnumerator BootAndSceneLoader_FullCycle_MenuMainArsenalAndBack()
        {
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return WaitForActiveScene("MainMenu", 5f);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "Boot loads MainMenu");
            MainMenuView menu = Object.FindAnyObjectByType<MainMenuView>();
            Assert.IsNotNull(menu);
            Assert.AreEqual("MainMenu", GameServices.Scenes.CurrentSceneName);

            menu.PlayGame();
            Assert.IsTrue(menu.MapSelectDialog.activeSelf, "PLAY opens the map selection dialog");
            menu.MapSmallButton.onClick.Invoke();
            yield return null;
            yield return WaitForActiveScene("Map_Small", 5f);
            Assert.AreEqual("Map_Small", SceneManager.GetActiveScene().name, "map choice loads Map_Small");
            MainSceneFlow mainFlow = Object.FindAnyObjectByType<MainSceneFlow>();
            Assert.IsNotNull(mainFlow);
            Assert.IsTrue(mainFlow.TeamSelect.gameObject.activeSelf);
            Assert.AreEqual(0, mainFlow.Mannequins.Count);
            mainFlow.SelectTeam(PlayerTuning.TeamBlue);
            yield return null;
            Assert.IsTrue(mainFlow.HasSelectedTeam);
            Assert.AreEqual(3, mainFlow.Mannequins.Count);

            GameServices.Scenes.LoadScene("MainMenu");
            yield return null;
            yield return WaitForActiveScene("MainMenu", 5f);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            menu = Object.FindAnyObjectByType<MainMenuView>();
            Assert.IsNotNull(menu);
            Assert.IsNull(Object.FindAnyObjectByType<HudController>(), "HUD is not left over in MainMenu");
            Assert.IsNull(Object.FindAnyObjectByType<WeaponHotbarView>());
            Assert.IsNull(Object.FindAnyObjectByType<MobileControlsView>());

            menu.ArsenalButton.onClick.Invoke();
            yield return null;
            yield return WaitForActiveScene("Arsenal", 5f);
            Assert.AreEqual("Arsenal", SceneManager.GetActiveScene().name, "АРСЕНАЛ loads Arsenal");
            ArsenalSceneFlow arsenalFlow = Object.FindAnyObjectByType<ArsenalSceneFlow>();
            Assert.IsNotNull(arsenalFlow);
            Assert.IsTrue(arsenalFlow.Player.GameplayActive);
            Assert.AreEqual(1, CountActiveListeners());
            Assert.IsNotNull(GameObject.Find("ArsenalHud"));

            arsenalFlow.BackButton.onClick.Invoke();
            yield return null;
            yield return WaitForActiveScene("MainMenu", 5f);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "back button returns to MainMenu");
            Assert.IsNull(Object.FindAnyObjectByType<HudController>());
            Assert.IsNull(Object.FindAnyObjectByType<ArsenalSceneFlow>());
            Assert.AreEqual(1, CountActiveListeners(), "one listener on the MainMenu camera");
            Assert.IsTrue(GameServices.IsReady);
            Assert.IsTrue(GameServices.Root.activeInHierarchy);
            Assert.AreEqual(1f, Time.timeScale, 1e-4f);
            Assert.AreEqual("MainMenu", GameServices.Scenes.CurrentSceneName);
            Assert.IsNotNull(Object.FindAnyObjectByType<MainMenuView>());
        }
    }
}
