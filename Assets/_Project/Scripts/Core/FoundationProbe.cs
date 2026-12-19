using QBLASTER.Controls;
using QBLASTER.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace QBLASTER.Core
{
    /// <summary>
    /// Development probe for Module 1 (Dev/FoundationProbe scene): verifies that the Input Actions,
    /// SettingsService JSON round-trip and the AudioService Master->Gameplay routing work.
    /// Temporary tooling: it is not part of the game HUD and can be deleted once Module 7 exists.
    /// </summary>
    public sealed class FoundationProbe : MonoBehaviour
    {
        private QBlasterInput _input;
        private Vector2 _lookAccumulated;
        private int _jumpCount;
        private int _fireCount;
        private int _cancelCount;
        private string _lastEvent = "-";
        private AudioClip _toneClip;
        private GUIStyle _labelStyle;

        private void OnEnable()
        {
            if (!QBlasterInput.TryFromProjectWideActions(out _input))
            {
                Debug.LogError("[FoundationProbe] Project-wide Input Actions are missing.");
                return;
            }

            _input.PlayerMap.Enable();
#if UNITY_EDITOR
            // Debug-only binding: F fires in the editor, never in builds.
            _input.Fire.AddBinding("<Keyboard>/f");
#endif
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.PlayerMap.Disable();
            }
        }

        private void Update()
        {
            if (_input == null)
            {
                return;
            }

            Vector2 look = _input.Look.ReadValue<Vector2>();
            _lookAccumulated += look;

            if (_input.Jump.WasPressedThisFrame())
            {
                _jumpCount++;
                _lastEvent = $"Jump pressed ({_input.Jump.activeControl?.displayName})";
            }

            if (_input.Fire.WasPressedThisFrame())
            {
                _fireCount++;
                _lastEvent = $"Fire pressed ({_input.Fire.activeControl?.displayName})";
            }

            if (_input.Cancel.WasPressedThisFrame())
            {
                _cancelCount++;
                _lastEvent = $"Cancel pressed ({_input.Cancel.activeControl?.displayName})";
            }
        }

        private void OnGUI()
        {
            if (_input == null)
            {
                return;
            }

            SettingsService settings = GameServices.IsReady ? GameServices.Settings : SettingsService.Instance;
            _labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            GUILayout.BeginArea(new Rect(16, 16, 620, 640), GUI.skin.box);

            GUILayout.Label("<b>QBLASTER — Module 1 Foundation Probe</b>", _labelStyle);
            GUILayout.Space(6);
            GUILayout.Label($"Move (WASD / arrows): {_input.Move.ReadValue<Vector2>()}", _labelStyle);
            GUILayout.Label($"Look (LMB drag / touch drag): {_input.Look.ReadValue<Vector2>()}  accumulated: {_lookAccumulated}", _labelStyle);
            GUILayout.Label($"LMB held: {(Mouse.current != null && Mouse.current.leftButton.isPressed)}   Touch delta: {(_input.Look.activeControl != null ? _input.Look.activeControl.device.displayName : "none")}", _labelStyle);
            GUILayout.Label($"Jump (Space): {_input.Jump.IsPressed()}  count: {_jumpCount}", _labelStyle);
            GUILayout.Label($"Fire (editor: F): {_input.Fire.IsPressed()}  count: {_fireCount}", _labelStyle);
            GUILayout.Label($"Cancel (Esc): {_input.Cancel.IsPressed()}  count: {_cancelCount}", _labelStyle);
            GUILayout.Label($"Last input event: {_lastEvent}", _labelStyle);
            GUILayout.Space(10);

            if (settings == null)
            {
                GUILayout.Label("SettingsService is not ready.", _labelStyle);
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label("<b>SettingsService</b>", _labelStyle);
            GUILayout.Label($"file: {settings.SettingsFilePath}", _labelStyle);
            GUILayout.Label($"platform: {(settings.IsMobile ? "mobile" : "desktop")}   recommended quality: {settings.DetectRecommendedQuality()} ({settings.GetQualityName(settings.DetectRecommendedQuality())})", _labelStyle);
            GUILayout.Label($"graphicsQuality: {settings.GraphicsQuality}  shadowQuality: {settings.ShadowQuality}  AA: {settings.Antialiasing}  fpsLimit: {settings.FpsLimit}", _labelStyle);
            GUILayout.Label($"renderScale: {settings.GetRenderScale():0.00}  renderSize: {settings.GetRenderSize().x}x{settings.GetRenderSize().y}  targetFrameRate: {Application.targetFrameRate}", _labelStyle);
            GUILayout.Label($"masterVolume: {settings.MasterVolume:0.00}  mixer: {(GameServices.Audio != null && GameServices.Audio.Mixer != null ? GameServices.Audio.Mixer.name : "none")}  db: {AudioService.MasterDecibelsFor(settings.MasterVolume):0.0}", _labelStyle);
            GUILayout.Label($"lookSensitivity: {settings.LookSensitivity:0.00}  crosshair L/T/G: {settings.CrosshairLength}/{settings.CrosshairThickness}/{settings.CrosshairGap}  color: {settings.CrosshairColor}", _labelStyle);
            GUILayout.Label($"showFps: {settings.ShowFps}  devPolygons: {settings.DevShowPolygons}  devObjects: {settings.DevShowObjects}  adaptive: {settings.AdaptiveResolution}", _labelStyle);
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Volume -10%"))
            {
                settings.SetMasterVolume(settings.MasterVolume - 0.1f);
            }

            if (GUILayout.Button("Volume +10%"))
            {
                settings.SetMasterVolume(settings.MasterVolume + 0.1f);
            }

            if (GUILayout.Button("Play test tone (Gameplay bus)"))
            {
                PlayTestTone();
            }

            if (GUILayout.Button("Graphics quality +1"))
            {
                settings.SetGraphicsQuality((settings.GraphicsQuality + 1) % 4);
            }

            if (GUILayout.Button("Shadow quality +1"))
            {
                settings.SetShadowQuality((settings.ShadowQuality + 1) % 4);
            }

            if (GUILayout.Button("AA +1"))
            {
                settings.SetAntialiasing((settings.Antialiasing + 1) % 4);
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void PlayTestTone()
        {
            if (_toneClip == null)
            {
                const int sampleRate = 44100;
                const float duration = 0.35f;
                int samples = Mathf.RoundToInt(sampleRate * duration);
                float[] data = new float[samples];
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (float)sampleRate;
                    float envelope = Mathf.Clamp01((duration - t) / 0.05f);
                    data[i] = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.4f * envelope;
                }

                _toneClip = AudioClip.Create("ProbeTone", samples, 1, sampleRate, false);
                _toneClip.SetData(data, 0);
            }

            if (GameServices.Audio != null)
            {
                GameServices.Audio.PlayOneShot(_toneClip, AudioBus.Gameplay);
            }
        }
    }
}
