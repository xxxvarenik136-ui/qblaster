using NUnit.Framework;
using QBLASTER.Settings;
using QBLASTER.Weapons;
using UnityEngine;

namespace QBLASTER.Tests
{
    public sealed class AudioMathTests
    {
        [Test]
        public void LinearToDecibels_MatchesGodotLinearToDb()
        {
            Assert.AreEqual(0f, AudioService.LinearToDecibels(1f), 1e-4f);
            Assert.AreEqual(-6.0206f, AudioService.LinearToDecibels(0.5f), 1e-3f);
            Assert.AreEqual(-20f, AudioService.LinearToDecibels(0.1f), 1e-3f);
            Assert.AreEqual(-80f, AudioService.LinearToDecibels(0f), 1e-3f, "clamped to 0.0001 -> -80 dB");
            Assert.AreEqual(0f, AudioService.LinearToDecibels(4f), 1e-4f, "clamped to 1.0 -> 0 dB");
        }

        [Test]
        public void MasterDecibels_MutesBelowThreshold()
        {
            Assert.AreEqual(-80f, AudioService.MasterDecibelsFor(0f));
            Assert.AreEqual(-80f, AudioService.MasterDecibelsFor(0.0005f));
            Assert.AreEqual(-80f, AudioService.MasterDecibelsFor(0.001f));
            Assert.AreEqual(-53.9794f, AudioService.MasterDecibelsFor(0.002f), 1e-3f);
            Assert.AreEqual(0f, AudioService.MasterDecibelsFor(1f), 1e-4f);
        }

        [Test]
        public void WeaponAudioProfile_DefaultsMatchBlasterB()
        {
            var profile = ScriptableObject.CreateInstance<WeaponAudioProfile>();
            try
            {
                Assert.AreEqual(-3f, profile.volumeDb);
                Assert.AreEqual(2f, profile.minDistance);
                Assert.AreEqual(35f, profile.maxDistance);
                Assert.AreEqual(AudioRolloffMode.Logarithmic, profile.rolloffMode);
                Assert.AreEqual(1f, profile.spatialBlend);
                Assert.AreEqual(0.7079f, profile.VolumeLinear, 1e-3f);
                Assert.IsFalse(profile.HasClips);
                Assert.IsNull(profile.PickRandomClip());
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void WeaponAudioProfile_PicksClipsAndPitchDeterministically()
        {
            var profile = ScriptableObject.CreateInstance<WeaponAudioProfile>();
            try
            {
                var clipA = AudioClip.Create("a", 16, 1, 44100, false);
                var clipB = AudioClip.Create("b", 16, 1, 44100, false);
                profile.shotClips = new[] { clipA, clipB };
                profile.pitchMin = 0.95f;
                profile.pitchMax = 1.05f;

                var rng = new System.Random(1234);
                for (int i = 0; i < 20; i++)
                {
                    AudioClip picked = profile.PickRandomClip(rng);
                    Assert.IsTrue(picked == clipA || picked == clipB);
                    float pitch = profile.PickPitch(rng);
                    Assert.GreaterOrEqual(pitch, 0.95f);
                    Assert.LessOrEqual(pitch, 1.05f);
                }

                profile.pitchMin = profile.pitchMax = 1f;
                Assert.AreEqual(1f, profile.PickPitch());
                Object.DestroyImmediate(clipA);
                Object.DestroyImmediate(clipB);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }
    }
}
