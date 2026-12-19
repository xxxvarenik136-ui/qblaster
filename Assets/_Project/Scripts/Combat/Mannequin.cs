using System;
using QBLASTER.Core;
using QBLASTER.Effects;
using UnityEngine;

namespace QBLASTER.Combat
{
    /// <summary>
    /// Training dummy (Migration.md 5.2, Godot mannequin.gd): 100 HP, team-based friendly fire,
    /// headshot zone at local y >= 1.72, 0.1 s red overlay flash, damage numbers, and death
    /// (collider off, Animator stopped, Model hidden, Base/Ring kept, robot blow, Died event).
    /// Respawn is owned by MannequinManager (destroy + new instance after 10 s).
    /// </summary>
    public sealed class Mannequin : MonoBehaviour, ITarget
    {
        public const int DefaultMaxHealth = 100;
        public const float HitFlashTime = 0.1f;
        public const float HeadMinLocalY = 1.72f;
        public const float RobotBlowCenterHeight = 1.1f;

        [SerializeField] private int maxHealth = DefaultMaxHealth;
        [SerializeField] private GameObject modelRoot;
        [SerializeField] private Animator modelAnimator;
        [SerializeField] private HitFlashOverlay hitFlash;

        private int _health;
        private bool _dead;
        private string _team = string.Empty;

        public event Action Died;
        public event Action<int, int> HealthChanged;

        public int MaxHealth => maxHealth;
        public int Health => _health;
        public bool IsAlive => !_dead;
        public string Team => _team;
        public HitFlashOverlay HitFlash => hitFlash;

        public void Configure(int maxHealth, GameObject modelRoot, Animator modelAnimator, HitFlashOverlay hitFlash)
        {
            this.maxHealth = maxHealth;
            this.modelRoot = modelRoot;
            this.modelAnimator = modelAnimator;
            this.hitFlash = hitFlash;
        }

        private void Awake()
        {
            _health = maxHealth;
            _dead = false;
            if (modelRoot == null)
            {
                Transform model = transform.Find("Model");
                modelRoot = model != null ? model.gameObject : null;
            }

            if (modelAnimator == null && modelRoot != null)
            {
                modelAnimator = modelRoot.GetComponent<Animator>();
            }

            if (hitFlash == null)
            {
                hitFlash = GetComponent<HitFlashOverlay>();
            }
        }

        public void SetTeam(string value)
        {
            _team = value ?? string.Empty;
        }

        public string GetTeam()
        {
            return _team;
        }

        public bool IsEnemyOf(string otherTeam)
        {
            return !string.IsNullOrEmpty(_team) && !string.IsNullOrEmpty(otherTeam) && _team != otherTeam;
        }

        public bool IsHeadshot(Vector3 hitPoint)
        {
            return transform.InverseTransformPoint(hitPoint).y >= HeadMinLocalY;
        }

        public void FlashHit()
        {
            if (_dead)
            {
                return;
            }

            hitFlash?.Flash(HitFlashTime);
        }

        public void TakeDamage(int amount, Vector3 hitPoint, string attackerTeam = "")
        {
            if (_dead || amount <= 0)
            {
                return;
            }

            if (!string.IsNullOrEmpty(attackerTeam) && attackerTeam == _team)
            {
                return;
            }

            _health = Mathf.Max(_health - amount, 0);
            HealthChanged?.Invoke(_health, maxHealth);
            EffectService.Instance?.SpawnDamageNumber(amount, hitPoint);
            if (_health <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            if (_dead)
            {
                return;
            }

            _dead = true;
            hitFlash?.Clear();
            foreach (Collider col in GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            if (modelAnimator != null)
            {
                modelAnimator.enabled = false;
            }

            if (modelRoot != null)
            {
                modelRoot.SetActive(false);
            }

            EffectService.Instance?.SpawnRobotBlow(transform.position + Vector3.up * RobotBlowCenterHeight);
            Died?.Invoke();
        }
    }
}
