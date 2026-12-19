using System;
using QBLASTER.Effects;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.Core
{
    /// <summary>
    /// Persistent scene switcher. Replaces Godot's instant change_scene_to_file calls:
    /// no fade, one active scene, Time.timeScale reset, active effects released on unload.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class SceneLoader : MonoBehaviour
    {
        public static SceneLoader Instance { get; private set; }

        /// <summary>Raised when a load starts (scene name or path).</summary>
        public event Action<string> SceneLoadStarted;

        /// <summary>Raised after the new scene finished loading (scene name as in Build Settings).</summary>
        public event Action<string> SceneLoaded;

        public string CurrentSceneName { get; private set; }
        public string ActiveSceneName { get; private set; }
        public bool IsLoading { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            ActiveSceneName = SceneManager.GetActiveScene().name;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        /// <summary>
        /// Starts loading a scene by name (must be in Build Settings) or by asset path.
        /// Mirrors the original instant switch: by default the next frame's load replaces the active scene.
        /// </summary>
        public AsyncOperation LoadScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError("[SceneLoader] Scene name is empty.");
                return null;
            }

            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] Already loading '{ActiveSceneName}', ignoring request for '{sceneName}'.");
                return null;
            }

            IsLoading = true;
            ActiveSceneName = sceneName;
            SceneLoadStarted?.Invoke(sceneName);

            AsyncOperation operation;
            try
            {
                operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            }
            catch (Exception exception)
            {
                IsLoading = false;
                Debug.LogError($"[SceneLoader] Failed to start loading '{sceneName}': {exception.Message}");
                return null;
            }

            if (operation == null)
            {
                IsLoading = false;
            }

            return operation;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            IsLoading = false;
            CurrentSceneName = scene.name;

            // Original behaviour: no pause survives a scene change, effects return to their pools.
            Time.timeScale = 1f;
            if (EffectService.Instance != null)
            {
                EffectService.Instance.ReleaseAllActive();
            }

            SceneLoaded?.Invoke(scene.name);
        }
    }
}
