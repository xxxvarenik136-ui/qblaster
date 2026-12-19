using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode test infrastructure: Editor's default pointer/keyboard focus routing hides
    /// InputSystem events from game code when the editor window is unfocused (background CI/test runs).
    /// Route all device input to the game during tests, and drop virtual devices left over by earlier
    /// runs (domain reload is disabled in this project).
    /// </summary>
    [SetUpFixture]
    public sealed class PlayModeInputTestSetup
    {
        [OneTimeSetUp]
        public void SetUp()
        {
            if (InputSystem.settings != null)
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }

            RemoveVirtualTestDevices();
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            RemoveVirtualTestDevices();
        }

        private static void RemoveVirtualTestDevices()
        {
            var toRemove = new List<InputDevice>();
            foreach (InputDevice device in InputSystem.devices)
            {
                if (device != null && !string.IsNullOrEmpty(device.name) &&
                    (device.name.StartsWith("Test") || device.name.StartsWith("Diag")))
                {
                    toRemove.Add(device);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                InputSystem.RemoveDevice(toRemove[i]);
            }
        }
    }
}
