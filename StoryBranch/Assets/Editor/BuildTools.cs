using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StoryBranch.EditorTools
{
    public static class BuildTools
    {
        [MenuItem("StoryBranch/Compilar para Windows")]
        public static void BuildWindows()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/StoryBranch.unity" },
                locationPathName = "Builds/Windows/StoryBranch.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log($"[StoryBranch] Windows build: {report.summary.result}, {report.summary.totalErrors} errors");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>-executeMethod StoryBranch.EditorTools.BuildTools.BuildLinux</summary>
        [MenuItem("StoryBranch/Compilar para Linux")]
        public static void BuildLinux()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/StoryBranch.unity" },
                locationPathName = "Builds/Linux/StoryBranch.x86_64",
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            Debug.Log($"[StoryBranch] Build: {report.summary.result}, {report.summary.totalErrors} errores");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
