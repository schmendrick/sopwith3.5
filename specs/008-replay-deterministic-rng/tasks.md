# Tasks: Replay-Deterministic RNG Parity

**Input**: Design documents from `/specs/008-replay-deterministic-rng/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/simulation-determinism-rng-contract.md`, `quickstart.md`

**Tests / verification layers**:

1. **`sopwith3/scripts/replay/run-tests.ps1`** — compiles and runs **C++ unit tests** for replay parser, contract helpers, compare utilities, etc. It does **not** launch the game executable or exercise **golden binary tapes**.
2. **`tools/run-rng-parity.ps1`** — C++ vs C# **RNG parity harness** stdout contract (tokens include `full`, `bomb`, `bird`, `computer`, …).
3. **Golden tape repeatability (FR-003)** — Phase 2B fixture set: **`bird.tape`**, **`bomb.tape`** (minimal quick smoke), **`computer.tape`**, **`full.tape`**. Two engine playback runs with the same tape → identical raw **`.sidecar`** bytes. **These tapes are not yet wired into `run-tests.ps1`** — address in **Phase 2b** below (document today; script integration via **T021**).

**Organization**: Tasks follow user stories US1 (P1), US2 (P1), US3 (P2). **Repository scope**: C++ groundwork + contracts + in-repo harnesses—not the external C# game port.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files / no ordering dependency)
- **[Story]**: `[US1]` … `[US3]` for user-story phases only

## Path Conventions

Primary code lives under **`sopwith3/src/`** (see `plan.md`). Scripts: **`sopwith3/scripts/replay/run-tests.ps1`** (unit tests only), **`tools/run-rng-parity.ps1`**, **`sopwith3/scripts/replay/run-golden-tapes.ps1`** (engine golden tapes — **T021**). Feature evidence under **`specs/008-replay-deterministic-rng/`**.

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Align on gates and capture baselines before code changes.

- [X] T001 Read `specs/008-replay-deterministic-rng/plan.md` and `specs/008-replay-deterministic-rng/spec.md` for FR-003 acceptance (C++ repeatability, optional harness parity only).
- [X] T002 [P] Run `tools/run-rng-parity.ps1` from repository root and save console output to `specs/008-replay-deterministic-rng/evidence-baseline-rng-parity.txt`.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Inventory all RNG surfaces and prove replay tests green **before** migration slices. **No user story implementation should start before this checkpoint.**

- [X] T003 Create `specs/008-replay-deterministic-rng/evidence-rng-inventory.md` documenting all matches from searching `sopwith3/src/**/*.cpp` and `sopwith3/src/**/*.h` for `rand(`, `srand`, `random_shuffle`, `#include <random>`, and related non-portable RNG APIs.
- [X] T004 Tag each row in `evidence-rng-inventory.md` as **In-scope simulation/replay**, **Deferred** (e.g., multiplayer-only), or **Resolved/N/A** with one-line rationale referencing FR-005/FR-006.
- [X] T005 Run `sopwith3/scripts/replay/run-tests.ps1` and save log to `specs/008-replay-deterministic-rng/evidence-baseline-replay-tests.txt`.

**Checkpoint**: Inventory exists; baseline RNG parity + replay **unit** tests captured.

---

## Phase 2b: Golden tape fixtures *(explicit gap — not in `run-tests.ps1` today)*

**Purpose**: Document the **four** Phase 2B golden tapes and add **repeatability automation** for at least **`bomb.tape`** (quick check); optional expansion to **`bird.tape`**, **`computer.tape`**, **`full.tape`**.

