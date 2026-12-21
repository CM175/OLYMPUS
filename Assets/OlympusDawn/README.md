# OLYMPUS • Dawn

A visual pass for the existing **OlympusGame** scene. The temple uses ivory stone, lapis roofing and bronze trim. Blue and vermilion standards identify the two sides. The sun on the temple front repeats on the capture seal.

## Start here

Use Unity **6000.3.9f1** with the packages already declared by this project. Choose one installation route.

- On the **art/olympus-dawn** branch the files are installed already.
- On a checkout of **Reinforcement-Learning-AIs** at `4203531`, import `OLYMPUS-Dawn.unitypackage` using **Assets → Import Package → Custom Package**. Keep all items checked. The package requires the existing scene, map generator, hero database, combat scripts, URP and Input System.

After Unity finishes importing, choose **Olympus → Dawn → Play Olympus**. Save any open scene edits if prompted. You can also open `Assets/Scenes/OlympusGame.unity` and press Play. Use the Game view. Changes appear at runtime, so the saved scene looks the same in Edit Mode.

Click a hero and **Deploy**, or use the arrow keys and Enter. Gamepad D-pad and south button also work on the selection screen. The HUD shows the existing keyboard bindings, E for primary skill, Q for secondary, Shift for mobility and F for ultimate. The existing input action asset still controls combat.

## What changes

- The loader activates only for the exact gameplay scene path when loaded alone. It leaves the training arena and additive scene loads alone.
- The sky, drifting cloud layer, warm directional light and distance haze frame the floating temples. Decorative triangles are grouped by finish. They have no colliders or AI components.
- The geometry pass reads the generated objects under `MapGenerator/Olympus` and runs again after a map rebuild. Ornament proportions are tuned for this scene's 14 by 20 m temple and 7 m seal. Review the dimensions in `DawnGeometry.cs` if you resize the temple.
- The selection screen uses the current roster and calls the project's character selection manager. The original HUD components keep updating behind hidden canvas groups. Ability cards read cooldowns, current actions and ultimate charge. The draft supports the eight heroes in the current database.
- Each first-person weapon is a visual attachment to the player camera. The animation reads attack timing. Weapon damage, movement, projectiles, AI, objective rules, team sizes and respawn settings stay with the existing game. The result banner reports the objective's game-over flag. It does not stop the existing simulation.

## Tuning

| File | Edit |
| --- | --- |
| `DawnPalette.cs` | Team colors, metals, limestone, glow and foliage |
| `DawnGeometry.cs` | Sun reliefs, friezes, hanging leaves, banners, seal, floating islands and towers |
| `DawnStage.cs` | Scene filter, material creation, light angle, fog, mesh upload and rebuild handling |
| `Resources/OlympusDawn/` | Sky and cloud shaders, shared noise and color conversion |
| `DawnInterface.cs` | Menu camera, selection layout, reticle, live scores, damage feedback and respawn view |
| `DawnArsenal.cs` and `DawnRelic.cs` | Weapon geometry, camera fit and attack motion |

## Playtest checks

1. Run **Olympus → Dawn → Check Assets** and inspect the Unity Console. In Play Mode check the blue entrance, opposite red entrance, jump pads and the gold sun inside the point.
2. Try Zeus, Hermes, Apollo and Minotaur to compare the bolt, paired blades, bow and axe. Verify that the reticle and actual attack line agree. Test walls and unusual aspect ratios.
3. Confirm cooldowns, charge, contest, low health and the death camera. Inspect the UI at the resolution used for playtesting.
4. Run the training scene separately. No Dawn camera or geometry should be present.
5. For a desktop build ensure OlympusGame is included in the active build profile and verify shader variants on the target GPU. The package leaves build settings unchanged.

To remove the pass from a package installation, stop Play Mode and remove only the imported `Assets/OlympusDawn` folder in Unity. On the feature branch, switch back to the original branch.

## Validation scope

The new runtime files compiled against Unity 6.3 engine references, Input System 1.18 and API declarations extracted from the project. The editor commands were checked against a separate UnityEditor reference. A standalone geometry test classified 724 renderers from the scene transforms and checked all eight weapon meshes. Unity import, shader compilation, in-engine presentation, frame rate and player builds still require an Editor playtest.
