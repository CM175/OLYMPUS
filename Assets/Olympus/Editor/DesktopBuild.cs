using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Olympus.Editor
{
    /// <summary>Build the active desktop target with the generated arena as the only scene.</summary>
    public static class DesktopBuild
    {
        [MenuItem("Olympus/Build Desktop Player")]
        public static void Build()
        {
            const string scene = "Assets/Olympus/Generated/MountOlympus.unity";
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
            {
                if (!Application.isBatchMode && !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                ArenaBuilder.Generate();
            }
            string output = "Builds/" + target;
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
