using System;
using QBLASTER.Level;
using QBLASTER.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = QBLASTER.Player.PlayerInput;

namespace QBLASTER.UI
{
    /// <summary>
    /// Module 9.3 Main scene flow (Godot main.gd): spawn at Arena/Spawn, show TeamSelect with the
    /// player hidden and physics disabled, bind HUD/WallGun/mannequins, activate gameplay after team
    /// selection and quit on Esc. Death/respawn is coordinated by HudController + PlayerCamera.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MainSceneFlow : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private MannequinManager mannequins;
        [SerializeField] private WallGun wallGun;
        [SerializeField] private HudController hud;
        [SerializeField] private TeamSelectView teamSelect;
        [SerializeField] private HealthBarView healthBar;
        [SerializeField] private MobileControlsView mobileControls;
        [SerializeField] private WeaponHotbarView hotbar;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private Camera deathCamera;

        private bool _subscribed;

        public static readonly Vector3 DeathCameraTarget = new Vector3(0f, 0.3f, 0.5f);

        public event Action QuitRequested;

        public bool QuitEnabled { get; set; } = true;
        public bool HasSelectedTeam { get; private set; }
        public string SelectedTeam { get; private set; } = string.Empty;
        public PlayerController Player => player;
        public Transform SpawnPoint => spawnPoint;
        public MannequinManager Mannequins => mannequins;
        public WallGun WallGun => wallGun;
        public HudController Hud => hud;
        public TeamSelectView TeamSelect => teamSelect;
        public HealthBarView HealthBar => healthBar;
        public MobileControlsView MobileControls => mobileControls;
        public WeaponHotbarView Hotbar => hotbar;
        public PlayerInput PlayerInputComponent => playerInput;
        public Camera DeathCamera => deathCamera;

        public void Configure(
            PlayerController targetPlayer,
            Transform spawn,
            MannequinManager manager,
            WallGun gun,
            HudController hudController,
            TeamSelectView select,
            HealthBarView health,
            MobileControlsView controls,
            WeaponHotbarView hotbarView,
            PlayerInput input,
            Camera deathCam)
        {
            player = targetPlayer;
            spawnPoint = spawn;
            mannequins = manager;
            wallGun = gun;
            hud = hudController;
            teamSelect = select;
            healthBar = health;
            mobileControls = controls;
            hotbar = hotbarView;
            playerInput = input;
            deathCamera = deathCam;
        }

        private void ResolveReferences()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (mannequins == null)
            {
                mannequins = FindAnyObjectByType<MannequinManager>();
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
        }

        private void Start()
        {
            ResolveReferences();
            if (teamSelect != null && !_subscribed)
            {
                teamSelect.TeamSelected += HandleTeamSelected;
                _subscribed = true;
            }

            BeginTeamSelection();
        }

        private void OnDestroy()
        {
            if (teamSelect != null && _subscribed)
            {
                teamSelect.TeamSelected -= HandleTeamSelected;
                _subscribed = false;
            }
        }

        public void BeginTeamSelection()
        {
            HasSelectedTeam = false;
            SelectedTeam = string.Empty;

            if (player != null)
            {
                if (spawnPoint != null)
                {
                    player.SetSpawnTransform(spawnPoint);
                }

                player.GameplayActive = false;
                player.StopFiring();
                player.SetAimPitchDegrees(0f);
                if (player.InputSource != null)
                {
                    player.InputSource.enabled = false;
                }

                player.SetSelectionHidden(true);
            }

            teamSelect?.Show();
            if (hud != null && player != null)
            {
                hud.Bind(player);
            }

            mobileControls?.SetInputEnabled(false);
            hotbar?.SetInputEnabled(false);
            if (player != null)
            {
                healthBar?.SetTeam(player.GetTeam());
            }

            wallGun?.Setup(player);
            if (deathCamera != null)
            {
                deathCamera.transform.LookAt(DeathCameraTarget, Vector3.up);
            }
        }

        public void SelectTeam(string team)
        {
            HandleTeamSelected(team);
        }

        public void HandleTeamSelected(string team)
        {
            if (!PlayerController.IsValidTeam(team) || player == null)
            {
                return;
            }

            if (HasSelectedTeam)
            {
                return;
            }

            SelectedTeam = team;
            HasSelectedTeam = true;
            teamSelect?.Hide();
            player.SetTeam(team);
            healthBar?.SetTeam(team);
            player.SetAimPitchDegrees(0f);
            player.GameplayActive = true;
            player.SetSelectionHidden(false);
            if (playerInput != null)
            {
                playerInput.enabled = true;
            }

            if (player.InputSource != null)
            {
                player.InputSource.enabled = true;
            }

            mobileControls?.SetInputEnabled(true);
            hotbar?.SetInputEnabled(true);
            mannequins?.StartWithTeam(team);
            wallGun?.Setup(player);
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
                RequestQuit();
            }
        }

        public void RequestQuit()
        {
            QuitRequested?.Invoke();
            if (QuitEnabled)
            {
                Application.Quit();
            }
        }
    }
}
