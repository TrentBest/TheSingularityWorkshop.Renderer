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

The resulting RenderFrame carries the snapshot's source identity, monotonic and opaque revision tokens, the request's observer identity plus the host-supplied observer revision, and the snapshot's coordinate-frame identity and spatial unit. Stable entity/part identities and resource references are preserved by the existing snapshot-to-frame path. Spatial provenance is carried on the frame itself so a downstream adapter receiving only RenderFrame does not have to retain the wrapper or reconstruct coordinate semantics from a consumer convention. Legacy manually constructed frames remain valid but report no spatial provenance.

## What this proves

ObserverPresentationFrameTests verify:

- matching request and snapshot produce a frame with exact source and observer provenance;
- a mismatch in any source identity/revision/frame/unit field is rejected;
- negative observer revisions are rejected;
- entity identity and geometry/resource references survive the handoff unchanged;
- coordinate-frame identity and spatial unit survive on the generated RenderFrame, including when the consumer receives only the frame.

This closes a gap between a validated presentation request and the platform-neutral frame contract. A consumer can now receive both the requested presentation mode and a frame whose provenance has been checked against the same source snapshot.

## What this does not do

This is not a cutaway renderer. It does not clip triangles, extract section caps, filter geometry by depth, blend translucent ground, derive thermal/occupancy values, composite layers, schedule GPU work, or emit pixels. The frame remains a neutral list of source-backed draw commands and retained-image references plus source spatial metadata. Visualize and the authoritative domain adapters still own those downstream operations.

The request remains metadata, not a mutation to the source. Turning a presentation mode on or off cannot change simulation state through this class.
