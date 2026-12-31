# Handover: steps 1 and 2 of the roadmap

As of 2026-12-31, branch `recordings` (made from `008-replay-deterministic-rng`), not pushed. Every box of steps 1 and 2 is ticked, and `check.ps1` passes with 18 recordings in about 12 seconds. Step 3 is not started: there is no C# yet.

## Decision before step 3

**Should the first C# version leave out Author's Edition (`-D`) and multiplayer?** I recommend yes. No recording uses either, so nothing would prove that part of the port, and together they are most of the lines no recording reaches. C# could refuse `rules=author` with a clear message. If you want Author's Edition, record tapes for it first: `recordings.csv` and `check.ps1` already support it.

## What changed

**Step 1**

- The five hollow tests and the helpers only they used are gone. That includes `replay_contract`, which the roadmap did not name but nothing used any more.

**Step 2, dump format**

- Objects are numbered when they are created and written in the order of the game's own list.
- The dumps now also hold velocities, the player's keys, `randv`, level, target and ox state, fragment type and the planes' internals.
- Every frame has its own running number, `frame_index`.
- `sopwith3/docs/replay-usage.md` describes the format. It is schema version 4.

**Step 2, tools**

- `replay-compare` names the first different frame, object and field. It no longer accepts a file that lacks only its last line.
- `test-replay-compare.ps1` changes a real dump in several ways and expects each change to be reported at the right place.
- `sopwith3/tests/replay/recordings.csv` holds the options of every recording. All scripts read it, and C# can too.
- Fixed-step mode lasts until the game exits. `full` now takes 2.5 instead of 4.4 seconds.
- `check.ps1 -Renew <name>` replaces the reference of one recording. The script stops a game that does not end within 30 seconds and still compares what it wrote.

**Step 2, generated tapes**

A bot (`sopwith3/tools/tape_bot.cpp`) plays the real game in place of the keyboard, and the game records the tape. `sopwith3/scripts/replay/generate-tapes.ps1` makes all 14 tapes again in about 10 seconds. Two runs gave identical files.

| Recording | What it shows |
|---|---|
| `win-computer` | All 17 enemy targets destroyed against the computer in frame 966, then level 1 |
| `targets-level1`, `targets-level3` | Targets that shoot, every second frame at level 1 and every frame above it |
| `brake` | The brake in level flight, on the runway, and in a climb until the plane stalls |
| `last-life` | The last life lost in a crash, then the restart |
| `novice` | Novice mode at the ceiling and at its minimum speed |
| `random-1` to `random-8` | Random play in all three modes, levels 0 to 5 |

## Changes in the game's own code

Outside the dump code, these are all the changes to the game:

- `object.cpp`: a counter gives each object its number. Before, the number was set later.
- `plane.cpp`: `collxv` and `collyv` start at 0. Before, they held random memory, but the game never read them before setting them.
- `player.cpp`: the keys of the frame are kept for the dump. Nothing else reads them.
- `sopwith.cpp`: fixed-step mode is decided once, and the dump call has no parameter any more.

## How I know the game still behaves the same

1. **Before the format change** all four dumps stayed byte-identical after every task.
2. **The format change** was compared before any reference was renewed. A script compared every old field, the ground and `framecounter` in every frame of the old and the new dump. It matched objects by their state, and an object had to keep the same partner for its whole life. All four recordings were equal, and so were four older tapes from the game folder: about 1.2 million values.
3. **The script itself was tested.** I changed six single values in a dump, and it found all six in the right frame.
4. **The new fields** were checked for sense: the keys equal the tape in every frame, and bullets, bombs and fragments move by exactly their velocity.
5. **The generated tapes** were also played by the original game, built before my first change. All 14 give the same state in every frame, another 4.4 million values.

**A green check was not trusted.** I changed rules on purpose in temporary copies:

