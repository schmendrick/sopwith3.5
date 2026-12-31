# Design of the C# version

Written on 2026-12-31, before the first playable version (step 4 of the roadmap).

## The library for graphics, sound and input

**Decision: SDL3, through the NuGet package `SDL3-CS` 3.4.22, with `SDL3-CS.Windows` for the native DLL.**

### What the game needs

- One picture of 640x400 pixels, drawn by the game itself into memory. The world has 320x200 pixels at double size, but the text and the dotted line at the top use single pixels.
- One tone at a time, a square wave that the game calculates itself. No sound files.
- Every key press and release, not just which keys are down at the moment of a frame. A frame takes 110 ms, so a quick tap would often get lost.
- Its own timer, independent of the screen.

### The options

| Option | For | Against |
|---|---|---|
| **SDL3 with `SDL3-CS`** | Fits all four needs. Stable SDL release. C#-style functions with documentation, callbacks are normal delegates | Practically one maintainer |
| SDL3 with `ppy.SDL3-CS` | Fits all four needs. Several contributors, used by the game osu! | Contains a development version of SDL (3.5.0). Pointers and `unsafe` code, no documentation in the code |
| MonoGame 3.8.6.1 | Best known, many examples, has key events too | Brings its own game loop and a system for graphics and sound files, neither of which the game needs |
| Raylib-cs 8.1.0 | Very simple | Reads keys per frame, reports no releases as events. The package calls itself passively maintained |
| WinForms with NAudio | Familiar C#, no native library except for sound | Scaling, timing and joystick are all left to us, with three different interfaces |
| WPF | Has menus and a bitmap to draw into | Draws in step with the screen, needs a second library for sound |
| Silk.NET, FNA, Avalonia, Sokol | | SDL3 only in a preview (Silk.NET), no official NuGet package (FNA), a toolkit for user interfaces (Avalonia), C# version archived (Sokol) |

### How it was decided

My first choice was `ppy.SDL3-CS`. Grok and Claude Opus were asked to knock it down. Both would keep SDL3 and found none of the other options better. They disagree on the package: Grok would keep `ppy.SDL3-CS`, Opus would change to `SDL3-CS`.

| Objection | From | Checked |
|---|---|---|
| `ppy.SDL3-CS` contains a development version of SDL | Opus | True: 3.5.0. SDL calls odd versions "not suitable for stable software distributions". **This decided it** |
| `ppy.SDL3-CS` is raw C with pointers, risky for the sound callback | both | True, and `SDL3-CS` avoids it |
| The stable SDL lacks a fix for keys that get stuck on Windows | Grok | True, but only with the option for raw keyboard input, which is off by default. The fix is planned for 3.4.24 |
| SDL3 asks for sound in changing amounts, SDL 1.2 always for 1024 samples | both | True, see "Sound" below |
| SDL3 blurs the picture when it scales | both | True by default, see "Picture" below |
| A held key sends repeated key presses | both | True, SDL 1.2 did not. They are ignored |
| Key codes depend on the keyboard layout, SDL 1.2 always used the US layout | Opus | True, see "Keys" below |
| MonoGame has key events too | both | True, my reason against it was partly wrong. The game loop and the content system still count against it |

**The risk of one maintainer** is kept small: the version is fixed, and all SDL calls are in one project. A change to `ppy.SDL3-CS` would only touch that project.

## Design decisions

### Projects

| Project | Contents |
|---|---|
| `Sopwith.Core` | Rules, picture and sound logic, tapes. No library, so everything in it can be compared with the C++ version |
| `Sopwith` | The game to play: window, sound output, keys, timer, menus. The only project that knows SDL |
| `Sopwith.Replay` | Plays recordings for `check.ps1` |

*Other option:* draw and choose sounds in `Sopwith`. Then neither could be tested without a window.

### Picture

- `Picture` in `Sopwith.Core` draws every pixel into an array of 640x400 colour numbers. *Other option:* one texture per sprite, drawn by SDL. That is the modern way, but the result could not be compared pixel by pixel.
- **The picture is drawn between moving and collisions,** as in the original. `Game.Step()` therefore calls back at that moment. *Other option:* draw after the step. Everything would show the state after the collisions, which the original shows one frame later.
- SDL scales the picture without blurring it. The window has the picture's size, times the scaling set in Windows, as far as it fits on the screen.
- `-W` makes the picture wider than the original's 640, `-Wfull` as wide as the screen. It shows and sounds more of the world, and the rules stay the same. The height stays 400.
- `-G` draws the PCX files of the old Allegro version instead of the original pictures. Hits are still decided by the original shapes, so tapes play the same. Only the plane in level flight is drawn, and the other angles are turned from it, as Allegro did.

### Sound

- The logic of `soundsys.cpp` is ported as it is, with priorities, slides and the tune: one tone at a time, chosen from the objects on the screen.
- The tone is calculated in blocks of 1024 samples at 22050 Hz, as in the original, because the pitch only changes between blocks. SDL gets as many blocks as it asks for. *Other option:* calculate at the rate of the sound card. The edges would be a little sharper, but Windows also converted the sound of the original.

### Keys

- The game keys are the same places on the keyboard on every layout: `Z` and `X` are the two leftmost letters at the bottom, `,` `.` `/` the three keys at the right. This is how SDL 1.2 did it. *Other option:* go by the letter. On a German or Swiss keyboard, `Z` would then be far away from `X`.
- In the menu, the letter counts.
- Pressed and released keys go through the same small state machine as in the original, so a quick tap counts for one frame.
- `S` switches the sound once per press. The original switches it again in every frame while the key is held.

### Time

- 18.2 ticks per second, one frame every two ticks, as in the original.
- After a longer interruption, such as moving the window, the game goes on without catching up. The original plays all missed frames at once.

### Recording

- `-h<name>` records a tape and `-v<name>` plays one, in the original's format, so each version can play the tapes of the other.
- After a restart, two frames have the same number, and the original can then write a tape that plays back differently (see `sopwith3/docs/findings.md`). C# writes one more entry in that case, which both versions read correctly.

### Not in the first version

- Joystick, and the second menu that asks for it. Decided since: the C# version will not have a joystick. The C++ version keeps its code
- The keyboard mode without key releases ("non-IBM keyboard")
- Author's Edition and multiplayer, as decided before

## Several players (added later)

- **Only the keys travel.** Every computer runs the whole game. In each frame each player sends theirs to the host, which sends the keys of all back. *Other option:* the host calculates and sends the state, which would be much more data and a second way to play the game.
- **The connection is TCP on port 3847**, in `Sopwith.Core/Link.cs`. The game waits for the slowest player, so it needs a fast network. *Other option:* UDP with delayed keys, which copes better with the internet.
- **Players join only at the start.** The original let them join later.
- A player who leaves or is silent for 10 seconds is dropped. Without the host, each of the others goes on alone, also when three or more were playing.
- There is no password: whoever reaches the port before the game starts can join.
- **The rules are those of the original,** including that the plane of another player does not fly home after losing, while your own does.
- **The C++ version is still the reference.** It has no network here, so `SOPWITH_REMOTE` gives it the keys of the other players from tapes. `check.ps1` also plays three of these games over a connection within the computer.
