using System.Linq;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEngine;

/// <summary>Exercise both policy contracts on a dormant clone without registering an Academy agent.</summary>
public static class SquadPolicyChecks
{
    [MenuItem("Olympus/AI/Check policy contracts")]
    public static void Check()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy.prefab");
        var holder = new GameObject("Temporary squad check");
        holder.SetActive(false);
        try
        {
            var clone = Object.Instantiate(prefab, holder.transform);
            var parameters = clone.GetComponent<BehaviorParameters>();
            AssertContract(parameters, "CombatAgent", 89, 5, 6, 9, 2, 3);
            var legacy = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>("Assets/AIModels/CombatAgent.onnx");
            if (!legacy || parameters.Model != legacy)
                throw new System.InvalidOperationException("Enemy requires the 89-input CombatAgent fallback. Load SquadAgent through Resources.");
            clone.GetComponent<RLEnemyCombatAgent>().ConfigureSquad();
            AssertContract(parameters, "SquadAgent", 151, 5, 6, 9, 5, 5, 5);
            AssertContract(prefab.GetComponent<BehaviorParameters>(), "CombatAgent", 89, 5, 6, 9, 2, 3);
            var poseidon = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Poseidon.prefab");
            var trident = poseidon.GetComponentInChildren<TridentStrike>(true);
            if (!trident || trident.MaximumRange < 25f || trident.PreferredRange > trident.MaximumRange)
                throw new System.InvalidOperationException("Check TridentStrike melee and throw tuning.");
            Debug.Log("Both Olympus policy contracts and Poseidon ranges passed.");
        }
        finally { Object.DestroyImmediate(holder); }
    }

    static void AssertContract(BehaviorParameters bp, string policy, int size, params int[] actions)
    {
        if (bp.BehaviorName != policy || bp.BrainParameters.VectorObservationSize != size ||
            !bp.BrainParameters.ActionSpec.BranchSizes.SequenceEqual(actions))
            throw new System.InvalidOperationException("Unexpected contract for " + policy);
    }
}
