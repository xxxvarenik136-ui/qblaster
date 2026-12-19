using UnityEngine;

namespace QBLASTER.Combat
{
    /// <summary>
    /// Marks a collider as a surface that accepts bullet-hole decals (Godot group "bullet_decal").
    /// Replaces string group lookups with an explicit component. Used by walls in Module 2 prefabs;
    /// consumed by the hitscan / decal code in Modules 4 and 6.
    /// </summary>
    public sealed class BulletDecalSurface : MonoBehaviour
    {
    }
}
