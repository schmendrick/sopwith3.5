# Quickstart: Replay-Deterministic RNG Parity

**Feature**: `008-replay-deterministic-rng`

**Intent**: Commands here support **in-repo verification**—primarily **repeatable C++ replay artifacts** and **existing** RNG parity harness checks (`tools/`). The **production C# game port** lives **outside** this project; this repo lays **groundwork + contracts**, not full cross-game parity. See `spec.md` → **Goals**.

## Preconditions

- Windows maintainer environment per **Toolchain-Readme** (MSYS2 MinGW64, SDL baseline).
- Builds produce `sopwith3` / test binaries needed for replay and parity scripts.
- For **repeatability**, compare **two C++ runs** on the **same machine** (same inputs → same artifact bytes).

## 1. Replay library unit tests *(not golden tapes)*

`sopwith3/scripts/replay/run-tests.ps1` builds and runs **C++ tests** for replay parsing, artifact layout, compare helpers, etc. It does **not** start **`sopwith3.exe`** or replay **golden binary tapes**—use §1b for that.

```powershell
cd sopwith3
.\scripts\replay\run-tests.ps1
```

Fix compile/link prerequisites per script comments if object files are missing.

### 1b. Golden tapes — engine playback *(Phase 2B fixtures)*

Normative single-player tapes:

| Tape | Role |
|------|------|
| **`bomb.tape`** | **Quick smoke** — explosion / blast-related paths |
| **`bird.tape`** | Flock / object-order-sensitive paths |
| **`computer.tape`** | Vs-computer AI paths |
| **`full.tape`** | Broad coverage |

**`run-tests.ps1` does not** run engine playback on these files. Use **`run-golden-tapes.ps1`** (`sopwith3/scripts/replay/`):

- Run with **no arguments** to print usage.
- **`-All`** runs all four tapes (missing `.tape` files are skipped per stem). **`computer`** playback uses **`-c -i -q`** (vs computer); **bomb**, **bird**, **full** use **`-s -i -q`**.
- **`-Single <bomb|bird|computer|full>`** runs one fixture with the same rules.

```powershell
cd sopwith3
.\scripts\replay\run-golden-tapes.ps1                    # prints help
.\scripts\replay\run-golden-tapes.ps1 -All               # all four (cwd = tape dir unless -TapeDirectory)
.\scripts\replay\run-golden-tapes.ps1 -Single bomb
.\scripts\replay\run-golden-tapes.ps1 -All -TapeDirectory <folder_with_tapes>
# Full playbacks can take a long time.
```

If a run seems stuck, check whether the current **`basename.<n>.sidecar`** file is **still growing** on disk (e.g. refresh size in Explorer or `Get-Item`). Growing size means frames are still being written—the run is progressing, not hung.

- **CLI / token rules**: `sopwith3/docs/replay-usage.md`
- **Fixture matrix / broader determinism workflow**: `specs/003-phase2b-determinism-prereqs/quickstart.md`
- **RNG harness tokens and matrices**: `tools/README.md`

Place `.tape` files where your `-v` token resolves (typically the working directory). For **FR-003** repeatability: two playbacks → compare raw **`basename.<n>.sidecar`** bytes (`specs/001-baseline-replay-verification/contracts/replay-verification-contract.md`).

## 2. Phase 2B RNG parity (arithmetic / stream contract)

```powershell
cd tools
.\run-rng-parity.ps1
```

Ensures C++ and C# harness outputs remain **byte-identical** for contract vectors (`specs/003-phase2b-determinism-prereqs/rng-core-contract.md`).

## 3. Replay artifact repeatability (manual or scripted)

1. **Automated**: `scripts/replay/run-golden-tapes.ps1` (§1b).
2. **Manual**: two playbacks, same tape and options → `Get-FileHash` or `replay-compare` on the two new sidecars (`docs/replay-usage.md`).

Details and host procedure: **`evidence-repeatability.md`**.

## 4. External C# game port *(out of scope for closing this repo feature)*

Full-game replay artifact comparison vs an **external** C# build is **not** required here. Optionally, keep **RNG harness** parity (§2) as long as those tools ship in-repo.

## 5. Where to read contracts

- **`specs/003-phase2b-determinism-prereqs/rng-core-contract.md`** — seed + arithmetic harness rules.
- **`specs/008-replay-deterministic-rng/contracts/simulation-determinism-rng-contract.md`** — engine integration / prohibited APIs.
- **`specs/001-baseline-replay-verification/contracts/replay-verification-contract.md`** — sidecar shape and comparison semantics (diagnostic ordering).

## 6. Evidence for merges *(log locations)*

Per constitution: attach **repeatability** proof (same input → same bytes on one machine) and note **migration slice** id when touching simulation RNG.

| Artifact | Path |
|----------|------|
| RNG parity baseline (stdout) | `specs/008-replay-deterministic-rng/evidence-baseline-rng-parity.txt` |
| Replay unit tests baseline | `specs/008-replay-deterministic-rng/evidence-baseline-replay-tests.txt` |
| Repeatability procedure / bomb gate | `specs/008-replay-deterministic-rng/evidence-repeatability.md` |
| Migration slices + validation summary | `specs/008-replay-deterministic-rng/evidence-migration-slices.md` |
| RNG inventory | `specs/008-replay-deterministic-rng/evidence-rng-inventory.md` |
