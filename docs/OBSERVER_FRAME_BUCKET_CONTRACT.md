# Observer-to-frame bucket provenance contract

**Status: partially implemented foundations; immutable frame/bucket envelope remains a design proposal, not a public API.** Stable Event Horizon identity and per-index bucket membership revisions now exist. This document records the remaining consumer contract to validate before adding envelope types or changing constructors. It responds to the incremental bucketed-image consumer requirements in Renderer issue #29 and Visualize issue #63.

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

## Atomic publication authority: required design boundary

The multi-bucket acceptance operation cannot be implemented correctly by composing the existing per-index locks after the fact. Capturing index A and then index B is not one transaction: either index may change while the other is being captured, and rechecking both revisions still leaves a race between the final recheck and publication. A lock held by one membership index cannot prove freshness for another index, the authoritative source, or the observer.

The publication authority therefore belongs to the Experience/host, which already owns authoritative source state, observer revisions, and the preparation lifecycle. Before Renderer adds a public batch-acceptance API, the host contract must provide one serialized acceptance/commit boundary that:

1. Validates the frame's exact source identity, numeric revision, and optional source-native revision token against the authoritative source generation.
2. Validates the frame's observer identity and revision against the observer state used to cover the frame.
3. Validates every bucket record against the exact membership-index identity, horizon/bucket identity, and membership revision captured for that record.
4. Confirms every prepared output belongs to the still-current preparation attempt and that its disposition is publishable.
5. Makes the accepted batch visible as one publication decision, or rejects the whole batch without exposing a partially accepted result.

All mutations that can invalidate those generations must participate in the same host-owned serialization authority (or an equivalent source-owned lease/transaction protocol). If membership indexes remain independently mutable outside that authority, the host cannot honestly claim cross-index atomic publication. Renderer must not pretend otherwise by acquiring several private locks in an arbitrary order, by validating snapshots sequentially, or by invoking host callbacks while holding Renderer locks.

Renderer's role in this boundary is to provide immutable, structurally validated batch data and opaque generation tokens, plus narrow per-index freshness primitives where useful. It does not own the global commit lock, authoritative world/observer state, preparation scheduling, or publication side effects. The exact host transaction/lease API remains an integration design decision and must be demonstrated by concurrency tests before Renderer exposes a public batch-acceptance surface.

## Proposed shape: one frame plus bucket records

Prefer a companion immutable batch/envelope over adding presentation and scheduling metadata directly to every draw command:

1. **Frame reference:** one immutable `RenderFrame` carrying the shared source identity/revision and ordered commands. The batch must not copy or duplicate command payloads.
2. **Observer provenance:** stable opaque observer ID and monotonic observer revision. Multiple observers over the same source revision produce separate batches; no shared mutable observer cache is implied.
3. **Horizon provenance:** stable opaque Event Horizon ID, distinct from its descriptive name. Names may change for documentation; IDs are the correlation key.
4. **Bucket provenance:** stable opaque bucket ID plus the domain/bucket name, scoped to its horizon. The ID is the correlation key; the name remains inspectable.
5. **Membership provenance:** the exact bucket membership revision used for the evaluation. This is distinct from the authoritative source revision and from the observer revision.
6. **Work disposition and publication lifecycle:** use one closed disposition vocabulary with five mutually exclusive snapshots: `refresh-required`, `pending-preparation`, `refreshed`, `valid-reuse`, and `invalidated`. Their meanings are:
   - `refresh-required`: the coordinator issued a refresh ticket; no replacement output is committed.
   - `pending-preparation`: the host has accepted responsibility for that ticket and preparation is still in flight; this is host lifecycle state, not a claim that Renderer schedules work.
   - `refreshed`: preparation completed and the host successfully committed it through the bucket's current-generation completion gate (currently `TryCompleteRefresh`); only then may newly prepared commands be associated with this record.
   - `valid-reuse`: the bucket confirmed the cached representation is current and the consumer recorded reuse (currently `TryRecordReuse`); cached commands may be associated with this record.
   - `invalidated`: the ticket or prepared result lost its source, observer, or membership generation race and must not be published as current.
   
   A record with `refresh-required`, `pending-preparation`, or `invalidated` has no publishable command association. These states describe evaluation/preparation diagnostics, not valid frame content. A publishable frame batch contains only `refreshed` and/or `valid-reuse` bucket records. Ticket issuance alone is never `refreshed`; a pending or failed/cancelled preparation is never publishable. The disposition is an immutable snapshot, not a live bucket reference or mutable ticket.
7. **Command association:** each publishable bucket record identifies its commands through immutable indices/ranges into the shared frame. These are frame-local addressing only, never semantic identity. The commands' stable entity/part IDs remain the semantic identity. Every command in the batch frame belongs to exactly one bucket record: no unassigned commands and no overlapping ranges. An intentionally empty bucket is represented by a valid record with zero command indices. If one semantic part must appear in two independently cached buckets, the producer must model two distinct commands/parts explicitly; the batch must not silently duplicate one command across owners.

