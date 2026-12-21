# OLYMPUS · Charon’s Crossing

A 5v5 tug-of-war on the River Styx. Play as Blue with four bots against five Red bots. The new arena uses the existing OlympusGame heroes, attacks, respawns, input and trained combat model. It builds at runtime and leaves the original Olympus scene and baked data intact.

## Start

- Open the **feature/styx-crossing** branch in Unity **6000.3.9f1**. Everything is installed.
- Alternatively, import **Releases/OLYMPUS-Styx.unitypackage** into the existing Olympus repository at **art/olympus-dawn** commit 1077463 or its parent 4203531. It includes the Dawn assets and updates the Dawn interface. Keep local edits to that script under version control. This package depends on the repository’s gameplay scripts and prefabs. The separate Phase 1 prototype has a different API.
- Run **Olympus → Styx → Play Charon's Crossing**. Choose a hero and press **Deploy** or **Enter**. The clock starts on confirmation.
- The upper right map button, **F2** or the gamepad north button switches maps during selection. On the result screen use **Enter** or gamepad south to restart, or **F2** to return to Olympus.
- For a player build, include **Assets/Scenes/OlympusGame.unity** in the build profile. Use the map switch on the selection screen. The package does not edit build settings.

## Win the crossing

Stand within 5 m of the ferry. One escort moves it at 1 m/s, two at 1.2 m/s and three or more at 1.4 m/s. If both teams are present the boat stops. An empty ferry stays put. The circle follows its center, changes color with control and turns gold during contests. The boat is a spirit and does not block shots, move heroes or provide cover.

Drive it 28 m from the center to the opposing arch for an immediate win. The top meter shows its current position, nearby escort counts and time. The blue team advances toward the red arch. Use the raised galleries to attack the escorts, then descend to the ring. The shallow glowing lane is safe. Falling into the deep river is lethal.

At 10 minutes, the side ahead wins unless a trailing hero is in the ring. The trailing team has to take the lead and has four seconds to get back after leaving the ring. A tie at the horn goes to the first team to move ahead. Overtime lasts up to one minute. A dead tie at that limit is a draw.

## How it fits

| File under Assets/Styx | Responsibility |
| --- | --- |
| FerryRace.cs | Pure C# rules, occupancy bounds, time, overtime and final result |
| StyxPlan.cs | Walkable boxes, collision dimensions, spawn positions, ramps and materials |
| StyxOrnaments.cs | Pillars, gates, banners, background towers, ferry and ring |
| StyxWorld.cs | Mesh and material creation, runtime navigation, spawn reachability, lighting and resource cleanup |
| StyxVoyage.cs | Scene selection, delayed bot start, escort steering, falling, result and restart |
| StyxDisplay.cs | Optional partial implementation of DawnInterface for the map picker and match overlay |
| Resources/Styx | Eclipse sky and moving river shaders using Dawn’s shared noise functions |
| StyxChecks.cs and Editor/StyxTools.cs | Editor-only checks and launch menu |

The only existing source file changed is **Assets/OlympusDawn/DawnInterface.cs**. Its optional partial methods compile away if you remove Assets/Styx. The training scene is excluded by an exact scene path and single-load check. Map choice lasts for one scene launch.

## Check and tune

Run **Olympus → Styx → Run Checks** for shader import, rules, symmetric spawns and mesh validation. At startup the game validates a complete NavMesh path from each spawn to midriver. A failed preparation logs an error and falls back to Olympus. The new arena uses 63 box colliders and builds its NavMesh from those box dimensions. No editor bake is required for this arena.

Playtest the opening wave, navigation around the ramps, contested stops, death, return after a knockback and the results screen. The AI model retains combat control. The escort code steers bots outside the circle, with one flanker per team near midfield. No retraining was performed. Tune the bot routes and skill usage after observing full matches.

The shipped defaults are first-pass balance values. Change Gate, Radius, Seconds, Grace and ExtraLimit in FerryRace.cs. Changing Gate also moves the arches. Check surrounding geometry and spawns before expanding the route. The HP, ability and attack tuning remains with the existing hero prefabs.

Standalone checks covered reference compilation, the rule suite, mesh generation, external Recast connectivity and isolated shader math. Unity import, live bot performance, GPU appearance and player builds still need an Editor playtest.
