using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AnatomyAtlas.EditorTools
{
    /// <summary>
    /// Menu "Anatomy Atlas > Build for Web": builds the anatomy scene for the browser into the
    /// WebBuild folder (outside Assets, ignored by git), ready to upload to GitHub Pages or itch.io.
    /// Requires the "Web Build Support" module (Unity Hub > Installs > Add modules).
    /// </summary>
    public static class WebBuild
    {
        private const string ScenePath = "Assets/Scenes/AtlasAnatomia.unity";

        [MenuItem("Anatomy Atlas/Build for Web")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Anatomy Atlas",
                    "Web Build Support is not installed.\n\nUnity Hub > Installs > (this Unity version) > Add modules > Web Build Support.", "OK");
                return;
            }
            if (!File.Exists(Path.Combine(Application.dataPath, "..", ScenePath)))
            {
                EditorUtility.DisplayDialog("Anatomy Atlas", ScenePath + " not found. Run the BodyParts3D import first.", "OK");
                return;
            }

            // Compressed download; GitHub Pages does not send compression headers, so the
            // loader must be able to decompress the files itself (decompression fallback).
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "WebBuild"));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                // Burst writes debug information next to the build: it must not be published
                foreach (var dir in Directory.GetDirectories(outDir, "*_DoNotShip"))
                    Directory.Delete(dir, true);

                Debug.Log($"[Anatomy Atlas] Web build OK: {outDir} ({report.summary.totalSize / (1024 * 1024)} MB)");
                EditorUtility.RevealInFinder(Path.Combine(outDir, "index.html"));
            }
            else
            {
                Debug.LogError($"[Anatomy Atlas] Web build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            }
        }
    }
}
