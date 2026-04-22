# Feature Specification: Replay-Deterministic RNG Parity

**Feature Branch**: `008-replay-deterministic-rng`  
**Created**: 2026-04-23  
**Status**: Draft  
**Input**: User description: "Deterministic RNG for replay parity across C++ and C# port: Remove or isolate C++ libc random (`rand`, `random`, non-deterministic shuffle) from simulation and replay-deterministic paths so seeding and random draws match what the C# port must implement; replay outputs (sidecars / replay artifacts) stay byte-for-byte comparable for the same inputs. at first scope is simulation + replay-deterministic code only — defer audio, cosmetics, or other non-replay-visible randomness unless proven to affect replay bytes. Incremental migration (not global one-shot replace). Align with Phase 2B determinism intent (portable deterministic RNG for baseline simulation path). Follow with plan and tasks after spec is approved."

## Goals *(product intent vs verification)*

**North-star (cross-project)**: A **future external C# game port** (not maintained in this repository) should be able to reproduce **the same** single-player simulation decisions as this **C++ baseline**, using the **same documented RNG policy**.

**Scope of *this* repository / this feature**: **Groundwork only**—primarily **C++** simulation and replay-deterministic paths, plus **written contracts** and **in-repo verification** (replay tests, repeatability, existing **small C# parity harnesses** such as Phase 2B RNG arithmetic—**not** the full game port). **Delivering, integrating, or byte-matching against the production C# game is explicitly out of scope here.**

**Means (in-repo C++)**: On in-scope paths, **replace or remove** non-portable / implementation-defined randomness in **C++** (e.g., `rand`, `srand`, unspecified `std::random_*` behavior, implementation-defined `shuffle`) with **one portable policy**: explicit rules for state, seeding, **sequence of draws**, and **integer semantics** that are **written down** (starting from Phase 2B / `randv` contracts) so that policy can later be **implemented identically** in an external C# port—without relying on libc behavior; the port **follows the spec**, it is **not** a milestone owned by this repo.

**Verification (what this project actually gates on)**: **Same-machine** runs of the **C++** baseline must yield **repeatable raw-byte** in-scope replay artifacts for agreed scenarios (same inputs → same bytes across runs). **Optional**: keep **in-repo harness** checks (e.g., C++ vs C# **RNG parity tool** stdout) where they already exist as **contract arithmetic** tests—not as a stand-in for shipping the external game. **Full-game C++ vs external C# sidecar comparison is not required to complete this feature.**

## Clarifications

### Session 2026-04-23

- Q: How should “identical replay outputs” be judged for this feature? → A: Raw on-disk contents of each in-scope replay artifact file MUST match byte-for-byte between baseline and port (Option A — no reliance on semantic comparison alone).
- Q: How should text replay artifacts be specified so raw-byte parity is achievable across machines? → A: **Same-machine** validation is sufficient: baseline and port runs compared on one host meet acceptance; identical raw bytes across different machines or OSes are **not** required.
- Q: Is the production **C# game port** part of this repository’s deliverable for this feature? → A: **No**—this work is **C++ groundwork + contracts + in-repo checks**; the external C# port is **out of project scope** here (see **Goals**).

**Scope note**: Earlier clarification answers used “baseline vs port” wording for acceptance; **`Goals` and `FR-003`** define **this repo’s** gate as **repeatable C++ artifacts** plus policy. Mandatory **full-game byte comparison against an external C# build** is **not** required to ship this groundwork.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Repeatable Replay Artifacts and Deterministic Simulation (Priority: P1)

As a maintainer working **in this repository**, I can run the same replay inputs through the **C++ baseline** **on one machine** and get **simulation-driven replay outputs** (sidecars and other agreed artifacts) that are **byte-for-byte repeatable** when randomness affects those outputs—so nondeterministic RNG plumbing is eliminated and future external ports have a stable specification to follow.

**Why this priority**: Repeatable artifact bytes **in C++** prove the simulation stream is pinned to portable rules; that is the **direct** deliverable of this repo. Cross-language **game** parity is a **later** concern for the **external** C# port project.

**Independent Test**: For a fixed set of documented replay inputs, run the **C++** baseline twice on the **same machine** and compare raw artifact bytes without normalization; they MUST match; mismatches indicate nondeterminism still tied to banned sources or ordering.

**Acceptance Scenarios**:

1. **Given** a replay input set that exercises simulation randomness, **When** replay is executed twice under parity conditions **on the same machine**, **Then** emitted in-scope replay artifacts match exactly byte-for-byte between those **two C++ runs**.
2. **Given** identical seeds and deterministic draw order on the portable baseline path, **When** simulation advances, **Then** no hidden source of variability remains on replay-visible paths solely due to platform or standard-library random facilities.

---

### User Story 2 - Incremental, Verifiable Migration (Priority: P1)

As a maintainer, I can migrate randomness usage in small, reviewable steps—each step retaining or improving parity checks—rather than replacing all random usage at once, so risk stays bounded and regressions are localized.

**Why this priority**: The codebase size and coupling make a single sweeping change unsafe; incremental migration matches delivery reality.

**Independent Test**: After each migration slice merges, existing parity checks pass and any new slice-specific checks cover the migrated surface.

**Acceptance Scenarios**:

1. **Given** a defined migration slice (e.g., a subsystem or call chain), **When** that slice is switched to the portable deterministic approach, **Then** parity verification for that slice passes and unrelated areas remain unchanged in behavior within scope.
2. **Given** a regression in a migrated slice, **When** parity checks run, **Then** failure localizes to the slice without ambiguous attribution across the whole codebase.

---

### User Story 3 - Clear Scope Boundary for Deferred Randomness (Priority: P2)

As a maintainer, I know which domains (e.g., presentation-only or non-replay-visible effects) still use deferred randomness and under what condition they would enter scope, so effort focuses on replay-visible simulation first.

**Why this priority**: Prevents scope creep while leaving a documented path if deferred sources affect replay bytes.

**Independent Test**: Documentation lists deferred categories and the criterion for pulling a category into scope; replay parity checks do not require resolving deferred categories unless evidence shows replay bytes depend on them.

**Acceptance Scenarios**:

1. **Given** audio, cosmetic, or other categorically deferred randomness, **When** parity review proceeds, **Then** those categories are explicitly out of scope unless a recorded proof links them to replay artifact bytes.
2. **Given** new evidence that a deferred source affects replay outputs, **When** scope is updated, **Then** that source is scheduled as a targeted migration slice with parity acceptance criteria.

---

### Edge Cases

- Replay inputs that historically depended on unspecified ordering of containers or shuffle—migration must preserve defined draw order consistent with the portable baseline path.
- **Same-machine check**: Raw-byte **repeatability** for **C++** on a **single** host is required; byte-for-byte equality of artifacts across **different** machines or OS installs is **not** required for this feature’s acceptance (may still be pursued separately).
- On a **given** host, replay artifact bytes for the same logical inputs must not vary between runs solely because of implementation-defined random facilities on replay-visible paths.
- **SESSION headers, timestamps, schema labels, encoding, and line endings** on that host must be deterministic enough that **successive C++ runs** yield raw-byte parity there; non-deterministic metadata in emitted files violates acceptance unless explicitly excluded from in-scope artifacts by written agreement.
- Partial migration: some modules on portable RNG while others remain legacy only if parity harnesses still pass and replay bytes remain stable for in-scope scenarios.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: For simulation logic and replay-deterministic code paths, the **C++** product MUST NOT depend on standard-library or platform random facilities whose outputs or sequencing are **not** fully specified for bit-accurate reproduction in another language. Where randomness is needed, it MUST flow from **documented portable rules** (not ad hoc `rand()`-style sources) so an **external** C# implementation **could** mirror the **same algorithm, order of operations, and integer widths** without guessing platform behavior.
- **FR-002**: Seeding and every random draw that influences replay-visible outcomes MUST follow the **same** portable deterministic rules as the Phase 2B baseline simulation path (single coherent source of randomness semantics), including **explicit** update and consume order—so any future port implementing those rules gets **equivalent** draws—not merely statistically similar behavior.
- **FR-003**: **Repository acceptance**: For identical replay inputs and parity conditions on the **same machine**, the **C++** baseline MUST emit **repeatable** in-scope replay artifact files: **two** runs with the same inputs produce **byte-for-byte identical** raw file contents (e.g., hashing or binary diff). **Out of scope for closing this feature**: mandatory byte comparison against a **production C# game build** (that port is **not** part of this project). **In-repo optional checks**: Where **small C# parity harnesses** already exist (e.g., RNG arithmetic tools), maintaining **byte-identical harness output** vs C++ remains a **contract regression** gate for those tools only, not a substitute for full-game port work.
- **FR-004**: Migration MUST proceed incrementally: each change set addresses a bounded surface, maintains or improves determinism checks, and does not require a single monolithic replacement of all random usage before value is delivered.
- **FR-005**: Categories such as audio-only, cosmetic-only, or other non-replay-visible randomness MUST remain out of scope until evidence demonstrates that they affect bytes of replay artifacts; such evidence MUST trigger a scoped follow-up rather than silent inclusion.
- **FR-006**: Where legacy random usage is identified on in-scope paths, it MUST be removed, routed through the portable deterministic mechanism, or isolated so it cannot affect replay-visible outputs for parity scenarios.

### Key Entities

- **Replay input**: The inputs required to reproduce a run under the project’s replay workflow (including logical tape or token and any agreed environmental parity constraints).
- **Parity execution context (raw bytes)**: For FR-003 repeatability, successive **C++** runs on the **same host** are compared so encoding, line endings, and OS-local emission behavior are held constant; any **harness-vs-harness** compare uses the same rule on one machine.
- **Replay artifact**: Files or binary streams emitted during replay that are used for parity comparison (e.g., sidecars); exact membership follows the project’s replay verification agreement.
- **Portable deterministic RNG policy**: The rules for seed derivation, draw order, and integer semantics that **this C++ codebase** follows and that an **external** port is expected to mirror (aligned with Phase 2B determinism intent).
- **Migration slice**: A deliberately bounded set of code paths or subsystems migrated in one increment with its own parity acceptance.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: For an agreed catalog of replay scenarios that stress simulation randomness, **repeat C++ runs on the same machine** yield **100% raw-byte identical** in-scope replay artifact files (same length and same byte sequence end-to-end).
- **SC-002**: Parity failures attributable to randomness on in-scope paths are reproducible: the same inputs produce the same mismatch signature on repeated runs (no intermittent drift from non-deterministic sources).
- **SC-003**: Each merged migration increment documents which surfaces moved under the portable deterministic policy and shows passing parity checks for those surfaces (maintainers can audit scope growth over time).
- **SC-004**: Deferred randomness categories have a written exclusion rule; expanding scope requires an explicit artifact-level justification (observed byte difference or proven coupling), not assumption alone.

## Assumptions

- The project already defines or will define which outputs count as replay artifacts for parity; this feature applies to those agreed artifacts, not an open-ended audit of every file the engine might write.
- Raw-byte repeatability is evaluated **per host**: on that host, successive **C++** runs emit **identical file bytes** for in-scope artifacts; cross-machine standardization is **not** required for this feature’s acceptance.
- The **future external C# game port** is expected to follow the portable deterministic RNG policy documented here rather than legacy libc behavior; **implementing that port is not part of this repository’s scope** for this feature.
- “Replay-deterministic code paths” means code whose execution affects replay artifact bytes for in-scope scenarios; identification may use existing traces, harnesses, or parity tooling from prior phases.
- Incremental migration may temporarily retain legacy random in out-of-scope modules without violating this spec, provided in-scope replay bytes remain stable and parity gates pass.
