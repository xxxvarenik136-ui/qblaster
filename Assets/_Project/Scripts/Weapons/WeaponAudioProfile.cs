using System;
using UnityEngine;

namespace QBLASTER.Weapons
{
    /// <summary>
    /// Shot sound set for a weapon. Module 2 creates the Blaster B profile from the three original
    /// WAV files; Module 4 plays it through AudioService on the Gameplay bus.
    /// Values mirror player.gd _setup_weapon_sounds(): volume -3 dB, max distance 35 m,
    /// logarithmic roll-off, top-level 3D source at the muzzle position.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponAudioProfile", menuName = "QBLASTER/Weapons/Weapon Audio Profile")]
    public sealed class WeaponAudioProfile : ScriptableObject
    {
        public AudioClip[] shotClips = Array.Empty<AudioClip>();

        [Range(-80f, 6f)] public float volumeDb = -3f;
        public float minDistance = 2f;
        public float maxDistance = 35f;
        public AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic;
        [Range(0f, 1f)] public float spatialBlend = 1f;
        public float pitchMin = 1f;
        public float pitchMax = 1f;

        public float VolumeLinear => Mathf.Pow(10f, volumeDb / 20f);

        public bool HasClips => shotClips != null && shotClips.Length > 0;

        public AudioClip PickRandomClip()
        {
            if (!HasClips)
            {
                return null;
            }

            return shotClips[UnityEngine.Random.Range(0, shotClips.Length)];
        }

        public AudioClip PickRandomClip(System.Random rng)
        {
            if (!HasClips)
            {
                return null;
            }

            if (rng == null)
            {
                return shotClips[0];
            }

            return shotClips[rng.Next(0, shotClips.Length)];
        }

        public float PickPitch(System.Random rng = null)
        {
            if (Mathf.Approximately(pitchMin, pitchMax))
            {
                return pitchMin;
            }

            float t = rng != null ? (float)rng.NextDouble() : UnityEngine.Random.value;
            return Mathf.Lerp(pitchMin, pitchMax, t);
        }
    }
}
