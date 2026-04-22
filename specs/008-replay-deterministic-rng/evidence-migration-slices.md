# Migration slices — replay-deterministic RNG

**Feature**: `008-replay-deterministic-rng`  
**Purpose**: Bounded changes with audit trail (`SC-003`). Each slice: replay unit tests + RNG parity harness green.

---

## Slice 1 — Simulation `randv` surfaces + replay seeding policy

**Hypothesis**: In-scope gameplay paths already route explosion / sound-branch randomness through **`randv`**; replay validation uses **token-derived seed** and tape header without libc `rand`/`srand`. Remaining work is **documentation + inventory**, not broad refactors.

**Files / scope**:

- `sopwith3/src/sopwith.cpp` — portable policy comment at `randv` initialization (replay vs live).
- `sopwith3/src/object.cpp`, `plane.cpp`, `bomb.cpp`, `target.cpp`, `soundsys.cpp` — verified against `evidence-rng-inventory.md` (no `rand()` call sites).

**Verification** (2026-04-23):

- `sopwith3/scripts/replay/run-tests.ps1` → log captured in `evidence-baseline-replay-tests.txt`
- `tools/run-rng-parity.ps1` → log captured in `evidence-baseline-rng-parity.txt`

---

## Slice 2 — Multiplayer `random_shuffle` classification

**Hypothesis**: `std::random_shuffle` in `hawknl/network.h` and `libnet/network.h` affects **multiplayer server slot assignment** only — **deferred** for single-player replay baseline until artifact-byte proof ties it to sidecars.

**Action**: Code unchanged; justification in `evidence-deferred-rng.md`. Inventory rows **R09–R11** remain **Deferred**.

**Verification**: same as Slice 1 (scripts unchanged by this classification).

---

## Final validation summary (2026-04-23)

Replay library tests, RNG parity harness, and golden-tape helper **`run-golden-tapes.ps1`** are the agreed gate stack. Feature **008** closes on **repeatable C++ sidecar bytes** for the same inputs on one machine (`FR-003`); optional C# **harness** parity stays a **contract regression** only (`tools/run-rng-parity.ps1`). Full golden playbacks can take **substantial wall-clock time** per run—plan for long sessions when validating `full.tape`.

**Closing spot-check**: `sopwith3/scripts/replay/run-tests.ps1` — 10 passed; `tools/run-rng-parity.ps1` — all tokens/steps passed. **`rng-core-contract.md` / `rng_parity_tool.cpp` semantics unchanged** — no C# harness edits required (`T018` N/A).
