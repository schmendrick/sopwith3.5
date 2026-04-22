# Quickstart: Replay-Deterministic RNG Parity

**Feature**: `008-replay-deterministic-rng`

**Intent**: Commands here support **in-repo verification**—primarily **repeatable C++ replay artifacts** and **existing** RNG parity harness checks (`tools/`). The **production C# game port** lives **outside** this project; this repo lays **groundwork + contracts**, not full cross-game parity. See `spec.md` → **Goals**.

## Preconditions

- Windows maintainer environment per **Toolchain-Readme** (MSYS2 MinGW64, SDL baseline).
- Builds produce `sopwith3` / test binaries needed for replay and parity scripts.
- For **repeatability**, compare **two C++ runs** on the **same machine** (same inputs → same artifact bytes).

## 1. Replay library unit tests *(not golden tapes)*

`sopwith3/scripts/replay/run-tests.ps1` builds and runs **C++ tests** for replay parsing, artifact layout, compare helpers, etc. It does **not** start **`sopwith3.exe`** or replay the **golden binary tapes** listed below—that automation is tracked as a **gap** in **`tasks.md`** (**T021**: `run-golden-tapes.ps1` or extend `run-tests.ps1`).

```powershell
# Typical: run from sopwith3 package root where scripts live
cd sopwith3
.\scripts\replay\run-tests.ps1
```

Fix compile/link prerequisites per script comments if object files are missing.

### Golden tapes (Phase 2B fixture set)

Normative single-player tapes for determinism / repeatability work (see also `specs/003-phase2b-determinism-prereqs/`):

| Tape | Role |
|------|------|
| **`bomb.tape`** | **Quick smoke** — explosion / blast-related paths |
| **`bird.tape`** | Flock / object-order-sensitive paths |
| **`computer.tape`** | Vs-computer AI paths |
| **`full.tape`** | Broad coverage |

Place tapes where your playback token resolves (same directory as **`sopwith3.exe`** or path your `-v` token uses). For **FR-003** repeatability: run **two** playbacks with the same tape and compare raw **`basename.<n>.sidecar`** bytes (see `specs/001-baseline-replay-verification/contracts/replay-verification-contract.md`).

## 2. Phase 2B RNG parity (arithmetic / stream contract)

Use the existing RNG parity runner (exact script path may vary — **`tools/run-rng-parity.ps1`** in repo root):

```powershell
cd tools
.\run-rng-parity.ps1
```

Ensures C++ and C# harness outputs remain **byte-identical** for contract vectors.

## 3. Replay artifact repeatability

Use project replay workflow (tape + sidecar emission) documented in **`docs/`** and **`specs/001-baseline-replay-verification/`**. After changes to RNG plumbing:

1. Generate sidecars twice from the **same** tape/token on the **same** machine.
2. Compare **raw bytes** (e.g., PowerShell `Get-FileHash` or binary diff).

## 4. External C# game port *(out of scope for closing this repo feature)*

Full-game replay artifact comparison vs an **external** C# build is **not** required here. Optionally, keep **RNG harness** parity (§2) as long as those tools ship in-repo.

## 5. Where to read contracts

- **`specs/003-phase2b-determinism-prereqs/rng-core-contract.md`** — seed + arithmetic harness rules.
- **`specs/008-replay-deterministic-rng/contracts/simulation-determinism-rng-contract.md`** — engine integration / prohibited APIs.
- **`specs/001-baseline-replay-verification/contracts/replay-verification-contract.md`** — sidecar shape and comparison semantics (diagnostic ordering).

## 6. Evidence for merges

Per constitution: attach **repeatability** proof (same input → same bytes on same machine) and note **migration slice** id when touching simulation RNG.