A frame may contain multiple bucket records under one observer/source envelope. This preserves shared source data and avoids repeating frame-wide provenance on every command. If the implementation cannot guarantee one authoritative observer revision for all records in a batch, the batch must be split rather than silently mixing observer evaluations. A batch is an atomic publication unit: every included bucket record must pass source, observer, and membership freshness checks before the batch is accepted. If one included record is stale, reject that batch; the host may assemble a new batch from still-valid outputs, but must not imply that omitted buckets were refreshed or that the partial batch is a complete world snapshot.

## Required invariants

- All records in a batch refer to the same frame source ID/revision and observer ID/revision.
- Horizon ID and bucket ID are nonblank opaque identities; display names are nonblank but are never parsed for behavior.
- Each bucket's membership revision is non-negative and is not conflated with source revision.
- Command indices are in range, immutable after construction, and deterministic. Every frame command is assigned to exactly one bucket record; overlaps and unassigned commands are rejected. A bucket may intentionally own zero commands.
- A stale source, observer, or membership result cannot be promoted as current merely because its commands are structurally valid.
- `valid-reuse` requires the current source, observer, and membership revisions to match the cached output and a successful consumer reuse signal; Visualize still owns cache contents and realization.
- `refreshed` is legal only after the bucket accepted the matching refresh generation; ticket issuance is only `refresh-required`, and host-owned in-flight work is `pending-preparation`.
- `invalidated` output is never publishable. A late completion cannot replace a newer generation. Ticket/generation identity remains host/coordinator lifecycle data unless a separate immutable correlation token is explicitly required.
- All included bucket records publish atomically against the same source and observer revisions. A stale included record rejects the batch; a host may rebuild a narrower batch but must not label it complete without an explicit completeness contract.
- Moving a member between buckets increments/invalidate both affected membership revisions. An intentionally empty bucket is valid only after successful preparation of that empty result; absent, cancelled, partial, or failed preparation is not equivalent to empty output.
- Empty command sets remain valid when intentionally produced. Empty output is not proof of successful source acquisition or completeness.
- No-feasible-candidate and stale-observer/source outcomes remain explicit; policy composition must not silently fall back to an incompatible horizon cadence or lower-than-required fidelity.

## Implemented provenance foundations

**Implemented and tested:** `EventHorizon.Id` and `EventHorizonBucket.Id` supply stable instance identities distinct from their descriptive names. `EventHorizonBucketMembershipIndex.GetMembershipRevision(bucket)` supplies a per-index, per-bucket monotonic membership revision: add/remove advances the affected bucket; move advances both source and destination; no-op operations leave revisions unchanged. These revisions are deliberately scoped to one membership index and are not source/observer revisions or the bucket's refresh invalidation generation.

**Also implemented and tested:** `EventHorizonBucketMembershipIndex.CaptureSnapshot(bucket)` captures the bucket's stable horizon/bucket identities, descriptive names, membership revision, and deterministically ordered member IDs under one index lock. The returned `EventHorizonBucketMembershipSnapshot` is immutable and remains stable after later membership changes. This closes the split-read race between separately asking for a revision and a member list within one index.

Focused evidence: `EventHorizonBucketMembershipIndexTests.cs` verifies independent revision progression, move behavior, no-op stability, distinct horizon IDs for equal names, and snapshot identity/revision/member consistency plus read-only stability after later mutations.

This membership snapshot is atomic only for one membership index and one bucket. The separate bucket-state snapshot is atomic only for that bucket. To avoid racing those two reads, `EventHorizonBucketMembershipIndex.CaptureDiagnosticSnapshot(bucket)` now captures both under the membership-index lock (which remains held while the bucket state lock is acquired) and returns an immutable `EventHorizonBucketDiagnosticSnapshot`. This gives a coherent membership generation plus bucket freshness/metrics observation for one bucket; later membership or bucket changes do not mutate it. The lock order is index then bucket, matching membership mutation and the membership-fenced refresh acceptance path.

The composite diagnostic snapshot still does not capture coordinator observer state, other membership indexes, host preparation lifecycle, or `RenderFrame`; the full immutable frame/bucket envelope remains unimplemented.

**Also implemented and tested:** `EventHorizonBucket.CaptureStateSnapshot()` captures one bucket's stable horizon/bucket identities, configured cadence, current and cached source revisions, invalidation generation, dirty reasons, cache-validity flag, last accepted refresh time, and diagnostic counters under the bucket's own lock. This gives diagnostics and downstream correlation a coherent bucket-state observation instead of requiring several independently timed property reads. The snapshot is immutable and remains unchanged as the bucket later advances.

The membership snapshot and bucket-state snapshot are intentionally separate consistency domains: the membership index lock and bucket state lock are not acquired as one transaction. A consumer must not combine them and claim a cross-domain atomic frame/evaluation. Neither snapshot captures observer state, host preparation lifecycle, or `RenderFrame`; the full immutable frame/bucket envelope remains unimplemented.

