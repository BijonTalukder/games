using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LastDraw.Editor
{
    public static class AndroidBuild
    {
        private const string ScenePath = "Assets/Scenes/DuelScene.unity";
        private const string OutputPath = "Builds/Android/LastDraw.apk";

        public static void Build()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Directory.CreateDirectory(Path.Combine(projectRoot, "Builds", "Android"));

            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/ExplorationScene.unity", ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception("Android build failed: " + summary.result + " (" + summary.totalErrors + " errors)");
            }

            Debug.Log("[LastDraw] Android build succeeded: " + OutputPath +
                      " size=" + summary.totalSize + " bytes time=" + summary.totalTime);
        }
    }
}
