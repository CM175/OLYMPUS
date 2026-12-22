using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.MLAgents;

public enum TrainingMatchState
{
    Waiting,
    Playing,
    Finished
}

public class TrainingMatchManager : MonoBehaviour
{
    [Header("Match Settings")]
    [SerializeField] private float matchDuration = 300f;
    [SerializeField] private int eliminationScoreLimit = 10;
    [SerializeField] private float respawnDelay = 5f;
    [SerializeField] private float restartDelay = 0.25f;

    [Header("Match Rewards")]
    [SerializeField] private float winReward = 1f;
    [SerializeField] private float lossReward = -1f;

    public TrainingMatchState State { get; private set; } = TrainingMatchState.Waiting;
    public int TeamAScore { get; private set; }
    public int TeamBScore { get; private set; }
    public float TimeRemaining { get; private set; }
    public float RespawnDelay => respawnDelay;
    public bool IsMatchActive => State == TrainingMatchState.Playing;

    public event Action OnMatchStarted;
    public event Action<Team?> OnMatchEnded;

    private TrainingArena _arena;
    private readonly HashSet<RLEnemyCombatAgent> _respawning = new HashSet<RLEnemyCombatAgent>();
    private bool _restartQueued;
    private int _matchId;
    private bool _finishPending;

    // Stage zero preserves the original scene and the old trainer YAML.
    public int Lesson { get; private set; }
    private CapturePoint _point;
    private float _lastLead;
    private bool _secured;
    private bool Temple => Lesson >= 2;
    private bool Ferry => SquadSession.Current.map == "styx";
    private float Elapsed { get; set; }

    private void ReadLesson()
    {
        Lesson = Mathf.Clamp(Mathf.RoundToInt(
            Academy.Instance.EnvironmentParameters.GetWithDefault("olympus_lesson", 0f)), 0, 3);
        if (SquadSession.Current.squad && Lesson == 0) Lesson = 3;
        if (Lesson == 0) return;
        if (_arena == null || _arena.agent == null || _arena.opponent == null ||
            (!Ferry && !_arena.Objective.TryGetComponent(out _point)))
            throw new InvalidOperationException($"Training arena {name} needs two agents and a CapturePoint.");
        if (SquadSession.Current.squad) { winReward = 5f; lossReward = -5f; }
        _arena.PrepareLessonSpawn(Lesson);
    }

    // The legacy arena serializes 75 seconds. A full 0.83 point/s capture needs at least 120.
    private float Duration => Lesson == 1 ? 45f : Lesson == 2 ? 90f :
        SquadSession.Current.squad ? Mathf.Max(150f, matchDuration) : matchDuration;

    // One differential payout per point scored. Trading captures cannot mint rewards.
    private void PayScore()
    {
        if (!Temple) return;
        float lead = Ferry ? 100f * _arena.Objective.position.z / OlympusDawn.Styx.FerryRace.Gate : _point.teamAScore - _point.teamBScore;
        float reward = (lead - _lastLead) * 0.04f;
        _lastLead = lead;
        if (reward == 0f) return;
        foreach (var actor in _arena.Members)
            actor.AddReward(actor.GetComponent<TeamMember>().team == Team.TeamA ? reward : -reward);
    }

    private void Awake()
    {
        _arena = GetComponent<TrainingArena>();
        if (_arena == null) _arena = GetComponentInParent<TrainingArena>();
    }

    private void Start()
    {
        Academy.Instance.OnEnvironmentReset += OnTrainerReset;
        ReadLesson();
        StartMatch();
    }

    private void OnDestroy()
    {
        if (Academy.IsInitialized)
            Academy.Instance.OnEnvironmentReset -= OnTrainerReset;
    }

    // Academy sends this before forcing both agents through OnEpisodeBegin.
    private void OnTrainerReset()
    {
        ReadLesson();
        if (Lesson == 0) return;
        StopAllCoroutines();
        _arena.ClearShots();
        _arena.RerollHeroes();
        _arena.ResetObjectiveState();
        StartMatch();
    }

    private void Update()
    {
        if (!IsMatchActive) return;
        Elapsed += Time.deltaTime;
        PayScore();
        if (Ferry) { TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.deltaTime); return; }
        TimeRemaining -= Time.deltaTime;
        if (TimeRemaining > 0f) return;

