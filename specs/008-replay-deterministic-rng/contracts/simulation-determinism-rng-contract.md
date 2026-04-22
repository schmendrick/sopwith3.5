# Contract: Simulation Determinism RNG (Replay Parity Surface)

## Purpose

In **this repository**, replace implementation-defined C++ randomness on in-scope simulation/replay-deterministic paths with **explicit, documented rules** (seed, state, draw sequence, integer semantics) so behavior is **repeatable** in **C++** and **could** be mirrored **bit-accurately** by an **external** program that implements the same spec (**e.g.** a future C# game port—**not delivered or required here**).

**Verification here**: repeatable **same-machine raw-byte** replay artifacts from the **C++** baseline plus existing **in-repo parity harness** contracts where applicable—not mandatory full-game C++ vs external-port comparison.

See `specs/008-replay-deterministic-rng/spec.md` (**Goals** section).

**Normative arithmetic and harness vectors** remain in **`specs/003-phase2b-determinism-prereqs/rng-core-contract.md`** — this contract adds **engine integration rules** without changing those formulas.

## 1) Authoritative stream

- **Canonical state** is the simulation **`randv`** (`short`), with seeding and legacy update semantics as in **rng-core-contract** and **`object.cpp`** explosion handling.
- **No parallel primary stream** may affect replay-visible outcomes (e.g., separate `rand()` sequence interleaved with `randv` advances on in-scope paths).

## 2) Prohibited on in-scope paths

Unless isolated such that outputs **cannot** reach in-scope replay artifacts:

- **`rand()` / `srand()` / `random()`** from C/POSIX `<cstdlib>` when used for **non-deterministic** sequences across platforms.
- **`std::random_device`** and implementation-defined `<random>` engines for simulation decisions.
- **`std::random_shuffle`** and similar **unspecified-order** APIs where the implementation’s choice is not defined in a port-matched spec.

## 3) Allowed patterns

- **Deterministic functions of `randv`** and fixed-width integer ops as documented (including v2 explosion-type derivation without mutating `randv` where applicable).
- **Explicit portable substitute** for any removed API (e.g., deterministic permutation keyed off `randv` or stable sort) **documented in the migration slice** and covered by tests.
- **Deferred sources** listed in feature **deferred registry** until **promotion_trigger** (artifact byte proof) is met.

## 4) Scope boundaries

- **In scope**: Code that can change **logical simulation** or **replay sidecar / agreed artifact bytes** for single-player baseline replay.
- **Deferred by default**: Presentation-only effects, purely cosmetic variation, and **multiplayer networking** paths that do not affect single-player replay artifacts — until proven otherwise.

**Deferred registry**: Enumerated categories and promotion rules live in [`../evidence-deferred-rng.md`](../evidence-deferred-rng.md).

## 5) Verification expectations

- **Regression**: Existing Phase 2B RNG parity harnesses remain valid references for arithmetic identity.
- **Integration**: Replay artifact repeatability tests and agreed raw-byte compares on **one host** between baseline and port binaries.

## 6) Change control

Any change to seed derivation, `randv` update order, or explosion-branch draw rules that affects parity MUST:

1. Update **`rng-core-contract.md`** if harness parity definitions change, **or**
2. Be confined to implementation paths **not** covered by harnesses only with **explicit** replay fixture evidence and documentation.
