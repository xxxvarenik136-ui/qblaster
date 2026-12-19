using QBLASTER.Combat;
using QBLASTER.Core;
using QBLASTER.Player;
using UnityEngine;

namespace QBLASTER.Level
{
    /// <summary>
    /// Arsenal pedestal pickup trigger (Migration.md 5.6, Godot arsenal_pickup.gd): hides the display
    /// weapon/letter/light for 8 s, grants 30 rounds and forces the pedestal's weapon to be equipped
    /// even when the slot was already owned (important for the starter pistol B).
    /// </summary>
    public sealed class ArsenalPickup : MonoBehaviour
    {
        public const float DefaultRespawnTime = 8f;
        public const int DefaultAmmo = 30;

        [SerializeField] private string weaponId = "a";
        [SerializeField] private int ammo = DefaultAmmo;
        [SerializeField] private float respawnTime = DefaultRespawnTime;
        [SerializeField] private GameObject weaponObject;
        [SerializeField] private GameObject letterObject;
        [SerializeField] private GameObject lightObject;

        private bool _collected;
        private float _respawnLeft;

        public string WeaponId => weaponId;
        public int Ammo => ammo;
        public float RespawnTime => respawnTime;
        public bool IsCollected => _collected;
        public float RespawnRemaining => _respawnLeft;
        public int CollectedCount { get; private set; }
        public int RestoredCount { get; private set; }

        public void Configure(string weaponId, int ammo, float respawnTime, GameObject weaponObject, GameObject letterObject, GameObject lightObject)
        {
            this.weaponId = weaponId;
            this.ammo = ammo;
            this.respawnTime = respawnTime;
            this.weaponObject = weaponObject;
            this.letterObject = letterObject;
            this.lightObject = lightObject;
        }

        private void Awake()
        {
            _collected = false;
            _respawnLeft = 0f;
            CollectedCount = 0;
            RestoredCount = 0;
        }

        private void Update()
        {
            if (!_collected)
            {
                return;
            }

            _respawnLeft -= Time.deltaTime;
            if (_respawnLeft <= 0f)
            {
                Restore();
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

            // Pedestals force their weapon to become active even if the slot was already owned.
            PlayerController player = ComponentLookup.FindComponentInParents<PlayerController>(other);
            if (player != null && player.Inventory != null)
            {
                int index = player.Inventory.FindSlot(weaponId);
                if (index >= 0)
                {
                    player.Inventory.EquipSlot(index);
                }
            }
        }

        private void Restore()
        {
            _collected = false;
            _respawnLeft = 0f;
            RestoredCount++;
            SetDisplayVisible(true);
        }

        private void SetDisplayVisible(bool visible)
        {
            if (weaponObject != null)
            {
                weaponObject.SetActive(visible);
            }

            if (letterObject != null)
            {
                letterObject.SetActive(visible);
            }

            if (lightObject != null)
            {
                lightObject.SetActive(visible);
            }
        }
    }
}
