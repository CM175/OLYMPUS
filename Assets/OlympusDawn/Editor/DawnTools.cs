using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OlympusDawn.Editor
{
    /// <summary>Open the existing gameplay scene and verify the two resource shaders before Play.</summary>
    public static class DawnTools
    {
        [MenuItem("Olympus/Dawn/Play Olympus")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Verify();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(DawnStage.ArenaPath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Olympus/Dawn/Check Assets")]
        public static void Verify()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(DawnStage.ArenaPath))
                throw new InvalidOperationException("Olympus Dawn requires OlympusGame from the Reinforcement-Learning-AIs branch.");
            foreach (var resource in new[] { "DawnSky", "CloudSea" })
            {
                var shader = Resources.Load<Shader>("OlympusDawn/" + resource);
                if (!shader || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException("Check the Unity shader import for " + resource + ".");
            }
            if (!Shader.Find("Universal Render Pipeline/Lit"))
                throw new InvalidOperationException("The URP Lit shader is missing.");
            Debug.Log("Olympus Dawn found the arena and shaders. Choose Olympus > Dawn > Play Olympus to preview.");
        }
    }
}
