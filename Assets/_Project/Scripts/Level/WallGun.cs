using System.Collections.Generic;
using QBLASTER.Core;
using QBLASTER.Effects;
using QBLASTER.Player;
using UnityEngine;

namespace QBLASTER.Level
{
    /// <summary>
    /// Wall-mounted sentry gun (Migration.md 5.4, Godot wall_gun.gd): every 3 seconds fires straight
    /// along its barrel (+Z of Aim / root), hits Player or World up to 60 m, deals 21 damage to the
    /// player after tracer travel delay. Silent while the player is inactive (team not selected) or dead.
    /// </summary>
    public sealed class WallGun : MonoBehaviour
    {
        public const float FireInterval = 3.0f;
        public const int Damage = 21;
        public const float MaxDistance = 60.0f;
        public const float TracerSpeed = 55.0f;
        public const float FlashTime = 0.09f;
        public const float MuzzleLightEnergy = 3.2f;
        public static readonly Color TracerColor = new Color(1.0f, 0.28f, 0.16f);

        [SerializeField] private Transform aim;
        [SerializeField] private Transform muzzle;
        [SerializeField] private Light muzzleLight;

        private PlayerController _player;
        private float _cooldown = FireInterval;
        private float _flash;
        private readonly List<float> _pendingPlayerDamage = new List<float>();

        public float Cooldown => _cooldown;
        public int FireCount { get; private set; }
        public int PendingDamageCount => _pendingPlayerDamage.Count;
        public PlayerController Player => _player;

        public void Configure(Transform aim, Transform muzzle, Light muzzleLight)
        {
            this.aim = aim;
            this.muzzle = muzzle;
            this.muzzleLight = muzzleLight;
        }

        public void Setup(PlayerController player)
        {
            _player = player;
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerController>();
            }
        }

        private void ResolveReferences()
        {
            if (aim == null)
            {
                aim = transform.Find("Aim");
            }

            if (muzzle == null && aim != null)
            {
                muzzle = aim.Find("Muzzle");
            }

            if (muzzle == null)
            {
                muzzle = FindDeep(transform, "Muzzle");
            }

            if (muzzleLight == null && aim != null)
            {
                Transform lightTransform = aim.Find("MuzzleLight");
                if (lightTransform != null)
                {
                    muzzleLight = lightTransform.GetComponent<Light>();
                }
            }
        }

        private static Transform FindDeep(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateFlash(dt);
            UpdatePendingDamage(dt);

            if (_player == null)
            {
                return;
            }

            // Wait for team selection (GameplayActive false) and skip the death countdown.
            bool active = _player.GameplayActive;
            bool alive = _player.IsAlive();
            if (!active || !alive)
            {
                _cooldown = FireInterval;
                return;
            }

            _cooldown -= dt;
            if (_cooldown > 0f)
            {
                return;
            }

            _cooldown = FireInterval;
            FireForward();
        }

        private void FireForward()
        {
            ResolveReferences();
            if (muzzle == null)
            {
                return;
            }

            Vector3 from = muzzle.position;
            Vector3 direction = aim != null ? aim.forward : transform.forward;
            Vector3 to = from + direction * MaxDistance;
            Vector3 endPosition = to;
            bool hitsPlayer = false;

            if (Physics.Raycast(from, direction, out RaycastHit hit, MaxDistance, GameLayers.WallGunHitMask, QueryTriggerInteraction.Ignore))
            {
                endPosition = hit.point;
                hitsPlayer = _player != null && hit.collider.GetComponentInParent<PlayerController>() == _player;
            }

            EffectService effects = EffectService.Instance;
            effects?.SpawnTracer(from, endPosition, TracerSpeed, TracerColor);
            effects?.SpawnMuzzleFlash(from + direction * 0.05f, direction);

            if (hitsPlayer)
            {
                float delay = Mathf.Clamp(Vector3.Distance(from, endPosition) / TracerSpeed, 0.05f, 0.8f);
                _pendingPlayerDamage.Add(delay);
            }

            _flash = FlashTime;
            if (muzzleLight != null)
            {
                muzzleLight.intensity = MuzzleLightEnergy;
            }

            FireCount++;
        }

        private void UpdatePendingDamage(float dt)
        {
            for (int i = _pendingPlayerDamage.Count - 1; i >= 0; i--)
            {
                float remaining = _pendingPlayerDamage[i] - dt;
                if (remaining > 0f)
                {
                    _pendingPlayerDamage[i] = remaining;
                    continue;
                }

                _pendingPlayerDamage.RemoveAt(i);
                if (_player != null)
                {
                    // The turret passes no attacker team, so it can hurt any team like in Godot.
                    _player.TakeDamage(Damage);
                }
            }
        }

        private void UpdateFlash(float dt)
        {
            if (_flash <= 0f)
            {
                return;
            }

            _flash = Mathf.Max(_flash - dt, 0f);
            if (muzzleLight != null)
            {
                muzzleLight.intensity = MuzzleLightEnergy * (_flash / FlashTime);
            }
        }
    }
}
