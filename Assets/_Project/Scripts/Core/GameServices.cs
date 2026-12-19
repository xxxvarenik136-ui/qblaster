using QBLASTER.Effects;
using QBLASTER.Settings;
using UnityEngine;

namespace QBLASTER.Core
{
    /// <summary>
    /// Persistent service registry. Replaces Godot autoloads GameSettings / EffectPool and adds
    /// AudioService and SceneLoader. Created once before the first scene loads and survives every
    /// scene switch (DontDestroyOnLoad). Safe against duplicate creation and domain-reload-disabled play mode.
    /// </summary>
    public static class GameServices
    {
        public const string RootObjectName = "[GameServices]";

        private static GameObject _root;

        public static bool IsReady => _root != null;
        public static SettingsService Settings { get; private set; }
        public static AudioService Audio { get; private set; }
        public static EffectService Effects { get; private set; }
        public static SceneLoader Scenes { get; private set; }
        public static GameObject Root => _root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _root = null;
            Settings = null;
            Audio = null;
            Effects = null;
            Scenes = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureInitialized()
        {
            if (_root != null)
            {
                return;
            }

            GameObject existing = GameObject.Find(RootObjectName);
            if (existing != null)
            {
                Bind(existing);
                return;
            }

            var root = new GameObject(RootObjectName);
            Object.DontDestroyOnLoad(root);
            Bind(root);
        }

        private static void Bind(GameObject root)
        {
            _root = root;
            Object.DontDestroyOnLoad(root);

            // Order matters: AudioService resolves the mixer first, SettingsService applies volume to it.
            Audio = GetOrAdd<AudioService>(root);
            Effects = GetOrAdd<EffectService>(root);
            Scenes = GetOrAdd<SceneLoader>(root);
            Settings = GetOrAdd<SettingsService>(root);
        }

        private static T GetOrAdd<T>(GameObject root) where T : Component
        {
            T component = root.GetComponent<T>();
            if (component == null)
            {
                component = root.AddComponent<T>();
            }

            return component;
        }
    }
}
