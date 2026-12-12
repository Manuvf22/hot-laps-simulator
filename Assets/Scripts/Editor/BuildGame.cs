using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HotLaps.EditorTools
{
    /// <summary>Build de Windows en Build/HotLapsMX5.exe con las escenas de Build Settings.</summary>
    public static class BuildGame
    {
        [MenuItem("HotLaps/Compilar build de Windows")]
        public static void Build()
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Build/HotLapsMX5.exe",
                target = BuildTarget.StandaloneWindows64
            };
            BuildSummary s = BuildPipeline.BuildPlayer(options).summary;
            string text = $"Build {s.result}: {s.totalErrors} errores, {s.totalTime.TotalSeconds:0} s";
            if (s.result == BuildResult.Succeeded) Debug.Log(text);
            else Debug.LogError(text);
        }
    }
}
