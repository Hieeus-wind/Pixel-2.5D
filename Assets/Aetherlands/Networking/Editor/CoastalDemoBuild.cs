using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Aetherlands.Networking.Editor
{
    public static class CoastalDemoBuild
    {
        [MenuItem("Tools/Aetherlands/Build Windows Multiplayer Demo")]
        public static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Aetherlands/Generated/Scenes/CoastalBenchmark.unity" },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = "Builds/CoastalDemo/CoastalDemo.exe"
            });
            Debug.Log($"Coastal demo build: {report.summary.result} ({report.summary.totalErrors} errors)");
        }
    }
}
