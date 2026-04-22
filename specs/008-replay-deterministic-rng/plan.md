# Implementation Plan: Replay-Deterministic RNG Parity

**Branch**: `008-replay-deterministic-rng` | **Date**: 2026-04-23 | **Spec**: `specs/008-replay-deterministic-rng/spec.md`  
**Input**: Feature specification from `specs/008-replay-deterministic-rng/spec.md`

## Summary

**Outcome (this repository)**: **Groundwork**—pin **C++** simulation/replay RNG to **explicit portable rules** (Phase 2B `randv` / contracts) and ship **repeatable same-machine replay artifacts**, **documented policy**, and **in-repo verification** (replay tests; existing **small C# parity harnesses** such as RNG arithmetic **only where already present**—not the external game). **Out of scope here**: building or validating the **production C# game port** (separate project per constitution).

**Technical means**: In **C++**, remove or replace **non-portable** random sources (`rand`, `random`, implementation-defined `random_shuffle`, etc.) so **seeding and draws** follow the **single portable policy** in `specs/003-phase2b-determinism-prereqs/rng-core-contract.md`. **Proof of readiness**: incremental migration slices with **repeatability**: **two C++ runs**, same inputs → **identical raw-byte** in-scope artifacts on one machine (**no cross-OS requirement**). Downstream external port implements the **same documented rules**.

**North-star outside this repo**: An external C# game could mirror those rules later for gameplay parity—that is **not** this milestone’s ship gate.

## Technical Context

**Language/Version**: C++ (Sopwith 3.5 `sopwith3` sources, MSYS2 MinGW64), C# parity harnesses (`tools/csharp/*`, `net10.0`)  
**Primary Dependencies**: SDL 1.2 baseline build; existing replay sidecar pipeline (`replay_contract`, `replay_validate`, `replay_paths`); Phase 2B RNG parity tools (`rng_parity_tool`, `RngParityHarness`)  
**Storage**: UTF-8 sidecars and stdout parity artifacts under maintainer workflows; tape binaries per replay token normalization  
**Testing**: `sopwith3/scripts/replay/run-tests.ps1` (replay **library** unit tests only—does **not** drive golden **`*.tape`** playback); **`tools/run-rng-parity.ps1`**; golden tape repeatability (**`bird.tape`**, **`bomb.tape`** quick smoke, **`computer.tape`**, **`full.tape`**) — script integration pending per **`tasks.md`** Phase **2b**  
**Target Platform**: Windows 11 + MSYS2 (canonical maintainer path per constitution); same-machine **C++ repeatability** for artifact acceptance  
**Project Type**: native game/simulation codebase + CLI/test harnesses + managed parity tools in one repo  
**Performance Goals**: Parity and replay regression suites remain “routine local verification” time (no hard numeric SLA — avoid RNG refactor hot paths unnecessary allocation)  
**Constraints**: Incremental merges only; defer audio/cosmetics unless proven to touch replay artifact bytes; preserve gameplay baseline while changing RNG plumbing (Principle I)  
**Scale/Scope**: Simulation + replay-deterministic paths first; network `random_shuffle` and other multiplayer-only surfaces **classified** and typically **deferred** until tied to replay bytes (see `research.md`)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **Principle I — Preserve gameplay baseline while hardening determinism**: PASS — intent is plumbing isolation and portable draws, not gameplay redesign; each slice validated before broad refactors.
- **Principle II — Replay artifacts and diagnostics are canonical**: PASS — acceptance remains tied to machine-diffable sidecars/parity outputs; first-divergence tooling remains applicable.
- **Principle III — Verification gates and reproducible evidence**: PASS — every migration slice requires repeatable runs and parity/replay checks; RNG/replay logic changes must carry evidence per merge policy.
- **Principle IV — Stable identity, ordering, and logical-frame contracts**: PASS — shuffle/order migrations must specify **deterministic ordering** replacing unspecified `random_shuffle` where in scope.
- **Principle V — Scope discipline**: PASS — C# port stays separate production code per repo rules; this work hardens shared **policy** for parity; single-player replay remains the baseline target; out-of-scope randomness explicitly listed.

No complexity exceptions required.

## Project Structure

### Documentation (this feature)

```text
specs/008-replay-deterministic-rng/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── simulation-determinism-rng-contract.md
└── tasks.md                 # created by /speckit.tasks (not created here)
```

### Source Code (repository root)

```text
sopwith3/src/
├── sopwith.cpp              # replay token / seeding, playback header randv I/O
├── object.cpp               # canonical randv update + v2 explosion-type path
├── plane.cpp, bomb.cpp, target.cpp  # randv consumers (explosion branches)
├── soundsys.cpp             # troubled-plane branch uses randv (not libc rand)
├── hawknl/network.h
├── libnet/network.h       # random_shuffle — classify vs replay scope
├── Makefile.msys2          # parity/replay targets as needed

sopwith3/tools/
├── rng_parity_tool.cpp     # Phase 2B RNG harness (contract reference)
└── gameplay_parity_tool.cpp   # optional cross-check where gameplay decisions overlap

tools/
├── run-rng-parity.ps1
├── csharp/RngParityHarness/
└── (replay/compare scripts per docs)

sopwith3/scripts/replay/
└── run-tests.ps1           # replay artifact / contract tests

specs/003-phase2b-determinism-prereqs/
└── rng-core-contract.md    # authoritative portable RNG arithmetic + seed derivation
```

**Structure Decision**: Changes concentrate in `sopwith3/src` simulation/replay call graph; parity harnesses provide cross-language checks without replacing production `sopwith3.exe` parity tools wholesale.

## Phase 0 — Research Outcome

Captured in `specs/008-replay-deterministic-rng/research.md`.

Key outcomes:

- Treat **`randv`** plus **token-derived seed** (`seed_from_replay_token` in `sopwith.cpp`) as the **canonical stream** for simulation-visible randomness; extend Phase 2B contracts rather than inventing parallel generators.
- **`random_shuffle`** in networking headers is **high risk** for determinism but **likely out of scope** for single-player replay unless networking participates in replay artifact bytes — handle via classification + deterministic substitute if pulled in-scope.
- **Same-machine raw bytes** imply SESSION/metadata emission must be stable on that host when comparing C++ vs port — coordinate with replay writer/session rules if timestamps remain volatile (document in tasks if contract change needed).

## Phase 1 — Design Outcome

| Artifact | Purpose |
|----------|---------|
| `data-model.md` | Entities: replay input, parity execution context, simulation RNG state, migration slice, deferred-source registry |
| `contracts/simulation-determinism-rng-contract.md` | Rules for allowed RNG surfaces on simulation/replay paths vs deferred buckets |
| `quickstart.md` | Same-machine replay + parity commands for validation |

Agent context pointer in `.cursor/rules/specify-rules.mdc` is updated to this feature plan.

## Phase 2 — Implementation Planning *(stop here for /speckit.plan)*

Implementation workstreams for `/speckit.tasks` (indicative, not final task order):

1. **Inventory**: Static search and call-graph notes for `rand`, `random`, `random_shuffle`, `<random>`, `srand` across `sopwith3/src`; tag each hit as simulation/replay-deterministic vs deferred (audio-only, network-only, etc.).
2. **Baseline policy**: Align all in-scope draws with `rng-core-contract.md` semantics; ensure seeding paths in `sopwith.cpp` never mix an unportable second stream on replay-visible runs.
3. **Incremental slices**: e.g., (a) explosion/sound branches already on `randv` — verify no stray libc; (b) replace or isolate remaining libc calls; (c) replace `random_shuffle` with deterministic permutation keyed by portable state **if** that code can affect replay-order or artifacts.
4. **Verification**: Extend or reuse `run-tests.ps1` / replay repeatability tests; keep `run-rng-parity.ps1` green; add slice-specific regression where a surface migrated.
5. **Evidence**: Document deferred categories and “promotion to scope” criterion (artifact byte proof) per SC-004.
6. **Downstream policy**: Keep **documented** integer-width and update rules current for an **external** port author; keep **in-repo RNG parity harness** contracts green where those tools ship—**without** requiring the external C# game in this repo.

## Post-design Constitution Re-check

| Principle | Result |
|-----------|--------|
| I | PASS |
| II | PASS |
| III | PASS |
| IV | PASS |
| V | PASS |

## Complexity Tracking

None.
