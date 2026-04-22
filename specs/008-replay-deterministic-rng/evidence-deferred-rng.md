# Deferred randomness registry

**Feature**: `008-replay-deterministic-rng`  
**Related**: FR-005, SC-004, `contracts/simulation-determinism-rng-contract.md` §4.

## Categories (current)

| Category | Examples in tree | Rationale |
|----------|------------------|-----------|
| **Multiplayer connection ordering** | `random_shuffle` in `hawknl/network.h`, `libnet/network.h` (server assigns player slots) | Affects networked join order only; single-player replay baseline and sidecars do not depend on this path until proven otherwise. |
| **Network sync fields** | `send_receive->add(randv)` in same headers | Session negotiation / sync — outside canonical single-player tape replay artifacts. |

## Promotion criterion (SC-004)

A deferred category moves **in-scope** when there is **artifact-level proof**: two runs that should match produce **different raw bytes** in an agreed in-scope sidecar (or trace), and bisection shows the deferred source participates in that diff. Record the finding in `evidence-migration-slices.md` and schedule a bounded slice with deterministic replacement (e.g., stable ordering keyed off portable state).

## Non-goals (unless promoted)

- Presentation-only or cosmetic variation with no replay bytes.
- Audio paths that do not affect sidecar rows (troubled-plane tone selection already uses `randv` where it touches simulation state).