- [X] T020 Update `specs/008-replay-deterministic-rng/quickstart.md` with a **Golden tapes** subsection: list **`bird.tape`**, **`bomb.tape`** (recommended quick smoke), **`computer.tape`**, **`full.tape`**; clarify that **`run-tests.ps1` does not run engine playback** on these files; point to `specs/003-phase2b-determinism-prereqs/quickstart.md` / `tools/README.md` for token conventions.
- [X] T021 Add **`sopwith3/scripts/replay/run-golden-tapes.ps1`** **or** extend **`sopwith3/scripts/replay/run-tests.ps1`** to: locate built **`sopwith3.exe`**, run **two** playback passes per tape from a configurable directory, compare raw bytes of emitted **`basename.<n>.sidecar`** pairs (or successive runs per repeatability procedure); **minimum requirement**: default **`bomb.tape`** only; **SKIP** with clear message when exe or tapes missing. *(Implementer chooses invoke flags per `docs/replay-usage.md`.)*

**Checkpoint**: Readers and CI know how to smoke golden tapes; automation exists for **`bomb.tape`** at minimum.

---

## Phase 3: User Story 1 — Repeatable Replay Artifacts and Deterministic Simulation (Priority: P1) — MVP

**Goal**: **C++** emits **byte-for-byte repeatable** in-scope replay artifacts on the same machine for agreed inputs (spec US1, FR-003, SC-001).

**Independent Test**: Same replay inputs → run twice → raw artifact files identical (hash or binary compare).

