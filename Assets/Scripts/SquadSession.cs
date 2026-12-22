using System;
using System.IO;
using UnityEngine;
using Unity.InferenceEngine;

/// <summary>Opt-in simulation settings read before any agent registers with the Academy.</summary>
[Serializable]
public sealed class SquadSession
{
    public int players = 1;
    public string map = "arena";
    public bool cover;
    public bool squad;
    public int benchmark;
    public int pid;
    public int seed = 1847;
    private static SquadSession current;
    private static int cells;
    public static SquadSession Current => current ??= Read();
    public bool World => map == "olympus" || map == "styx";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear()
    {
        current = null;
        cells = 0;
        AbilityVfx.Suppressed = false;
    }

    private static SquadSession Read()
    {
        string json = Environment.GetEnvironmentVariable("OLYMPUS_SESSION");
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool("Olympus.Benchmark", false))
        {
            UnityEditor.SessionState.SetBool("Olympus.Benchmark", false);
            return new SquadSession { squad = true, cover = true, players = 2, benchmark = 100 };
        }
        const string file = "Library/OlympusSession.json";
        if (File.Exists(file))
        {
            json = File.ReadAllText(file);
            try
            {
                using var proc = System.Diagnostics.Process.GetProcessById(JsonUtility.FromJson<SquadSession>(json).pid);
                if (proc.HasExited) return new SquadSession();
            }
            catch (ArgumentException) { return new SquadSession(); }
        }
#endif
        if (string.IsNullOrEmpty(json)) return new SquadSession();
        var settings = JsonUtility.FromJson<SquadSession>(json);
        settings.players = Mathf.Clamp(settings.players, 1, 5);
        return settings;
    }

    // Bound each worker to at most 32 learning actors, independent of team size.
    public bool ClaimCell() => ++cells <= (World || benchmark > 0 ? 1 : 32 / players);

    public static int Difficulty
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("Olympus.BotDifficulty", 1), 0, 2);
        set => PlayerPrefs.SetInt("Olympus.BotDifficulty", Mathf.Clamp(value, 0, 2));
    }

    public static void ConfigureLive(GameObject obj)
    {
        if (obj.TryGetComponent<Unity.MLAgents.DecisionRequester>(out var requester))
            requester.DecisionPeriod = Difficulty == 0 ? 9 : Difficulty == 2 ? 3 : 5;
        var model = Resources.Load<ModelAsset>("SquadAgent");
        if (model && obj.TryGetComponent<RLEnemyCombatAgent>(out var agent)) agent.ConfigureSquad(model);
    }
}
