# Roadmap

**Goal:** a faithful C# port of Sopwith 3, proven against the C++ original frame by frame. New features come only after it matches.

**How we know it matches:** a recorded game (`.tape`) is replayed and every frame's state is dumped (`.sidecar`). The same recording must give the same dump in C++ and in C#.

## Rules

- `check.ps1` stays green. If a change is meant to alter the dumps, renew the references in the same change and say why.
- A test must run the real game code. No mock-ups that reimplement it.
- One roadmap, this file. No per-feature specs, plans or evidence files.
- The C++ version is the reference. Its quirks are ported, not fixed.

## 1. Clean up

- [x] Remove the spec-driven documentation, mock parity tools, three hollow tests and leftover debug logging. The old state is the git tag `pre-cleanup-2026-12-31`
- [x] One command that builds, tests and checks all four recordings: `check.ps1`
- [x] Remove the five remaining hollow tests in `sopwith3/tests/replay`: `test_replay_parser`, `test_artifact_generation`, `test_schema_mismatch`, `test_missing_required_row`, `test_scope_baseline_singleplayer`. They only call helpers that neither the game nor `replay-compare` uses. Keep `test_replay_paths`
- [x] Remove those helpers too, after checking that nothing else needs them: `replay_validate`, `replay_parser`, `replay_ordering`, `replay_verify`, `replay_compare_structure` (and `replay_contract`, which nothing used once they were gone). Also take them out of `Makefile.msys2` and `run-tests.ps1`

## 2. Make the recordings trustworthy

This comes before any C#, so the dump format changes only once. The list is closed: when it is done, the port starts. New ideas go to step 5.

**Dump format**

- [x] Number objects when they are created and write them in the game's own list order. Today the numbering can fall back to memory addresses (`replay_writer_entities.cpp`), which C# cannot reproduce, and the list order, which decides updates and collisions, is not visible
- [x] Record the missing state: velocities, the player's effective keys, `randv`, level, target and ox state, fragment type, and the planes' internals (`athome`, going home, acceleration, flaps, bomb delay, collision velocity)
- [x] Give every dumped frame its own running number. `framecounter` does not advance on a restart, so `full` contains frame 1089 twice
- [x] Renew the four references, after checking that the state they already had is unchanged

**Tools**

- [x] Fix `replay-compare`: report the exact frame, object and field. It also reports success when the second file lacks only its last line
- [x] Add a test that a changed dump is caught and reported at the right place
- [x] Keep each recording's options (mode, level, rules) in one list that both versions use: `sopwith3/tests/replay/recordings.csv`. The tape stores only the seed and the keys
- [x] Keep fixed-step mode on until the game exits. Today it ends with the tape, so the last frames run in real time

**Coverage**

- [x] Generate tapes with a script, all ending with the quit key. Targeted ones for what the four never reach: targets that shoot (needs level 1 or higher), the brake, losing the last life in a crash, novice mode, winning against the computer. Plus random ones that start from a valid take-off, because purely random keys mostly crash early
- [x] Measure line coverage of the game logic with gcov and list the unreached lines that matter here

All 18 recordings together reach 980 of the 1082 lines of game rules, the first four alone 930. Nearly all of the rest is Author's Edition, multiplayer, joystick or the second keyboard layout. What a normal game can do and no recording shows:

- Anything at the ends of the map: a bomb leaving it (`bomb.cpp:60`), a bullet or fragment flying out sideways (`bullet.cpp:50`, `frag.cpp:74`), the autopilot looking past the end (`aim()`, `plane.cpp:498`)
- The last enemy target is destroyed while the player's own plane is down: a win after the crash (`player.cpp:90`), or a loss on the last life (`endgame()`, `sopwith.cpp:1245`, and `player.cpp:113`)
- Firing without ammunition left (`plane.cpp:227`)
- Two objects at exactly the same `x`, where the order of a target and something else decides (`sopwith.cpp:1027`)
- Winning level 6, after which the level stays the same (`restart()`, `sopwith.cpp:1168`)
- Going home while right above the runway but still too high to land (`plane.cpp:435`)

**Done when** every box above is ticked and `check.ps1` passes with the new references and the generated tapes.

## 3. Port the game logic to C#

