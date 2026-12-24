# OLYMPUS squad training

Start with the [Phase 2 combat pilot and evaluation guide](PHASE2.md) to train from SquadPilot02 and compare the two models.

## First run

Open this checkout in Unity **6000.3.9f1**. The project pins that version. Opening it with 6000.0.58f1 can cause built-in package errors. Run **Olympus → AI → Check policy contracts** and check the Console. The Enemy prefab keeps CombatAgent as the fallback. This checkout includes the optional Resources/SquadAgent.onnx for normal matches.

Use the existing working Python environment, or make a separate environment with Python 3.10.12. From the project root on Windows, a clean setup is

```powershell
py -3.10 -m venv .venv
.\.venv\Scripts\Activate.ps1
python -m pip install -r requirements-training.txt
```

Open `Assets/Scenes/Training Env.unity`. Run these commands with Play Mode off.

```powershell
python train_olympus.py check
python train_olympus.py pilot --players 2 --run-id SquadPilot01
```

Wait for the listening message, then press Play. Expect **SquadAgent** for teams 0 and 1. Verify four actors per active cell and check the Console for observation, mask, model or NavMesh errors. Stop on any contract mismatch. The launcher passes the session through `Library/OlympusSession.json` for the Editor or an environment variable for a built player. If a hard kill left a marker, first verify the trainer has exited, then remove only that marker.

## Which run to use

| Mode | Behavior | Inputs | Discrete branches | Purpose |
| --- | --- | --- | --- | --- |
| smoke, train | CombatAgent | 89 | 5, 6, 9, 2, 3 | Existing 1v1 curriculum |
| pilot | SquadAgent | 151 | 5, 6, 9, 5, 5, 5 | 327,680-step integration check |
| squad | SquadAgent | 151 | 5, 6, 9, 5, 5, 5 | 5,000,000-step self-play run |

Use a fresh run ID for each experiment. Resume with the same mode, map, team size and run ID plus `--resume`. PPO requires a compatible .pt checkpoint. An exported ONNX is for inference. The old CombatAgent checkpoint cannot initialize SquadAgent. Keep the eight hero slots in the same order.

One possible progression follows. Run each job separately. Stop Play Mode between jobs. Confirm the source checkpoint exists before initializing the next job.

```powershell
python train_olympus.py squad --players 2 --run-id SquadDuos01
python train_olympus.py squad --players 3 --run-id SquadTrios01 --initialize-from SquadDuos01
python train_olympus.py squad --players 5 --run-id SquadFive01 --initialize-from SquadTrios01
python train_olympus.py squad --players 5 --map olympus --run-id SquadOlympus01 --initialize-from SquadFive01
python train_olympus.py squad --players 5 --map styx --run-id SquadStyx01 --initialize-from SquadFive01
```

For both world maps open `Assets/Scenes/OlympusGame.unity` and wait for the listening message before pressing Play. Training bypasses human selection. World maps run one match at a time. To run headless, choose **Olympus → Build Training Player** for the arena or **Olympus → Build Desktop Player** for Olympus and Styx. Add `--env .\Builds\StandaloneWindows64\Training\OLYMPUS.exe` or the corresponding Game build. The legacy prototype generator is under **Olympus → Legacy Prototype**.

## What the policy learns

The squad action branches choose yaw offset, attack or ability, movement, intent, enemy and elevation offset. Intent can engage, contest, retreat, protect or flank. Steering, line of sight, simple projectile leading, ability legality and the NavMesh remain game code. The network receives five enemy slots, surrounding geometry, recent sightings and coarse sounds, an ally in need, inbound projectiles, nearby traps and barriers, ultimate readiness and objective context. Apollo can aim a healing shot at a wounded teammate while protecting them.

Arena training varies heroes, mirrored spawn positions, cover and objective position. The cell limit is 32 learning actors per worker plus opponents, subject to available cells. Squad matches use lesson 3, a minimum 150-second arena clock and up to 30 seconds of temple overtime. The live Olympus training clock defaults to 300 seconds. Styx uses its own ferry rules. Progress pays 0.04 per point of lead gained, symmetrically to each member of a side. A squad win sets the last reward to +5, a loss to −5 and a draw to zero. Credit for damage follows actual health loss, including delayed hits. Shield credit estimates prevented damage from intercepted shots.

## Check learning and compare models

```powershell
python train_olympus.py report --run-id SquadPilot01
tensorboard --logdir results
python -m unittest discover -s Verification
```

The report averages the last five logged values per series. Look for completed matches under Olympus/L3, side balance, draws, damage, healing, blocked damage, assists, stuck time, point participation and ability waste. EffectivePrimaryFraction is the fraction of primary uses that caused any enemy HP loss or ally healing. A burst counts once. A few summaries can pass without a finished match while parallel cells run. If no matches finish across multiple full simulated clocks, inspect the clock and reset events before spending more compute. Self-play Elo changes with the opponent pool.

To compare two frozen squad exports, create `Assets/Resources` if needed. Import the new policy as `SquadCandidate.onnx` and a fixed baseline as `SquadOpponent.onnx`. Stop Python training, then choose **Olympus → AI → Benchmark squad models**. This runs 50 paired 2v2 arena fixtures with swapped spawns and hero assignments. Check the Console for the timestamped CSV in Application.persistentDataPath. Report wins, losses and draws separately. Use the same baseline for each comparison. Physics and frame timing can still vary. Repeat comparisons and playtest both maps before promoting a model.

To deploy a selected squad export, copy it to `Assets/Resources/SquadAgent.onnx`, allow import and start a new match. Remove that optional asset to restore CombatAgent. Move benchmark models out of Resources before a release build. F2 changes reaction timing on the selection screen. Relaxed also introduces some horizontal aim error.

## Integration checks

- Run the Editor policy check and Edit Mode tests, including frontal armor. Inspect the first 2v2 arena round, deaths, staggered respawns and a full reset. Check old arrows, traps, buffs and capture occupancy.
- Verify a low-health ally draws healing, invisibility breaks target tracking, and losing sight does not discharge a held bow. Check that pillars stop projectiles, the tidal wave crosses the floor and a trap arms without blocking the character controller.
- Test incoming and outgoing shots at both barriers. Compare the block metric with individual impacts. Test damage from ahead, behind and the environment against Achilles.
- Check five heroes per side in a live match, a single countdown, overtime, the result screen and repeated rematches. Run both maps with a fixed checkpoint. Review spawn overlap, stuck time, falls and objective participation before tuning reward weights.
- The Python tests use a trainer double. Run the real check command in the pinned environment and use Unity Play Mode to validate physics, policy output shapes, model import and scene startup.
