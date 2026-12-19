using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace QBLASTER.Settings
{
    public enum AudioBus
    {
        Master = 0,
        Gameplay = 1,
    }

    /// <summary>
    /// Persistent audio service. Replaces the Godot "Master -> Gameplay" bus layout with an
    /// AudioMixer (Resources/QBLASTER.mixer) and exposes one-shot helpers routed to those groups.
    /// The Gameplay DSP chain (EQ / compressor / reverb) is documented in Migration.md 1.5 and
    /// stays disabled until Module 6 wires combat audio.
    /// </summary>
    [DefaultExecutionOrder(-975)]
    public sealed class AudioService : MonoBehaviour
    {
        public const string MixerResourcePath = "QBLASTER";
        public const string MasterGroupName = "Master";
        public const string GameplayGroupName = "Gameplay";
        public const string MasterVolumeParameter = "MasterVolume";
        public const float MuteDecibels = -80f;
        public const float MuteThreshold = 0.001f;

        public static AudioService Instance { get; private set; }

        [SerializeField] private AudioMixer mixer;

        private AudioMixerGroup _masterGroup;
        private AudioMixerGroup _gameplayGroup;
        private bool _usesMixerVolume;
        private readonly List<AudioSource> _sourcePool = new List<AudioSource>();
        private int _nextSourceIndex;

        public AudioMixer Mixer => mixer;
        public AudioMixerGroup MasterGroup => _masterGroup;
        public AudioMixerGroup GameplayGroup => _gameplayGroup;
        public float MasterVolume { get; private set; } = 1f;
        public bool UsesMixerVolume => _usesMixerVolume;
        /// <summary>Most recent one-shot requested through the service (observability for tests/debug).</summary>
        public AudioSource LastPlayedSource { get; private set; }
        public AudioClip LastPlayedClip { get; private set; }
        public AudioBus LastPlayedBus { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            ResolveMixer();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ResolveMixer()
        {
            if (mixer == null)
            {
                mixer = Resources.Load<AudioMixer>(MixerResourcePath);
            }

            _masterGroup = null;
            _gameplayGroup = null;
            _usesMixerVolume = false;
            if (mixer == null)
            {
                return;
            }

            _masterGroup = FindExactGroup(MasterGroupName);
            _gameplayGroup = FindExactGroup(GameplayGroupName) ?? _masterGroup;
            _usesMixerVolume = mixer.GetFloat(MasterVolumeParameter, out _);
        }

        // FindMatchingGroups does substring matching ("Master" also lists "Master/Gameplay"),
        // so pick the group by exact name.
        private AudioMixerGroup FindExactGroup(string groupName)
        {
            if (mixer == null)
            {
                return null;
            }

            AudioMixerGroup[] matches = mixer.FindMatchingGroups(groupName);
            foreach (AudioMixerGroup group in matches)
            {
                if (group != null && group.name == groupName)
                {
                    return group;
                }
            }

            return matches.Length > 0 ? matches[0] : null;
        }

        /// <summary>Assigns a mixer explicitly (used by editor setup and tests).</summary>
        public void SetMixer(AudioMixer value)
        {
            mixer = value;
            ResolveMixer();
            ApplyMasterVolume();
        }

        /// <summary>Godot linear_to_db(clamp(v, 0.0001, 1.0)).</summary>
        public static float LinearToDecibels(float linear)
        {
            return 20f * Mathf.Log10(Mathf.Clamp(linear, 0.0001f, 1f));
        }

        /// <summary>Decibel value written to the Master bus: muted below 0.001, otherwise linear_to_db.</summary>
        public static float MasterDecibelsFor(float linearVolume)
        {
            float clamped = Mathf.Clamp01(linearVolume);
            return clamped <= MuteThreshold ? MuteDecibels : LinearToDecibels(clamped);
        }

        public void SetMasterVolume(float linearVolume)
        {
            MasterVolume = Mathf.Clamp01(linearVolume);
            ApplyMasterVolume();
        }

        public void ApplyMasterVolume()
        {
            if (_usesMixerVolume && mixer != null)
            {
                mixer.SetFloat(MasterVolumeParameter, MasterDecibelsFor(MasterVolume));
            }
        }

        public AudioMixerGroup GetGroup(AudioBus bus)
        {
            if (bus == AudioBus.Gameplay && _gameplayGroup != null)
            {
                return _gameplayGroup;
            }

            return _masterGroup;
        }

        /// <summary>Non-positional one-shot (UI / 2D sounds).</summary>
        public AudioSource PlayOneShot(AudioClip clip, AudioBus bus = AudioBus.Gameplay, float volume = 1f, float pitch = 1f)
        {
            if (clip == null)
            {
                return null;
            }

            AudioSource source = AcquireSource();
            ConfigureSource(source, bus, 0f, volume, pitch, 1f, 500f, AudioRolloffMode.Linear);
            source.transform.localPosition = Vector3.zero;
            source.clip = clip;
            source.Play();
            LastPlayedSource = source;
            LastPlayedClip = clip;
            LastPlayedBus = bus;
            return source;
        }

        /// <summary>
        /// Positional one-shot. When <paramref name="parent"/> is null the source stays at the
        /// AudioService root (top-level) and is placed in world space at <paramref name="position"/>.
        /// </summary>
        public AudioSource PlayOneShot(
            AudioClip clip,
            Vector3 position,
            AudioBus bus = AudioBus.Gameplay,
            Transform parent = null,
            float volume = 1f,
            float pitch = 1f,
            float minDistance = 1f,
            float maxDistance = 500f,
            AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic,
            float spatialBlend = 1f)
        {
            if (clip == null)
            {
                return null;
            }

            AudioSource source = AcquireSource();
            if (parent != null)
            {
                source.transform.SetParent(parent, false);
                source.transform.localPosition = Vector3.zero;
            }
            else
            {
                source.transform.SetParent(transform, false);
                source.transform.position = position;
            }

            ConfigureSource(source, bus, spatialBlend, volume, pitch, minDistance, maxDistance, rolloffMode);
            source.clip = clip;
            source.Play();
            LastPlayedSource = source;
            LastPlayedClip = clip;
            LastPlayedBus = bus;
            if (parent != null)
            {
                // Detach after the call so a pooled source never stays parented to a destroyed target.
                source.transform.SetParent(transform, true);
                source.transform.position = position;
            }

            return source;
        }

        private void ConfigureSource(
            AudioSource source,
            AudioBus bus,
            float spatialBlend,
            float volume,
            float pitch,
            float minDistance,
            float maxDistance,
            AudioRolloffMode rolloffMode)
        {
            source.Stop();
            source.outputAudioMixerGroup = GetGroup(bus);
            source.spatialBlend = Mathf.Clamp01(spatialBlend);
            source.volume = Mathf.Clamp01(volume) * (_usesMixerVolume ? 1f : MasterVolume);
            source.pitch = pitch;
            source.loop = false;
            source.playOnAwake = false;
            source.dopplerLevel = 0f;
            source.minDistance = Mathf.Max(0.01f, minDistance);
            source.maxDistance = Mathf.Max(minDistance, maxDistance);
            source.rolloffMode = rolloffMode;
            source.reverbZoneMix = 1f;
            source.priority = 128;
            source.spread = 0f;
        }

        private AudioSource AcquireSource()
        {
            for (int i = 0; i < _sourcePool.Count; i++)
            {
                int index = (_nextSourceIndex + i) % _sourcePool.Count;
                AudioSource candidate = _sourcePool[index];
                if (candidate != null && !candidate.isPlaying)
                {
                    _nextSourceIndex = (index + 1) % _sourcePool.Count;
                    return candidate;
                }
            }

            var go = new GameObject($"AudioSource_{_sourcePool.Count:00}");
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            _sourcePool.Add(source);
            _nextSourceIndex = _sourcePool.Count % Mathf.Max(_sourcePool.Count, 1);
            return source;
        }
    }
}
