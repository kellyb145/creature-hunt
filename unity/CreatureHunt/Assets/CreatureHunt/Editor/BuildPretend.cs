using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CreatureHunt.Editor
{
    /// <summary>
    /// Makes the pretend room as a Windows program. Run by tools/pretend.sh. With CREATURE_HUNT_MEASURE set it goes into a folder
    /// of its own and has Unity's own counters in it.
    /// </summary>
    public static class BuildPretend
    {
        public static void Build()
        {
            PretendSceneBuilder.Build();
            bool measures = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CREATURE_HUNT_MEASURE"));
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, $"../../../build/{(measures ? "pretend-measure" : "pretend")}/CreatureHuntPretend.exe"));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PretendSceneBuilder.ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = measures ? BuildOptions.Development : BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Pretend room {report.summary.result}, {report.summary.totalErrors} errors.");
            Debug.Log($"Pretend room written to {output}");
        }
    }
}
