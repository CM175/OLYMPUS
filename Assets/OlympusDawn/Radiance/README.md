# OLYMPUS · Radiance

This is a presentation update for **CM175/OLYMPUS**, based on **feature/styx-crossing** at **c296955**. It targets the repository's **Unity 6000.3.9f1** URP project. It needs the existing OlympusGame scene, character database, gameplay scripts, Dawn and Styx. It does not modify the package manifest, scene, character prefabs, ability balance or bot training.

## Play

1. Open the **art/styx-radiance** checkout in Unity Hub. All runtime assets are installed on the branch.
2. Choose **Olympus → Styx → Run Checks**. This checks the art imports and shaders, the eight mesh payloads, arena geometry and ferry rules.
3. Choose **Olympus → Styx → Play Charon's Crossing**. Use the mouse, arrows or D-pad to choose a hero. Click Deploy or press Enter. F2 switches maps during selection.
4. During play, the bottom left shows life, the central seal tracks the ultimate and the right side shows equipped skills. LMB attacks. E, Q, left Shift and F depend on the selected kit. The UI omits unassigned slots, including the ultimate on this revision of Hades.

### Package installation

For an existing **c296955** checkout, import **Releases/OLYMPUS-Radiance.unitypackage** once through **Assets → Import Package → Custom Package**. Back up any local changes first. The package adds art and replaces these existing files plus their matching metadata.

- Assets/OlympusDawn/DawnInterface.cs
- Assets/OlympusDawn/DawnRelic.cs
- Assets/OlympusDawn/Editor/DawnTools.cs
- Assets/Styx/StyxDisplay.cs
- Assets/Scripts/Abilities/Hades/SoulChain.cs

The Soul Chain change removes one unused UnityEditor import for player compilation. Use the matching Editor through Hub. The separate 6000.0.58f1 prototype uses a different gameplay API. Older Dawn or Styx packages can overwrite this UI.

## Presentation code

All paths in this table are relative to Assets/OlympusDawn.

| Path | What to change |
| --- | --- |
| Radiance/RadiantInterface.cs | Roster cards, portrait UVs, gold dial, kit rows and icon assignments |
| Radiance/CombatReadout.cs | Hit confirmation, damage direction, life segments, locks and ultimate meter |
| Radiance/RadiantRoster.cs | Per-hero tint, height and visual adapters for spawned heroes |
| Radiance/Rites.cs | One dynamic additive mesh for a bounded set of 40 cast or impact bursts, local hand effects and objective motes |
| Radiance/SculptData.cs | Compressed mesh decoder with bounds checks |
| Resources/Radiance/Divinity.shader | Stylized URP diffuse bands, metallic accents, emissive jewels and team-coloured edges |
| Resources/Radiance/Embers.shader | Depth-tested additive strokes |
| DawnRelic.cs | First-person movement, attack and cast timing |
| Radiance/RadianceChecks.cs | Editor import checks invoked from the Dawn and Styx menus |

The bot figures are derived from the eight original meshes. Seven use a trunk and four pivoted limb groups. Zeus uses a simplified single-piece OBJ with body motion. This is procedural animation. The source models, hit proxies and colliders remain in place. Only source rendering and imported studio lights are suppressed. The first-person player sees their relic. During stealth the existing gameplay components control mesh visibility. A missing mesh or unsupported figure shader keeps the source model visible.

Art feedback observes the ability execution edge or a new cooldown timestamp. Effects are cosmetic and short-lived. Projectile impacts, targeting, team assignment and damage stay with the game's scripts. Hit numbers require a damage event with the local attacker. A grouping window of 0.24 seconds combines consecutive hits. The inspector-friendly source prefabs keep their original spelling, including Achillies.

## Editing the art

The checkout includes optional tools under **ArtSource/Radiance** outside the Unity import tree. Blender is needed only to regenerate character art. From the project root, use Blender 4.3.2 in background mode. The commands overwrite the derived meshes and portrait atlas.

```sh
blender --background --factory-startup --python-exit-code 1 --python ArtSource/Radiance/bake.py
blender --background --factory-startup --python-exit-code 1 --python ArtSource/Radiance/portraits.py
```

Keep studio.py's atlas order aligned with Pantheon in RadiantRoster.cs. Each RAD1 file is gzip-compressed. The header stores four magic bytes and a part count. Each part stores a float3 pivot, 32-bit vertex and index counts, 13-byte vertices and unsigned 16-bit indices. Vertices carry three signed 16-bit coordinates at 8192 units per metre, three signed normal bytes and four colour/finish bytes. Re-export the original SVGs as same-named PNGs at their document sizes if you edit the UI art. The Barlow Condensed font license is in Resources/Radiance/OFL.txt.

## In-Editor regression pass

- Check hero select at 16:9 and ultrawide, especially long skill names, F2 switching, mouse hit areas and gamepad deployment.
- Watch the first bot spawn and at least one respawn. Confirm feet, eye height, team outlines and overhead bars. Check Zeus and Minotaur at bridge edges.
- Try Hades' Shadow Step and Hermes' invisibility against both teams. Verify all proxy meshes return, hidden trails disappear and old models stay hidden.
- Compare an instant attack, held bow, chained root, ultimate and interrupt. Watch for false hit confirmations, cancelled effects and cooldown changes.
- Contest the ferry and temple, then rematch. Profile the first spawn, peak fight and scene reload. Review transparent overdraw, memory and input latency on target hardware.

The C# reference builds, mesh integrity tests, standalone shader math and offline art renders do not exercise the Unity renderer, shader importer, live input, physics or player build pipeline.
