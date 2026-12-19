using System;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// Health, death and respawn (Migration.md 3.6, 13.12). Single respawn timer source:
    /// RespawnRemaining (no coroutines, no second timer in UI). Respawn never touches inventory/ammo.
    /// </summary>
    public sealed class PlayerLifecycle : MonoBehaviour
    {
        public const int MaxHealth = PlayerTuning.MaxHealth;

        private PlayerController _player;
        private int _health = MaxHealth;
        private bool _alive = true;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        /// <summary>HealthChanged(current, max).</summary>
        public event Action<int, int> HealthChanged;
        public event Action Died;
        public event Action Respawned;
        /// <summary>Raised only for damage that was actually applied (used for the camera shake).</summary>
        public event Action<int> Damaged;

        public int Health => _health;
        public bool Alive => _alive;
        /// <summary>Seconds left until the post-death respawn; 0 while alive. Owned only by this component.</summary>
        public float RespawnRemaining { get; private set; }
        public Vector3 SpawnPosition => _spawnPosition;
        public Quaternion SpawnRotation => _spawnRotation;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _health = MaxHealth;
            _alive = true;
            RespawnRemaining = 0f;
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        public int GetHealth()
        {
            return _health;
        }

        public bool IsAlive()
        {
            return _alive;
        }

        /// <summary>
        /// Copies a spawn marker transform and immediately places the player there (Godot set_spawn_transform).
        /// </summary>
        public void SetSpawnTransform(Transform spawn)
        {
            if (spawn == null)
            {
                return;
            }

            _spawnPosition = spawn.position;
            _spawnRotation = spawn.rotation;
            if (_player == null)
            {
                _player = GetComponent<PlayerController>();
            }

            _player?.TeleportTo(_spawnPosition, _spawnRotation);
        }

        /// <summary>
        /// Damage entry point. Ignores dead players, non-positive amounts and friendly fire
        /// (sourceTeam equal to the player's team; empty/null sourceTeam is allowed).
        /// </summary>
        public void TakeDamage(int amount, string sourceTeam = "")
        {
            if (!_alive || amount <= 0)
            {
                return;
            }

            string team = _player != null ? _player.GetTeam() : PlayerTuning.TeamBlue;
            if (!string.IsNullOrEmpty(sourceTeam) && sourceTeam == team)
            {
                return;
            }

            _health = Mathf.Max(_health - amount, 0);
            HealthChanged?.Invoke(_health, MaxHealth);
            Damaged?.Invoke(amount);
            if (_health <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            if (!_alive)
            {
                return;
            }

            _alive = false;
            RespawnRemaining = PlayerTuning.RespawnDelay;

            if (_player == null)
            {
                _player = GetComponent<PlayerController>();
            }

            _player?.HandleDeathState();
            Died?.Invoke();
        }

        private void Update()
        {
            if (_alive)
            {
                return;
            }

            RespawnRemaining = Mathf.Max(RespawnRemaining - Time.deltaTime, 0f);
            if (RespawnRemaining <= 0f)
            {
                RespawnAfterDeath();
            }
        }

        private void RespawnAfterDeath()
        {
            RespawnRemaining = 0f;
            _health = MaxHealth;
            _alive = true;
            _player?.HandleRespawnTeleport(_spawnPosition, _spawnRotation);
            HealthChanged?.Invoke(_health, MaxHealth);
            Respawned?.Invoke();
        }

        /// <summary>
        /// Explicit respawn (fall recovery, debug button). Does nothing while dead: the post-death
        /// path is driven only by RespawnRemaining. Like Godot respawn(), it does not raise Respawned.
        /// </summary>
        public void Respawn()
        {
            if (!_alive)
            {
                return;
            }

            _player?.HandleRespawnTeleport(_spawnPosition, _spawnRotation);
            if (_health != MaxHealth)
            {
                _health = MaxHealth;
                HealthChanged?.Invoke(_health, MaxHealth);
            }
        }
    }
}
