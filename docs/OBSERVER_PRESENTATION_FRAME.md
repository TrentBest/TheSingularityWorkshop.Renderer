# Observer presentation frame handoff

**Status:** Implemented and CPU-testable source-to-frame provenance handoff. No geometry or pixel transformation is performed.

## Purpose

Observer presentation modes describe *how one observer asks to inspect a source*. Scene snapshots describe *which immutable source revision and resources are available*. The ObserverPresentationFrame joins those contracts and produces the existing neutral RenderFrame only when the request is compatible with the exact snapshot.

## Contract

Construct with:

- an immutable RenderSceneSnapshot;
- an explicitly initialized RenderView;
- an ObserverPresentationRequest;
- the host-owned observer/view revision.

Construction fails closed unless all four source compatibility fields match exactly:

1. source identity;
2. monotonic source revision;
3. coordinate-frame identity;
4. spatial unit.

The resulting RenderFrame carries the snapshot's source identity, monotonic and opaque revision tokens, the request's observer identity plus the host-supplied observer revision, and the snapshot's coordinate-frame identity and spatial unit. Stable entity/part identities, source-defined semantic roles, and resource references are preserved by the snapshot-to-frame path. `RenderDrawCommand.SemanticRole` is optional for legacy commands but is populated from every `RenderSceneEntity` projection, so downstream consumers do not have to infer domain roles from resource IDs or geometry. Spatial provenance is carried on the frame itself so a downstream adapter receiving only RenderFrame does not have to retain the wrapper or reconstruct coordinate semantics from a consumer convention. Legacy manually constructed frames remain valid but report no spatial provenance.

## What this proves

ObserverPresentationFrameTests verify:

- matching request and snapshot produce a frame with exact source and observer provenance;
- a mismatch in any source identity/revision/frame/unit field is rejected;
- negative observer revisions are rejected;
- entity identity and geometry/resource references survive the handoff unchanged;
- coordinate-frame identity and spatial unit survive on the generated RenderFrame, including when the consumer receives only the frame.

This closes a gap between a validated presentation request and the platform-neutral frame contract. A consumer can now receive both the requested presentation mode and a frame whose provenance has been checked against the same source snapshot.

## Host integration sequence

A consuming host should use the existing observer pipeline and coordinator rather than introducing a second observer scheduler or a panel router that makes representation decisions. The intended sequence is:

1. Capture one immutable authoritative source snapshot and retain its exact source identity, monotonic revision, opaque revision token, coordinate frame, and spatial unit.
2. Capture the host-owned observer snapshot. Pair its identity and revision with the exact source snapshot used for the evaluation; do not read a newer observer revision halfway through frame assembly.
3. Evaluate through `ObserverRepresentationPipeline.Evaluate` / `ObserverRepresentationCoordinator`. Honor the returned refresh tickets and the existing bucket cadence/acceptance rules.
4. Prepare representation candidates from that same source/observer evaluation. Commit them only through `HorizonRepresentationHandoff`; stale candidates must be rejected if either authoritative source revision or observer revision has advanced.
5. Build the selected frame from the same immutable scene snapshot with `RenderSceneSnapshot.CreateFrame(view, observerId, observerRevision)`. Do not stamp a newer observer revision onto a frame selected from an older evaluation.
6. Route the completed frame to Visualize or other presentation consumers. Downstream panel routing is fan-out only; it must not replace Renderer policy or reinterpret source/observer provenance.

The source and observer revisions are a paired evaluation boundary, not interchangeable counters. Source revision advancement invalidates source-derived representation data; observer revision advancement invalidates observer-relative selection. A pending candidate that was valid for either old revision cannot be promoted after that revision changes. The host remains responsible for capturing authoritative snapshots and for ensuring that the provenance it supplies truthfully describes the state used to prepare the candidate.

### Minimum consumer regression

A small host integration test should:

- capture one immutable source snapshot and stable entity/resource identities;
- evaluate two successive host observer revisions against explicit source/observer pairs;
- prove each committed frame carries the exact pair used for its evaluation;
- prepare a candidate, advance the source revision, and prove the old candidate is rejected;
- repeat with an observer revision advance and prove the old candidate is rejected;
- prove downstream fan-out does not alter frame identity or provenance.

`ObserverPresentationFrameTests.CommittedHorizonCandidateAndPresentationFrameShareTheExactSourceObserverPair` now exercises the cross-contract boundary: a prepared Horizon candidate is committed against the same source/observer pair carried by the resulting presentation frame, and a subsequent observer revision advance prevents an old candidate from being promoted.

This is a host integration acceptance recipe, not a claim that Renderer owns the host's observer capture or that a specific AnyApp/GUI composition is already present in this repository.

### Cross-repository consumer evidence

The host-side path is now exercised by the Bunnies native frame producer on `development` at [`c7aee08`](https://github.com/TrentBest/SingularityBunnies/commit/c7aee0882df8dd97e590ada2464ea9250767f150). Its `RabbitSceneSnapshotFactory` projects immutable population snapshots into Renderer scene snapshots; `RabbitRendererFrameProducer` composes the projection with `ObserverPresentationRequest` / `ObserverPresentationFrame`, preserving explicit host view matrices, observer revisions, source revisions, and revision tokens. The corresponding [Bunnies issue #8](https://github.com/TrentBest/SingularityBunnies/issues/8) records the live-frame delivery seam and its current limits.

The downstream Visualize browser-submission contract has an optional per-instance `identityMap` sidecar carrying entity ID, part ID, and Renderer representation. Its exporter emits the map only when every instance slot is covered exactly once by an unambiguous one-instance command; incomplete, overlapping, or grouped coverage omits it. The Visualize implementation and tests are tracked in [Visualize issue #64](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/64). This is the correct consumer boundary for identity-preserving batching; Renderer should continue to supply stable semantic identities and representation decisions rather than own browser serialization or batching.

These cross-repository proofs establish a native snapshot → Renderer presentation frame → Visualize submission path and a bounded live-frame delivery seam. They do **not** establish a fully migrated Bunnies root exhibit, continuous native simulation hosting in the browser, actual underground triangle clipping, thermal derivation, or a completed multi-layer habitat scene. Those remain explicit downstream acceptance work.

## What this does not do

This is not a cutaway renderer. It does not clip triangles, extract section caps, filter geometry by depth, blend translucent ground, derive thermal/occupancy values, composite layers, schedule GPU work, or emit pixels. The frame remains a neutral list of source-backed draw commands and retained-image references plus source spatial metadata. Visualize and the authoritative domain adapters still own those downstream operations.

The request remains metadata, not a mutation to the source. Turning a presentation mode on or off cannot change simulation state through this class.
