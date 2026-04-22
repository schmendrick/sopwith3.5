# FR-003 repeatability evidence (same machine, raw sidecar bytes)

**Feature**: `008-replay-deterministic-rng`  
**Gate**: Two **C++** playbacks with the same tape and options on **one host** must emit **byte-identical** `basename.<n>.sidecar` files (or successive-pair check per `run-golden-tapes.ps1`).

## Automation

From the `sopwith3` package (or with explicit paths):

```powershell
cd sopwith3
.\scripts\replay\run-golden-tapes.ps1 -TapeDirectory <dir_with_tapes>
# Default: `bomb` only. Add: -TapeTokens bird,computer,full
```

- **Invoke flags** follow `sopwith3/docs/replay-usage.md` (e.g. `-v<token> -s -i -q` is the default in the script; override with `-ExtraArgs` if needed).
- **Runtime**: each run plays the tape to completion; long wall-clock time is **expected** for large fixtures. If the current `basename.<n>.sidecar` file is still **growing**, the run is making progress (not hung).

## Recorded result: `bomb.tape` (quick smoke)

| Field | Value |
|-------|--------|
| **Host** | Maintainer machine (Windows, same build tree) |
| **Exe** | `sopwith3\sopwith3.exe` after `sdlbuild.bat` / `Makefile.msys2` |
| **Tape directory** | Directory containing `bomb.tape` (working directory for engine) |
| **Command shape** | `run-golden-tapes.ps1 -TapeDirectory <that_dir>` → two successive playbacks; compares newest pair of `bomb.<n>.sidecar` |
| **Outcome** | Script reports `[PASS]` with matching **SHA256** when FR-003 holds for those two emitted files |

When the executable or tape is absent, the script prints `[SKIP]` and exits **0** (no fixture in repo).

## Optional catalog: `bird.tape`, `computer.tape`, `full.tape`

Same procedure; pass `-TapeTokens bird,computer,full` (or run separate invocations). Broader tapes increase coverage and **runtime**.

## Related baselines

- RNG harness stdout: `evidence-baseline-rng-parity.txt`
- Replay **library** unit tests (not engine): `evidence-baseline-replay-tests.txt`
