using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = QBLASTER.Player.PlayerInput;

namespace QBLASTER.Dev
{
    /// <summary>
    /// Temporary Module 7 debug flow: shows the TeamSelect overlay on start, keeps the player inactive
    /// and input disabled until a team is chosen, then activates gameplay/mannequins/mobile controls.
    /// Editor-only H/K/R shortcuts drive damage/death/respawn for manual HUD checks.
    /// </summary>
    public sealed class Module7DebugFlow : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private MannequinManager mannequinManager;
        [SerializeField] private HealthBarView healthBar;
        [SerializeField] private MobileControlsView mobileControls;
        [SerializeField] private TeamSelectView teamSelect;
        [SerializeField] private WeaponHotbarView hotbar;
        [SerializeField] private PlayerInput playerInput;

        private bool _subscribed;

        public bool HasSelectedTeam { get; private set; }
        public string SelectedTeam { get; private set; } = string.Empty;

        public void Configure(
            PlayerController targetPlayer,
            MannequinManager manager,
            HealthBarView healthBarView,
            MobileControlsView controls,
            TeamSelectView select,
            WeaponHotbarView hotbarView,
            PlayerInput input)
        {
            player = targetPlayer;
            mannequinManager = manager;
            healthBar = healthBarView;
            mobileControls = controls;
            teamSelect = select;
            hotbar = hotbarView;
            playerInput = input;
        }

        private void Awake()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (mannequinManager == null)
            {
                mannequinManager = FindAnyObjectByType<MannequinManager>();
            }

            if (playerInput == null && player != null)
            {
                playerInput = player.GetComponent<PlayerInput>();
            }
        }

        private void Start()
        {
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
            if (playerInput != null)
            {
                playerInput.enabled = false;
                playerInput.SuppressMouseLook = false;
            }

            if (player != null)
            {
                player.GameplayActive = false;
                player.StopFiring();
                player.SetSelectionHidden(true);
                player.SetAimPitchDegrees(0f);
            }

            mobileControls?.SetInputEnabled(false);
            hotbar?.SetInputEnabled(false);
            if (healthBar != null && player != null)
            {
                healthBar.SetTeam(player.GetTeam());
            }

            teamSelect?.Show();
        }

        public void HandleTeamSelected(string team)
        {
            if (team != PlayerTuning.TeamBlue && team != PlayerTuning.TeamRed)
            {
                return;
            }

            SelectedTeam = team;
            HasSelectedTeam = true;
            if (player != null)
            {
                player.SetTeam(team);
                player.GameplayActive = true;
                player.SetSelectionHidden(false);
                player.SetAimPitchDegrees(0f);
            }

            healthBar?.SetTeam(team);
            if (playerInput != null)
            {
                playerInput.enabled = true;
            }

            mobileControls?.SetInputEnabled(true);
            hotbar?.SetInputEnabled(true);
            mannequinManager?.StartWithTeam(team);
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (!HasSelectedTeam || player == null)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.hKey.wasPressedThisFrame)
            {
                player.TakeDamage(25, "debug");
            }

            if (keyboard.kKey.wasPressedThisFrame)
            {
                player.TakeDamage(PlayerLifecycle.MaxHealth, "debug");
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                player.Respawn();
            }
#endif
        }
    }
}
