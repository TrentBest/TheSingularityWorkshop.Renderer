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

## Multi-observer contract proof

`MultiObserverSceneSnapshotIntegrationTests` exercises the source-snapshot boundary with one immutable, source-provenanced fixture consumed by two independent `ObserverRepresentationCoordinator` instances. The observers occupy different positions and produce distinct `RenderFrame` command selections from the same source ID/revision.

The regressions verify:

- stable entity identities and world transforms survive observer-relative representation changes;
- each frame retains the exact source provenance of the snapshot it projects;
- observer A and observer B own separate per-entity/per-horizon buckets;
- each observer's initial evaluation accepts its own refresh work;
- in-cadence evaluation reuses one observer's cached results without changing the other observer's reuse accounting;
- when the source advances from revision 7 to revision 8, both observers independently invalidate and refresh their selected buckets, retain stable entity identities, and then independently reuse the revision-8 output.

This closes the deterministic source-revision invalidation contract gap; it is still a fixture, not a connection to a live consumer-owned world, shared-resource arbitration, or production scene feed. The test does not claim that computation is shared across observers or that CPU command frames were submitted to a GPU.

## Current limits and next proof

The current coordinate-frame and unit values are descriptive strings; no transform conversion, unit normalization, spatial indexing, culling, streaming, or persistent resource catalog is implemented here.

The next integration proof should replace the deterministic source fixture with a consumer-owned source adapter, exercise source-revision changes across both observers, and compare selected work against a full-rate baseline. It must report work, allocations, and elapsed time separately. Cross-observer shared computation requires explicit dependency/ownership rules and independent evidence; GPU execution and presentation require a separate backend proof.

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
