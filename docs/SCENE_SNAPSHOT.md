# Source-Owned Scene Snapshots

## Ownership

The authoritative world remains owned by the consuming experience or world system. Renderer does not create persistent world state, assign entity identity, or become the source of truth.

A consumer projects the state needed for rendering into `RenderSceneSnapshot`. The snapshot is immutable and identifies the exact source revision from which it was derived.

## Snapshot contract

A snapshot carries:

- **Source identity and revision** — `SourceId` plus a monotonically meaningful source revision chosen by the producer.
- **Spatial interpretation** — coordinate-frame and spatial-unit labels. These are explicit labels, not an implicit conversion or a claim that every source uses the same handedness or axis convention.
- **Stable subject identity** — `RenderEntityId` is independent of geometry and material resource IDs. A subject can change representation without changing identity.
- **Semantic role** — a producer-defined role such as `building.tower` or `road.segment`. Renderer does not own the vocabulary.
- **Transform and draw selection** — the world transform, representation, index range, and optional instance-data range needed to form a neutral draw command.
- **Typed resource catalog** — geometry, material, and instance-data IDs are checked against catalog entries. Resource entries carry the source revision that produced them.

The snapshot validates unique entity/resource IDs, finite transforms, resource kinds, and that no catalog entry claims a future source revision.

## Frame handoff

`RenderSceneSnapshot.CreateFrame(RenderView)` creates the ordered `RenderDrawCommand` sequence and carries the snapshot's source ID/revision into `RenderFrame`.

A frame without explicit provenance remains supported for existing callers. Consumers can distinguish it through `HasSourceProvenance`; a source revision is not inferred from frame time or a resource ID.

The command snapshot is a CPU-side contract. It does not retain GPU handles, guarantee resource lifetime beyond the producer's catalog contract, submit work to a device, or prove that pixels were presented. A host/backend must still resolve resource identities and enforce its own upload, synchronization, and lifetime rules.

## Current limits and next proof

This is the first contract slice, not a complete world integration. The current coordinate-frame and unit values are descriptive strings; no transform conversion, unit normalization, spatial indexing, culling, streaming, or persistent catalog is implemented here.

The next integration proof should replace synthetic subject fixtures with a consumer-owned source snapshot, preserve entity identity through representation promotion/demotion, invalidate resources when source revisions change, and compare selected work against a full-rate baseline. It must report work, allocations, and elapsed time separately. GPU execution and presentation require independent evidence.

## Example

```csharp
var snapshot = new RenderSceneSnapshot(
    sourceId: "city-world",
    sourceRevision: 42,
    coordinateFrame: "world-right-handed-y-up",
    spatialUnit: "meters",
    entities: entities,
    resources: resources);

RenderFrame frame = snapshot.CreateFrame(view);
```
