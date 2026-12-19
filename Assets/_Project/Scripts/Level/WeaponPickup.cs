using QBLASTER.Combat;
using QBLASTER.Core;
using UnityEngine;

namespace QBLASTER.Level
{
    /// <summary>
    /// Floating arena weapon pickup (Migration.md 5.6, Godot weapon_pickup.gd): spins at 1.4 rad/s,
    /// bobs 0.08 m at 2 Hz, hides gun/label/light for 8 s after collection, grants 30 rounds, keeps the
    /// pad and trigger, and pops back on respawn (scale 0.2 → 1 over 0.3 s, Back/Out).
    /// </summary>
    public sealed class WeaponPickup : MonoBehaviour
    {
        public const float DefaultRespawnTime = 8f;
        public const int DefaultAmmo = 30;
        public const float DefaultSpinSpeed = 1.4f;
        public const float DefaultBobHeight = 0.08f;
        public const float BobFrequency = 2f;
        public const float RespawnPopTime = 0.3f;
        public const float RespawnPopStartScale = 0.2f;

        [SerializeField] private string weaponId = "a";
        [SerializeField] private int ammo = DefaultAmmo;
        [SerializeField] private float respawnTime = DefaultRespawnTime;
        [SerializeField] private float spinSpeed = DefaultSpinSpeed;
        [SerializeField] private float bobHeight = DefaultBobHeight;
        [SerializeField] private Transform gunPivot;
        [SerializeField] private GameObject labelObject;
        [SerializeField] private GameObject lightObject;

        private float _baseY;
        private float _time;
        private bool _collected;
        private float _respawnLeft;
        private float _popElapsed = -1f;

        public string WeaponId => weaponId;
        public int Ammo => ammo;
        public float RespawnTime => respawnTime;
        public float SpinSpeed => spinSpeed;
        public float BobHeight => bobHeight;
        public bool IsCollected => _collected;
        public float RespawnRemaining => _respawnLeft;
        public Transform GunPivot => gunPivot;
        public GameObject LabelObject => labelObject;
        public GameObject LightObject => lightObject;
        public int CollectedCount { get; private set; }

        public void Configure(
            string weaponId,
            int ammo,
            float respawnTime,
            float spinSpeed,
            float bobHeight,
            Transform gunPivot,
            GameObject labelObject,
            GameObject lightObject)
        {
            this.weaponId = weaponId;
            this.ammo = ammo;
            this.respawnTime = respawnTime;
            this.spinSpeed = spinSpeed;
            this.bobHeight = bobHeight;
            this.gunPivot = gunPivot;
            this.labelObject = labelObject;
            this.lightObject = lightObject;
        }

        private void Awake()
        {
            if (gunPivot == null)
            {
                Transform visual = transform.Find("Visual");
                gunPivot = visual != null ? visual.Find("GunPivot") : null;
            }

            if (labelObject == null && gunPivot != null && gunPivot.parent != null)
            {
                Transform label = gunPivot.parent.Find("LabelA") ?? gunPivot.parent.Find("LabelC");
                labelObject = label != null ? label.gameObject : null;
            }

            if (lightObject == null && gunPivot != null && gunPivot.parent != null)
            {
                Transform light = gunPivot.parent.Find("Light");
                lightObject = light != null ? light.gameObject : null;
            }

            _baseY = gunPivot != null ? gunPivot.localPosition.y : 0f;
            _time = 0f;
            _collected = false;
            _respawnLeft = 0f;
            _popElapsed = -1f;
            CollectedCount = 0;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_collected)
            {
                _respawnLeft -= dt;
                if (_respawnLeft <= 0f)
                {
                    Respawn();
                }

                return;
            }

            _time += dt;
            if (gunPivot != null)
            {
                // spinSpeed is rad/s like Godot's rotation.y += spin_speed * delta.
                gunPivot.localRotation *= Quaternion.Euler(0f, spinSpeed * Mathf.Rad2Deg * dt, 0f);
                Vector3 position = gunPivot.localPosition;
                position.y = _baseY + Mathf.Sin(_time * BobFrequency) * bobHeight;
                gunPivot.localPosition = position;
            }

            if (_popElapsed >= 0f && gunPivot != null)
            {
                _popElapsed += dt;
                float t = Mathf.Clamp01(_popElapsed / RespawnPopTime);
                float scale = Mathf.LerpUnclamped(RespawnPopStartScale, 1f, EaseOutBack(t));
                gunPivot.localScale = Vector3.one * scale;
                if (t >= 1f)
                {
                    _popElapsed = -1f;
                    gunPivot.localScale = Vector3.one;
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected)
            {
                return;
            }

            IWeaponCollector collector = ComponentLookup.FindInParents<IWeaponCollector>(other);
            if (collector == null)
            {
                return;
            }

            _collected = true;
            _respawnLeft = respawnTime;
            CollectedCount++;
            SetDisplayVisible(false);
            collector.CollectWeapon(weaponId, ammo);
        }

        private void Respawn()
        {
            _collected = false;
            _respawnLeft = 0f;
            _time = 0f;
            if (gunPivot != null)
            {
                Vector3 position = gunPivot.localPosition;
                position.y = _baseY;
                gunPivot.localPosition = position;
                gunPivot.localScale = Vector3.one * RespawnPopStartScale;
            }

            _popElapsed = 0f;
            SetDisplayVisible(true);
        }

        private void SetDisplayVisible(bool visible)
        {
            if (gunPivot != null)
            {
                gunPivot.gameObject.SetActive(visible);
            }

            if (labelObject != null)
            {
                labelObject.SetActive(visible);
            }

            if (lightObject != null)
            {
                lightObject.SetActive(visible);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
