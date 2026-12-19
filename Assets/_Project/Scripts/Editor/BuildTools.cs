using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace QBLASTER.EditorTools
{
    /// <summary>Player build entry points (menu + batchmode -executeMethod).</summary>
    public static class BuildTools
    {
        public const string WindowsOutput = "Builds/Windows/QBLASTER.exe";
        public const string AndroidOutput = "Builds/Android/QBLASTER.apk";

        [MenuItem("QBLASTER/Build/Windows x64")]
        public static void BuildWindows()
        {
            Build("Windows x64", BuildTarget.StandaloneWindows64, WindowsOutput);
        }

        [MenuItem("QBLASTER/Build/Android APK")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build("Android", BuildTarget.Android, AndroidOutput);
        }

        private static void Build(string label, BuildTarget target, string outputPath)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[QBLASTER] Build aborted: no enabled scenes in Build Settings.");
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = target,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[QBLASTER] {label} build SUCCEEDED: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime.TotalSeconds:0.0} s, errors: {summary.totalErrors})");
            }
            else
            {
                Debug.LogError($"[QBLASTER] {label} build FAILED: {summary.result}, errors: {summary.totalErrors}, output: {summary.outputPath}");
                if (report.steps != null)
                {
                    foreach (BuildStep step in report.steps)
                    {
                        foreach (BuildStepMessage message in step.messages)
                        {
                            if (message.type == LogType.Error || message.type == LogType.Exception)
                            {
                                Debug.LogError($"[QBLASTER] [{step.name}] {message.content}");
                            }
                        }
                    }
                }
            }
        }
    }
}
