using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Bento.Editor
{
    public static class AndroidApkBuilder
    {
        [MenuItem("Bento/Build Android Test APK")]
        public static void BuildApkMenu() => BuildApkInternal(isBatch: false);

        public static void BuildApk() => BuildApkInternal(isBatch: true);

        private static void BuildApkInternal(bool isBatch)
        {
            string outputPath = ResolveOutputPath();
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            bool prevBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[AndroidApkBuilder] Building APK ({scenes.Length} scenes) -> {outputPath}");
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(opts);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = prevBuildAppBundle;
            }
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[AndroidApkBuilder] SUCCEEDED: {outputPath} ({summary.totalSize / (1024f * 1024f):F2} MB, {summary.totalTime.TotalSeconds:F1}s)");
                if (isBatch) EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[AndroidApkBuilder] FAILED: {summary.result} (errors={summary.totalErrors}, warnings={summary.totalWarnings})");
            if (isBatch) EditorApplication.Exit(1);
        }

        private static string ResolveOutputPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-buildOutput", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(args[i + 1]))
                    return args[i + 1];
            }
            return Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Builds", $"BentoMaster_v{PlayerSettings.bundleVersion}.apk");
        }
    }
}
