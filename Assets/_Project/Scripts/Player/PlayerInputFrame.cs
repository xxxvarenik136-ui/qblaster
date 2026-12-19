using System;
using UnityEngine;

namespace QBLASTER.Player
{
    /// <summary>
    /// One tick of movement input. Mirrors Godot scripts/net/player_input_frame.gd.
    /// Move: x = right, y = forward (Unity-native; backward is y &lt; 0).
    /// Angles are degrees in the original gameplay convention: yaw wraps to [-180, 180],
    /// pitch is clamped to [-62, 52] with positive pitch looking up and default -15 (down).
    /// </summary>
    [Serializable]
    public struct PlayerInputFrame
    {
        public int Sequence;
        public Vector2 Move;
        public float AimYawDegrees;
        public float AimPitchDegrees;
        public bool Jump;
    }
}
