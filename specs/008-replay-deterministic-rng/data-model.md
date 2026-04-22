# Data Model: Replay-Deterministic RNG Parity

**Feature**: `008-replay-deterministic-rng`  
**Spec**: `spec.md`

## Entities

### Replay input

| Field | Description |
|-------|-------------|
| `token` / tape path | Logical replay identifier; normalized per `rng-core-contract` token rules for seed derivation |
| `tape_binary` | Canonical `*.tape` input where applicable |
| `playback_header_seed` | Optional `randv` read from recorded history when playing back |
| `environment_constraints` | Same-machine pairing, build flavor, flags that must match for repeatable **C++** runs under FR-003 |

**Relationships**: Drives **simulation RNG state** initialization before logical frames advance.

---

### Parity execution context (raw bytes)

| Field | Description |
|-------|-------------|
| `host_identity` | One machine runs **successive C++ builds** for repeatability acceptance |
| `artifact_paths` | Ordered list of in-scope files whose **full raw bytes** are compared run-to-run |
| `comparison_method` | Binary equality (hash or `fc`/Compare-File); no semantic normalization for FR-003 |

**Validation**: **Two C++ runs** with the same inputs produce **identical byte length and sequence** per artifact. Optional separate row: **harness** compare (C++ vs in-repo C# parity tool) for contract tests only.

---

### Simulation RNG state (`randv` stream)

| Field | Description |
|-------|-------------|
| `randv` | Signed 16-bit rolling state; updated per legacy rules in `object.cpp` for applicable explosion paths |
| `seed` | Derived from token or loaded from playback header / live `time(0)` only outside deterministic replay modes |
| `draw_semantics` | Documented consume order: any branch that branches on randomness must draw from this stream or derived formulas in `rng-core-contract` |

**Relationships**: **Many gameplay decisions** (explosion paths, troubled sound bit, etc.) **read** `randv` or expressions over it — order of evaluation matters for parity.

---

### Replay artifact

| Field | Description |
|-------|-------------|
| `path` | e.g. `basename.n.sidecar` per replay verification baseline contract |
| `encoding` | UTF-8 text with agreed row grammar |
| `membership` | Declared in project replay verification agreement — only these files are FR-003 targets |

**Relationships**: Produced by replay/simulation pipeline; compared in **parity execution context**.

---

### Migration slice

| Field | Description |
|-------|-------------|
| `id` | Short label (e.g., `shuffle-network-deferred`, `soundsys-verify`) |
| `code_paths` | Files/functions touched |
| `verification` | Commands/tests that must pass post-merge (replay tests, RNG parity, etc.) |
| `status` | Planned / merged |

---

### Deferred randomness source (registry)

| Field | Description |
|-------|-------------|
| `category` | e.g. `network_shuffle`, `cosmetic`, `audio_only` |
| `rationale` | Why currently deferred |
| `promotion_trigger` | Proof that replay artifact bytes depend on this source |

## State transitions

- **Idle → Seeded**: On run start, `randv` initialized from token hash or playback header.
- **Seeded → Per-frame advances**: Game logic consumes/updates `randv` in documented order; no alternate RNG stream may interleave on in-scope paths.
- **Deferred → In-scope**: When evidence shows artifact bytes depend on a deferred source, create a new **migration slice** and update **deferred registry**.

## Rules (from spec)

- In-scope paths MUST NOT depend on non-portable libc RNG for replay-visible outcomes.
- Incremental slices MUST leave verification green or improve coverage without monolithic flag-day replacement.
