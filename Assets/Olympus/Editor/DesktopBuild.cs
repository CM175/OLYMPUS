using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Olympus.Editor
{
    /// <summary>Build gameplay and simulation as separate desktop players.</summary>
    public static class DesktopBuild
    {
        [MenuItem("Olympus/Build Desktop Player")]
        public static void Build() => BuildScene("Assets/Scenes/OlympusGame.unity", "Game");

        [MenuItem("Olympus/Build Training Player")]
        public static void BuildTraining() => BuildScene("Assets/Scenes/Training Env.unity", "Training");

        private static void BuildScene(string scene, string folder)
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            string file;
            switch (target)
            {
                case BuildTarget.StandaloneWindows64: file = "OLYMPUS.exe"; break;
                case BuildTarget.StandaloneLinux64: file = "OLYMPUS.x86_64"; break;
                case BuildTarget.StandaloneOSX: file = "OLYMPUS.app"; break;
                default: throw new System.InvalidOperationException("Select a desktop build profile first.");
            }
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                throw new FileNotFoundException("Missing build scene", scene);
            if (!Application.isBatchMode && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            string output = "Builds/" + target + "/" + folder;
            Directory.CreateDirectory(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene },
                target = target,
                locationPathName = output + "/" + file,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.InvalidOperationException("Desktop build failed. Inspect the Unity build report.");
            Debug.Log("OLYMPUS built at " + report.summary.outputPath);
        }
    }
}