        TimeRemaining = 0f;
        if (Temple)
        {
            // Let a live overtime contest resolve, with a 30 second training cap.
            if (_point.isOvertime && _overtimeLeft > 0f)
            {
                _overtimeLeft -= Time.deltaTime;
                return;
            }
            FinishMatch(_lastLead > 0f ? Team.TeamA : _lastLead < 0f ? Team.TeamB : (Team?)null);
            return;
        }
        if (TeamAScore > TeamBScore) FinishMatch(Team.TeamA);
        else if (TeamBScore > TeamAScore) FinishMatch(Team.TeamB);
        else FinishMatch(null);
    }

    private float _overtimeLeft;

    public void StartMatch()
    {
        // Prevent huge physics/movement jumps when training at high time scales
        Time.maximumDeltaTime = 0.05f;
        TeamAScore = 0;
        TeamBScore = 0;
        TimeRemaining = Ferry ? OlympusDawn.Styx.FerryRace.Seconds : Duration;
        Elapsed = 0f;
        _lastLead = 0f;
        _secured = false;
        _overtimeLeft = 30f;
        _respawning.Clear();
        _restartQueued = false;
        _finishPending = false;
        _matchId++;   // invalidates respawn timers left over from the previous match
        State = TrainingMatchState.Playing;
        ReviveDeadAgents();
        if (Lesson == 0) Debug.Log("[TrainingMatch] Match started.");
        OnMatchStarted?.Invoke();
    }

    public void RegisterElimination(Team killerTeam)
    {
        if (!IsMatchActive) return;

        if (killerTeam == Team.TeamA) TeamAScore++;
        else if (killerTeam == Team.TeamB) TeamBScore++;
        else return;

        //Debug.Log($"[TrainingMatch] Team A: {TeamAScore} | Team B: {TeamBScore}");

        // Don't finish inside the death event: the killer's kill reward is booked by a later subscriber,
        // and EndEpisode() before it would push that reward into the next episode. Resolve in LateUpdate.
        if (Temple) return;
        int limit = Lesson == 1 ? 1 : eliminationScoreLimit;
        if (TeamAScore >= limit || TeamBScore >= limit)
            _finishPending = true;
    }

    private void LateUpdate()
    {
        if (!_finishPending || !IsMatchActive) return;
        _finishPending = false;

        if (TeamAScore > TeamBScore) FinishMatch(Team.TeamA);
        else if (TeamBScore > TeamAScore) FinishMatch(Team.TeamB);
        else FinishMatch(null);
    }

    private void ReviveDeadAgents()
    {
        if (_arena == null) return;
        foreach (var actor in _arena.Members)
            if (actor.IsTrainingDead) actor.RespawnForTraining();
    }

    public void ScheduleRespawn(RLEnemyCombatAgent agent)
    {
        if (!IsMatchActive || agent == null || !_respawning.Add(agent)) return;
        StartCoroutine(RespawnRoutine(agent, _matchId));
    }

    private IEnumerator RespawnRoutine(RLEnemyCombatAgent agent, int matchId)
    {
        yield return new WaitForSeconds(respawnDelay);
        if (matchId != _matchId) yield break;   // match ended/restarted while waiting
        _respawning.Remove(agent);

        if (IsMatchActive && agent != null && agent.IsTrainingDead)
            agent.RespawnForTraining();
    }

    public void FinishMatch(Team? winner)
    {
        if (!IsMatchActive) return;
        State = TrainingMatchState.Finished;
        //Debug.Log(winner.HasValue
        //    ? $"[TrainingMatch] {winner.Value} wins!"
        //    : "[TrainingMatch] Match ended in a draw.");

        if (Lesson != 0)
        {
            var stats = Academy.Instance.StatsRecorder;
            string prefix = $"Olympus/L{Lesson}/";
            stats.Add(prefix + "Draw", winner.HasValue ? 0f : 1f);
            stats.Add(prefix + "Kills", TeamAScore + TeamBScore);
            stats.Add(prefix + "TeamAWin", winner == Team.TeamA ? 1f : 0f);
            stats.Add(prefix + "TeamBWin", winner == Team.TeamB ? 1f : 0f);
            stats.Add(prefix + "Seconds", Elapsed);
            if (Temple && !Ferry)
            {
                stats.Add(prefix + "Secured", _secured ? 1f : 0f);
                stats.Add(prefix + "TotalScore", _point.teamAScore + _point.teamBScore);
            }
        }
        OnMatchEnded?.Invoke(winner);
        _arena.ClearShots();
        if (_arena.CompleteTrial(winner, Elapsed, TeamAScore, TeamBScore)) return;
        foreach (var actor in _arena.Members)
            actor.ApplyMatchOutcome(winner, winReward, lossReward);
        // EndEpisode immediately requests a new pose. Sample just once for the whole roster.
        ReadLesson();
        foreach (var actor in _arena.Members) actor.EndEpisodeOnce();

        if (!_restartQueued)
        {
            _restartQueued = true;
            StartCoroutine(RestartMatchRoutine());
        }
    }

    private IEnumerator RestartMatchRoutine()
    {
        yield return new WaitForSeconds(restartDelay);
        if (_arena != null)
        {
            _arena.ResetObjectiveState();
            _arena.RerollHeroes();

        }
        StartMatch();
    }

    public void FinishFromObjective(PointOwner winner)
    {
        if (!IsMatchActive || Lesson == 1) return;
        _secured = true;
        switch (winner)
        {
            case PointOwner.TeamA: FinishMatch(Team.TeamA); break;
            case PointOwner.TeamB: FinishMatch(Team.TeamB); break;
            default: FinishMatch(null); break;
        }
    }
}