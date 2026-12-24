# OLYMPUS

Start with the [Phase 2 combat pilot and evaluation guide](PHASE2.md) to train from SquadPilot02 and compare the two models.

**Mount Olympus and Styx | Unity 6 URP | 5v5**

Open the project with **6000.3.9f1** as pinned in ProjectSettings. Play [OlympusGame](Assets/Scenes/OlympusGame.unity), choose a hero, then deploy. Press F2 during selection for bot reaction speed. The Desktop Player build starts the game. The Training Player build starts the separate arena.

Read the [squad training guide](TRAINING.md) for the pilot, 5v5 curriculum, checkpoint handling and benchmark. The existing 89-input agent remains available. Train a separate 151-input policy before deploying squad inference.

The original Phase 1 prototype below lives under `Assets/Olympus` and has its own rules, scene and tests. Its tuning and controls apply to the prototype only.

---

# OLYMPUS  /  Phase 1

**Capture the Temple · Mount Olympus · 5v5 · Unity 6 / URP**

Choose **Olympus → Legacy Prototype → Open Mount Olympus** if the scene does not open automatically. Press **Play**, choose a hero, and click **Enter the Arena**. Standard play is one local keyboard-and-mouse player with four allied bots against five enemy bots. Each team fields all four heroes and duplicates your selection.

**Quick first match.** Pick Zeus, cross the bridge, and hold the gold ring. Use Storm Shield before crossing open ground. Aim at the floor near a cluster of enemies when casting Wrath. Each second of uncontested ownership earns one point. Standing on the seal with an enemy freezes the meter and scoring.

| Input | Action |
| --- | --- |
| Mouse, WASD, Space | Look, move, jump |
| Left mouse, held | Primary attack |
| Left Shift | First ability |
| E or right mouse | Second ability |
| F | Achilles’ third ability |
| Q | Ultimate at 100% |
| Tab, held | Rosters, kills, deaths, damage and effective healing |
| Escape | Pause, resume or return to hero selection |
| Enter | Start the selected match from the draft |

Use the **Standard / 9 Bots** button to cycle through three optional synergy drills. Each replaces two allied bot slots with a specific pair. The drill bots use borrowed kits for future heroes. The draft remains limited to four playable kits. Returning to hero selection ends the local match.

**Verification boundary.** The pure rules passed 20 NUnit cases under .NET 8. The rules, runtime and EditMode test sources compiled with Roslyn against reference assemblies. The scene builder and desktop build code were also compile-checked using older UnityEditor references with the URP bootstrap call excluded. Unity Editor was unavailable. Package import, pipeline creation, sky shader compilation, the seven engine-dependent cases, actual match feel and player builds remain unverified. This delivery contains source and a scene generator. It includes no prebuilt executable.

## 1. Folder and assembly architecture

All paths are relative to the extracted project root. The file index in `Verification/Files.txt` includes the individual source and content paths.

| Assembly or file | Responsibility and dependencies |
| --- | --- |
| `Assets/Olympus/Runtime/Rules/Olympus.Rules.asmdef` | Engine-independent C# types, combat math, pair resolution and objective clock. No Unity reference. |
| `Assets/Olympus/Runtime/Olympus.Runtime.asmdef` | Depends on Rules. Contains ScriptableObjects, fixed-step simulation, player and bot commands, physics and presentation. |
| `Assets/Olympus/Editor/Olympus.Editor.asmdef` | Editor only. References Rules, Runtime, URP and Core RP. Generates the arena, renderer and desktop player. |
| `Assets/Olympus/Tests/EditMode/Olympus.EditMode.asmdef` | Editor test assembly for pure rules and Unity physics fixtures. |
| `Assets/Olympus/Content/GameCatalog.asset` | Entry point for the 39-asset graph. Holds all roster, pair, timing and economy references. |
| `Packages/manifest.json` | Declares URP 17.0.4, Test Framework 1.4.6 and required Unity modules. |
| `ProjectSettings/ProjectVersion.txt` and `ProjectSettings/InputManager.asset` | Editor pin and legacy mouse axes. Keep Active Input Handling on Input Manager or Both if merging into another project. |

No external art packs, services, account sign-in code, or networking packages are required by the runtime. Visuals are procedural blockout geometry with a custom sky and synthesized audio.

## 2. Interfaces and event flow

| File | Public contract |
| --- | --- |
| `Assets/Olympus/Runtime/Rules/Contracts.cs` | `IDamageable`, `IHealable`, `IHealthDamageable`, `IAbility`, `ISynergyContributor`, `ISynergyRule`, `IGameModeObjective`, `Hit`, `EventBus`, `MatchChanged`, `PairChanged` |
| `Assets/Olympus/Runtime/Gameplay/Intent.cs` | `Intent`, `ICommandSource`, `IMovementController`, `IAbilityCaster`, `PlayerCommands`, `CombatCue` |

