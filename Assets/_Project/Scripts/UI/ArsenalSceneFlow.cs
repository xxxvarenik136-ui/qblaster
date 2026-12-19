using System;
using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlayerInput = QBLASTER.Player.PlayerInput;

namespace QBLASTER.UI
{
    /// <summary>
    /// Module 9.4 Arsenal scene flow (Godot arsenal.gd): player immediately active on blue at
    /// (0,0,-6) with 2° pitch, HUD without TeamSelect, WallGun active, back button + Esc return to menu.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ArsenalSceneFlow : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private WallGun wallGun;
        [SerializeField] private HudController hud;
        [SerializeField] private TeamSelectView teamSelect;
        [SerializeField] private HealthBarView healthBar;
        [SerializeField] private MobileControlsView mobileControls;
        [SerializeField] private WeaponHotbarView hotbar;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private Camera deathCamera;
        [SerializeField] private Button backButton;
        [SerializeField] private RectTransform backButtonRect;

        private bool _transitioning;
        private bool _wired;

        public static readonly Vector3 DeathCameraTarget = new Vector3(0f, 1.4f, 6f);

        public event Action<string> SceneChangeRequested;

        public bool SceneTransitionsEnabled { get; set; } = true;
        public bool IsTransitioning => _transitioning;
        public PlayerController Player => player;
        public Transform SpawnPoint => spawnPoint;
        public WallGun WallGun => wallGun;
        public HudController Hud => hud;
        public TeamSelectView TeamSelect => teamSelect;
        public HealthBarView HealthBar => healthBar;
        public MobileControlsView MobileControls => mobileControls;
        public WeaponHotbarView Hotbar => hotbar;
        public PlayerInput PlayerInputComponent => playerInput;
        public Camera DeathCamera => deathCamera;
        public Button BackButton => backButton;

        public void Configure(
            PlayerController targetPlayer,
            Transform spawn,
            WallGun gun,
            HudController hudController,
            TeamSelectView select,
            HealthBarView health,
            MobileControlsView controls,
            WeaponHotbarView hotbarView,
            PlayerInput input,
            Camera deathCam,
            Button back,
            RectTransform backRect)
        {
            player = targetPlayer;
            spawnPoint = spawn;
            wallGun = gun;
            hud = hudController;
            teamSelect = select;
            healthBar = health;
            mobileControls = controls;
            hotbar = hotbarView;
            playerInput = input;
            deathCamera = deathCam;
            backButton = back;
            backButtonRect = backRect;
        }

        private void Awake()
        {
            ResolveReferences();
            teamSelect?.Hide();
        }

        private void ResolveReferences()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (wallGun == null)
            {
                wallGun = FindAnyObjectByType<WallGun>();
            }

            if (hud == null)
            {
                hud = FindAnyObjectByType<HudController>();
            }

            if (hud != null)
            {
                teamSelect ??= hud.TeamSelect;
                healthBar ??= hud.HealthBar;
                mobileControls ??= hud.MobileControls;
                hotbar ??= hud.Hotbar;
            }

            if (playerInput == null && player != null)
            {
                playerInput = player.GetComponent<PlayerInput>();
            }

            if (backButton == null)
            {
                backButton = MenuUiRuntime.FindButton(transform.root, "BackButton");
            }

            if (backButtonRect == null && backButton != null)
            {
                backButtonRect = (RectTransform)backButton.transform;
            }
        }

        private void Start()
        {
            ResolveReferences();
            teamSelect?.Hide();

            if (player != null)
            {
                if (spawnPoint != null)
                {
                    player.SetSpawnTransform(spawnPoint);
                }

                player.SetTeam(PlayerTuning.TeamBlue);
                player.SetAimPitchDegrees(2f);
                player.GameplayActive = true;
                player.SetSelectionHidden(false);
                if (player.InputSource != null)
                {
                    player.InputSource.enabled = true;
                }
            }

            if (hud != null && player != null)
            {
                hud.Bind(player);
            }

            healthBar?.SetTeam(PlayerTuning.TeamBlue);
            mobileControls?.SetInputEnabled(true);
            hotbar?.SetInputEnabled(true);
            wallGun?.Setup(player);

            if (deathCamera != null)
            {
                deathCamera.transform.LookAt(DeathCameraTarget, Vector3.up);
            }

            if (!_wired)
            {
                if (backButton != null)
                {
                    backButton.onClick.AddListener(BackToMenu);
                }

                if (backButtonRect != null)
                {
                    mobileControls?.AddBlocker(backButtonRect);
                }

                _wired = true;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                BackToMenu();
            }
        }

        public void BackToMenu()
        {
            if (_transitioning)
            {
                return;
            }

            SceneChangeRequested?.Invoke(MainMenuView.MainMenuSceneName);
            if (!SceneTransitionsEnabled)
            {
                return;
            }

            _transitioning = true;
            if (GameServices.IsReady && GameServices.Scenes != null)
            {
                GameServices.Scenes.LoadScene(MainMenuView.MainMenuSceneName);
            }
            else
            {
                SceneManager.LoadScene(MainMenuView.MainMenuSceneName, LoadSceneMode.Single);
            }
        }
    }
}
