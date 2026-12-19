using UnityEngine;

namespace QBLASTER.Core
{
    /// <summary>Explicit interface/component lookups up the hierarchy (replaces Godot groups/has_method).</summary>
    public static class ComponentLookup
    {
        public static T FindInParents<T>(Component source) where T : class
        {
            if (source == null)
            {
                return null;
            }

            MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is T match)
                {
                    return match;
                }
            }

            return null;
        }

        public static T FindComponentInParents<T>(Component source) where T : Component
        {
            return source != null ? source.GetComponentInParent<T>(true) : null;
        }
    }
}
