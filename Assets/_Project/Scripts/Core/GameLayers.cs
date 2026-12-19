using UnityEngine;

namespace QBLASTER.Core
{
    /// <summary>
    /// Named physics layers and masks. Mirrors the Godot layer table from Migration.md 4.2:
    /// Godot layer 1 = Player, 2 = World, 3 (value 4) = CameraBlocker.
    /// Unity uses dedicated user layers 8..11 to avoid clashes with built-in layers.
    /// </summary>
    public static class GameLayers
    {
        public const int Player = 8;
        public const int World = 9;
        public const int CameraBlocker = 10;
        public const int Pickup = 11;

        public const int PlayerMask = 1 << Player;
        public const int WorldMask = 1 << World;
        public const int CameraBlockerMask = 1 << CameraBlocker;
        public const int PickupMask = 1 << Pickup;

        /// <summary>Player body collides with world geometry only.</summary>
        public const int PlayerCollisionMask = WorldMask;

        /// <summary>World geometry blocks the player.</summary>
        public const int WorldCollisionMask = PlayerMask;

        /// <summary>Hitscan bullets test world geometry (targets are hit through the IDamageable check, like in Godot).</summary>
        public const int BulletHitMask = WorldMask;

        /// <summary>Wall gun ray test: player + world.</summary>
        public const int WallGunHitMask = PlayerMask | WorldMask;

        /// <summary>
        /// Camera occlusion mask: only World geometry collides with the camera. CameraCeiling on the
        /// CameraBlocker layer must not pull the camera into the player while jumping or looking down.
        /// </summary>
        public const int CameraBlockMask = WorldMask;

        /// <summary>Pickup trigger detects the player.</summary>
        public const int PickupDetectMask = PlayerMask;

        /// <summary>Layer names as they must appear in TagManager (index = layer number).</summary>
        public static readonly (int index, string name)[] NamedLayers =
        {
            (Player, "Player"),
            (World, "World"),
            (CameraBlocker, "CameraBlocker"),
            (Pickup, "Pickup"),
        };
    }

    /// <summary>Shared non-gameplay constants taken from the Godot project settings.</summary>
    public static class GameConstants
    {
        public const int ReferenceWidth = 1280;
        public const int ReferenceHeight = 720;
        public const float FixedTimestep = 1f / 60f;
        public const string ProductName = "QBLASTER";
        public const string Version = "2.0";
        public const string AndroidPackage = "com.qblaster.game";
    }
}
