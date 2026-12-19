using System;
using System.Collections;
using System.Collections.Generic;
using QBLASTER.Core;
using QBLASTER.Level;
using QBLASTER.Player;
using QBLASTER.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.UI
{
    /// <summary>FPS statistics returned by the benchmark (Godot benchmark_runner.gd _calculate).</summary>
    public struct BenchmarkStats
    {
        public float FpsMax;
        public float FpsMin;
        public float FpsAvg;
        public float FpsLow;
        public int Frames;
        public int Seconds;
        public bool HasResult => Frames > 0;
    }

    /// <summary>Pure statistics math of BenchmarkRunner._calculate.</summary>
    public static class BenchmarkMath
    {
        public static BenchmarkStats Calculate(IReadOnlyList<float> samples, int seconds)
        {
            if (samples == null || samples.Count == 0)
            {
                return new BenchmarkStats { Seconds = seconds };
            }

            float minimum = float.PositiveInfinity;
            float maximum = 0f;
            float total = 0f;
            for (int i = 0; i < samples.Count; i++)
            {
                float value = samples[i];
                if (value < minimum)
                {
                    minimum = value;
                }

                if (value > maximum)
                {
                    maximum = value;
                }

                total += value;
            }

            var sorted = new List<float>(samples);
            sorted.Sort();
            int lowCount = Mathf.Max(1, Mathf.CeilToInt(sorted.Count * 0.001f));
            float lowTotal = 0f;
            for (int i = 0; i < lowCount; i++)
            {
                lowTotal += sorted[i];
            }

            return new BenchmarkStats
            {
                FpsMax = maximum,
                FpsMin = minimum,
                FpsAvg = total / samples.Count,
                FpsLow = lowTotal / lowCount,
                Frames = samples.Count,
                Seconds = seconds,
            };
        }
    }

    /// <summary>
    /// Module 8 benchmark runner (Godot benchmark_runner.gd): loads a temporary copy of the Main
    /// scene additively, starts blue gameplay, hides the HUD, spawns 12 extra neutral mannequins,
    /// flies a camera around the arena while the player fires SMG A, samples FPS for
    /// DurationSeconds (after WarmupSeconds), then restores settings/synchronisation and unloads.
    /// </summary>
    public sealed class BenchmarkRunner : MonoBehaviour
    {
        public const float WarmupSecondsDefault = 2f;
        public const float DurationSecondsDefault = 12f;
        public const int ExtraMannequins = 12;
        public const float OrbitRadius = 9f;
        public const float OrbitHeight = 3.6f;
        public const float OrbitSpeed = 0.45f;
        public const float CameraFov = 78f;
        public const float CameraNear = 0.05f;
        public const float CameraFar = 80f;
        public const string ArenaScene = MapCatalog.MediumSceneName;

        public static readonly Vector3 CameraLookTarget = new Vector3(0f, 1.1f, 1f);
        public static readonly Vector3 ExtraMannequinCenter = new Vector3(0f, 0f, 1f);

        [SerializeField] private float warmupSeconds = WarmupSecondsDefault;
        [SerializeField] private float durationSeconds = DurationSecondsDefault;
        [SerializeField] private GameObject extraMannequinPrefab;
        [SerializeField] private string arenaSceneName = ArenaScene;

        private Coroutine _routine;

        public event Action<BenchmarkStats> Finished;

        public bool IsRunning { get; private set; }
        public float Elapsed { get; private set; }
        public float LiveFps { get; private set; }
        public float WarmupSeconds => warmupSeconds;
        public float DurationSeconds => durationSeconds;
        public string ArenaSceneName => arenaSceneName;
        public GameObject ExtraMannequinPrefab => extraMannequinPrefab;

        public void Configure(GameObject mannequinPrefab, float warmup = WarmupSecondsDefault, float duration = DurationSecondsDefault, string sceneName = ArenaScene)
        {
            extraMannequinPrefab = mannequinPrefab;
            warmupSeconds = Mathf.Max(0f, warmup);
            durationSeconds = Mathf.Max(0.05f, duration);
            arenaSceneName = string.IsNullOrEmpty(sceneName) ? ArenaScene : sceneName;
        }

        public static Vector3 OrbitPosition(float timeSeconds)
        {
            float angle = timeSeconds * OrbitSpeed;
            return new Vector3(Mathf.Cos(angle) * OrbitRadius, OrbitHeight, -Mathf.Sin(angle) * OrbitRadius);
        }

        public void Begin()
        {
            if (IsRunning)
            {
                return;
            }

            if (!isActiveAndEnabled)
            {
                Finished?.Invoke(default);
                return;
            }

            IsRunning = true;
            Elapsed = 0f;
            LiveFps = 0f;
            _routine = StartCoroutine(RunRoutine());
        }

        private IEnumerator RunRoutine()
        {
            int previousMaxFps = Application.targetFrameRate;
            int previousVsync = QualitySettings.vSyncCount;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;

            SettingsService settings = SettingsService.Instance;
            bool adaptiveWasOn = settings == null || settings.AdaptiveResolution;
            settings?.SetAdaptiveResolution(false);

            bool loaded = false;
            Scene arena = default;
            BenchmarkStats stats = default;

            AsyncOperation load = SceneManager.LoadSceneAsync(arenaSceneName, LoadSceneMode.Additive);
            if (load != null)
            {
                while (!load.isDone)
                {
                    yield return null;
                }

                loaded = true;
                arena = SceneManager.GetSceneByName(arenaSceneName);
                if (!arena.IsValid() || !arena.isLoaded)
                {
                    arena = SceneManager.GetSceneByName(System.IO.Path.GetFileNameWithoutExtension(arenaSceneName));
                }
            }

            if (loaded && arena.IsValid())
            {
                // Let MainSceneFlow.Start / HudController.Start settle before taking control.
                yield return null;
                yield return null;

                MainSceneFlow flow = FindInScene<MainSceneFlow>(arena);
                PlayerController player = flow != null && flow.Player != null ? flow.Player : FindInScene<PlayerController>(arena);
                HudController hud = flow != null && flow.Hud != null ? flow.Hud : FindInScene<HudController>(arena);
                WallGun wallGun = flow != null && flow.WallGun != null ? flow.WallGun : FindInScene<WallGun>(arena);

                if (flow != null)
                {
                    flow.SelectTeam(PlayerTuning.TeamBlue);
                    flow.QuitEnabled = false;
                }

                if (hud != null)
                {
                    hud.gameObject.SetActive(false);
                }

                if (player != null)
                {
                    if (player.InputSource != null)
                    {
                        player.InputSource.enabled = false;
                    }

                    player.GameplayActive = true;
                    player.SetAimPitchDegrees(0f);
                    if (player.Inventory != null)
                    {
                        player.Inventory.Collect("a", 60);
                        player.Inventory.EquipSlot(1);
                    }

                    wallGun?.Setup(player);
                    GameObject[] roots = arena.GetRootGameObjects();
                    Transform arenaRoot = roots.Length > 0 ? roots[0].transform : null;

                    if (arenaRoot != null && extraMannequinPrefab != null)
                    {
                        for (int i = 0; i < ExtraMannequins; i++)
                        {
                            float angle = Mathf.PI * 2f * i / ExtraMannequins;
                            Vector3 position = ExtraMannequinCenter + new Vector3(Mathf.Cos(angle) * 5f, 0f, -Mathf.Sin(angle) * 5f);
                            GameObject mannequin = Instantiate(extraMannequinPrefab, position, Quaternion.identity, arenaRoot);
                            mannequin.name = $"BenchmarkMannequin_{i:00}";
                        }
                    }

                    Camera benchmarkCamera = CreateBenchmarkCamera(arenaRoot);
                    benchmarkCamera.transform.position = OrbitPosition(0f);
                    benchmarkCamera.transform.LookAt(CameraLookTarget, Vector3.up);
                    benchmarkCamera.enabled = true;

                    if (player.CameraRig != null && player.CameraRig.GameplayCamera != null)
                    {
                        player.CameraRig.GameplayCamera.enabled = false;
                    }

                    player.StartFiring();

                    // Warm-up: settle shaders and the scene before sampling.
                    Elapsed = 0f;
                    LiveFps = 0f;
                    float warmupStart = Time.realtimeSinceStartup;
                    float cameraTime = 0f;
                    while (Time.realtimeSinceStartup - warmupStart < warmupSeconds)
                    {
                        yield return null;
                        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.000001f);
                        cameraTime += dt;
                        benchmarkCamera.transform.position = OrbitPosition(cameraTime);
                        benchmarkCamera.transform.LookAt(CameraLookTarget, Vector3.up);
                    }

                    var samples = new List<float>(512);
                    float previousTime = Time.realtimeSinceStartup;
                    float started = previousTime;
                    cameraTime = 0f;
                    while (Time.realtimeSinceStartup - started < durationSeconds)
                    {
                        yield return null;
                        float now = Time.realtimeSinceStartup;
                        float delta = Mathf.Max(now - previousTime, 0.000001f);
                        previousTime = now;
                        cameraTime += delta;
                        Elapsed = now - started;
                        benchmarkCamera.transform.position = OrbitPosition(cameraTime);
                        benchmarkCamera.transform.LookAt(CameraLookTarget, Vector3.up);

                        float fps = 1f / delta;
                        LiveFps = fps;
                        samples.Add(fps);
                    }

                    player.StopFiring();
                    stats = BenchmarkMath.Calculate(samples, Mathf.RoundToInt(durationSeconds));
                }
            }

            if (loaded && arena.IsValid() && arena.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(arena);
                if (unload != null)
                {
                    while (!unload.isDone)
                    {
                        yield return null;
                    }
                }

                yield return null;
            }

            settings?.SetAdaptiveResolution(adaptiveWasOn);
            Application.targetFrameRate = previousMaxFps;
            QualitySettings.vSyncCount = previousVsync;

            Elapsed = 0f;
            LiveFps = 0f;
            IsRunning = false;
            _routine = null;
            Finished?.Invoke(stats);
        }

        private static Camera CreateBenchmarkCamera(Transform arenaRoot)
        {
            var cameraObject = new GameObject("BenchmarkCamera");
            if (arenaRoot != null)
            {
                cameraObject.transform.SetParent(arenaRoot, false);
            }

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = CameraFov;
            camera.nearClipPlane = CameraNear;
            camera.farClipPlane = CameraFar;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.055f, 1f);
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.depth = 10f;
            cameraObject.AddComponent<CameraQualityApplier>();
            return camera;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return null;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
