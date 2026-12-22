using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.InferenceEngine;

/// <summary>Play 50 paired, side-swapped, two-on-two matches using frozen models.</summary>
public static class SquadBenchmark
{
    [MenuItem("Olympus/AI/Benchmark squad models")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Resources.Load<ModelAsset>("SquadCandidate") || !Resources.Load<ModelAsset>("SquadOpponent"))
            throw new System.InvalidOperationException("Place two compatible squad ONNX models in Resources as SquadCandidate and SquadOpponent.");
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Training Env.unity");
        SessionState.SetBool("Olympus.Benchmark", true);
        EditorApplication.isPlaying = true;
    }
}
