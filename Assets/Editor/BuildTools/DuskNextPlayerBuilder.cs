using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    public static class DuskNextPlayerBuilder
    {
        public const string OutputDirectory = "Builds/DuskNext-Windows";
        public const string ExecutableName = "DuskNext.exe";

        public static void BuildWindowsBatch()
        {
            BuildWindows();
        }

        public static void BuildWindows()
        {
            string output = Path.GetFullPath(OutputDirectory);
            Directory.CreateDirectory(output);
            string executable = Path.Combine(output, ExecutableName);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/DuskNext/Scenes/DuskNext.unity" },
                locationPathName = executable,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException("DuskNext build failed: " + report.summary.result);
            }
            Debug.Log("[DuskNext] Player build completed: " + executable);
        }
    }
}

