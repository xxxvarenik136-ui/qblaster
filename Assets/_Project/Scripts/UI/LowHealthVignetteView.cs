using QBLASTER.Player;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Full-screen low-health edge vignette (Migration.md 7.8, Godot low_health_vignette.gd).
    /// Hidden above 50 HP and on death; strength (50-hp)/49 drives intensity 0.09..0.82 via the
    /// QBLASTER/UI/LowHealthVignette shader. Mouse-transparent UI layer (not a post effect).
    /// </summary>
    public sealed class LowHealthVignetteView : Image
    {
        public const float StartHealth = 50f;
        public const float MinIntensity = 0.09f;
        public const float MaxIntensity = 0.82f;
        public static readonly Color TintColor = new Color(0.72f, 0.015f, 0.01f, 1f);

        [SerializeField] private Material vignetteMaterial;

        private Material _runtimeMaterial;
        private PlayerController _player;
        private float _intensity;
        private float _strength;
        private int _appliedHealth = 100;

        public float Intensity => _intensity;
        public float Strength => _strength;
        public bool IsVisible => enabled;
        public int AppliedHealth => _appliedHealth;
        public Material RuntimeMaterial => _runtimeMaterial;

        public void Configure(Material material)
        {
            vignetteMaterial = material;
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            color = Color.white;
            if (!Application.isPlaying)
            {
                if (vignetteMaterial != null)
                {
                    material = vignetteMaterial;
                }

                return;
            }

            EnsureMaterial();
            enabled = false;
            ApplyIntensity(0f);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            color = Color.white;
            if (!Application.isPlaying)
            {
                if (vignetteMaterial != null)
                {
                    material = vignetteMaterial;
                }

                return;
            }

            EnsureMaterial();
        }

        protected override void OnDestroy()
        {
            Unbind();
            if (_runtimeMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_runtimeMaterial);
                }
                else
                {
                    DestroyImmediate(_runtimeMaterial);
                }

                _runtimeMaterial = null;
            }

            base.OnDestroy();
        }

        private void EnsureMaterial()
        {
            if (!Application.isPlaying || _runtimeMaterial != null)
            {
                return;
            }

            Material source = vignetteMaterial != null ? vignetteMaterial : material;
            if (source == null)
            {
                return;
            }

            _runtimeMaterial = new Material(source) { name = source.name + "_Runtime" };
            _runtimeMaterial.SetColor("_TintColor", TintColor);
            _runtimeMaterial.SetFloat("_Intensity", _intensity);
            material = _runtimeMaterial;
        }

        public void Bind(PlayerController player)
        {
            Unbind();
            _player = player;
            if (player == null)
            {
                HideVignette();
                return;
            }

            player.HealthChanged += HandleHealthChanged;
            player.Died += HandleDied;
            player.Respawned += HandleRespawned;
            Refresh(player.GetHealth());
        }

        public void Unbind()
        {
            if (_player != null)
            {
                _player.HealthChanged -= HandleHealthChanged;
                _player.Died -= HandleDied;
                _player.Respawned -= HandleRespawned;
                _player = null;
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            Refresh(current);
        }

        private void HandleDied()
        {
            _appliedHealth = 0;
            HideVignette();
        }

        private void HandleRespawned()
        {
            if (_player != null)
            {
                Refresh(_player.GetHealth());
            }
        }

        public void Refresh(int health)
        {
            _appliedHealth = health;
            if (health <= 0 || health > StartHealth)
            {
                HideVignette();
                return;
            }

            EnsureMaterial();
            enabled = true;
            _strength = Mathf.Clamp01((StartHealth - health) / (StartHealth - 1f));
            _intensity = Mathf.Lerp(MinIntensity, MaxIntensity, _strength);
            ApplyIntensity(_intensity);
            SetVerticesDirty();
        }

        private void HideVignette()
        {
            _strength = 0f;
            _intensity = 0f;
            enabled = false;
            ApplyIntensity(0f);
        }

        private void ApplyIntensity(float value)
        {
            if (_runtimeMaterial != null)
            {
                _runtimeMaterial.SetFloat("_Intensity", value);
            }
        }

        public static float ComputeStrength(int health)
        {
            if (health <= 0 || health > StartHealth)
            {
                return 0f;
            }

            return Mathf.Clamp01((StartHealth - health) / (StartHealth - 1f));
        }

        public static float ComputeIntensity(int health)
        {
            if (health <= 0 || health > StartHealth)
            {
                return 0f;
            }

            return Mathf.Lerp(MinIntensity, MaxIntensity, ComputeStrength(health));
        }
    }
}
