Please work directly on the Unity 6 project in this folder. The source of truth is `OriginalFlash/renegaderacing_f82bc9fe.swf` plus the JPEXS export under `OriginalFlash/Extracted/`; the current `Assets/RR` Unity implementation is a failed prototype, NOT an accurate port. Read `README_CODEX_HANDOFF.md` first.

GOAL: Produce ONE genuinely playable, source-faithful Level 1 in Unity 6. We need the car to spawn correctly on the original track, remain on the ground, keep wheels correctly placed, accelerate, brake, jump, climb the first hill and recover. Existing issues: falling through the terrain, opponent bus overlapping car, mismatched transforms/physics scale, wheel placement and visual scenery mismatch. Do not add remaining levels until Level 1 is proven.

PHASE A — AUDIT THE ORIGINAL SOURCE FIRST:
- Read `OriginalFlash/Extracted/scripts/Game/PlayerCar.as` and related game/car classes.
- Read `OriginalFlash/Extracted/scripts/org/flixel/box2d/FlxBox2dUtil.as`, FlxBox2dMap.as, FlxBox2dLoadLevel.as, and any needed terrain/camera classes.
- Extract XML data from `OriginalFlash/Extracted/binaryData/1748_Game.Registry__cars.bin` and original level_1 bin (identify filename in the folder); verify original chassis vertices, wheel positions, suspension, gravity, track polygons, spawn coordinates, terrain layers and opponent replay starts.
- Compare exact formulas with `Assets/RR/Editor/RRProjectBuilder.cs` and `Assets/RR/Scripts/RRVehicleController.cs` and document each important mismatch. Original Flash physics is 30 pixels/metre (P2M 1/30); importer currently uses PPU 100. Translate ALL quantities consistently; don't assume the mismatch alone proves a bug.

PHASE B — REPAIR/PORT, NOT GUESS:
- Use original collision geometry and proper collision layers. Compute ground height from geometry, not visual textures. Validate all ground polygons and continuity at spawn.
- Port the original suspension and wheel position/rotation mechanics into Unity Physics2D, faithfully where practical, with identified physical constants and clear explanations for unavoidable differences. Avoid hardcoded physics hacks/huge forces.
- Fix respawn and basic controls; prevent rivals from starting on top of the player (can disable rivals while testing physics).
- Validate the visual assets' transparency, pivots, layer sorting and landscape framing later, after collisions work.

PHASE C — RUN ACTUAL UNITY TESTS ON MY PC:
- Determine local Unity executable path. Create tests that load the generated Level 1 scene; assert enough terrain colliders, continuous road beneath spawn, non-penetrating car/wheels, stable 5-second idle, correct forward progress on holding accelerator, ability to climb initial hill, and recovery.
- Run the tests using Unity Editor batchmode with -runTests; collect and inspect logs and XML results. Fix failures, rerun. Do not claim working unless tests have passed. For visual issues, take a screenshot via Unity or give explicit user manual validation instructions.
- Keep changes in small commits/backups; stop on unsupported assumptions and report exact source evidence. Do not apply old v0.x zip patches uncritically.

Please first show a concise audit of source-to-Unity mismatches and the planned edits, then implement and test without asking me to repeatedly upload ZIP files. Work in this local folder and show exact test outcomes.
