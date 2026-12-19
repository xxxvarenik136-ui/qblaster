using System;
using QBLASTER.Effects;
using TMPro;
using UnityEngine;

namespace QBLASTER.Combat
{
    /// <summary>
    /// Shootable arsenal target (Migration.md 5.5, Godot arsenal_target.gd): 100 HP, always an enemy,
    /// no headshot, 0.1 s red overlay flash, "NN  //  HP" label with colour thresholds, goes DOWN for
    /// 5 s (visual hidden, collider disabled) and restores itself with Destroyed/Restored events.
    /// </summary>
    public sealed class ArsenalTarget : MonoBehaviour, ITarget
    {
        public const int DefaultMaxHealth = 100;
        public const float HitFlashTime = 0.1f;
        public const float RespawnTime = 5f;

        [SerializeField] private int maxHealth = DefaultMaxHealth;
        [SerializeField] private int slotNumber = 1;
        [SerializeField] private TextMeshPro healthLabel;
        [SerializeField] private GameObject visual;
        [SerializeField] private BoxCollider hitCollider;
        [SerializeField] private HitFlashOverlay hitFlash;

        private int _health;
        private bool _dead;
        private bool _initialized;
        private float _respawnRemaining;

        public event Action Destroyed;
        public event Action Restored;
        public event Action<int, int> HealthChanged;

        public int MaxHealth => maxHealth;
        public int Health => _health;
        public int SlotNumber => slotNumber;
        public bool IsAlive => !_dead;
        public float RespawnRemaining => _respawnRemaining;
        public TextMeshPro HealthLabel => healthLabel;
        public HitFlashOverlay HitFlash => hitFlash;
        public string LabelText => healthLabel != null ? healthLabel.text : string.Empty;
        public Color LabelColor => healthLabel != null ? healthLabel.color : Color.clear;

        public void Configure(TextMeshPro label, GameObject visualObject, BoxCollider collider, HitFlashOverlay overlay, int slot = 1)
        {
            healthLabel = label;
            visual = visualObject;
            hitCollider = collider;
            hitFlash = overlay;
            slotNumber = slot;
        }

        public void SetSlotNumber(int slot)
        {
            slotNumber = Mathf.Max(1, slot);
            if (_initialized)
            {
                UpdateLabel();
            }
        }

        private void Awake()
        {
            if (visual == null)
            {
                Transform visualTransform = transform.Find("Visual");
                visual = visualTransform != null ? visualTransform.gameObject : null;
            }

            if (hitCollider == null)
            {
                hitCollider = GetComponent<BoxCollider>();
            }

            if (hitFlash == null)
            {
                hitFlash = GetComponent<HitFlashOverlay>();
            }

            if (healthLabel == null)
            {
                Transform labelTransform = transform.Find("HealthLabel");
                healthLabel = labelTransform != null ? labelTransform.GetComponent<TextMeshPro>() : null;
            }

            _health = maxHealth;
            _dead = false;
            _respawnRemaining = 0f;
            _initialized = true;
            UpdateLabel();
        }

        public bool IsEnemyOf(string otherTeam)
        {
            // Arsenal targets ignore teams and are always enemies.
            return true;
        }

        public bool IsHeadshot(Vector3 hitPoint)
        {
            return false;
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

            _health = Mathf.Max(_health - amount, 0);
            FlashHit();
            EffectService.Instance?.SpawnDamageNumber(amount, hitPoint);
            HealthChanged?.Invoke(_health, maxHealth);
            UpdateLabel();
            if (_health <= 0)
            {
                Down();
            }
        }

        private void Down()
        {
            if (_dead)
            {
                return;
            }

            _dead = true;
            hitFlash?.Clear();
            if (visual != null)
            {
                visual.SetActive(false);
            }

            if (hitCollider != null)
            {
                hitCollider.enabled = false;
            }

            _respawnRemaining = RespawnTime;
            if (healthLabel != null)
            {
                healthLabel.text = $"{slotNumber:00}  //  DOWN";
                healthLabel.color = new Color(1f, 0.3f, 0.22f, 1f);
            }

            Destroyed?.Invoke();
        }

        private void Update()
        {
            if (!_dead)
            {
                return;
            }

            _respawnRemaining = Mathf.Max(_respawnRemaining - Time.deltaTime, 0f);
            if (_respawnRemaining <= 0f)
            {
                Restore();
            }
        }

        private void Restore()
        {
            _dead = false;
            _health = maxHealth;
            _respawnRemaining = 0f;
            if (visual != null)
            {
                visual.SetActive(true);
            }

            if (hitCollider != null)
            {
                hitCollider.enabled = true;
            }

            UpdateLabel();
            HealthChanged?.Invoke(_health, maxHealth);
            Restored?.Invoke();
        }

        private void UpdateLabel()
        {
            if (healthLabel == null)
            {
                return;
            }

            if (_dead)
            {
                healthLabel.text = $"{slotNumber:00}  //  DOWN";
                healthLabel.color = new Color(1f, 0.3f, 0.22f, 1f);
                return;
            }

            healthLabel.text = $"{slotNumber:00}  //  {_health} HP";
            float ratio = (float)_health / Mathf.Max(maxHealth, 1);
            if (ratio > 0.6f)
            {
                healthLabel.color = new Color(0.55f, 1f, 0.62f, 1f);
            }
            else if (ratio > 0.3f)
            {
                healthLabel.color = new Color(1f, 0.8f, 0.25f, 1f);
            }
            else
            {
                healthLabel.color = new Color(1f, 0.34f, 0.24f, 1f);
            }
        }
    }
}
