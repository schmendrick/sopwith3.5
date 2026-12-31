# Sopwith 3.5

This project is my working **Sopwith 3.5** codebase.

It starts from the Sopwith 3 source code published on SourceForge, which itself is based on the original 1984 Sopwith code, and continues from there with modern fixes and cleanup work.

## Why this repository exists

- Make the code compile reliably on... well... win11, as I will not test myself on other OS.
- Fix bugs found while rebuilding and testing the code.
- Preserve the gameplay baseline while improving reliability and maintainability.
- Extend the replay feature.
- In 2015, I also created Sopwith.NET (on SourceForge). It was an experiment to port Sopwith 3 C++ to C#. The game ran, but never got past alpha because I made the classic mistake: extending while porting.

## AI coding experiment + extensions

Another core goal of this project is to explore the practical potential of modern AI-assisted coding on a real legacy codebase. I do not plan to write much code myself (mostly). I want to see how much AI can really do.

The goal is a faithful C# port that is proven against the C++ game by replaying recorded games and comparing every frame. New features come after that.

- `ROADMAP.md`: the plan and where it stands
- `csharp/`: the C# port, playable in a first version. `csharp/DESIGN.md` explains its design
- `sopwith3/docs/findings.md`: discoveries about the old code
- `sopwith3/docs/replay-usage.md`: recording, playing back and comparing games
- `sopwith3/docs/rng-rules.md`: random number and integer rules a port has to match
- `Toolchain-Readme.md`: the required Windows SDL toolchain (**MSYS2 MinGW64 + SDL 1.2**)

## Play the C# version

Needs the .NET 10 SDK. Without an option after `--` it starts with the title screen, and `-H` lists all options:

```powershell
dotnet run --project csharp/Sopwith -c Release -- -c
```

`-W1920` widens the screen from 640 pixels to 1920, up to 6000, and shows more of the world. `-Wfull` makes it as wide as your screen:

```powershell
dotnet run --project csharp/Sopwith -c Release -- -c -Wfull
```

`-G` shows the graphics with more colours that are in `sopwith3/data/images`. They only change the look, so hits are decided as before. To use your own, give a folder: `-Gmy-pictures`. A picture is a PCX file with 256 colours, named like the ones there, and the first colour is transparent.

```powershell
dotnet run --project csharp/Sopwith -c Release -- -c -Wfull -G
```

### Several players

One computer starts the game, the others join it over the network. `-R2` makes the host wait for two others, up to seven, and `-E2` adds two planes flown by the computer. Windows may ask whether the host is allowed to accept connections.

```powershell
dotnet run --project csharp/Sopwith -c Release -- -S
```

On the other computer, with the name or address of the host after `-A`:

```powershell
dotnet run --project csharp/Sopwith -c Release -- -C -ATHEHOST
```

Keys: X faster, Z slower, `,` climb, `/` descend, `.` flip, Space fire, B bomb, H fly home, S sound, Esc quit. They are named after a US keyboard. On other keyboards, use the keys in the same places.

## Check that everything still works

Builds the C++ game and the C# port, runs the tests, plays all recorded games with both and compares them with their references, without opening a window. Needs the .NET 10 SDK:

```powershell
powershell -ExecutionPolicy Bypass -File check.ps1
```

## Scope (current)

- In scope: the C++ game as the reference, replay checks, and the C# port in this repository.
- Out of scope: platforms other than Windows 11.

## Build Toolchain Requirement

The maintained/native build path for this repository is:

- **Windows 11**
- **MSYS2 MinGW64 toolchain**
- **SDL 1.2 package (`mingw-w64-x86_64-SDL`)**

Use `sopwith3/src/Makefile.msys2` (or `sopwith3/sdlbuild.bat`, which wraps it) for supported builds.

## Name

I refer to this project as **Sopwith 3.5** to distinguish it from the original Sopwith 3 distribution variants and to reflect the extension effort.

## Original authors and attribution

- **Sopwith (1984):** David L. Clark.
- **Sopwith 3 lineage:** Andrew Jenner and Jornand de Buisonjé (as credited in the Sopwith 3 source headers), based on David L. Clark's original Sopwith work.

This repository keeps those attributions explicit and preserves upstream notices. 

## Licensing

Yes, both license files should be acknowledged clearly.

The short version:

- `sopwith/license.txt` covers the original Sopwith source/license lineage.
- `sopwith3/copying.txt` is the GNU GPL v2 text used by the Sopwith 3 lineage/source tree.

If you redistribute binaries or source from this repo, keep both upstream license texts included and intact, and preserve all attribution/copyright notices.
