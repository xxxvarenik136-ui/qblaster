using System;
using UnityEngine;

namespace QBLASTER.Settings
{
    /// <summary>Mobile control ids used by the layout editor (Godot GameSettings.CONTROL_IDS).</summary>
    public static class ControlIds
    {
        public const string Joystick = "joystick";
        public const string Jump = "jump";
        public const string Fire = "fire";

        public static readonly string[] All = { Joystick, Jump, Fire };
    }

    [Serializable]
    public sealed class ControlPositionsData
    {
        public Vector2 joystick = new Vector2(-1f, -1f);
        public Vector2 jump = new Vector2(-1f, -1f);
        public Vector2 fire = new Vector2(-1f, -1f);

        public Vector2 Get(string id)
        {
            switch (id)
            {
                case ControlIds.Joystick: return joystick;
                case ControlIds.Jump: return jump;
                case ControlIds.Fire: return fire;
                default: return new Vector2(-1f, -1f);
            }
        }

        public void Set(string id, Vector2 value)
        {
            switch (id)
            {
                case ControlIds.Joystick: joystick = value; break;
                case ControlIds.Jump: jump = value; break;
                case ControlIds.Fire: fire = value; break;
            }
        }
    }

    /// <summary>
    /// JSON model persisted to Application.persistentDataPath/settings.json.
    /// Field defaults intentionally mirror a fresh Godot ConfigFile:
    /// graphicsQuality = -1 means "not saved yet, auto-detect on load".
    /// </summary>
    [Serializable]
    public sealed class SettingsData
    {
        public const int CurrentSchemaVersion = 1;
        public const int CurrentMobileTuningVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;

        // [game]
        public float lookSensitivity = 1.0f;

        // [crosshair]
        public float crosshairLength = 7.0f;
        public float crosshairThickness = 2.0f;
        public float crosshairGap = 7.0f;
        public Color crosshairColor = new Color(0.85f, 0.98f, 1.0f, 0.8f);

        // [graphics]
        public int graphicsQuality = -1;
        public int shadowQuality = 2;
        public int antialiasing = 1;
        public int fpsLimit = 0;
        public int mobileTuningVersion = 0;

        // [audio]
        public float masterVolume = 1.0f;

        // [hud]
        public bool showFps = false;

        // [developer]
        public bool devShowPolygons = false;
        public bool devShowObjects = false;

        // [controls]
        public ControlPositionsData controls = new ControlPositionsData();
    }
}