Render input buffers taps and world-space aim. Each fixed tick, the local player and bots emit the same `Intent`. Heroes process commands, attacks resolve, then the objective counts living occupants. The first acting seat rotates each tick. The per-match event bus reports ownership, contest transitions, end states, pair changes, casts, impacts, healing, area pulses, waves, deaths and respawns. Disposable listeners disconnect on exit. Continuous bars read authoritative state directly.

**Multiplayer boundary.** Replace command producers with validated, tick-indexed inputs. Replace direct object references in presentation events with stable entity IDs before serialization. The current physics scene is local and the match uses Unity character controllers. Network replication, prediction, rollback, matchmaking and ranked services remain Phase 2 work.

## 3. ScriptableObject schemas and tuning

Each of these schema files is in `Assets/Olympus/Runtime/Data/`.

| File | Authored data |
| --- | --- |
| `GameCatalog.cs` | Roster, synergies, capture and time limits, respawn, immunity, energy economy and wave geometry |
| `HeroDefinition.cs` | Identity, role, draft eligibility, HP, speed, equipment, passive, ultimate, optional practice kit and cosmetic IDs |
| `AttackDefinition.cs` | Shared title, hint, effect ID, sound, cooldown, charges, power, reach, radius, duration, projectile speed and secondary value |
| `WeaponDefinition.cs`, `AbilityDefinition.cs`, `UltimateDefinition.cs` | Typed primary, regular and ultimate asset slots derived from the shared payload |
| `PassiveDefinition.cs` | Trait, strength, radius, pulse interval and frontal dot threshold |
| `SynergyDefinition.cs` | Pair members, effect, strength and defense fraction |

**All numbers below are Phase 1 assumptions.** Distances use metres, speeds use metres per second, time uses seconds and each charge refills serially. Damage and healing use HP. Primary attacks repeat without ammo. The primary cooldown is the minimum interval between attacks.

| Hero | HP and speed | Primary | Passive |
| --- | --- | --- | --- |
| Zeus · Vanguard | 500, 6 | Lightning Bolts deal 49 every 0.48. Speed 52, range 65, radius 0.14. | Static Energy deals 12 each second to visible enemies within 4. |
| Achilles · Striker | 305, 6 | Spear & Shield thrust deals 69 every 0.52. Sweep 3.9 with radius 0.52. | Bronze Guard reduces damage 30% inside a horizontal 120° frontal cone, inclusive. |
| Athena · Mystic | 265, 6 | Spear of Wisdom deals 36 every 0.42. Instant ray up to 52. | Clear Counsel gives nearby allies 25% faster regular ability recovery within 9. No self-bonus. Strongest aura wins. |
| Hermes · Trickster | 225, 7.5 | Winged Daggers deal 26 every 0.21. Speed 39, range 38, radius 0.10. | Winged Steps increases the base speed of 6 by 25%. |

| Hero and slot | Skill | Effect | Cooldown |
| --- | --- | --- | --- |
| Zeus · Shift | Sky Charge | Rush 8 over 0.28 with upward speed 8. | 7 |
| Zeus · E | Storm Shield | Personal 220 HP barrier for 4. | 11 |
| Zeus · Q | Wrath of Olympus | Target up to 29 away. Eight 34-damage pulses every 0.5 within radius 7, starting immediately. | 4 plus energy |
| Achilles · Shift | Spear Throw | Deal 115 to the first enemy. Speed 40, range 55, radius 0.17. | 5 |
| Achilles · E | Shield Bash | Rush 5 over 0.22. The first collision deals 58 and stuns for 0.8. | 8 |
| Achilles · F | Battle Cry | Gain 30% damage for 4. | 12 |
| Achilles · Q | Achilles’ Fury | Cleanse and reject stuns for 7. Gain 40% damage and 35% speed. Damage can still kill Achilles. | 7 plus energy |
| Athena · Shift | Tactical Shield | Ally barrier absorbs 145 for 4, range 24. | 9 |
| Athena · E | Blessing of Wisdom | Restore up to 105 to an injured ally within 24. | 6 per charge, two charges |
| Athena · Q | Divine Strategy | All living teammates including Athena gain 25% damage and 25% reduction for 8. | 8 plus energy |
| Hermes · Shift | Blink Dash | Sweep 6 in movement direction, defaulting to forward. | 4 per charge, two charges |
| Hermes · E | Backstab | Deal 58 within 3.1, radius 0.65. Triple to 174 if the defender-to-attacker dot is below −0.25. | 5 |
| Hermes · Q | Messenger of the Gods | Hide from enemy vision and bot targeting and gain 65% speed for 6. Primary or Backstab breaks the effect. Attacks can still connect. | 6 plus energy |

