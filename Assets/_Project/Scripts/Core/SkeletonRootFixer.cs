using UnityEngine;

namespace QBLASTER.Core
{
    /// <summary>
    /// Runtime fix for the GLB -> FBX converted Blue/Red KayKit models. Their exported rest pose has
    /// Rig_Medium rotated -90 deg X and the "root" bone +90 deg X (the two cancel visually in the
    /// bind pose), while the extracted animation clips key Rig_Medium to identity and never animate
    /// "root". Without this fix the Animator would leave the +90 deg root rotation in place and lay the
    /// character flat along +Z in Play Mode. Awake normalizes both transforms so the skeleton is upright
    /// for the Animator and for evaluation; edit-mode bind-pose bounds keep using the original asset.
    /// </summary>
    public sealed class SkeletonRootFixer : MonoBehaviour
    {
        [SerializeField] private Transform rigRoot;
        [SerializeField] private Transform skeletonRoot;

        public void Configure(Transform rigRoot, Transform skeletonRoot)
        {
            this.rigRoot = rigRoot;
            this.skeletonRoot = skeletonRoot;
        }

        private void Awake()
        {
            Apply();
        }

        public void Apply()
        {
            if (rigRoot != null)
            {
                rigRoot.localRotation = Quaternion.identity;
            }

            if (skeletonRoot != null)
            {
                skeletonRoot.localRotation = Quaternion.identity;
            }
        }
    }
}
