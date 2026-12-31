# Handover: steps 1 to 4 and the first features of step 5

As of 2026-12-31, branch `recordings` (made from `008-replay-deterministic-rng`), not pushed. The C# version is playable and now has a settable screen width, the new graphics and multiplayer. `README.md` says how to start them. `check.ps1` plays 24 recordings with the C++ game and with the C# port, and all are identical to their references. It also plays three of them over a network connection within the computer. The sections from "Decided for step 3" on describe steps 1 to 4, when there were 18 or 19 recordings.

## Step 5 so far

- **Screen width:** `-W1920` or `-Wfull`, up to 6000. It shows and sounds more of the world, the rules and the height stay the same. At 640 the 19 single-player recordings draw and sound as before. Only the menu has a new line.
- **New graphics:** `-G` draws the PCX files of `sopwith3/data/images`, which only the old Allegro version showed. There are planes, targets and the live ox. Everything else keeps its old picture. Hits use the old shapes, although the factories look taller.
- **Multiplayer:** `-S` starts a game, `-C -A<host>` joins it. Design and limits are in `csharp/DESIGN.md`. To make references, the C++ game got one test input: `SOPWITH_REMOTE` gives it the other players' keys from tapes (`sopwith3/docs/replay-usage.md`). Its network code is still not built.
- **Joystick:** decided, the C# version will not have one. The C++ version keeps its code.

**Not confirmed**

- Multiplayer between two real computers. It was only tried on this PC: the recordings over a local connection, and two windows of the game without pressing keys. So nobody has played it yet.
- What happens to the other players when a game ends, with three or more. The recordings keep everybody connected to the end.
- Width and new graphics have no lasting test. The pictures were compared and looked at once, with scripts in a temp folder.

**Next**

- Play it on two computers. The second one, the Triton, needs the code first. It could not be reached from the app: it has no SSH connection there.
- Picture and sound in `check.ps1`, see "Ideas for later".

## Decided for step 3

The first C# version leaves out Author's Edition (`-D`) and multiplayer. Multiplayer has been added since. Author's Edition can follow later, once there are tapes recorded with it.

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

## What I would change in step 3 (written before it, done since)

These proposals are now in the roadmap, with a finer order of the recordings.

1. **Add the missing work.** The list has no task for targets that shoot or for novice mode. Both now have recordings.
2. **Put small recordings before `full`.** `full` needs bullets, winning, restart and the autopilot at once, over 1120 frames. Better after `bomb`: `brake`, then `last-life` (restart, 358 frames), then `novice`, then the two `targets` ones, then `full`.
3. **Write the collision test as a plain pixel test.** `collided()` is about 100 lines of bit shifting that read past the end of the masks. For all object sizes and overlaps, with random masks, it gave the same answer as "some pixel is set in both masks". The lowest bit is the leftmost pixel.
4. **Number the objects the same way.** The number is given in the constructor, so a flock gets its number before its birds, and the copy of the plane in `aim()` uses none.
5. **Give the C# runner a frame limit.** A game that has gone wrong can miss its quit key and never end. That happened in three recordings with the changed brake rule.
6. **The random numbers are simpler than they look.** Under the standard rules `randv` never changes after the start. It only decides the types of fragments.
7. **Change the trap about reading outside arrays.** No recording gets there, also not in `aim()`. So no recording can show whether a replacement value is right. Pick one and write it down.
8. **Add three small traps:** colours in the dump are palette numbers (31, 227, 178), lines end with CR LF, and the first frame after a restart has the same `framecounter` as the frame before. The tape reader has to copy the last one.

## Step 3: the C# port

The rules of the game are in `csharp/Sopwith.Core`, without graphics, sound and input. `csharp/Sopwith.Replay` plays recordings with them and writes the same dumps as the C++ game.

- **One `Game` object holds everything.** `Step(keys)` plays one frame. Nothing is static, so all recordings run at the same time in one program, in about half a second.
- **The order of the original is kept,** but not its code line by line. Rules of Author's Edition and multiplayer are left out, and `rules=author` is refused.

How I know it matches:

1. All 19 recordings give the same dump, byte for byte.
2. 120 new bot games were played in C++ first and then in C#, in all three modes and at levels 0 to 6. The first 48 showed one mistake, and after the fix all 120 match in every frame. They include flights without ammunition.
3. Of 14 rules changed on purpose in C#, the recordings catch 11. One of the other three makes no difference. The other two are on the list of rules no recording reaches: the end of the levels at 6, and the order of two objects at the same position.

**The mistake:** I had left out a check in the collision with the ground that looked like a shortcut. On steep slopes it is not. All 18 recordings passed without it, so I added one of the new games as the recording `slope`.

**Values I had to choose,** because the original reads outside its arrays there and no recording gets there: beyond the ends of the map the ground is as high as at the end, craters stop at the end, and the victory picture stays at the last one.

## Step 4: the first playable version

`csharp/Sopwith` is the game with window, sound and keys. `csharp/DESIGN.md` has the design, the options and why SDL3 was chosen.

How I know that picture and sound match: a temporary copy of the C++ game logged every picture and every tone while it played the 19 recordings and 120 bot games. C# makes the same 104,000 pictures, pixel by pixel, and the same 312,000 tones. Of 8 mistakes made on purpose, 7 were noticed and one makes no difference. This comparison is not part of `check.ps1`, which only checks the rules.

Recording works in both directions: the C++ game plays tapes from the C# version identically, also when a key changes in the frame after a restart.

Both versions draw a picture every 109.8 ms on average. Felix played both side by side and found them the same.

Not confirmed: how it sounds through real speakers. In one of three measured runs there was a single gap of half a second, cause unknown.

## Ideas for later

Not done, because the list of step 2 is closed:

- **Picture and sound in `check.ps1`:** they were only compared once, so a later mistake in the drawing or sound code would go unnoticed. Step 5 has begun without it.
- **Smooth movement, switchable:** the game calculates 9 frames per second, and the window could draw positions in between. The picture would then be up to 110 ms behind.
- Tapes for the open rules above. The end of the map and the empty gun are the easy ones.
- Two values are still missing in the dumps: whether a plane drops a bomb in this frame, and which enemy a computer plane is after. If `computer` differs in C#, the second one would help.
- After a win, the game still waits in real time while it counts the bonus, even in fixed-step mode.
- `run-golden-tapes.ps1`, `verify-baseline.ps1` and `runcomputer.bat` could go. `check.ps1` and `replay-compare` cover what they do.

Oddities of the original game are in `sopwith3/docs/findings.md`, under 2026-12-31.
