using UnityEngine;

namespace QBLASTER.Combat
{
    public enum HitboxZone
    {
        Torso,
        Head,
        Arm,
        Leg,
    }

    /// <summary>
    /// Per-limb damage hitbox. Lives on a child of an animated bone so it follows the pose.
    /// The head zone uses HeadDamageMultiplier (1.25) on the base damage.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class Hitbox : MonoBehaviour
    {
        public const float HeadDamageMultiplier = 1.25f;

        [SerializeField] private HitboxZone zone = HitboxZone.Torso;
        [SerializeField] private float damageMultiplier = 1f;
        [SerializeField] private Collider attachedCollider;

        public HitboxZone Zone => zone;
        public float DamageMultiplier => damageMultiplier;
        public bool IsHead => zone == HitboxZone.Head;

        public Collider OwnCollider
        {
            get
            {
                if (attachedCollider == null)
                {
                    attachedCollider = GetComponent<Collider>();
                }

                return attachedCollider;
            }
        }

        public void Configure(HitboxZone hitboxZone, float multiplier = 1f)
        {
            zone = hitboxZone;
            damageMultiplier = Mathf.Max(0f, multiplier);
            attachedCollider = GetComponent<Collider>();
        }

        public int ApplyMultiplier(int baseDamage)
        {
            return ScaleDamage(baseDamage, damageMultiplier);
        }

        public static int ScaleDamage(int baseDamage, float multiplier)
        {
            if (baseDamage <= 0)
            {
                return 0;
            }

            return Mathf.Max(1, Mathf.FloorToInt(baseDamage * Mathf.Max(0f, multiplier) + 0.5f));
        }

        public bool ContainsPoint(Vector3 worldPoint)
        {
            Collider own = OwnCollider;
            if (own == null || !own.enabled || !own.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (own.bounds.Contains(worldPoint))
            {
                return true;
            }

            return (own.ClosestPoint(worldPoint) - worldPoint).sqrMagnitude <= 1e-6f;
        }
    }
}
