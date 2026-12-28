# RENEGADE RACING: CODEX HANDOFF

Use the [level acceptance checks](AGENTS.md) for every new level and revision. They cover stray red artwork, coin pickups, and contact effects.

This archive was assembled from the user's latest uploaded Unity project ("Renegade Racing(1).zip"), their original SWF, and their JPEXS extraction. It is NOT a verified working port.

## Root folder contents
- `Assets/`, `Packages/`, `ProjectSettings/`: current Unity 6 project. Open this folder in Unity Hub AND Codex; do not open the `OriginalFlash` folder as a Unity project.
- `OriginalFlash/renegaderacing_f82bc9fe.swf`: original Flash SWF.
- `OriginalFlash/Extracted/`: original JPEXS-exported assets, scripts, sprites, sounds, and binaryData. Kept OUTSIDE `Assets` to prevent Unity trying to import thousands of original files.
- `Diagnostics/`: screenshots of observed gameplay failures.
- `CODEX_TASK.md`: recommended Codex instructions.

## Prior development history (important)
Previous ChatGPT sessions produced several Unity prototype patches v0.1-v0.7. Repeated attempts failed to match original Flash behavior. Known visible symptoms: chassis falling through visible ground, wheel visually detaching, a bus overlapping the player's car at spawn, incorrect camera/scenery positions, car failing to climb slope. Do not assume the latest prototype is correct, and do not blindly preserve its physics approximations.

The original Flash extraction has Game/PlayerCar.as and org/flixel/box2d/* source; binaryData entries include Registry__cars.bin and Registry__level_0..18.bin. Original source uses P2M=1/30 and M2P=30; Unity builder uses PPU=100. The differing scales are NOT inherently wrong, but all quantities/forces/geometry must be consistently converted. Original suspension uses revolute/prismatic/distance joints and custom chassis polygon; prototype approximates these. Original PlayerCar.as references START_POSITION_RANDOMISER = 1500; trace use and spawning flow rather than applying offsets blindly.

User wants a faithful original Level 1 first, THEN other levels and new levels, eventually mobile support. Focus on correct physics, track positions, wheels and collision before visual polish. Opponent recorded replay paths are in level-related data.

## Suggested development process
1. Preserve/commit current Unity project before edits. Inspect source and project first.
2. Trace Flash -> Unity pixel/physics transforms, terrain polygon semantics, colliders, spawn and wheel offsets. Write down invariants and test cases.
3. Implement only a minimal faithful player car & original Level 1 terrain in one reproducible scene. Rebuild actual physics instead of ad hoc fixes. Verify with Unity batchmode PlayMode tests, inspect logs. Since PlayMode tests cannot fully prove rendering, use screenshots + manual input test too.
4. Fix defects until tests pass. Then incorporate scenery, six rivals, HUD, and progression.
5. Don't report success until Unity actually compiles/tests; clearly state unverified aspects.

## Running local Unity
The user has Unity 6000.6.5f1 installed on Windows; locate the executable using Unity Hub or under `C:\Program Files\Unity\Hub\Editor\6000.6.5f1\Editor\Unity.exe`. It may be installed elsewhere. Run editor in -batchmode with -runTests / -testPlatform PlayMode (verify editor-version syntax). Do not have the same project open in multiple Unity Editor instances when running batchmode. Local command execution may need user approval.

## File legality
Assets, music and source may be copyrighted. This bundle is for analysis and private prototyping. Publishing/distributing a new version using original copyrighted content may require permission.
