using QBLASTER.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace QBLASTER.Dev
{
    /// <summary>
    /// Temporary Module 3 debug HUD (Migration.md 3.7). Shows movement/camera/health state and exposes
    /// respawn, team switch, damage and death for manual verification; deleted when Module 7 builds the real HUD.
    /// Hotkeys: R respawn, T team blue/red, H damage 25, K die.
    /// </summary>
    public sealed class Module3DebugHud : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        private GUIStyle _labelStyle;
        private GUIStyle _titleStyle;

        public void Configure(PlayerController target)
        {
            player = target;
        }

        private void Awake()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }
        }

        private void Update()
        {
            if (player == null)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                Respawn();
            }

            if (keyboard.tKey.wasPressedThisFrame)
            {
                ToggleTeam();
            }

            if (keyboard.hKey.wasPressedThisFrame)
            {
                player.TakeDamage(25, "debug");
            }

            if (keyboard.kKey.wasPressedThisFrame)
            {
                Kill();
            }
        }

        private void OnGUI()
        {
            if (player == null)
            {
                return;
            }

            _labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
            _titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, richText = true };

            GUILayout.BeginArea(new Rect(14f, 14f, 470f, 520f), GUI.skin.box);
            GUILayout.Label("QBLASTER — Module 3 Debug (Player & Camera)", _titleStyle);
            GUILayout.Label("Move: WASD/arrows · Jump: Space · Look: LMB drag / touch drag", _labelStyle);
            GUILayout.Label("Hotkeys: R respawn · T team · H damage 25 · K die", _labelStyle);
            GUILayout.Space(6f);

            Vector3 velocity = player.Velocity;
            Vector3 position = player.transform.position;
            PlayerMotor motor = player.Motor;
            PlayerAnimation anim = player.AnimationController;
            PlayerCamera cam = player.CameraRig;

            GUILayout.Label($"speed: {player.PlanarSpeed:0.00} m/s   y: {velocity.y:0.00} m/s   vel: ({velocity.x:0.00}, {velocity.y:0.00}, {velocity.z:0.00})", _labelStyle);
            GUILayout.Label($"grounded: {player.IsGrounded}   sphere fallback: {(motor != null && motor.GroundedBySphere)}", _labelStyle);
            GUILayout.Label($"coyote: {player.CoyoteRemaining:0.000} s   jump buffer: {player.JumpBufferRemaining:0.000} s", _labelStyle);
            GUILayout.Label($"HP: {player.GetHealth()}/{Mathf.RoundToInt(player.MaxHealth)}   alive: {player.IsAlive()}   respawn in: {player.RespawnRemaining:0.00} s", _labelStyle);
            GUILayout.Label($"pos: ({position.x:0.00}, {position.y:0.00}, {position.z:0.00})   yaw: {player.AimYawDegrees:0.0}°   pitch: {player.AimPitchDegrees:0.0}°", _labelStyle);
            GUILayout.Label($"team: <b>{player.GetTeam()}</b>   input frames: {player.InputHistoryCount}/128   simulated: {player.SimulatedFrameCount}", _labelStyle);
            if (anim != null)
            {
                GUILayout.Label($"anim: {anim.State} · {anim.CurrentClip} · phase {anim.CurrentPhase:0.00} · blend {anim.LastBlendSeconds:0.00} s", _labelStyle);
            }

            if (cam != null)
            {
                GUILayout.Label($"camera: {cam.CurrentDistance:0.00} m (safe {cam.CurrentSafeFraction:0.00}) · model hidden: {cam.ModelHidden} · shake: {cam.ShakeTimeRemaining:0.00} s", _labelStyle);
            }

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUI.enabled = player.IsAlive();
            if (GUILayout.Button("Respawn (R)"))
            {
                Respawn();
            }

            GUI.enabled = true;
            if (GUILayout.Button("Team: " + player.GetTeam() + " (T)"))
            {
                ToggleTeam();
            }

            if (GUILayout.Button("Damage 25 (H)"))
            {
                player.TakeDamage(25, "debug");
            }

            GUI.enabled = player.IsAlive();
            if (GUILayout.Button("Die (K)"))
            {
                Kill();
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void Respawn()
        {
            player.Respawn();
        }

        private void ToggleTeam()
        {
            string next = player.GetTeam() == PlayerTuning.TeamBlue ? PlayerTuning.TeamRed : PlayerTuning.TeamBlue;
            player.SetTeam(next);
        }

        private void Kill()
        {
            player.TakeDamage(PlayerLifecycle.MaxHealth, "debug");
        }
    }
}