| Changed rule | Caught by | First difference |
|---|---|---|
| Bomb delay 10 to 9 | `bomb` | frame 30, player, `bomb_delay` |
| Smoke lives 10 to 9 frames | `bomb` | frame 88, smoke, `life` |
| Constant in the fragment formula, 7491 to 7493 | `bomb` | frame 53, fragment, `fragment_type` |
| Highest throttle 4 to 3 | `full` | frame 17, player, `accel` |
| Brake stops at 1 instead of 0 | `brake`, `novice`, three random ones | frame 63 in `brake`, player, `accel` |
| Targets shoot every frame at level 1 | `targets-level1`, `win-computer`, `random-5` | frame 39 in `targets-level1`, target, `firing` |
| Novice minimum speed 1 to 2 | `novice` | frame 381, player, `speed` |
| Victory lasts 71 instead of 72 frames | `win-computer`, `full` | frame 966 in `win-computer`, player, `endcounter` |

The first four are examples: other recordings caught some of them too. The original four recordings miss the changed brake, target and novice rules completely.

**What this does not prove**

- Author's Edition, multiplayer and joystick were never played. Only the few changes listed above can have affected them.
- Sound, graphics and real-time speed are not in the dumps.
- The proof scripts and the original build are in a temp folder, not in the repository. To repeat the comparison, build the game from `008-replay-deterministic-rng`.

## Game rules no recording reaches

The recordings reach 980 of the 1082 lines of game rules (the first four alone: 930). `sopwith.cpp` is not in that count, because it is mostly menus and drawing. I read its unreached lines and conditions separately. In a normal game, this is still open:

- **The ends of the map:** a bomb leaving it, a bullet or fragment flying out sideways, the autopilot looking past the end. In the recordings these things stay between about x = 140 and x = 2860 of 3000.
- **The last enemy target is destroyed while your own plane is down:** a win after the crash, or a loss on the last life.
- **Firing without ammunition left.**
- **Winning level 6,** after which the level stays the same.
- **Going home while right above the runway but too high to land.**

The places in the code are in `ROADMAP.md`. Line coverage has a limit: a line counts as reached even if only one of its conditions ever decided it. I went through the conditions as well, and the list includes what I found there.

Three pieces of code can never run in a normal game: wounded planes (only Author's Edition), a computer plane choosing between two enemies (only multiplayer), and the first check in `Frag::update()`.

## What I would change in step 3

I left the step as it is. These are proposals.

1. **Add the missing work.** The list has no task for targets that shoot or for novice mode. Both now have recordings.
2. **Put small recordings before `full`.** `full` needs bullets, winning, restart and the autopilot at once, over 1120 frames. Better after `bomb`: `brake`, then `last-life` (restart, 358 frames), then `novice`, then the two `targets` ones, then `full`.
3. **Write the collision test as a plain pixel test.** `collided()` is about 100 lines of bit shifting that read past the end of the masks. For all object sizes and overlaps, with random masks, it gave the same answer as "some pixel is set in both masks". The lowest bit is the leftmost pixel.
4. **Number the objects the same way.** The number is given in the constructor, so a flock gets its number before its birds, and the copy of the plane in `aim()` uses none.
5. **Give the C# runner a frame limit.** A game that has gone wrong can miss its quit key and never end. That happened in three recordings with the changed brake rule.
6. **The random numbers are simpler than they look.** Under the standard rules `randv` never changes after the start. It only decides the types of fragments.
7. **Change the trap about reading outside arrays.** No recording gets there, also not in `aim()`. So no recording can show whether a replacement value is right. Pick one and write it down.
8. **Add three small traps:** colours in the dump are palette numbers (31, 227, 178), lines end with CR LF, and the first frame after a restart has the same `framecounter` as the frame before. The tape reader has to copy the last one.

## Ideas for later

Not done, because the list of step 2 is closed:

- Tapes for the open rules above. The end of the map and the empty gun are the easy ones.
- Two values are still missing in the dumps: whether a plane drops a bomb in this frame, and which enemy a computer plane is after. If `computer` differs in C#, the second one would help.
- After a win, the game still waits in real time while it counts the bonus, even in fixed-step mode.
- `run-golden-tapes.ps1`, `verify-baseline.ps1` and `runcomputer.bat` could go. `check.ps1` and `replay-compare` cover what they do.

Oddities of the original game are in `sopwith3/docs/findings.md`, under 2026-12-31.
