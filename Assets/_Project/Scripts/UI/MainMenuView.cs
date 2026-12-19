using System;
using System.Globalization;
using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using QBLASTER.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Module 8.1 main menu controller (Godot main_menu.gd): lives on the MainMenuHud prefab.
    /// Sets up the showcase hero, wires PLAY/ARSENAL/SETTINGS/FRIENDS/QUIT, Esc priority, friends
    /// dialog, benchmark progress overlay and the four-row results plate.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MainMenuView : MonoBehaviour
    {
        public const string FriendsMessage = "Список друзей появится в следующем обновлении.";
        public const string BenchmarkWarmupText = "ПРОГРЕВ СЦЕНЫ...";
        public const string BenchmarkFailedText = "БЕНЧМАРК НЕ ЗАПУСТИЛСЯ";
        public const string MapSelectTitle = "ВЫБОР КАРТЫ";
        public const string ArsenalSceneName = "Arsenal";
        public const string MainMenuSceneName = "MainMenu";

        public static readonly Vector3 CameraTarget = new Vector3(1.85f, 1.15f, -1.35f);

        [Header("Scene references")]
        [SerializeField] private PlayerController hero;
        [SerializeField] private Camera menuCamera;
        [SerializeField] private AudioListener menuListener;
        [SerializeField] private GameObject benchmarkMannequinPrefab;
        [SerializeField] private float benchmarkWarmupSeconds = BenchmarkRunner.WarmupSecondsDefault;
        [SerializeField] private float benchmarkDurationSeconds = BenchmarkRunner.DurationSecondsDefault;

        [SerializeField] private GameObject mainUi;
        [SerializeField] private SettingsPanelView settingsPanel;
        [SerializeField] private GameObject mapSelectDialog;
        [SerializeField] private GameObject friendsDialog;
        [SerializeField] private GameObject benchmarkOverlay;
        [SerializeField] private GameObject benchmarkResults;
        [SerializeField] private Button playButton;
        [SerializeField] private Button mapSmallButton;
        [SerializeField] private Button mapMediumButton;
        [SerializeField] private Button mapBigButton;
        [SerializeField] private Button mapSelectBackButton;
        [SerializeField] private Button arsenalButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button friendsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button friendsBackButton;
        [SerializeField] private Button resultsCloseButton;
        [SerializeField] private TMP_Text benchmarkStatusLabel;
        [SerializeField] private TMP_Text benchmarkFramesLabel;
        [SerializeField] private GameObject benchmarkStatsContainer;
        [SerializeField] private TMP_Text benchmarkFailedLabel;
        [SerializeField] private TMP_Text statMaxValue;
        [SerializeField] private TMP_Text statMinValue;
        [SerializeField] private TMP_Text statAvgValue;
        [SerializeField] private TMP_Text statLowValue;

        private bool _initialized;
        private bool _transitioning;
        private bool _benchmarkRunning;
        private BenchmarkRunner _benchmarkRunner;
        private BenchmarkStats _lastStats;

        public event Action<string> SceneChangeRequested;
        public event Action QuitRequested;
        public event Action<BenchmarkStats> BenchmarkCompleted;

        public bool SceneTransitionsEnabled { get; set; } = true;
        public bool QuitEnabled { get; set; } = true;
        public bool IsTransitioning => _transitioning;
        public bool IsBenchmarkRunning => _benchmarkRunning;
        public GameObject MainUI => mainUi;
        public SettingsPanelView Settings => settingsPanel;
        public GameObject MapSelectDialog => mapSelectDialog;
        public GameObject FriendsDialog => friendsDialog;
        public GameObject BenchmarkOverlay => benchmarkOverlay;
        public GameObject BenchmarkResults => benchmarkResults;
        public Button PlayButton => playButton;
        public Button MapSmallButton => mapSmallButton;
        public Button MapMediumButton => mapMediumButton;
        public Button MapBigButton => mapBigButton;
        public Button MapSelectBackButton => mapSelectBackButton;
        public Button ArsenalButton => arsenalButton;
        public Button SettingsButton => settingsButton;
        public Button FriendsButton => friendsButton;
        public Button QuitButton => quitButton;
        public Button FriendsBackButton => friendsBackButton;
        public Button ResultsCloseButton => resultsCloseButton;
        public TMP_Text BenchmarkStatusLabel => benchmarkStatusLabel;
        public TMP_Text BenchmarkFramesLabel => benchmarkFramesLabel;
        public TMP_Text StatMaxValueLabel => statMaxValue;
        public TMP_Text StatMinValueLabel => statMinValue;
        public TMP_Text StatAvgValueLabel => statAvgValue;
        public TMP_Text StatLowValueLabel => statLowValue;
        public PlayerController Hero => hero;
        public Camera MenuCamera => menuCamera;
        public AudioListener MenuListener => menuListener;
        public BenchmarkRunner ActiveBenchmarkRunner => _benchmarkRunner;
        public BenchmarkStats LastBenchmarkStats => _lastStats;
        public float BenchmarkWarmupSeconds
        {
            get => benchmarkWarmupSeconds;
            set => benchmarkWarmupSeconds = Mathf.Max(0f, value);
        }

        public float BenchmarkDurationSeconds
        {
            get => benchmarkDurationSeconds;
            set => benchmarkDurationSeconds = Mathf.Max(0.05f, value);
        }

        public GameObject BenchmarkMannequinPrefab
        {
            get => benchmarkMannequinPrefab;
            set => benchmarkMannequinPrefab = value;
        }

        public void Configure(
            PlayerController heroPlayer,
            Camera camera,
            AudioListener listener,
            GameObject mannequinPrefab,
            string gameScene = null,
            string arsenalScene = ArsenalSceneName)
        {
            hero = heroPlayer;
            menuCamera = camera;
            menuListener = listener;
            benchmarkMannequinPrefab = mannequinPrefab;
            _ = gameScene;
            _ = arsenalScene;
            _initialized = false;
        }

        private void Awake()
        {
            ResolveReferences();
            Initialize();
            DisableHeroForDisplay();
        }

        private void Start()
        {
            ResolveReferences();
            Initialize();
            FinishHeroDisplaySetup();
            SetupMenuCamera();
        }

        private void OnDestroy()
        {
            if (settingsPanel != null)
            {
                settingsPanel.BenchmarkRequested -= StartBenchmark;
            }

            if (_benchmarkRunner != null)
            {
                _benchmarkRunner.Finished -= HandleBenchmarkFinished;
            }
        }

        private void ResolveReferences()
        {
            hero ??= FindAnyObjectByType<PlayerController>();
            mainUi ??= FindGameObject(transform, "MainMenuUI");
            settingsPanel ??= MenuUiRuntime.FindFirst<SettingsPanelView>(transform);
            mapSelectDialog ??= FindGameObject(transform, "MapSelectDialog");
            friendsDialog ??= FindGameObject(transform, "FriendsDialog");
            benchmarkOverlay ??= FindGameObject(transform, "BenchmarkOverlay");
            benchmarkResults ??= FindGameObject(transform, "BenchmarkResults");
            playButton ??= MenuUiRuntime.FindButton(transform, "PlayButton");
            Transform mapRoot = mapSelectDialog != null ? mapSelectDialog.transform : transform;
            mapSmallButton ??= MenuUiRuntime.FindButton(mapRoot, "MapSmallButton");
            mapMediumButton ??= MenuUiRuntime.FindButton(mapRoot, "MapMediumButton");
            mapBigButton ??= MenuUiRuntime.FindButton(mapRoot, "MapBigButton");
            mapSelectBackButton ??= MenuUiRuntime.FindButton(mapRoot, "MapSelectBackButton");
            arsenalButton ??= MenuUiRuntime.FindButton(transform, "ArsenalButton");
            settingsButton ??= MenuUiRuntime.FindButton(transform, "SettingsButton");
            friendsButton ??= MenuUiRuntime.FindButton(transform, "FriendsButton");
            quitButton ??= MenuUiRuntime.FindButton(transform, "QuitButton");
            friendsBackButton ??= MenuUiRuntime.FindButton(friendsDialog != null ? friendsDialog.transform : transform, "BackButton");
            resultsCloseButton ??= MenuUiRuntime.FindButton(benchmarkResults != null ? benchmarkResults.transform : transform, "CloseButton");
            benchmarkStatusLabel ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkOverlay != null ? benchmarkOverlay.transform : transform, "BenchmarkStatus");
            benchmarkFramesLabel ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkResults != null ? benchmarkResults.transform : transform, "BenchmarkFrames");
            benchmarkStatsContainer ??= FindGameObject(benchmarkResults != null ? benchmarkResults.transform : transform, "StatsContainer");
            benchmarkFailedLabel ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkResults != null ? benchmarkResults.transform : transform, "BenchmarkFailedLabel");
            statMaxValue ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkResults != null ? benchmarkResults.transform : transform, "StatMaxValue");
            statMinValue ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkResults != null ? benchmarkResults.transform : transform, "StatMinValue");
            statAvgValue ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkResults != null ? benchmarkResults.transform : transform, "StatAvgValue");
            statLowValue ??= MenuUiRuntime.FindDeep<TMP_Text>(benchmarkResults != null ? benchmarkResults.transform : transform, "StatLowValue");
        }

        private static GameObject FindGameObject(Transform root, string name)
        {
            Transform found = MenuUiRuntime.FindDeep(root, name);
            return found != null ? found.gameObject : null;
        }

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            settingsPanel?.InitializeReferences();
            if (settingsPanel != null)
            {
                settingsPanel.BenchmarkRequested -= StartBenchmark;
                settingsPanel.BenchmarkRequested += StartBenchmark;
            }

            playButton?.onClick.AddListener(PlayGame);
            mapSmallButton?.onClick.AddListener(SelectSmallMap);
            mapMediumButton?.onClick.AddListener(SelectMediumMap);
            mapBigButton?.onClick.AddListener(SelectBigMap);
            mapSelectBackButton?.onClick.AddListener(CloseMapSelect);
            arsenalButton?.onClick.AddListener(OpenArsenal);
            settingsButton?.onClick.AddListener(OpenSettings);
            friendsButton?.onClick.AddListener(OpenFriends);
            quitButton?.onClick.AddListener(RequestQuit);
            friendsBackButton?.onClick.AddListener(CloseFriends);
            resultsCloseButton?.onClick.AddListener(HideBenchmarkResults);

            if (mainUi != null)
            {
                mainUi.SetActive(true);
            }

            mapSelectDialog?.SetActive(false);

            if (friendsDialog != null)
            {
                friendsDialog.SetActive(false);
            }

            if (benchmarkOverlay != null)
            {
                benchmarkOverlay.SetActive(false);
            }

            if (benchmarkResults != null)
            {
                benchmarkResults.SetActive(false);
            }

            settingsPanel?.HideImmediate();
            _initialized = true;
        }

        private void SetupMenuCamera()
        {
            if (menuCamera == null)
            {
                return;
            }

            if (menuListener == null)
            {
                menuListener = menuCamera.GetComponent<AudioListener>();
            }

            menuCamera.enabled = true;
            if (menuListener != null)
            {
                menuListener.enabled = true;
            }

            menuCamera.transform.LookAt(CameraTarget, Vector3.up);
        }

        private void DisableHeroForDisplay()
        {
            if (hero == null)
            {
                return;
            }

            hero.LocalController = false;
            hero.GameplayActive = false;
            if (hero.CharacterController != null)
            {
                hero.CharacterController.enabled = false;
            }

            if (hero.InputSource != null)
            {
                hero.InputSource.enabled = false;
            }

            if (hero.CameraRig != null)
            {
                hero.CameraRig.enabled = false;
            }

            if (hero.AnimationController != null)
            {
                hero.AnimationController.enabled = false;
            }

            foreach (Camera camera in hero.GetComponentsInChildren<Camera>(true))
            {
                camera.enabled = false;
            }

            foreach (AudioListener listener in hero.GetComponentsInChildren<AudioListener>(true))
            {
                listener.enabled = false;
            }

            hero.gameObject.layer = 0;
        }

        private void FinishHeroDisplaySetup()
        {
            if (hero == null)
            {
                return;
            }

            hero.SetTeam(PlayerTuning.TeamBlue);
            hero.SetSelectionHidden(false);
            if (hero.CharacterController != null)
            {
                hero.CharacterController.enabled = false;
            }

            hero.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            hero.SetAimPitchDegrees(0f);
            hero.Inventory?.Collect("a", WeaponTuning.DefaultStartAmmo);
            hero.Inventory?.EquipSlot(1);
            hero.Weapons?.SetDisplayPose();
            if (hero.Animator != null)
            {
                hero.Animator.Play(Animator.StringToHash("Idle_A"), 0, 0f);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_benchmarkRunning && _benchmarkRunner != null)
            {
                if (benchmarkStatusLabel != null)
                {
                    if (_benchmarkRunner.Elapsed <= 0f)
                    {
                        benchmarkStatusLabel.text = BenchmarkWarmupText;
                    }
                    else
                    {
                        benchmarkStatusLabel.text = string.Format(
                            CultureInfo.InvariantCulture,
                            "FPS: {0}      {1:0.0} / {2:0} СЕК",
                            Mathf.RoundToInt(_benchmarkRunner.LiveFps),
                            _benchmarkRunner.Elapsed,
                            _benchmarkRunner.DurationSeconds);
                    }
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                HandleEscape();
            }
        }

        public void HandleEscape()
        {
            if (_benchmarkRunning)
            {
                return;
            }

            if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.HandleBack();
                return;
            }

            if (mapSelectDialog != null && mapSelectDialog.activeSelf)
            {
                CloseMapSelect();
                return;
            }

            if (friendsDialog != null && friendsDialog.activeSelf)
            {
                friendsDialog.SetActive(false);
            }
        }

        /// <summary>PLAY opens the map picker; choosing a map starts that arena scene.</summary>
        public void PlayGame()
        {
            OpenMapSelect();
        }

        public void OpenMapSelect()
        {
            if (_transitioning || _benchmarkRunning)
            {
                return;
            }

            settingsPanel?.HideImmediate();
            friendsDialog?.SetActive(false);
            mapSelectDialog?.SetActive(true);
        }

        public void CloseMapSelect()
        {
            mapSelectDialog?.SetActive(false);
        }

        public void SelectSmallMap()
        {
            SelectMap(MapCatalog.SmallSceneName);
        }

        public void SelectMediumMap()
        {
            SelectMap(MapCatalog.MediumSceneName);
        }

        public void SelectBigMap()
        {
            SelectMap(MapCatalog.BigSceneName);
        }

        public void SelectMap(string sceneName)
        {
            if (_transitioning || _benchmarkRunning || string.IsNullOrEmpty(sceneName))
            {
                return;
            }

            mapSelectDialog?.SetActive(false);
            RequestScene(sceneName);
        }

        public void OpenArsenal()
        {
            RequestScene(ArsenalSceneName);
        }

        private void RequestScene(string sceneName)
        {
            if (_transitioning || _benchmarkRunning)
            {
                return;
            }

            SceneChangeRequested?.Invoke(sceneName);
            if (!SceneTransitionsEnabled)
            {
                return;
            }

            _transitioning = true;
            if (GameServices.IsReady && GameServices.Scenes != null)
            {
                GameServices.Scenes.LoadScene(sceneName);
            }
            else
            {
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            }
        }

        public void OpenSettings()
        {
            if (_benchmarkRunning || _transitioning)
            {
                return;
            }

            settingsPanel?.Open();
        }

        public void OpenFriends()
        {
            if (_benchmarkRunning || _transitioning)
            {
                return;
            }

            if (friendsDialog != null)
            {
                friendsDialog.SetActive(true);
            }
        }

        public void CloseFriends()
        {
            friendsDialog?.SetActive(false);
        }

        public void RequestQuit()
        {
            QuitRequested?.Invoke();
            if (QuitEnabled)
            {
                Application.Quit();
            }
        }

        public void StartBenchmark()
        {
            StartBenchmarkInternal();
        }

        private void StartBenchmarkInternal()
        {
            if (_benchmarkRunning || _transitioning)
            {
                return;
            }

            _benchmarkRunning = true;
            _lastStats = default;
            benchmarkResults?.SetActive(false);
            mainUi?.SetActive(false);
            mapSelectDialog?.SetActive(false);
            friendsDialog?.SetActive(false);
            settingsPanel?.HideImmediate();
            benchmarkOverlay?.SetActive(true);
            if (benchmarkStatusLabel != null)
            {
                benchmarkStatusLabel.text = BenchmarkWarmupText;
            }

            if (menuCamera != null)
            {
                menuCamera.enabled = false;
            }

            if (menuListener != null)
            {
                menuListener.enabled = false;
            }

            var runnerObject = new GameObject("BenchmarkRunner");
            runnerObject.transform.SetParent(transform, false);
            _benchmarkRunner = runnerObject.AddComponent<BenchmarkRunner>();
            _benchmarkRunner.Configure(benchmarkMannequinPrefab, benchmarkWarmupSeconds, benchmarkDurationSeconds);
            _benchmarkRunner.Finished += HandleBenchmarkFinished;
            _benchmarkRunner.Begin();
        }

        private void HandleBenchmarkFinished(BenchmarkStats stats)
        {
            if (_benchmarkRunner != null)
            {
                _benchmarkRunner.Finished -= HandleBenchmarkFinished;
                Destroy(_benchmarkRunner.gameObject);
                _benchmarkRunner = null;
            }

            benchmarkOverlay?.SetActive(false);
            _benchmarkRunning = false;
            if (menuCamera != null)
            {
                menuCamera.enabled = true;
            }

            if (menuListener != null)
            {
                menuListener.enabled = true;
            }

            mainUi?.SetActive(true);
            _lastStats = stats;
            ShowBenchmarkResults(stats);
            BenchmarkCompleted?.Invoke(stats);
        }

        public void ShowBenchmarkResults(BenchmarkStats stats)
        {
            if (benchmarkResults == null)
            {
                return;
            }

            benchmarkResults.SetActive(true);
            bool hasResult = stats.Frames > 0;
            benchmarkStatsContainer?.SetActive(hasResult);
            if (benchmarkFailedLabel != null)
            {
                benchmarkFailedLabel.gameObject.SetActive(!hasResult);
            }

            if (hasResult)
            {
                if (statMaxValue != null)
                {
                    statMaxValue.text = stats.FpsMax.ToString("0.0", CultureInfo.InvariantCulture);
                }

                if (statMinValue != null)
                {
                    statMinValue.text = stats.FpsMin.ToString("0.0", CultureInfo.InvariantCulture);
                }

                if (statAvgValue != null)
                {
                    statAvgValue.text = stats.FpsAvg.ToString("0.0", CultureInfo.InvariantCulture);
                }

                if (statLowValue != null)
                {
                    statLowValue.text = stats.FpsLow.ToString("0.0", CultureInfo.InvariantCulture);
                }

                if (benchmarkFramesLabel != null)
                {
                    SettingsService settings = SettingsService.Instance;
                    int limit = settings != null ? settings.FpsLimit : 0;
                    string limitText = limit == 0 ? "ВЫКЛ" : limit.ToString(CultureInfo.InvariantCulture);
                    benchmarkFramesLabel.text = string.Format(
                        CultureInfo.InvariantCulture,
                        "КАДРОВ: {0}   ·   ДЛИТЕЛЬНОСТЬ: {1} СЕК   ·   FPS-ЛИМИТ: {2}",
                        stats.Frames,
                        stats.Seconds,
                        limitText);
                }
            }
            else
            {
                if (benchmarkFramesLabel != null)
                {
                    benchmarkFramesLabel.text = string.Empty;
                }
            }
        }

        public void HideBenchmarkResults()
        {
            benchmarkResults?.SetActive(false);
        }
    }
}
