using UnityEngine;

namespace QBLASTER.Combat
{
    /// <summary>Damage entry point shared by all targets (Migration.md 5.1).</summary>
    public interface IDamageable
    {
        void TakeDamage(int amount, Vector3 hitPoint, string attackerTeam);
        bool IsAlive { get; }
    }

    /// <summary>Shootable target with team, headshot and hit-flash feedback (Migration.md 5.1).</summary>
    public interface ITarget : IDamageable
    {
        bool IsEnemyOf(string otherTeam);
        bool IsHeadshot(Vector3 hitPoint);
        void FlashHit();
    }

    /// <summary>Anything that can receive a collected weapon (Godot collect_weapon).</summary>
    public interface IWeaponCollector
    {
        void CollectWeapon(string weaponId, int ammo);
    }
}