**Targeting.** Athena selects the closest angular match among valid, visible allies with an aim dot above 0.92. She cannot self-target those two skills. Invalid support targets and missed Backstab attempts consume no charges. Projectiles and Wisdom can score precision damage at or above 1.55 above the victim’s feet. The standard multiplier is 1.5. The hurt volume is a single capsule. Melee and area damage have no precision bonus.

**Damage order.** Outgoing percentage bonuses add. Apply precision, then multiplicative team and frontal mitigation, then the barrier, then HP. Barriers replace weaker values without stacking. Healing clamps to missing HP, cannot revive, and does not refill a barrier. Death clears temporary effects. An ultimate requires 100 energy and a ready charge. Gain 0.8 per living second, 0.04 per damage dealt including absorption, and 0.06 per effective healing. Keep earned energy across death. Cooldown charges reset on respawn.

**Roster hooks.** `Assets/Olympus/Content/Heroes/` holds individual assets for Zeus, Achilles, Athena, Hermes, Poseidon, Artemis, Apollo, Ares, Hercules, Perseus, Odysseus, Medusa, Minotaur and Hecate. The ten future identities have `playable` disabled. Their `practiceKit` references a same-role proxy. To promote a hero, author their own kit and stats, enable the flag, and expand the four-card draft and default team selection. Existing effects, health, team and objective logic can be reused. New mechanics need a new effect handler. Skins, emotes, voice lines and banners are cosmetic metadata only.

### Allied pairs

Pairs require both identities alive on the same team. Death deactivates the pair immediately, and respawn re-evaluates it. Duplicate identities do not stack. The three rules are dormant in standard play because each requires a future hero.

| Asset under `Assets/Olympus/Content/Synergies/` | Pair and modifier |
| --- | --- |
| `StormTsunami.asset` | Zeus + Poseidon. A member’s primary also sends a 32-damage lightning wave up to 18, half-width 2.4, blocked by cover, once per 5 per caster. |
| `WarStrategy.asset` | Athena + Ares. The team gains 10% damage and 10% damage reduction. |
| `TwinHunt.asset` | Apollo + Artemis. Only the two members raise the precision multiplier from 1.5 to 1.85. |

## 4. Runtime implementation

| Exact file | Responsibility |
| --- | --- |
| `Assets/Olympus/Runtime/Gameplay/OlympusGame.cs` | Draft, ten seats, pause and restart, fixed ticks, cursor, input and camera lifecycle |
| `Assets/Olympus/Runtime/Gameplay/HeroController.cs` | Spawn, death, respawn, movement, aim and ability command order |
| `Assets/Olympus/Runtime/Gameplay/CharacterMotor.cs` | Capsule motion, gravity, jump, rush, blink, ceiling and wall collision |
| `Assets/Olympus/Runtime/Gameplay/AbilitySystem.cs` | 17 primary, active and ultimate effects, targeting gates, passive pulses and bash contact |
| `Assets/Olympus/Runtime/Gameplay/Battle.cs` | Collision queries, healing, damage, team buffs, projectile sweeps, storm pulses, wave and objective occupancy |
| `Assets/Olympus/Runtime/Gameplay/BotBrain.cs` | Bridge approach, sight checks, target selection, melee pursuit, flanking, support, skill use and stuck recovery |
| `Assets/Olympus/Runtime/Rules/Combat.cs` | Vitality, timed statuses, charge banks and ultimate energy |
| `Assets/Olympus/Runtime/Rules/SynergyResolver.cs` | Live team membership, active pairs, scoped modifiers and change notifications |
| `Assets/Olympus/Runtime/Rules/TempleMatch.cs` | Capture, neutralization, score, regulation, overtime, draw and terminal lock |
| `Assets/Olympus/Runtime/Presentation/Relics.cs` | Procedural hero bodies, relics, arms, team colors and status rings |
| `Assets/Olympus/Runtime/Presentation/BattleView.cs` | First-person camera, recoil, hit cues, projectile visuals, pooled flashes, storm and wave traces, generated audio |
| `Assets/Olympus/Runtime/Presentation/OlympusHud.cs` | Draft, reticle, HP, barrier, abilities, energy, point marker, score, scoreboard and results |
| `Assets/Olympus/Runtime/Presentation/OlympusSky.shader` | Procedural URP sky, sun halo and drifting clouds |

