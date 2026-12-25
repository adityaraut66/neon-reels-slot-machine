using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SlotGame.EditorTools
{
    /// <summary>
    /// Command-line / menu entry point for shipping the game: builds the Main scene as an
    /// uncompressed WebGL player into Build/WebGL (ready to be served by any static file server).
    /// </summary>
    public static class BuildScript
    {
        public const string WebGLOutputPath = "Build/WebGL";

        [MenuItem("Slot Game/Build WebGL")]
        public static void BuildWebGL()
        {
            if (!File.Exists(SlotGameSceneBuilder.ScenePath))
            {
                throw new FileNotFoundException("Main scene is missing. Run Slot Game > Rebuild Main Scene first.", SlotGameSceneBuilder.ScenePath);
            }

            // Make sure the build settings point at the game scene, in case someone builds the menu item directly.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SlotGameSceneBuilder.ScenePath, true) };

            // Ship with the game's own full-window web page (Assets/WebGLTemplates/SlotGame)
            // instead of Unity's default template, and keep the product name used for the
            // browser tab title in sync.
            PlayerSettings.productName = "Neon Reels";
            PlayerSettings.WebGL.template = "PROJECT:SlotGame";

            var options = new BuildPlayerOptions
            {
                scenes = new[] { SlotGameSceneBuilder.ScenePath },
                locationPathName = WebGLOutputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[SlotGame] WebGL build {summary.result}: {summary.totalSize} bytes in {summary.totalTime}, errors={summary.totalErrors}, warnings={summary.totalWarnings}");

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception("WebGL build failed: " + summary.result + " (" + summary.totalErrors + " errors)");
            }
        }
    }
}
