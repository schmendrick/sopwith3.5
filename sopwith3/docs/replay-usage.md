# Replay Usage

## Record Replay

From `sopwith3` directory:

```text
sopwith3.exe -h<replay_token>
```

`-h` **records** binary replay input history (see `sopwith.cpp` option parsing). The replay token is normalized to **`basename.tape`** for binary I/O: strip trailing `.tape` or `.rec`, then append `.tape`.


A text verification sidecar is written beside the tape as **`basename.<n>.sidecar`** (first run **`basename.1.sidecar`**; further runs allocate **`max(existing n)+1`** among `basename.*.sidecar` in that directory). Each file holds a full `SESSION` row plus one `FRAME_BEGIN`…`FRAME_END` block per simulated frame while the match is in progress.

Notes:
- Replay options require attached filenames (no space): `-hmyreplay`, `-vmyreplay`.
- In PowerShell, prefer `--%` to avoid argument parsing surprises, for example:
  `.\sopwith3.exe --% -hmyreplay` or `.\sopwith3.exe --% -vshort -s -i`

## Playback Replay

```text
sopwith3.exe -v<replay_token>
```

`-v` **plays back** binary tape after the same **`basename.tape`** normalization as recording. Playback also writes **`basename.<n>.sidecar`** using the same layout as recording (session identity reflects the tape basename and current options).

## Playback Log Output

Playback and replay-option instrumentation is written to `replay-visual.log` in the `sopwith3`
working directory.

Current log lines:
- `options_parse_start` / `options_parse_done`
- `record_option=<file>` when `-h<file>` is parsed
- `playback_option=<file>` when `-v<file>` is parsed
- `playback_open_attempt=<file>`
- `playback_open=ok|fail`
- `playback_header_seed=<seed>`
- `playback_stream_end_or_error`
- `playback_close=ok|fail`

Example:

```text
options_parse_start
playback_option=mytest
options_parse_done
playback_open_attempt=mytest
playback_open=ok
playback_header_seed=-6357
playback_close=ok
```

*(After normalization, the engine opens the corresponding `mytest.tape` path; the log may still show the raw token.)*

## Scope Boundaries

- In scope for this baseline: single-player deterministic replay verification.
- Deferred scope: multiplayer/network parity and non-baseline replay formats.
- Schema version mismatch is treated as a hard comparison failure.

## Baseline verification (byte compare)

Build the standalone comparator from `sopwith3/src`:

```text
mingw32-make -f Makefile.msys2 replay-compare
```

**Two explicit artifacts** (exit code 0 only when all lines are the same; otherwise it names the first differing frame, object and field):

```text
powershell -File scripts/replay/verify-baseline.ps1 -LeftArtifact <a.sidecar> -RightArtifact <b.sidecar>
```

**Basename shortcut** (single basename, no extension): discover **`basename.*.sidecar`** in the current directory, numeric sort by `n`. **Exactly two** matches ⇒ run one two-file compare. **More than two** ⇒ prints which files matched, exits non-zero — use **`replay-compare left right`** for the pair you care about.

```text
.\replay-compare.exe short
```

`replay-compare.exe` is produced next to `sopwith3.exe` in the `sopwith3` directory.

### Parity notes (golden baselines and ports)

Treat two sidecar files as comparable only when the underlying run is intended to be the same:
same binary replay tape 
(same file path not required; same tape bytes and header seed matter), same
CLI-affecting options that appear in `SESSION`, and the same stretch of gameplay (artifact length and
frame count change if one run exits earlier). The tape is the source of input history; the sidecar (the `basename.n.sidecar` file beside your `basename.tape`) is a
derived trace for diffing and for future parity checks (for example a C# port replaying the same tape at
logical-frame cadence).

The dump has no timer fields, so comparisons are not sensitive to wall-clock pacing differences between runs.

### Dump format (schema version 4)

One line per row, `KIND|key=value|...`, with Windows line ends. The first line is `SESSION`. Then every frame has:

- `FRAME_BEGIN` and `FRAME_END`. `frame_index` is the running number of the dumped frame, starting at 1.
- `FRAME`: `framecounter` is the game's own counter, which the tape uses. It does not advance in the frame that ends a game, so the last frame before a restart repeats a value. Also `randv` and `level`.
- `GROUND`: the height of all 3000 columns.
- One row per object, in the order of the game's object list. `PLAYER` is the human, `ENEMY` any other plane, `OBJECT` the rest.

`entity_id` counts objects in the order they are constructed, from 0, and never restarts. A flock takes its number before its first bird. The temporary plane that `aim()` copies takes none.

`keys` on the `PLAYER` row are the keys this frame acts on. `collxv` and `collyv` are 0 until the first plane collision and keep the last value afterwards.

## Check all recordings

From the repository root, `check.ps1` builds the game and its C# port, runs the replay tests, plays every recording with both and compares it with its reference in `sopwith3/tests/replay/golden`. It needs the .NET 10 SDK.

`sopwith3/tests/replay/recordings.csv` lists the recordings and the options each one needs (mode, level, rules). The tape stores only the seed and the keys, so a recording played with other options is a different game. Both the C++ check and the C# port read this list.

The recordings with an entry in the `bot` column were not played by a person. `sopwith3/scripts/replay/generate-tapes.ps1` makes them: a bot (`sopwith3/tools/tape_bot.cpp`) plays the real game in place of the keyboard, and the game records the tape. The same entry always gives the same tape, as long as the game rules stay the same. The script describes what each kind of bot does. After adding or changing one, write its reference with `check.ps1 -Renew <name>`.

It plays them without a window, sound or waiting. To do the same by hand, set these before starting the game with `-v`:

```powershell
$env:SDL_VIDEODRIVER = "dummy"
$env:SDL_AUDIODRIVER = "dummy"
$env:SOPWITH_FIXED_STEP = "1"
```

To watch a recording, start it without them: `.\sopwith3.exe --% -vbomb -s -i`. Mode `computer` needs `-c` instead of `-s`, `novice` needs `-n`, and level 2 needs `-g2`.

To renew a reference after an intended change of the dump, name it: `check.ps1 -Renew bomb,full`.

## Several players

The C++ version is built without a network. For reference games, the environment variable `SOPWITH_REMOTE` gives it the keys of the other players from tapes: `local=1;0=C:/a.tape;2=C:/b.tape` is this player's position, then a tape for every other position. Start the game with `-m -S`, and `-v` for this player's own tape. In `tests/replay/recordings.csv`, the column `network` holds the same text, with `computers=#` for `-E#`.
