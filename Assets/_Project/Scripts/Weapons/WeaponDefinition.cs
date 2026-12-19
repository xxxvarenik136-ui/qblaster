using System;
using UnityEngine;

namespace QBLASTER.Weapons
{
    /// <summary>
    /// Weapon data asset (Migration.md 4.1). B/A/C are fully defined; D-H carry the defaults
    /// (10 damage, 0.12 s interval, single shot, no spread, no ammo until collected).
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponDefinition", menuName = "QBLASTER/Weapons/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string id = "b";
        public string displayName = "ПИСТОЛЕТ";
        public string shortName = "ПИСТ";
        public WeaponView prefab;
        public bool ownedByDefault;
        public bool infiniteAmmo;
        public int startAmmo = WeaponTuning.DefaultStartAmmo;
        public int maxAmmo = WeaponTuning.DefaultMaxAmmo;
        public int pickupAmmo = WeaponTuning.PickupAmount;
        public float fireInterval = WeaponTuning.DefaultFireInterval;
        public int burstCount = WeaponTuning.DefaultBurstCount;
        public float burstShotInterval = WeaponTuning.DefaultBurstShotInterval;
        public int damage = WeaponTuning.DefaultDamage;
        public float spreadDegrees = WeaponTuning.DefaultSpreadDegrees;
        public Color tracerColor = new Color(0.4f, 0.86f, 1.0f);
        public AudioClip[] shotSounds = Array.Empty<AudioClip>();
    }
}
