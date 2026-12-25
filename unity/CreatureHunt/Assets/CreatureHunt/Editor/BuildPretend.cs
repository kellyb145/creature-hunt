using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CreatureHunt.Editor
{
    /// <summary>Makes the pretend room as a Windows program. Run by tools/pretend.sh.</summary>
    public static class BuildPretend
    {
        public static void Build()
        {
            PretendSceneBuilder.Build();
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../build/pretend/CreatureHuntPretend.exe"));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PretendSceneBuilder.ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Pretend room {report.summary.result}, {report.summary.totalErrors} errors.");
            Debug.Log($"Pretend room written to {output}");
        }
    }
}
