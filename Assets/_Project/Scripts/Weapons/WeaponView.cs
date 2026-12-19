using UnityEngine;

namespace QBLASTER.Weapons
{
    /// <summary>
    /// Runtime view of a weapon prefab: exposes the authored Grip/Muzzle/Up/Flash markers
    /// (Module 2 prefabs; barrel points along +Z, Up along +Y).
    /// </summary>
    public sealed class WeaponView : MonoBehaviour
    {
        [SerializeField] private Transform grip;
        [SerializeField] private Transform muzzle;
        [SerializeField] private Transform up;
        [SerializeField] private Transform flash;

        public Transform Grip => grip != null ? grip : (grip = Find("Grip"));
        public Transform Muzzle => muzzle != null ? muzzle : (muzzle = Find("Muzzle"));
        public Transform Up => up != null ? up : (up = Find("Up"));
        /// <summary>Flash marker, falling back to Muzzle if a prefab has no Flash node.</summary>
        public Transform Flash
        {
            get
            {
                if (flash == null)
                {
                    flash = Find("Flash") ?? Muzzle;
                }

                return flash;
            }
        }

        public void Configure(Transform grip, Transform muzzle, Transform up, Transform flash)
        {
            this.grip = grip;
            this.muzzle = muzzle;
            this.up = up;
            this.flash = flash;
        }

        private Transform Find(string childName)
        {
            foreach (Transform child in transform)
            {
                if (child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }

        private void Awake()
        {
            if (grip == null)
            {
                grip = Find("Grip");
            }

            if (muzzle == null)
            {
                muzzle = Find("Muzzle");
            }

            if (up == null)
            {
                up = Find("Up");
            }

            if (flash == null)
            {
                flash = Find("Flash") ?? muzzle;
            }
        }
    }
}