**Also implemented and tested:** `EventHorizonBucketWorkScheduler.Admit` now carries the exact `EventHorizonBucketMembershipSnapshot` used to populate each due admission's `Members`, alongside its `RefreshTicket`. The host must retain that snapshot throughout preparation and pass the same instance to `EventHorizonBucketMembershipIndex.TryCompleteRefresh(bucket, membershipSnapshot, ticket, completedAt)`. This connects scheduler admission to the membership-fenced acceptance gate without a second member/revision read. A valid, not-due reuse admission has no refresh ticket and no membership snapshot because no cohort enumeration or preparation is required. Each immutable membership snapshot carries the identity of the index instance and the horizon/bucket identities as well as its per-bucket revision and member cohort. The gate holds the receiving membership-index lock while validating that the snapshot came from this exact index and bucket and comparing its revision with the current per-bucket membership revision, then invokes the bucket's existing refresh-ticket/source/invalidation-generation completion gate. Membership `Add`, `Remove`, and `Move` use that same index lock before invalidating affected buckets, so membership cannot change between the revision check and bucket acceptance. A membership mismatch rejects the result and increments the bucket's rejected-refresh counter without replacing its cached source revision. Lock order is index then bucket, matching existing membership mutation paths.

This closes one precise race between a single membership index and one bucket's refresh acceptance. It does not validate observer freshness, other membership indexes, authoritative world state beyond the bucket's source revision, host preparation ownership, or frame publication. A later membership change still invalidates the accepted bucket normally. It is not the proposed multi-bucket/frame envelope.

## Policy composition status

**Implemented and tested:** `ObserverRepresentationPipeline` composes the multidimensional `DeterministicRepresentationPolicy`, explicit `RepresentationCandidateTargetMap`, correctness floor, and existing `ObserverRepresentationCoordinator`.

The current pipeline performs the following fail-closed preflight before coordinator mutation:

- validates the host-supplied observer identity/kind/revision and source identity/revision against the observation;
- snapshots the offered candidate set and validates complete target-map coverage against that exact snapshot;
- selects a feasible candidate against component-wise minimum fidelity and independent resource budgets;
- returns an explicit no-selection result without invoking the coordinator when no candidate is feasible;
- promotes the mapped candidate target with the domain correctness floor;
- passes the candidate's required update cadence to the coordinator as a hard bucket gate, while the coordinator retains responsibility for distance-selected horizon policy and its configured representation baseline.

Focused evidence lives in `ObserverRepresentationPipelineTests.cs` and `DeterministicRepresentationPolicyTests.cs`; the source-backed traceability entry is in `THEORY_IMPLEMENTATION_MAP.md`.

This closes the **policy-composition** gate only. It does not close the separate observer-to-frame bucket-envelope contract below. The pipeline does not prepare resources, schedule work, publish frames, own authoritative state, or claim that a refresh ticket is a completed representation. Do not implement a second scheduler: composition continues through the existing coordinator, bucket freshness/cadence, and FSM-backed refresh path.

## Acceptance tests before public API

1. Two observers evaluate one source revision and produce distinct observer provenance without cross-invalidating one another.
2. One observer batch carries multiple named buckets under one stable horizon identity without duplicating the frame/source snapshot.
3. Bucket membership changes after an evaluation; the old membership revision is marked invalid and cannot be published as current.
4. All five mutually exclusive disposition states are distinguishable; only refreshed and valid-reuse records may contribute commands to a publishable frame batch.
5. A stale source or observer result is rejected; a late completion cannot replace a newer generation.
6. Every command has exactly one bucket owner; overlap and unassigned commands are rejected, while an intentionally empty bucket remains representable.
7. Empty bucket output and an intentionally empty frame remain distinguishable from missing, cancelled, partial, or failed preparation; moving a member invalidates both old and new bucket membership generations.
8. Policy composition covers minimum-fidelity floors, independent budgets, no-feasible-candidate behavior, hysteresis, and compatible horizon/bucket cadence.
9. Existing `RenderFrame` constructors remain source-compatible unless a separately justified breaking change is approved.
10. Tests and XML docs prove the new contract without introducing upward dependencies.

## Consumer and narrative proof

Visualize should consume the immutable batch as data and decide how each bucket is assembled and cached; it must not reconstruct Renderer classifications from command order. StoryBuilder's observatory can expose two observers looking at one authoritative source revision, then show one bucket refreshing while another is validly reused. Until the batch contract is implemented, the experience must continue to show horizon/bucket decisions from coordinator traces and describe `RenderFrame` only as the source-provenanced command snapshot. The new stable horizon and membership revision values may be shown as provenance primitives, but must not be presented as proof of an atomically accepted frame/bucket batch.

## References

- [Renderer issue #29](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/29)
- [Visualize bucketed image assembly](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/blob/development/docs/BUCKETED_IMAGE_ASSEMBLY.md)
- [Visualize issue #63](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/63)
- [Renderer presentation handoff](PRESENTATION_HANDOFF.md)
- [Renderer implementation roadmap](IMPLEMENTATION_ROADMAP.md)
