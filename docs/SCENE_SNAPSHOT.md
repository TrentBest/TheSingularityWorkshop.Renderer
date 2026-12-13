# Source-Owned Scene Snapshots

## Ownership

The authoritative world remains owned by the consuming experience or world system. Renderer does not create persistent world state, assign entity identity, or become the source of truth.

A consumer projects the state needed for rendering into `RenderSceneSnapshot`. The snapshot is immutable and identifies the exact source revision from which it was derived.

## Snapshot contract

A snapshot carries:

- **Source identity and revision** — `SourceId` plus a monotonically meaningful numeric source revision chosen by the producer. An optional opaque `SourceRevisionId` preserves the upstream revision token when the source's native identity is not numeric.
- **Spatial interpretation** — coordinate-frame and spatial-unit labels. These are explicit labels, not an implicit conversion or a claim that every source uses the same handedness or axis convention.
- **Stable subject identity** — `RenderEntityId` is independent of geometry and material resource IDs. A subject can change representation without changing identity.
- **Semantic role** — a producer-defined role such as `building.tower` or `road.segment`. Renderer does not own the vocabulary.
- **Transform and draw selection** — the world transform, representation, index range, and optional instance-data range needed to form a neutral draw command.
- **Typed resource catalog** — geometry, material, and instance-data IDs are checked against catalog entries. Resource entries carry the source revision that produced them.

The snapshot validates unique entity/resource IDs, finite transforms, resource kinds, and that no catalog entry claims a future source revision.

## Frame handoff

`RenderSceneSnapshot.CreateFrame(RenderView)` creates the ordered `RenderDrawCommand` sequence and carries the snapshot's source ID/revision into `RenderFrame`.

A frame without explicit provenance remains supported for existing callers. Consumers can distinguish it through `HasSourceProvenance`; a source revision is not inferred from frame time or a resource ID. When supplied, the opaque `SourceRevisionId` travels beside the monotonic `SourceRevision` into `RenderFrame`, preserving source-native revision identities such as a geological revision GUID/string without coercing them into numbers.

The command snapshot is a CPU-side contract. It does not retain GPU handles, guarantee resource lifetime beyond the producer's catalog contract, submit work to a device, or prove that pixels were presented. A host/backend must still resolve resource identities and enforce its own upload, synchronization, and lifetime rules.

## Multiple draw parts, one semantic identity

A source subject may require more than one draw command—for example, a voxel surface whose triangles retain distinct material IDs. `RenderSceneEntity` therefore represents one draw part of a semantic entity, not necessarily the entire entity's complete geometry. A single-part entity may omit `RenderEntityPartId`; when a snapshot contains multiple draw parts for the same `RenderEntityId`, every part must carry a valid, unique part ID scoped to that entity. `RenderDrawCommand` preserves both identities.

This keeps three identities separate:

- **Entity ID:** the stable source-owned semantic subject (for example, one terrain chunk).
- **Part ID:** one stable draw partition within that subject (for example, one material region).
- **Resource IDs:** geometry/material/instance catalog entries that may be replaced as source revisions advance.

The source adapter controls partitioning and index ranges. It must preserve triangle/material association and source topology; Renderer does not extract meshes, smooth block faces, or infer material semantics. The snapshot's numeric source revision remains the host's monotonic ordering value; optional `SourceRevisionId` retains the exact opaque source revision token (for example, a Physics geological volume revision ID). The deterministic regression `PreservesOneSemanticEntityAcrossMultipleMaterialDrawParts` proves that two material draw parts retain one entity identity, distinct part identities, ordered index ranges, and source revision through `RenderFrame`. It is a Renderer contract fixture, not a Physics adapter or mesh-conversion proof.

## Multi-observer contract proof

`MultiObserverSceneSnapshotIntegrationTests` exercises the source-snapshot boundary with one immutable, source-provenanced fixture consumed by two independent `ObserverRepresentationCoordinator` instances. The observers occupy different positions and produce distinct `RenderFrame` command selections from the same source ID/revision.

The regressions verify:

- stable entity identities and world transforms survive observer-relative representation changes;
- each frame retains the exact source provenance of the snapshot it projects;
- observer A and observer B own separate per-entity/per-horizon buckets;
- each observer's initial evaluation accepts its own refresh work;
- in-cadence evaluation reuses one observer's cached results without changing the other observer's reuse accounting;
- when the source advances from revision 7 to revision 8, both observers independently invalidate and refresh their selected buckets, retain stable entity identities, and then independently reuse the revision-8 output.

The first multi-observer regression also accounts for selected index work across both assembled frames: 1,488 indices versus 5,400 when all six entity-observer projections use the full Interactive representation (72% fewer in this deliberately small fixture). This is deterministic representation-work accounting only—not elapsed-time, allocation, GPU, or population-scaling evidence. The source remains a synthetic fixture, not a live consumer-owned world or production scene feed; computation and resource arbitration are not shared across observers.

## Current limits and next proof

The current coordinate-frame and unit values are descriptive strings; no transform conversion, unit normalization, spatial indexing, culling, streaming, or persistent resource residency system is implemented here.

A consumer-owned source integration now exists in Experiences' `integrations/CapsuleClinic.VisualizeIntegration`: its local session captures an immutable arena snapshot with a session-issued monotonic revision; consumer factories build coarse and detailed frames from that same snapshot; and a consumer-owned handoff gates detailed promotion on bucket completion, pane coverage, and matching source/observer revisions. This is stronger than the deterministic fixture proof because it exercises an actual Experience-owned state capture, but it remains a bounded CPU/SVG integration with a deterministic fixture resource catalog—not a production world runtime, production resource resolver, or GPU backend. See [Renderer → presentation handoff](PRESENTATION_HANDOFF.md) for the exact evidence and limitations.