**Capture rules.** A living hero’s feet must be within a 6 m horizontal radius and less than 3 m vertically from the seal. Any number of solo-team occupants moves the meter at the same rate. A neutral capture takes 6 seconds. Flipping a fully owned point takes 6 to neutralize and another 6 to capture. A sole attacker denies enemy income immediately. The owner scores one point per second while unopposed, even with the ring empty or while restoring partial progress. Empty partial progress holds. Both teams present freezes capture and score.

First to 600 wins. Regulation lasts 720 seconds. An uncontested lead at timeout wins. A contested point or tie starts up to 60 seconds of overtime. A leader wins once its opposition leaves the ring. At the cap the higher score wins, with a draw on an exact tie. The intended duration is approximately 10–13 minutes. Respawn takes 7 seconds. Spawn immunity lasts 2 seconds or until a successful cast. Falling below world Y = −9 kills the actor.

## 5. Generate and build Mount Olympus

| File | Purpose |
| --- | --- |
| `Assets/Olympus/Runtime/Gameplay/ArenaLayout.cs` | Scene references for the catalog, camera, spawn transforms, seal and material palette |
| `Assets/Olympus/Editor/ArenaBuilder.cs` | Builds the courts, bridge approaches, raised watchtowers, ramps, pillars, gold ring, floating temples, lighting and ten spawns |
| `Assets/Olympus/Editor/PipelineSetup.cs` | Creates or reuses a URP renderer and pipeline |
| `Assets/Olympus/Editor/DesktopBuild.cs` | Builds the selected desktop target into `Builds/<target>/` |

Use **Olympus → Legacy Prototype → Open Mount Olympus** to create or load `Assets/Olympus/Generated/MountOlympus.unity`. **Olympus → Legacy Prototype → Rebuild Mount Olympus** replaces that generated scene after confirmation. Preserve any manual changes in a differently named scene first. Generation adds the scene to build settings and leaves existing hero assets intact. Select the generated scene manually in Build Profiles for the prototype. **Olympus → Build Desktop Player** builds OlympusGame for the active Windows x64, Linux x64 or macOS target with the matching platform module installed.

For an automated clean build, set `UNITY` to the path of the licensed Editor binary. Run from the project root, with the interactive Editor closed. The first command regenerates the scene. The second runs EditMode tests. The last builds a Linux player and requires Linux build support.

```bash
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod Olympus.Editor.ArenaBuilder.Generate -logFile "$PWD/arena.log"
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/EditMode.xml" -logFile "$PWD/tests.log"
"$UNITY" -batchmode -quit -projectPath "$PWD" -buildTarget StandaloneLinux64 -executeMethod Olympus.Editor.DesktopBuild.Build -logFile "$PWD/build.log"
```

## 6. Unit and EditMode tests

Use **Window → General → Test Runner → EditMode → Run All**. The suite includes 27 cases.

| File | Coverage | Verification here |
| --- | --- | --- |
| `Assets/Olympus/Tests/EditMode/RulesTests.cs` | Cooldown and charge rollover, haste, energy gates, frontal arc boundary, barrier expiry and damage order, stun immunity, team isolation, duplicate pairs, death, precision recipients, tick partitioning, timeout, contest, overtime and event teardown | 20 passed under NUnitLite on .NET 8 |
| `Assets/Olympus/Tests/EditMode/IntegrationTests.cs` | Asset imports, friendly filtering, solid cover, swept bolts with and without a wall, healing, cooldown aura, wave cooldown, revival and backstab | Seven compiled against references. Execution requires Unity. |

For a separate rules-only run with a .NET 8 SDK, use `dotnet test Verification/Rules.Tests.csproj`. The recorded run in `Verification/Rules-results.txt` used the same source files through Roslyn and NUnitLite.

## 7. Integration and tuning checklist

- [ ] Import with no Console errors. Confirm URP, the sky, sunlight, the first-person camera and mouse lock. Test Escape, resume, results, rematch and changing hero.
- [ ] Play all four kits. Verify 4 allies and 5 opponents on Tab. Check the three drills, including pair loss on death and return on respawn.
- [ ] Keep solid map colliders on layer 0, body capsules on layer 8, and decorative geometry collider-free. The session temporarily disables actor-to-actor blocking. Check melee against thin walls and point-blank shots at the capsule edges.
- [ ] Try the high routes, jumping onto cover, blinking into walls, falling, and standing above the ring. Confirm dead actors stop contesting. Test contested timeout and a tied overtime cap.
- [ ] Time several full matches. Tune score goal, charge income, bot accuracy, attack intervals, shield uptime and respawn together. The bots primarily use the central approaches and have local avoidance.
- [ ] For Phase 2, capture playtest telemetry, add route-aware bot navigation, dedicated hit volumes, animation and sound assets, server-side command validation, reconciliation and networked match services.
