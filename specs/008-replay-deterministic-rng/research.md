# Research: Replay-Deterministic RNG Parity

**Feature**: `008-replay-deterministic-rng`  
**Date**: 2026-04-23

## 1. Canonical simulation RNG stream

**Decision**: Use the existing **`randv`** update and consumption rules as the **single** portable random stream for gameplay simulation tied to replay, with seed established from **normalized replay token** (`seed_from_replay_token`) or playback header per `sopwith.cpp`, matching **Phase 2B** `rng-core-contract.md` (legacy update step, v2 explosion-type path, FNV-style token seeding).

**Rationale**: Phase 2B already defines cross-language parity for harness verification; duplicating a second generator would fork semantics and break downstream port alignment with the documented policy.

**Alternatives considered**:

- Introduce `std::mt19937` everywhere — rejected: harder to match bit-for-bit in C# and diverges from locked harness contracts.
- Keep libc `rand()` but fix seed — rejected: libc sequence is platform-defined and not port-stable.

## 2. Libc / `<cstdlib>` `rand()` on replay-visible paths

**Decision**: **Eliminate or bypass** direct `rand()` / `srand()` on any path that can affect **replay artifact bytes** or **simulation decisions** compared in parity work; route decisions through **`randv`** or explicit deterministic formulas documented alongside `rng-core-contract.md`.

**Rationale**: Matches FR-001/FR-006 and Phase 0 memo findings; `soundsys.cpp` already documents moving troubled-plane selection off libc to `randv`.

**Alternatives considered**:

- Allow `rand()` only in debug — rejected: violates repeatability gates for merges touching those paths.

## 3. `random_shuffle` / non-deterministic ordering

**Decision**: **`std::random_shuffle`** in `hawknl/network.h` and `libnet/network.h` is **non-deterministic** across implementations. For **single-player replay baseline**, treat these call sites as **deferred** unless replay or sidecar generation is proven to depend on network ordering. When a migration slice pulls them in-scope, replace with **deterministic permutation** (e.g., stable sort by entity id + portable pseudo-shuffle from `randv` steps, or explicit iteration order contract).

**Rationale**: Spec defers non-replay-visible randomness; multiplayer shuffle does not affect canonical single-player tape replay unless coupled to shared state that surfaces in artifacts.

**Alternatives considered**:

- Immediately replace all shuffles — rejected: violates incremental migration; scope creep without evidence.

## 4. Acceptance: repeatability (this repo) vs external port

**Decision**: **Repository gate**: **same-machine** validation that **two C++ runs** with identical inputs yield **full-file raw-byte identical** in-scope replay artifacts (no nondeterministic RNG drift). **Not a gate**: mandatory comparison to a **production C# game** binary built outside this repository. **Optional**: preserve **in-repo C# RNG parity harness** stdout byte identity vs C++ as an **arithmetic regression** shell only.

**Rationale**: Matches explicit **groundwork-only** scope; constitution already treats production C# as separate.

**Alternatives considered**:

- Require full-game C++/C# artifact parity before merging — rejected: external port is **not** part of this project.

## 5. Relationship to existing harnesses

**Decision**: **`rng_parity_tool` / `RngParityHarness`**: narrow **stdout contract** regression (already in-repo). **`run-tests.ps1` / replay tests**: integration + **repeatability** of **C++** artifact emission. External full-game parity is outside this milestone.

**Rationale**: Constitution Principle II — artifacts remain canonical debug surface; harnesses are layered verification.

**Alternatives considered**:

- Single tool for all parity — rejected: existing phase splits reduce regression blast radius.