The next proof is to adapt another authoritative domain (Physics volumetric terrain is the current consumer request; SingularityCity remains a candidate), replace fixture resource catalogs with host-resolved resource preparation, and measure selected work against a full-rate baseline. The Physics adapter must map its source revision, coordinate frame, chunk/subject identity, mesh topology, and per-triangle material regions into stable entity/part/resource identities without moving meshing into Renderer. It must report work, allocations, and elapsed time separately. Cross-observer shared computation requires explicit dependency/ownership rules and independent evidence; GPU execution and presentation require a separate backend proof.

## Physics volumetric terrain: adapter acceptance boundary

The current Physics source contract is now concrete enough to specify the adapter gate, but not to claim an implemented integration:

- `VoxelSurfaceMesh3d` exposes shared `Vector3d` world-space vertices, flattened triangle indices, one material ID per triangle, and one outward normal per triangle. It is an exposed block-face surface, not a smoothed or continuous isosurface.
- `SparseMaterialVoxelVolumeEnvelope3d` preserves dataset/revision identity, coordinate-frame ID, linear unit, axis convention, vertical datum and positive direction, material-catalog identity, source/model/algorithm provenance, and the immutable sparse-volume snapshot.
- Physics explicitly states that this envelope metadata does not perform coordinate transforms, unit conversion, georeferencing, material lookup, resampling, meshing, or terrain interpretation. A metadata string is not a transform.
- Renderer currently has no Physics project reference; its core snapshot contract accepts stable source/entity/part/resource IDs, descriptive frame/unit labels, draw ranges, and optional opaque revision identity. It does not accept or convert Physics mesh payloads.

Therefore the next integration should be a consumer/host adapter, not a new Renderer-to-Physics dependency. Before creating Renderer snapshot entities, the adapter must validate a declared transform from the Physics frame into the host render frame, unit scale, axis mapping/handedness, vertical datum and positive direction, finite/range-safe conversion from double coordinates to the host geometry format, and the expected precision error bound. It must retain the Physics opaque `RevisionId` as `SourceRevisionId`, supply a genuinely monotonic numeric ordering revision separately, preserve chunk/subject identity, and partition triangles by stable material region while retaining triangle-to-material association and stable part IDs. Geometry upload, material resolution, resource lifetime, and GPU residency remain host/Visualize responsibilities.

A valid acceptance test should use an actual Physics-produced immutable envelope and extracted mesh, prove the coordinate transform against known points, reject missing or incompatible spatial metadata and precision overflow, preserve normals/topology/material assignment, build source-provenanced Renderer frames, and verify stale source revisions cannot be promoted. Until that consumer-owned adapter and test exist, Renderer’s current volumetric tests remain synthetic contract fixtures—not Physics integration.

## Candidate consumer path: SingularityCity

The current City/Visualize work is a useful integration target, but it is not yet a live authoritative scene feed:

- SingularityCity's Civic Quarter model declares stable parcel/building IDs and the coordinate frame `singularity-city-civic-quarter-local-v1`, with `district-map-units`. Its current status and provenance are explicitly `connected-synthetic-proof` and `synthetic-authored-fixture`; its provenance revision is the string `v1`, not yet the numeric monotonic source revision required by this snapshot contract.
- The Visualize `CityWorld` adapter consumes that model and a generated Renderer horizon manifest. Its current browser-side cadence controls geometry rebuilds; it does not execute the .NET Renderer coordinator/FSM policy or consume a `RenderSceneSnapshot`.
- The current City model supplies 2D district geometry and stable domain IDs. Visualize currently creates presentation geometry/resources; the City fixture does not itself provide a production geometry/material resource catalog or a live simulation revision stream.

A correct next adapter should therefore be built at the City/host integration boundary, not by making Renderer depend on SingularityCity or Visualize. It must:

1. Obtain a complete, source-owned City snapshot with a stable source ID and a genuinely monotonic numeric revision. Do not invent a revision from browser frame count or silently coerce an arbitrary string label.
2. Preserve City parcel/building/room identity as stable Renderer entity identity. Representation and resource IDs must remain separate from domain identity.
3. Apply only an explicitly declared, validated transform from the City district frame into the chosen Renderer world frame. Do not infer scale, handedness, vertical datum, or units from matching dimensions.
4. Resolve geometry/material/instance resources at that source revision and populate the typed Renderer resource catalog. Resource creation and GPU lifetime remain host/Visualize responsibilities.
5. Exercise two observers against the same immutable source revision, then advance the authoritative source and prove both observers invalidate independently while retaining stable City identities.
6. Keep the evidence labels honest: a synthetic authored district remains a synthetic source even after it is adapted into a Renderer snapshot.

The exact upstream references are [SingularityCity Civic Quarter model](https://github.com/TrentBest/TheSingularityWorkshop.SingularityCity/blob/development/data/districts/civic-quarter.json), [City spatial-data contract](https://github.com/TrentBest/TheSingularityWorkshop.SingularityCity/blob/development/docs/MAPS_AS_CITY_DATA.md), and [Visualize CityWorld adapter](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/tree/development/integrations/CityWorld). These are integration inputs and ownership references, not evidence that the live adapter exists.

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
