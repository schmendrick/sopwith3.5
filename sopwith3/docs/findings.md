# Findings

## 2026-04-13

- **Corrupt SourceForge image assets:** The original SourceForge snapshot contained corrupt image files. The broken files were replaced with assets taken from a known working Sopwith 3 installation.
  - **Why this matters:** Therefore contained sprites never are used. 

- **Renderer/asset path behavior differs by build target:** The codebase has compile-time paths for multiple render backends (notably SDL and Allegro4-era paths). Allegro-oriented builds load repository PCX sprite assets when available, and can fall back to built-in/generated sprite data if files are missing/unreadable. SDL builds currently use built-in/generated sprite data by default.
  - **Why this matters:** Visual output differences can come from backend-specific asset loading behavior, not gameplay logic.
  - **Potential improvement:** Enable optional PCX loading on SDL path could be possible. Otherwise we should remove them from the repo because they are unused

## 2026-04-21

- **`-D` (“Author’s Edition”) is `version=7`, not one switch:** The CLI flag sets `version` to `7` via `getoption(..., version, 7)` in `sopwith.cpp`. Gameplay differences are everywhere the code branches on `version==2` vs `version!=2` (anything not `2` follows the alternate path, including `7`).
  - **Why this matters:** Treating `-D` as “one feature” is misleading; it is an alternate physics/combat/tuning profile spread across `plane.cpp`, `target.cpp`, `object.cpp`, `frag.cpp`, `bomb.cpp`, etc.
  - **Notable effects (non-exhaustive):** Default main-loop `speed` differs (`20` when `version==2`, else `15` in `run()`). Plane collisions can wound vs explode differently; AI/autopilot thresholds and gun lead differ; target bullet-hit and explosion paths differ; explosion velocity inherits more parent motion when not v2; distance/range helpers weight vertical differently; fragment collision rules differ from classic mode.

## 2026-04-22
- **Replay sidecar deterministic compare (playback vs playback):** Evidence that two identical playbacks yield byte-identical numbered sidecars (`basename.n.sidecar`) for the same normalized tape and CLI (schema v2 sidecars with `object_kind` on `OBJECT` rows, stable ordering, initialized `Object` fields). *(Earlier notes used `.state.txt`.)*
  - **Tape token:** `short` resolves to canonical **`short.tape`**.
  - **Commands run from `sopwith3/` (directory containing `sopwith3.exe` and `replay-compare.exe`):**
```powershell
.\sopwith3.exe --% -vshort -s -i
copy .\short.1.sidecar .\short.1.check-a.sidecar
.\sopwith3.exe --% -vshort -s -i
.\replay-compare.exe .\short.1.check-a.sidecar .\short.2.sidecar
```
*(Exact sidecar indices depend on what is already on disk; adjust copy/compare paths to match the two runs under test.)*

## 2026-12-31

- **Two frames share one `framecounter` after every restart:** `updateobjects()` does not count the frame in which the game restarts (last life lost, or level won). A tape finds its keys by `framecounter`, so a key that was first pressed in the first frame of the new game is played back one frame early.
  - **Why this matters:** Nothing but the `keys` field of the dump differs, because the plane is gone in that frame. A C# tape reader has to do the same. In a dump, only `frame_index` numbers every frame differently.

- **Reads and writes past the ends of the ground:** None of this is reached by a recording, and what it does depends on what the linker put next to the array. C# throws an exception instead.
  - `Frag::update()` reads `ground[x]` before it checks that `x` is on the map. Swapping the two checks gives the same result, because the fragment disappears in both cases.
  - A bomb close to the right edge (`x` from 2993) reads up to seven columns past the end in `checkcollisions()` and `crashed()`. If it explodes there, `crater()` also changes columns past the end.

- **Collision masks are read past their end, but it never matters:** `collided()` reads two bytes at a time and can touch the byte behind the last one of a mask. The result does not depend on that byte, tested for all sizes and overlaps with random masks.
  - The same test shows that `collided()` is nothing more than "some pixel is set in both masks". The lowest bit of a byte is its leftmost pixel. C# can write it that way.

- **Lives go on counting after the game is over:** While "THE END" is shown, `Playerplane::update()` takes a life in every frame, down to about -20.
  - **Why this matters:** The number is in the dumps, so C# has to count the same way.

- **`Plane::init()` reads `state` before anything has set it:** The constructor calls `init()`, which fills up the plane if `state` happens to be `CRASHED`. The constructor fills it up right afterwards anyway, so it makes no difference.

- **Destroying the last target can still lose the game:** `endgame()` makes the player the loser if the plane is on its last life and already falling or crashed.

- **A steep slope can be touched without a crash:** `checkcollisions()` compares a plane or bomb with the ground pixel by pixel only if the ground below its middle is close enough. On a steep slope, one side can already touch the ground while the middle is still too high. The object then goes on for another frame.
  - **Why this matters:** The first check looks like a shortcut, but C# needs it too. The recording `slope` shows it.

- **The victory pictures are read one too far:** `Plane::update()` uses picture `endcounter/ENDTIME` of four. If the player wins while the own plane is down, `endcounter` is 72 in the first frame, which gives a fifth picture. C# uses the fourth. No recording gets there.

- **Two sounds can own the only voice:** `tone()` in `sdl/sound.h` switches the speaker off for the tone 37, which is a rest in a tune. It does not tell the sound that had the voice, so the next one gets it too. Which of the two is heard then depends on the memory addresses of the objects, because `sounds` is a map with pointers as keys.
  - **Why this matters:** C# uses the order in which the objects were created instead. In 139 compared games, that gives the same tones.
