# Phase 2 · Squad combat pilot

This first pass keeps SquadAgent at 151 observations and six discrete branches of sizes 5, 6, 9, 5, 5 and 5. It changes which actions are offered, how bots execute them and how casts receive credit. Use the same runtime for both benchmark opponents. A previously exported model can behave differently with these rules.

## Run a short comparison

Use Unity 6000.3.9f1. Run **Olympus → AI → Check policy contracts**. Leave the Enemy prefab on **CombatAgent** with 89 inputs. The existing Resources/SquadAgent.onnx is selected at runtime for normal squad matches. The training arena supplies its own behavior before each agent activates. The branch keeps the existing model files.

Open **Training Env** with Play Mode off. Use the existing training environment in PowerShell from the project root.

```powershell
.\.venv\Scripts\Activate.ps1
python train_olympus.py check
python train_olympus.py pilot --players 2 --run-id SquadPhase2Pilot01 --initialize-from SquadPilot02
```

Wait for the listening message before pressing Play. Verify SquadAgent appears for both teams. This is a fresh 327,680-step run initialised from an existing local PPO checkpoint. The original run stays intact. If the old .pt checkpoint is missing, omit the initialization flag and its argument to start from scratch. Use a new ID for each experiment.

```powershell
python train_olympus.py report --run-id SquadPhase2Pilot01
```

## Evaluate against SquadPilot02

The two evaluation assets in Git may already contain older snapshots. Keep copies of those assets before changing them. The following uses the final exports of the two named runs and leaves the live SquadAgent model untouched. Run once after both jobs finish, with Play Mode off.

```powershell
$old = "results/SquadPilot02/SquadAgent.onnx"
$new = "results/SquadPhase2Pilot01/SquadAgent.onnx"
if (!(Test-Path $old) -or !(Test-Path $new)) { throw "Both exports are required." }
$backup = "results/bench-backup-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $backup -ErrorAction Stop | Out-Null
Copy-Item Assets/Resources/SquadCandidate.onnx,Assets/Resources/SquadOpponent.onnx $backup -ErrorAction Stop
Copy-Item $old Assets/Resources/SquadOpponent.onnx
Copy-Item $new Assets/Resources/SquadCandidate.onnx
```

Wait for import, then choose **Olympus → AI → Benchmark squad models**. The Console prints the CSV path after 100 matches. Supply that path to the summary tool.

```powershell
python evaluate_squad.py "C:\path\to\OlympusBenchmark.csv"
```

Review both the game results and the 50 paired fixtures. A large difference between the first and swapped scores warrants inspection of spawns and hero assignments. Re-run close comparisons before promoting a model. Neither self-play Elo nor a single pilot demonstrates stronger 5v5 play. This benchmark compares weights under the current bot code. It does not isolate the impact of code changes alone.

## What changed

- **Targeting** holds a valid target for 0.55 seconds by default. A reachable enemy, an enemy at or below 25% health or a wounded enemy recently hit by a nearby ally can qualify for an earlier switch. Death, concealment and occlusion clear the lock. The policy still chooses from legal targets.
- **Skill selection** uses ranges and timings in each ability's BotRule. Aimed casts check facing and recheck the actual target. Healing checks for missing health. Shields remain available without a visible enemy. Manual player controls keep their existing release timing.
- **Cast results** track damage, control effects, actual healing, empowered attacks and intercepted shots. Each activation can succeed once. The existing damage and healing rewards still use effective HP changes. Multiple damage ticks can contribute damage without multiplying the success counter. Utility pays +0.10 once for a qualifying effect. An unused trap is evaluated on replacement. Death preserves its pending result. The episode boundary clears it. A rejected placement leaves the previous trap intact.
- **Weapons** use the actual charge-dependent speed curve, projectile lead and gravity compensation. A release request can wait for a minimum draw and alignment. Poseidon retains a close-range melee tap. A lost target aborts the draw.
- **Positioning** changes how bots perform protect and retreat actions. Tanks interpose, Mystics stay behind, and flankers spread out. Retreat checks routes for cover and proximity to a teammate when injured or outnumbered. These are steering rules. The policy chooses intent.
- **Compatibility** keeps the current observation order, action dimensions and feed-forward network. Recurrent memory and new sensor inputs would require a separate training experiment.

## Read the report

| Metric | Interpretation |
| --- | --- |
| Skill/*/Uses, Succeeded, Missed, Unresolved | Per-activation outcomes for tracked skills. An interrupted window may be unresolved. A pending trap at match end is unresolved. |
| Combat/TargetSwitches, TargetAcquisitions, Reacquisitions | Direct switches, new targets and the same target seen again within 2.5 seconds. The old combined count is no longer comparable. |
| Combat/FocusDecisionFraction | Fraction of active decisions selecting a target recently damaged by a nearby ally. |
| Hero/*/MeanReleaseCharge, FullDrawFraction, CancelledDraws | Draw strength, fraction at least 98% charged and aborted draws. Melee trident taps are excluded from charge averages. |
| Hero/*/AllyHealingPerMinute | Ally HP restored as fractions of recipients' max health per active minute. |
| Hero/*/EffectivePrimaryFraction | Trigger pulls that caused enemy damage or ally healing. |
| Navigation/StuckFraction | Active time spent nearly stationary while trying to follow a path. |

The report averages each series over its five most recent logged values. Compare similar match lengths, hero exposure and team sizes. Check damage per minute alongside deaths, point participation and actual wins.

## Regression checks

```powershell
dotnet run --project Verification/CombatRules.csproj
python -m unittest discover -s Verification
```

The standalone rules check requires .NET 8. The Python checks use a trainer double and synthetic CSV data. In Unity, test a trap after 11 seconds and after its owner respawns, two overlapping defensive effects, a bow losing line of sight, an injured ally moving behind cover and a trident release near the melee threshold. Confirm both short and full match resets.
