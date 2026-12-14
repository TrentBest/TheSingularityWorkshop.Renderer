# Observer-to-frame bucket provenance contract

**Status: design proposal — not a public API and not yet implemented.** This document records the consumer contract to validate before adding types or changing constructors. It responds to the incremental bucketed-image consumer requirements in Renderer issue #29 and Visualize issue #63.

## Problem

The current pipeline has two useful but disconnected outputs:

- `ObserverRepresentationCoordinator.Evaluate` selects an Event Horizon, resolves one named bucket, advances that bucket's FSM representation, and returns a refresh ticket or a valid-cache-reuse result.
- `RenderFrame` is an immutable ordered command snapshot with optional authoritative source identity/revision and retained-image references. Each command can preserve semantic entity and part identity.

A consumer receiving only `RenderFrame` cannot recover which observer evaluation produced it, which Event Horizon and bucket classified its work, which membership revision was used, or whether the bucket was refreshed, reused, invalidated, or still pending. Inferring those facts from `RendererRepresentation`, command order, or a human-readable horizon name is unsafe.

## Ownership constraints

- The Experience/host owns authoritative source state, observer identity and revision, coordinate identity, camera/view inputs, and preparation lifecycle.
- Renderer owns observer-relative policy, Event Horizon and bucket classification, cadence/invalidation decisions, and immutable renderer-neutral provenance.
- FSM_API / host owns processing groups, dependencies, execution, retries, and preparation.
- Visualize owns geometry/material/image realization, retained-output caching, resource residency, and backend execution.
- StoryBuilder owns authored beats, narrative progression, and the Pages experience.

Renderer must not depend on Visualize, GUI, GUI.SVG, WPF, browser APIs, Unity, FSM_COS, or a graphics API. This contract carries no pixels, GPU handles, panel layout, shader/material semantics, or resource lifetime.

## Proposed shape: one frame plus bucket records

Prefer a companion immutable batch/envelope over adding presentation and scheduling metadata directly to every draw command:

1. **Frame reference:** one immutable `RenderFrame` carrying the shared source identity/revision and ordered commands. The batch must not copy or duplicate command payloads.
2. **Observer provenance:** stable opaque observer ID and monotonic observer revision. Multiple observers over the same source revision produce separate batches; no shared mutable observer cache is implied.
3. **Horizon provenance:** stable opaque Event Horizon ID, distinct from its descriptive name. Names may change for documentation; IDs are the correlation key.
4. **Bucket provenance:** stable opaque bucket ID plus the domain/bucket name, scoped to its horizon. The ID is the correlation key; the name remains inspectable.
5. **Membership provenance:** the exact bucket membership revision used for the evaluation. This is distinct from the authoritative source revision and from the observer revision.
6. **Work disposition:** a closed, documented value distinguishing at least refresh-required, valid-reuse, invalidated, and pending-preparation. It is an immutable evaluation result, not a live bucket reference or mutable refresh ticket. A completed frame must not claim a refresh is committed merely because a ticket was issued.
7. **Command association:** each bucket record identifies its commands through immutable indices/ranges into the shared frame. These are frame-local addressing only, never semantic identity. The commands' stable entity/part IDs remain the semantic identity. Define whether commands may be unassigned or belong to more than one bucket before implementation; default expectation is one bucket owner per command in a batch.

A frame may contain multiple bucket records under one observer/source envelope. This preserves shared source data and avoids repeating source provenance on every command. If the implementation cannot guarantee one authoritative observer revision for all records in a batch, the batch must be split rather than silently mixing observer evaluations.

## Required invariants

- All records in a batch refer to the same frame source ID/revision and observer ID/revision.
- Horizon ID and bucket ID are nonblank opaque identities; display names are nonblank but are never parsed for behavior.
- Each bucket's membership revision is non-negative and is not conflated with source revision.
- Command indices are in range, immutable after construction, and deterministic. Overlap/omission rules are explicit and tested.
- A stale source, observer, or membership result cannot be promoted as current merely because its commands are structurally valid.
- A valid-reuse disposition means the producer has verified the cached output against the current source, observer, and membership revisions. Renderer reports that decision; Visualize still owns cache contents and realization.
- A refresh-required disposition means new preparation is required; it does not mean preparation succeeded.
- Pending work cannot overwrite a newer generation. Ticket/generation identity remains host/coordinator lifecycle data unless a separate immutable correlation token is explicitly required.
- Empty command sets remain valid when intentionally produced. Empty output is not proof of successful source acquisition or completeness.
- No-feasible-candidate and stale-observer/source outcomes remain explicit; policy composition must not silently fall back to an incompatible horizon cadence or lower-than-required fidelity.

## Policy composition gate

The distance-based `ObserverRepresentationPolicy` and the multidimensional `DeterministicRepresentationPolicy` are both implemented and separately tested. Their composition is not implemented. Before connecting them to the coordinator, specify and test:

- how candidate ranking is constrained by the distance-selected horizon and its available buckets;
- how component-wise minimum fidelity is preserved;
- what happens when no candidate satisfies all required dimensions and independent resource budgets;
- how interaction/hazard intent can promote detail without selecting an incompatible bucket cadence;
- how hysteresis applies to the baseline while correctness floors may promote immediately;
- how stale source/observer inputs are rejected before FSM refresh/reuse is reported.

Do not implement a second scheduler. The composed result must flow through the existing coordinator, bucket freshness/cadence, and FSM-backed refresh path.

## Acceptance tests before public API

1. Two observers evaluate one source revision and produce distinct observer provenance without cross-invalidating one another.
2. One observer batch carries multiple named buckets under one stable horizon identity without duplicating the frame/source snapshot.
3. Bucket membership changes after an evaluation; the old membership revision is marked invalid and cannot be published as current.
4. A valid cache reuse is distinguishable from refresh-required and pending preparation.
5. A stale source or observer result is rejected; a late completion cannot replace a newer generation.
6. A command is mapped to the correct bucket while its stable entity/part identity survives ordering changes.
7. Empty bucket output and an intentionally empty frame remain distinguishable from missing, cancelled, partial, or failed preparation.
8. Policy composition covers minimum-fidelity floors, independent budgets, no-feasible-candidate behavior, hysteresis, and compatible horizon/bucket cadence.
9. Existing `RenderFrame` constructors remain source-compatible unless a separately justified breaking change is approved.
10. Tests and XML docs prove the new contract without introducing upward dependencies.

## Consumer and narrative proof

Visualize should consume the immutable batch as data and decide how each bucket is assembled and cached; it must not reconstruct Renderer classifications from command order. StoryBuilder's observatory can expose two observers looking at one authoritative source revision, then show one bucket refreshing while another is validly reused. Until the batch contract is implemented, the experience must continue to show horizon/bucket decisions from coordinator traces and describe `RenderFrame` only as the source-provenanced command snapshot.

## References

- [Renderer issue #29](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/29)
- [Visualize bucketed image assembly](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/blob/development/docs/BUCKETED_IMAGE_ASSEMBLY.md)
- [Visualize issue #63](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/63)
- [Renderer presentation handoff](PRESENTATION_HANDOFF.md)
- [Renderer implementation roadmap](IMPLEMENTATION_ROADMAP.md)