.NET 10, in this repository, no graphics or sound. It reads a `.tape` and writes a `.sidecar`. Progress is measured as the first differing frame of each recording.

Only the standard rules: no Author's Edition and no multiplayer. Keep the whole game state in one `Game` object with a step per frame, not in static fields. Apart from that, stay close to the functions and the order of the original.

- [x] **Frame 1 matches everywhere:** number types, ground, tape reader, dump writer, level setup, planes, targets, flocks, birds, oxen
- [x] **`bird` matches:** flight, crash, collisions, fragments, smoke. It has no bombs, bullets or enemy planes
- [x] **`brake` matches:** the brake and stalling
- [x] **`last-life` matches:** losing and the restart
- [x] **`bomb` matches:** bombs, craters, destroyed targets
- [x] **`targets-level1` and `targets-level3` match:** targets that shoot, bullets, the player's gun
- [x] **`novice` matches:** the rules of novice mode
- [x] **`random-1` matches:** the go-home autopilot (`Plane::gohome`, `aim`, `doomed`), which the computer planes use too
- [x] **`full` matches:** winning and the bonus
- [x] **`computer` and `win-computer` match:** choosing targets, cruising, shooting
- [x] **The other random recordings match**
- [x] `check.ps1` also runs the C# version
- [x] Remove the random number comparison in `tools/`. It is a copy of the rules and mixes the formulas of both rule sets, so the recordings replace it

**Done when** every recording and generated tape matches the C++ version on every frame.

The port is in `csharp/`: `Sopwith.Core` has the rules, `Sopwith.Replay` plays the recordings. It also matches in 120 other games that a bot played in the C++ version. One of them showed a mistake that no recording caught, so it is now the recording `slope`.

Traps:

- The collision sort must be stable. `List.Sort` is not, LINQ's `OrderBy` is.
- Objects created during an update are appended to the list and updated in the same frame.
- `aim()` works on a copy of the plane (`Plane tempplane(*this)`). A C# reference would change the real plane.
- Collision masks are chosen next to the sprites in `update()`, and the score bonus after a win is added in `restart()` between drawing calls. Both belong to the game logic.
- `score` is a 16-bit number. More number rules are in `sopwith3/docs/rng-rules.md`.
- The C++ code can read outside its arrays, for example `ground[x]` in `frag.cpp` before it checks `x`. C# throws there, so each case needs a guard. No recording gets there, also not in `aim()`, so none can prove a replacement value: pick one and write it down.
- A bomb at the far right edge writes past the end of `ground`. The original is undefined there, so a difference is accepted.
- `collided()` is a plain pixel test: some pixel is set in both masks. The lowest bit of a byte is its leftmost pixel. Write it that way.
- Objects get their number in the constructor: a flock before its birds. The copy of the plane in `aim()` uses none.
- The first frame after a restart has the same `framecounter` as the frame before, and the tape reader finds keys by `framecounter`.
- Under the standard rules `randv` never changes after the start.
- A game that has gone wrong can miss its quit key and never end, so stop at the end of the reference or at a frame limit.
- In the dump, colours are palette numbers (31, 227, 178) and lines end with CR LF.
- Keep the C++ compiler flags as they are. The code relies on integer overflow.

## 4. Make it playable

- [x] Choose the graphics, sound and input library: SDL3, see `csharp/DESIGN.md`
- [x] Graphics, input, sound, menus (the joystick is still missing)
- [x] Same game speed, and the same one-frame key delay as the original. Tapes cannot prove either. Both versions draw a picture every 109.8 ms, and Felix played both and found them the same

**Done when** a game recorded in C# replays identically in C++ with the same options, and it feels the same to play.

## 5. Extend it

New features start here. Ideas go below until then.

- **Multiplayer: decided, it belongs in the final product.** The C++ version here is built without a network library. `getremotekeys()` in `network.cpp` is a stub that returns 0: a test version could read the other players' keys from a file and so make multiplayer references. That would check the rules (`gamemode==MULTIPLE`), not the network code. Not tried yet
- Settable window size (a C++ version exists on the `extensions` branch)

## Out of scope

- The C++ network code. It stays in the tree, untested.
- Platforms other than Windows 11.
- For now, the `-D` rules ("Author's Edition"): different physics and combat, including wounded planes. They can follow once the standard rules match.
