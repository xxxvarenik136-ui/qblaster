using System.Collections.Generic;
using QBLASTER.Combat;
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
        private struct PendingPlayerDamage
        {
            public float Remaining;
            public int Damage;
        }

        private readonly List<PendingPlayerDamage> _pendingPlayerDamage = new List<PendingPlayerDamage>();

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
            int hitDamage = Damage;

            RaycastHit[] hits = Physics.RaycastAll(from, direction, MaxDistance, GameLayers.WallGunHitMask, QueryTriggerInteraction.Ignore);
            RaycastHit nearest = default;
            float nearestDistance = float.MaxValue;
            bool hasNearest = false;
            for (int i = 0; i < hits.Length; i++)
            {
                // The CharacterController is movement geometry, not a damage hitbox: skip it so the
                // ray reaches the player's per-limb Hitbox colliders behind/inside the capsule.
                if (hits[i].collider is CharacterController)
                {
                    continue;
                }

                if (hits[i].distance < nearestDistance)
                {
                    nearest = hits[i];
                    nearestDistance = hits[i].distance;
                    hasNearest = true;
                }
            }

            if (hasNearest)
            {
                endPosition = nearest.point;
                hitsPlayer = _player != null && nearest.collider.GetComponentInParent<PlayerController>() == _player;
                if (hitsPlayer)
                {
                    Hitbox hitbox = nearest.collider.GetComponent<Hitbox>() ?? nearest.collider.GetComponentInParent<Hitbox>();
                    hitDamage = hitbox != null ? hitbox.ApplyMultiplier(Damage) : Damage;
                }
            }

            EffectService effects = EffectService.Instance;
            effects?.SpawnTracer(from, endPosition, TracerSpeed, TracerColor);
            effects?.SpawnMuzzleFlash(from + direction * 0.05f, direction);

            if (hitsPlayer)
            {
                float delay = Mathf.Clamp(Vector3.Distance(from, endPosition) / TracerSpeed, 0.05f, 0.8f);
                _pendingPlayerDamage.Add(new PendingPlayerDamage { Remaining = delay, Damage = hitDamage });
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
                PendingPlayerDamage pending = _pendingPlayerDamage[i];
                float remaining = pending.Remaining - dt;
                if (remaining > 0f)
                {
                    pending.Remaining = remaining;
                    _pendingPlayerDamage[i] = pending;
                    continue;
                }

                _pendingPlayerDamage.RemoveAt(i);
                if (_player != null)
                {
                    // The turret passes no attacker team, so it can hurt any team like in Godot.
                    _player.TakeDamage(pending.Damage);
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
