using Debug = UnityEngine.Debug;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace DuskEditor.Debug
{
    /// <summary>Creates an isolated validation player build from the recovered source project.</summary>
    public static class DuskSourceBuilder
    {
        private const string OutputDirectory = "Builds/DuskAlpha-SourceTest";
        private const string ExecutableName = "DuskAlpha-SourceTest.exe";

        [MenuItem("Tools/Project Dusk/Build Source Validation Player")]
        public static void Build()
        {
            string outputPath = Path.GetFullPath(OutputDirectory);
            Directory.CreateDirectory(outputPath);

            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.StandaloneWindows64,
                new[] { GraphicsDeviceType.Direct3D11 });

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes
                    .Where(scene => scene.enabled)
                    .Select(scene => scene.path)
                    .ToArray(),
                locationPathName = Path.Combine(outputPath, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            UnityEngine.Debug.Log("[Dusk Source Build] result=" + summary.result
                + " size=" + summary.totalSize
                + " errors=" + summary.totalErrors
                + " warnings=" + summary.totalWarnings);

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Source validation build failed: " + summary.result);
            }
        }
    }
}



