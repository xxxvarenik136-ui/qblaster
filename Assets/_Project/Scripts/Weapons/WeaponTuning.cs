using System;
using UnityEngine;

namespace QBLASTER.Weapons
{
    /// <summary>Shared Module 4 constants (Migration.md 4.1, player.gd constants).</summary>
    public static class WeaponTuning
    {
        public const float FireInputDelay = 0.1f;
        public const float FireHold = 0.18f;
        public const float FireRaiseTime = 0.08f;
        public const float FireLowerTime = 0.14f;
        public const float FireWeightSpeed = 8f;
        public const float TracerSpeed = 70f;
        public const float HitRange = 100f;
        public const float MinHitDelay = 0.015f;
        public const float MaxHitDelay = 0.7f;
        public const float WeaponScale = 1.35f;

        public const float DefaultFireInterval = 0.12f;
        public const int DefaultBurstCount = 1;
        public const float DefaultBurstShotInterval = 0.08f;
        public const int DefaultDamage = 10;
        public const float DefaultSpreadDegrees = 0f;

        public const float BlasterBVolumeDb = -3f;
        public const float BlasterBMinDistance = 2f;
        public const float BlasterBMaxDistance = 35f;

        public const string FallbackWeaponId = "b";
        public const int DefaultStartAmmo = 30;
        public const int DefaultMaxAmmo = 60;
        public const int BlasterBPickupAmmo = 30;
        public const int PickupAmount = 30;
        public const float PickupRespawnTime = 8f;

        public static readonly Color TracerColorDefault = new Color(0.4f, 0.86f, 1.0f);
        public static readonly Color TracerColorA = new Color(1.0f, 0.82f, 0.18f);
        public static readonly Color TracerColorC = new Color(0.35f, 1.0f, 0.5f);

        public static readonly string[] WeaponOrder = { "b", "a", "c", "d", "e", "f", "g", "h" };
    }

    /// <summary>Pure firing math: cone spread and tracer-delay formula.</summary>
    public static class WeaponFiringMath
    {
        /// <summary>
        /// Uniform point over the circular cross-section of a half-angle cone:
        /// radius = tan(spreadDegrees) * sqrt(u), angle = 2*pi*v.
        /// </summary>
        public static Vector3 ApplySpread(Vector3 direction, float spreadDegrees, Func<float> random01 = null)
        {
            Vector3 dir = direction.sqrMagnitude > 1e-10f ? direction.normalized : Vector3.forward;
            if (spreadDegrees <= 0f)
            {
                return dir;
            }

            Vector3 upHint = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) < 0.98f ? Vector3.up : Vector3.right;
            Vector3 right = Vector3.Cross(upHint, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right).normalized;
            float u = random01 != null ? random01() : UnityEngine.Random.value;
            float v = random01 != null ? random01() : UnityEngine.Random.value;
            float radius = Mathf.Tan(spreadDegrees * Mathf.Deg2Rad) * Mathf.Sqrt(Mathf.Clamp01(u));
            float angle = v * Mathf.PI * 2f;
            Vector3 jittered = dir + right * (radius * Mathf.Cos(angle)) + up * (radius * Mathf.Sin(angle));
            return jittered.normalized;
        }

        /// <summary>clamp(distance / 70, 0.015, 0.7) — tracer travel delay before damage/effects.</summary>
        public static float HitDelay(float distance, float speed = WeaponTuning.TracerSpeed, float min = WeaponTuning.MinHitDelay, float max = WeaponTuning.MaxHitDelay)
        {
            if (speed <= 0f)
            {
                return min;
            }

            return Mathf.Clamp(distance / speed, min, max);
        }
    }
}
