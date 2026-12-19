using QBLASTER.Player;
using UnityEngine;

namespace QBLASTER.UI
{
    /// <summary>
    /// Wires the Module 7 HUD to the player (Migration.md 7.1-7.9): crosshair TargetHit, health bar and
    /// vignette bindings, hotbar inventory, mobile controls, death timer and the death-screen canvas
    /// visibility (hides HUD on Died, shows DeathOverlay, restores HUD on Respawned).
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        [SerializeField] private Canvas hudCanvas;
        [SerializeField] private Canvas deathOverlayCanvas;
        [SerializeField] private CrosshairView crosshair;
        [SerializeField] private HealthBarView healthBar;
        [SerializeField] private WeaponHotbarView hotbar;
        [SerializeField] private MobileControlsView mobileControls;
        [SerializeField] private LowHealthVignetteView vignette;
        [SerializeField] private PerformanceOverlayView performanceOverlay;
        [SerializeField] private DeathTimerView deathTimer;
        [SerializeField] private TeamSelectView teamSelect;
        [SerializeField] private PlayerController player;

        private bool _bound;

        public Canvas HudCanvas => hudCanvas;
        public Canvas DeathOverlayCanvas => deathOverlayCanvas;
        public CrosshairView Crosshair => crosshair;
        public HealthBarView HealthBar => healthBar;
        public WeaponHotbarView Hotbar => hotbar;
        public MobileControlsView MobileControls => mobileControls;
        public LowHealthVignetteView Vignette => vignette;
        public PerformanceOverlayView PerformanceOverlay => performanceOverlay;
        public DeathTimerView DeathTimer => deathTimer;
        public TeamSelectView TeamSelect => teamSelect;
        public PlayerController Player => player;
        public bool IsBound => _bound;

        public void Configure(
            Canvas hud,
            Canvas deathOverlay,
            CrosshairView crosshairView,
            HealthBarView healthBarView,
            WeaponHotbarView hotbarView,
            MobileControlsView mobileControlsView,
            LowHealthVignetteView vignetteView,
            PerformanceOverlayView performanceOverlayView,
            DeathTimerView deathTimerView,
            TeamSelectView teamSelectView)
        {
            hudCanvas = hud;
            deathOverlayCanvas = deathOverlay;
            crosshair = crosshairView;
            healthBar = healthBarView;
            hotbar = hotbarView;
            mobileControls = mobileControlsView;
            vignette = vignetteView;
            performanceOverlay = performanceOverlayView;
            deathTimer = deathTimerView;
            teamSelect = teamSelectView;
        }

        public void SetPlayerReference(PlayerController targetPlayer)
        {
            player = targetPlayer;
        }

        private void Awake()
        {
            ResolveReferences();
            if (deathOverlayCanvas != null)
            {
                deathOverlayCanvas.enabled = false;
            }
        }

        private void Start()
        {
            ResolveReferences();
            if (player != null && !_bound)
            {
                Bind(player);
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void ResolveReferences()
        {
            hudCanvas ??= FindCanvas("HudCanvas");
            deathOverlayCanvas ??= FindCanvas("DeathOverlay");
            crosshair ??= GetComponentInChildren<CrosshairView>(true);
            healthBar ??= GetComponentInChildren<HealthBarView>(true);
            hotbar ??= GetComponentInChildren<WeaponHotbarView>(true);
            mobileControls ??= GetComponentInChildren<MobileControlsView>(true);
            vignette ??= GetComponentInChildren<LowHealthVignetteView>(true);
            performanceOverlay ??= GetComponentInChildren<PerformanceOverlayView>(true);
            deathTimer ??= GetComponentInChildren<DeathTimerView>(true);
            teamSelect ??= GetComponentInChildren<TeamSelectView>(true);
        }

        private Canvas FindCanvas(string name)
        {
            foreach (Canvas canvas in GetComponentsInChildren<Canvas>(true))
            {
                if (canvas.name == name)
                {
                    return canvas;
                }
            }

            return null;
        }

        public void Bind(PlayerController targetPlayer)
        {
            if (_bound)
            {
                Unbind();
            }

            ResolveReferences();
            player = targetPlayer;
            if (player == null)
            {
                return;
            }

            _bound = true;
            player.TargetHit += HandleTargetHit;
            player.Died += HandleDied;
            player.Respawned += HandleRespawned;

            healthBar?.Bind(player);
            vignette?.Bind(player);
            hotbar?.Bind(player.Inventory);
            mobileControls?.Bind(player);
            deathTimer?.Bind(player);
            performanceOverlay?.ApplySettings();
            healthBar?.SetTeam(player.GetTeam());
            crosshair?.ApplySettings();

            bool alive = player.IsAlive();
            bool inputAllowed = alive && (teamSelect == null || !teamSelect.isActiveAndEnabled);
            if (hudCanvas != null)
            {
                hudCanvas.enabled = alive;
            }

            if (deathOverlayCanvas != null)
            {
                deathOverlayCanvas.enabled = !alive;
            }

            mobileControls?.SetInputEnabled(inputAllowed);
            hotbar?.SetInputEnabled(inputAllowed);
        }

        public void Unbind()
        {
            if (player != null)
            {
                player.TargetHit -= HandleTargetHit;
                player.Died -= HandleDied;
                player.Respawned -= HandleRespawned;
            }

            healthBar?.Unbind();
            vignette?.Unbind();
            hotbar?.Unbind();
            mobileControls?.Unbind();
            deathTimer?.Unbind();
            _bound = false;
        }

        private void HandleTargetHit(bool headshot)
        {
            crosshair?.ShowHit(headshot);
        }

        private void HandleDied()
        {
            if (hudCanvas != null)
            {
                hudCanvas.enabled = false;
            }

            if (deathOverlayCanvas != null)
            {
                deathOverlayCanvas.enabled = true;
            }

            mobileControls?.SetInputEnabled(false);
            hotbar?.SetInputEnabled(false);
        }

        private void HandleRespawned()
        {
            if (hudCanvas != null)
            {
                hudCanvas.enabled = true;
            }

            if (deathOverlayCanvas != null)
            {
                deathOverlayCanvas.enabled = false;
            }

            healthBar?.SetTeam(player != null ? player.GetTeam() : PlayerTuning.TeamBlue);
            bool allowInput = teamSelect == null || !teamSelect.isActiveAndEnabled;
            mobileControls?.SetInputEnabled(allowInput);
            hotbar?.SetInputEnabled(allowInput);
            crosshair?.ApplySettings();
        }
    }
}
