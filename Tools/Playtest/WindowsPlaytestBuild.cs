// Not part of the project: Tools/Build-Playtest.ps1 copies it into a checkout's Editor folder for one build and takes it out again.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Cryptforge.Editor
{
    public static class WindowsPlaytestBuild
    {
        // A development build that plays in a window on this computer. Its own product name keeps its save and its switch files apart from
        // the Editor's, which the tests write.
        public static void Build()
        {
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Playtest/Oyun.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            string name = PlayerSettings.productName;
            try
            {
                PlayerSettings.productName = name + " Playtest";
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development | BuildOptions.CompressWithLz4HC
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Playtest build failed: {report.summary.result}, {report.summary.totalErrors} errors.");
                Debug.Log($"Playtest built: {report.summary.outputPath} ({report.summary.totalSize} bytes)");
            }
            finally
            {
                PlayerSettings.productName = name;
            }
        }
    }
}
