using System.Collections.Generic;
using QBLASTER.Combat;
using QBLASTER.Core;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// Shared editor helper that builds per-limb hitboxes on a Mannequin_Medium skeleton:
    /// torso, head (1.25x damage), two capsules per arm, thigh + shin + foot capsules per leg.
    /// The capsules are children of bones so they follow the Animator pose.
    /// </summary>
    public static class CharacterHitboxBuilder
    {
        public const string HitboxPrefix = "Hitbox_";

        public static void AddHitboxes(Transform modelRoot, int layer)
        {
            if (modelRoot == null)
            {
                return;
            }

            var stale = new List<GameObject>();
            foreach (Hitbox existing in modelRoot.GetComponentsInChildren<Hitbox>(true))
            {
                if (existing != null)
                {
                    stale.Add(existing.gameObject);
                }
            }

            foreach (GameObject go in stale)
            {
                Object.DestroyImmediate(go);
            }

            AddCapsule(modelRoot, "spine", "Hitbox_Torso", layer, HitboxZone.Torso, 1f, new Vector3(0f, 0.36f, 0f), 1.02f, 0.30f);

            AddCapsule(modelRoot, "head", "Hitbox_Head", layer, HitboxZone.Head, Hitbox.HeadDamageMultiplier, new Vector3(0f, 0.41f, 0f), 1.10f, 0.38f);

            AddCapsule(modelRoot, "upperarm.l", "Hitbox_ArmL_Upper", layer, HitboxZone.Arm, 1f, new Vector3(0f, 0.12f, 0f), 0.36f, 0.105f);
            AddCapsule(modelRoot, "lowerarm.l", "Hitbox_ArmL_Lower", layer, HitboxZone.Arm, 1f, new Vector3(0f, 0.21f, 0f), 0.52f, 0.10f);
            AddCapsule(modelRoot, "upperarm.r", "Hitbox_ArmR_Upper", layer, HitboxZone.Arm, 1f, new Vector3(0f, 0.12f, 0f), 0.36f, 0.105f);
            AddCapsule(modelRoot, "lowerarm.r", "Hitbox_ArmR_Lower", layer, HitboxZone.Arm, 1f, new Vector3(0f, 0.21f, 0f), 0.52f, 0.10f);

            AddCapsule(modelRoot, "upperleg.l", "Hitbox_LegL_Upper", layer, HitboxZone.Leg, 1f, new Vector3(0f, 0.12f, 0f), 0.38f, 0.13f);
            AddCapsule(modelRoot, "lowerleg.l", "Hitbox_LegL_Lower", layer, HitboxZone.Leg, 1f, new Vector3(0f, 0.10f, 0f), 0.30f, 0.12f);
            AddCapsule(modelRoot, "foot.l", "Hitbox_FootL", layer, HitboxZone.Leg, 1f, new Vector3(0f, 0.08f, 0f), 0.32f, 0.115f);
            AddCapsule(modelRoot, "upperleg.r", "Hitbox_LegR_Upper", layer, HitboxZone.Leg, 1f, new Vector3(0f, 0.12f, 0f), 0.38f, 0.13f);
            AddCapsule(modelRoot, "lowerleg.r", "Hitbox_LegR_Lower", layer, HitboxZone.Leg, 1f, new Vector3(0f, 0.10f, 0f), 0.30f, 0.12f);
            AddCapsule(modelRoot, "foot.r", "Hitbox_FootR", layer, HitboxZone.Leg, 1f, new Vector3(0f, 0.08f, 0f), 0.32f, 0.115f);
        }

        private static Hitbox AddCapsule(
            Transform modelRoot,
            string boneName,
            string hitboxName,
            int layer,
            HitboxZone zone,
            float multiplier,
            Vector3 center,
            float height,
            float radius)
        {
            Transform bone = Module2PrefabBuilder.FindDeepChild(modelRoot, boneName);
            if (bone == null)
            {
                Debug.LogWarning($"[QBLASTER] Hitbox bone '{boneName}' was not found; skipping {hitboxName}.");
                return null;
            }

            var go = new GameObject(hitboxName);
            go.layer = layer;
            Transform t = go.transform;
            t.SetParent(bone, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;

            CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.center = center;
            capsule.radius = radius;
            capsule.height = Mathf.Max(height, radius * 2f);
            capsule.isTrigger = false;

            Hitbox hitbox = go.AddComponent<Hitbox>();
            hitbox.Configure(zone, multiplier);
            return hitbox;
        }
    }
}
