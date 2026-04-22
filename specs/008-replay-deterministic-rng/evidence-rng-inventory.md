# RNG surface inventory — `sopwith3/src`

**Scan date**: 2026-04-23  
**Patterns**: `rand(`, `srand`, `random_shuffle`, `#include <random>`, `randv`, related APIs.

## Summary

| Pattern | Hits (excluding comments) | Notes |
|---------|----------------------------|--------|
| `rand(` / `srand(` | **0** call sites | Only comment reference in `soundsys.cpp` (implementation uses `randv`). |
| `random_shuffle` | **2** | `hawknl/network.h`, `libnet/network.h` — multiplayer server startup only. |
| `#include <random>` | **0** | — |
| `randv` (simulation stream) | **Multiple** | Canonical portable stream per Phase 2B contracts. |

---

## Row-level inventory

| ID | Location | Pattern / symbol | Classification | Rationale |
|----|----------|------------------|----------------|-----------|
| R01 | `sopwith.cpp` | `randv`, `seed_from_replay_token`, playback header I/O | **In-scope simulation/replay** | FR-002/FR-003: token-derived seed and tape header seed for `-h`/`-v`; no libc RNG. |
| R02 | `sopwith.cpp` | `#include <cstdlib>` | **Resolved/N/A** | Used for `std::getenv` (`SOPWITH_FIXED_STEP`), not `rand`/`srand`. FR-006 satisfied for this include. |
| R03 | `sopwith.h` | `extern short randv` | **In-scope simulation/replay** | Global simulation RNG state. |
| R04 | `object.cpp` `createexplosion` | v2 path: local `randv1`; legacy path: updates `randv` | **In-scope simulation/replay** | Matches `rng-core-contract.md` §3–§4 legacy vs v2 split. |
| R05 | `plane.cpp` | `(randv&7)` explosion branches | **In-scope simulation/replay** | Uses shared `randv` stream only. |
| R06 | `bomb.cpp` | `(randv&7)` explosion branches | **In-scope simulation/replay** | Same as R05. |
| R07 | `target.cpp` | `(randv&7)` explosion branches | **In-scope simulation/replay** | Same as R05. |
| R08 | `soundsys.cpp` | `SOUND_PRIORITY_PLANE_TROUBLED`: `(randv&1)` | **In-scope simulation/replay** | FR-006: no `rand()`; bits from `randv` only. |
| R09 | `hawknl/network.h` | `random_shuffle(positions…)` | **Deferred** | FR-005: multiplayer-only player order; not on single-player replay artifact path unless proven otherwise. |
| R10 | `libnet/network.h` | `random_shuffle(positions…)` | **Deferred** | Same as R09. |
| R11 | `hawknl/network.h` / `libnet/network.h` | `send_receive->add(randv)` | **Deferred** | Network sync context; not baseline single-player replay sidecar emission. |

---

## Tagging rules (FR-005 / FR-006)

- **In-scope simulation/replay**: Code can affect single-player replay sidecars or shares the canonical `randv` contract — must stay on portable rules.
- **Deferred**: Multiplayer / cosmetic / non-replay-visible until artifact-byte proof — see `evidence-deferred-rng.md`.
- **Resolved/N/A**: Include or symbol reviewed; no libc RNG on replay-visible paths.
