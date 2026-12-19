using System.Collections;
using NUnit.Framework;
using QBLASTER.Controls;
using QBLASTER.Core;
using QBLASTER.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace QBLASTER.Tests
{
    /// <summary>
    /// PlayMode checks for Module 1: persistent services, Boot -> probe flow, project-wide input
    /// actions, mixer parameter, fixed timestep and the settings file on disk.
    /// </summary>
    public sealed class FoundationPlayModeTests
    {
        [UnityTest]
        public IEnumerator BootScene_LoadsProbe_AndAllServicesAreReady()
        {
            SceneManager.LoadScene("Boot");
            yield return null;

            float timeout = 5f;
            while (SceneManager.GetActiveScene().name != "MainMenu" && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "Boot must load the MainMenu scene after Module 8.");

            Assert.IsTrue(GameServices.IsReady);
            Assert.IsNotNull(GameServices.Settings);
            Assert.IsNotNull(GameServices.Audio);
            Assert.IsNotNull(GameServices.Effects);
            Assert.IsNotNull(GameServices.Scenes);
            Assert.AreSame(GameServices.Settings, SettingsService.Instance);
            Assert.AreSame(GameServices.Audio, AudioService.Instance);
            Assert.AreEqual(GameServices.Root, GameObject.Find(GameServices.RootObjectName), "Exactly one persistent root must exist after a scene switch.");
            Assert.IsTrue(GameServices.Root.scene.name == "DontDestroyOnLoad" || GameServices.Root.transform.parent == null && GameServices.Root.hideFlags == HideFlags.None);
            Assert.IsTrue(GameServices.Root.activeInHierarchy, "Services root must survive the scene change.");

            Assert.AreEqual(1f / 60f, Time.fixedDeltaTime, 1e-4f, "Physics tick must be 60 Hz.");
            Assert.IsFalse(Physics.queriesHitTriggers, "Physics.queriesHitTriggers must be disabled explicitly.");
            Assert.IsFalse(Input.simulateMouseWithTouches, "Legacy mouse->touch emulation must be off.");

            // Settings file is created on first save and contains the schema version.
            GameServices.Settings.SetMasterVolume(0.5f);
            Assert.IsTrue(System.IO.File.Exists(GameServices.Settings.SettingsFilePath));
            StringAssert.Contains("\"schemaVersion\": 1", System.IO.File.ReadAllText(GameServices.Settings.SettingsFilePath));

            // Master -> Gameplay mixer, volume in dB (0.5 -> ~ -6.02 dB).
            Assert.IsNotNull(GameServices.Audio.Mixer, "Resources/QBLASTER.mixer must be loaded.");
            Assert.IsTrue(GameServices.Audio.UsesMixerVolume, "Mixer must expose MasterVolume.");
            Assert.IsNotNull(GameServices.Audio.GameplayGroup, "Gameplay group must exist.");
            Assert.AreNotSame(GameServices.Audio.MasterGroup, GameServices.Audio.GameplayGroup);
            Assert.AreEqual("Master", GameServices.Audio.MasterGroup.name);
            Assert.AreEqual("Gameplay", GameServices.Audio.GameplayGroup.name);
            Assert.AreSame(GameServices.Audio.Mixer, GameServices.Audio.GameplayGroup.audioMixer, "Gameplay group belongs to the QBLASTER mixer.");
            Assert.IsTrue(GameServices.Audio.Mixer.GetFloat("MasterVolume", out float db));
            Assert.AreEqual(-6.0206f, db, 0.05f);

            GameServices.Settings.SetMasterVolume(0.0f);
            GameServices.Audio.Mixer.GetFloat("MasterVolume", out db);
            Assert.AreEqual(-80f, db, 0.01f, "Volume 0 mutes the Master bus (-80 dB).");

            // Project-wide input actions.
            Assert.AreEqual("QBlasterControls", InputSystem.actions.name);
            QBlasterInput input = QBlasterInput.FromProjectWideActions();
            Assert.AreEqual(5, input.PlayerMap.actions.Count);

            // Restore defaults so the developer's saved settings stay untouched.
            GameServices.Settings.SetMasterVolume(1.0f);
            GameServices.Audio.Mixer.GetFloat("MasterVolume", out db);
            Assert.AreEqual(0f, db, 0.01f);
        }
    }
}