- [X] T006 [US1] Refactor `sopwith3/src/sopwith.cpp` so replay-deterministic / playback paths initialize and advance **`randv`** only per portable policy (`specs/003-phase2b-determinism-prereqs/rng-core-contract.md`); remove any mixing of libc `srand`/`rand` on replay-visible modes per inventory.
- [X] T007 [P] [US1] Fix in-scope RNG usage in `sopwith3/src/plane.cpp`, `sopwith3/src/bomb.cpp`, and `sopwith3/src/target.cpp` per `evidence-rng-inventory.md` so explosion/branch randomness stays on the **`randv`** stream and contract order.
- [X] T008 [P] [US1] Verify and, if needed, fix `sopwith3/src/soundsys.cpp` so **SOUND_PRIORITY_PLANE_TROUBLED** selection uses only `randv` bits (no `rand()`).
- [X] T009 [US1] Align `sopwith3/src/object.cpp` **`randv`** legacy update and v2 explosion-type paths with documented consume/update order; resolve any inventory-flagged divergence from `rng-core-contract.md`.
- [X] T010 [US1] Produce `specs/008-replay-deterministic-rng/evidence-repeatability.md` documenting **two successive C++ runs** with identical inputs on one machine yielding **identical raw bytes** for agreed in-scope sidecars; **include at least `bomb.tape`** (quick) and, when feasible, the full set **`bird.tape`**, **`computer.tape`**, **`full.tape`** (exact CLI + paths recorded; align with **T020**/**T021**).

**Checkpoint**: US1 satisfied when repeatability evidence exists and FR-003 gate is met for catalog scenarios.

---

## Phase 4: User Story 2 — Incremental, Verifiable Migration (Priority: P1)

**Goal**: Land remaining surfaces in **bounded slices**; each slice passes `run-tests.ps1` + `run-rng-parity.ps1` and is documented for audit (SC-003).

**Independent Test**: After each slice, same verification scripts pass; `evidence-migration-slices.md` shows slice boundary and proof.

- [X] T011 [US2] Create `specs/008-replay-deterministic-rng/evidence-migration-slices.md` and define **Slice 1** scope (file list + hypothesis) from remaining **open** in-scope inventory rows.
- [X] T012 [US2] Implement **Slice 1** (code changes in identified paths under `sopwith3/src/`); append pass logs from `sopwith3/scripts/replay/run-tests.ps1` and `tools/run-rng-parity.ps1` to `evidence-migration-slices.md`.
- [X] T013 [US2] Implement **Slice 2** next bounded surface (e.g., additional cpp/h from inventory); re-run both scripts; update `evidence-migration-slices.md` and mark rows **Resolved** in `evidence-rng-inventory.md`.
- [X] T014 [US2] If `sopwith3/src/hawknl/network.h` or `sopwith3/src/libnet/network.h` **`random_shuffle`** is classified **in-scope**, replace with deterministic ordering keyed by portable state; if **deferred**, leave code but move justification to `evidence-deferred-rng.md` (coordinate with Phase 5).

**Checkpoint**: No open **in-scope** inventory rows without documented rationale; migration evidence complete.

---

## Phase 5: User Story 3 — Clear Scope Boundary for Deferred Randomness (Priority: P2)

**Goal**: Written **deferred** registry and promotion rule per SC-004 / FR-005.

**Independent Test**: Reader can tell what stays deferred until artifact-byte proof and how scope expands.

- [X] T015 [US3] Create `specs/008-replay-deterministic-rng/evidence-deferred-rng.md` listing deferred categories (e.g., multiplayer shuffle, cosmetic/audio-only) and **promotion** criterion (artifact-level proof of coupling to replay bytes).
- [X] T016 [US3] Add a short pointer in `specs/008-replay-deterministic-rng/contracts/simulation-determinism-rng-contract.md` §4 **Scope boundaries** linking to `evidence-deferred-rng.md`.

**Checkpoint**: Deferred randomness explicitly documented; contract cross-linked.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Maintainer-ready docs and final validation.

- [X] T017 [P] Refresh `specs/008-replay-deterministic-rng/quickstart.md` with final repeatability commands and log file locations from `evidence-repeatability.md` and `evidence-migration-slices.md`.
- [X] T018 [P] If `rng-core-contract.md` harness semantics or `sopwith3/tools/rng_parity_tool.cpp` outputs change, update `tools/csharp/RngParityHarness` (or sibling) so `tools/run-rng-parity.ps1` stays byte-green.
- [X] T019 Execute the full validation sequence in updated `quickstart.md` (replay tests + RNG parity + repeatability spot-check) and add a one-paragraph summary to `evidence-migration-slices.md` or `evidence-repeatability.md`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1** → **Phase 2** → **Phase 2b** (golden tapes doc + script) → **Phase 3 (US1)** → **Phase 4 (US2)** → **Phase 5 (US3)** → **Phase 6**
- **US2** depends on **US1** repeatability path being understood (inventory may parallelize fixes, but evidence should show US1 gate before declaring migration done).
- **US3** can proceed in parallel with late **US2** slices once deferred list is drafted (documentation-only), but finalize links after deferred content is stable.

### User Story Dependencies

- **US1**: Starts after Phase 2 checkpoint.
- **US2**: Builds on inventory + US1 fixes; slices are sequential within US2.
- **US3**: Can start after Phase 2 for drafting; finalize after US2 classification for `random_shuffle`.

### Parallel Opportunities

- **T002** parallel with **T001**
- **T007** parallel with **T008** after **T006** completes (shared `sopwith.cpp` seeding should be stable first—run **T006** before **T007**/**T008**)
- **T017** parallel with **T018**

---

## Parallel Example: User Story 1

After **T006** (`sopwith.cpp` seeding):

```text
T007 [US1] plane.cpp / bomb.cpp / target.cpp
T008 [US1] soundsys.cpp
```

---

## Implementation Strategy

### MVP First (User Story 1)

1. Complete Phase 1–2 (inventory + baselines).
2. Complete Phase 3 (US1) + **evidence-repeatability.md**.
3. Stop and validate: two-run byte identity for catalog scenarios.

### Incremental Delivery

1. Add US2 slices until inventory clean for in-scope rows.
2. Add US3 deferred registry + contract link.
3. Polish quickstart + final validation (Phase 6).

### MVP Scope Suggestion

**Minimum shippable groundwork**: Phase 2 + Phase 2b (**T020–T021**) + US1 core (**T003–T010**) with repeatable C++ artifacts, **golden-tape** procedure documented, and **`bomb.tape`** smoke automated when practicable.

---

## Notes

- Do **not** gate this feature on an **external C# game** binary; optional **RNG harness** parity only (`spec.md` Goals).
- Any change to **`rng-core-contract.md`** semantics must stay aligned with Phase 2B expectations—coordinate updates across `rng_parity_tool.cpp` and C# harness (**T018**).
