![The Singularity Workshop animated moniker](https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Renderer/development/docs/assets/moniker.svg)

# Renderer → presentation handoff

> Renderer decides what an observer needs to perceive. It does not decide how a host arranges its panels or which UI framework manifests the result.

**Status:** Responsibility contract plus two complementary CPU integration proofs. The deterministic observer proof composes Renderer policy, FSM-backed coordinator/bucket refresh, prepared-representation handoff, `RenderFrame`, and Visualize → GUI.SVG using a synthetic fixture. Separately, the Experience-owned Capsule Clinic integration captures authoritative state with a session-issued source revision, builds coarse/detailed frames and a resource catalog, and gates stale promotion through Renderer bucket/handoff contracts. Both are CPU/SVG and source-linked proofs; neither is a native/GPU runtime or a production graphics backend.

## 1. Responsibility map

~~~mermaid
flowchart LR
    E[Experience owns authoritative state] --> O[Observer context]
    O --> R[Renderer policy]
    R --> F[Renderer-neutral frame snapshot]
    F --> V[Optional Visualize adapter]
    V --> G[GUI panel or panel set]
    G --> H[Host presentation]
~~~

| Stage | Responsibility | Owner | Status |
|---|---|---|---|
| Authoritative world/experience | Identity, state, semantics, domain truth | Experience | External input |
| Observer context | Viewpoint, intent, perception needs, visibility inputs | Experience / observer provider | Contracts exist in part |
| Representation policy | Event Horizon and observer-relative detail/work decisions | Renderer | Synthetic observer proof plus Capsule Clinic consumer-owned source/revision handoff; broader production integration remains open |
| Frame snapshot | Ordered, renderer-neutral draw-command snapshot | Renderer | Executable CPU proof emits selected ordered frames with source provenance |
| Backend execution | Convert frame data into a particular presentation form | Visualize or another adapter | Visualize/GUI.SVG CPU adapter proof exists; native/GPU execution remains unproven |
| Panel placement | Choose panel identity, size, docking, arrangement, and host lifecycle | GUI / application host | Outside Renderer |

## 2. Why the boundary matters

A representation decision should survive changes in presentation technology. The same observer result may be inspected in a GUI panel, emitted as an SVG artifact, consumed by a simulation-side semantic observer, or eventually submitted to a GPU backend. These are different consumers of domain information, not interchangeable rendering engines.

Renderer must not acquire a dependency on Visualize, GUI.Core, GUI.SVG, WPF, browser APIs, Unity, or FSM_COS. Composition belongs above the package boundary.

**Semantic knowledge is not pixels.** Reducing visual detail must not silently remove facts an agent needs. A soldier may need a structured summary of nearby entities even when the visual representation is an impostor or is not drawn at all.

## 3. The panel handoff contract (scaffold)

Renderer should provide a stable representation/frame snapshot. A consumer or adapter may then map that snapshot to one or more panel targets.

**Every projection has a source rectangle.** Treat the source rectangle as explicit presentation input: it identifies the logical GUI/content region being projected, independently of where that content is ultimately displayed. It must not be inferred from a destination panel's dimensions. A host may map the same source rectangle to a screen panel, a window, a texture, or a world-space surface.

Keep these concepts separate:

- **Source rectangle:** the region of logical GUI content to project.
- **Destination surface:** the output surface or panel receiving that region.
- **Projection transform:** the mapping from source coordinates to destination coordinates. A world-space destination may require position, orientation, scale, and perspective; those are destination/projection concerns, not Renderer policy.

The target identity and layout are not Renderer concepts. Renderer should not carry docking rules, tab state, window handles, GUI node IDs, or platform controls. If viewport dimensions or camera matrices affect representation selection, they must be supplied as explicit observer/view inputs rather than inferred from a GUI widget. The source rectangle remains part of the presentation contract even when a destination changes.

### What the current public frame actually carries

The current public types make a deliberately narrower promise than the full handoff above:

- `RenderView` carries the finite observer world position plus view and projection matrices. It does not carry a source rectangle, destination surface, panel identity, viewport dimensions, or explicit coordinate-unit metadata.
- `RenderDrawCommand` carries geometry/material resource IDs, a finite world transform, index range, representation, optional instance range, an optional semantic entity ID, and an optional stable part ID scoped to that entity. Multiple material draw parts can therefore retain one semantic subject identity. It does not own the referenced resource lifetime or prove those resources exist in a backend.
- `RenderFrame` snapshots the ordered command sequence and pairs it with the view. It can carry optional scene-source provenance (`SourceId` + monotonic `SourceRevision` + optional opaque `SourceRevisionId`), optional host-supplied observer provenance (`ObserverId` + `ObserverRevision`), and an ordered `ImageCompositions` snapshot. Observer provenance is available only through the source-and-observer-provenanced constructors; legacy/source-only constructors remain compatible and leave observer provenance absent. Renderer records the host's observer identity/revision but does not own observer state or independently validate that revision. The numeric source revision supports ordering/invalidation; the optional token preserves the source system's exact non-numeric revision identity. Each `RenderImageComposition` carries a distinct `RenderImageId`, opaque source-bucket identity, rendered content revision, source-data revision, observer revision, pixel extent, and back-to-front layer. Image references are separate from geometry/material/instance resource IDs; repeated references to one image must agree on descriptor/revision metadata, and layers must be nondecreasing. The image reference list is immutable and backward-compatible constructors produce an empty list. The scene-source revision remains independent from each image's source/content/observer revisions. Renderer stores no pixel bytes, row pitch, payload provider, GPU handle, or image lifecycle. These provenance values correlate the source and observer context the producer says it used; they do not independently prove source authority, freshness, observer coverage, or completeness. The frame still does not encode cancellation or failure.

That means an adapter cannot truthfully derive the missing presentation and lifecycle facts from the frame alone. It must receive those inputs from its owning host/producer, or the contract must be extended later after ownership and revision semantics are specified. Keep source-rectangle and destination mapping at the presentation boundary; do not add panel layout or backend state to Renderer just to make the handoff diagram appear complete.

### Verified Visualize adapter status

The current Visualize `development` implementation provides a separate `integrations/RendererAdapter` project, implementing `IVisualizerFrameAdapter<RenderFrame>`. Its `RendererFrameAdapter.Adapt` preserves view matrices and observer position, command order, geometry/material/instance resource mapping, transforms, index ranges, representation, semantic entity identity and `PartId`. It also maps every `RenderImageComposition` into a `VisualizerImageComposition`, including the mapped image ID, source-bucket identity, content/source/observer revisions, pixel extent, and layer. `AdaptWithProvenance` additionally preserves `SourceId`, numeric `SourceRevision`, and opaque `SourceRevisionId` in the adapter-owned `RendererVisualizerFrame` sidecar; callers that use only `Adapt` do not receive that source-provenance sidecar. **The current adapter does not preserve `RenderFrame.ObserverId` or `ObserverRevision` in either `VisualizerFrame` or the sidecar.**

The remaining Renderer-to-Visualize provenance gap is **observer provenance**: `RenderFrame.ObserverId` and `ObserverRevision` are currently dropped by the adapter, even when the source frame carries them. The adapter-owned `RendererVisualizerFrame` sidecar currently stores source identity/revision/token only. Visualize should extend that sidecar (or an equivalent adapter-owned metadata contract) to preserve the optional observer identity/revision and add tests for both present and absent observer provenance. This is a Visualize-owned adapter change; Renderer must not add a Visualize dependency or implement the adapter. The focused adapter tests should continue to protect the already-mapped `PartId` and retained-image fields as well as the source-provenance sidecar. Track this consumer boundary in [Visualize issue #60](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/60) and [Renderer issue #42](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/42).

The intended handoff should make these questions answerable without binding Renderer to a UI framework:

- Which observer/view produced this snapshot?
- What ordered commands and resource identities does it contain?
- Which representation was selected, and what evidence or policy produced it?
- What source rectangle is being projected, and what view/projection/viewport inputs apply?
- Which destination surface receives the projection, and is its mapping screen-space or world-space?
- Is the snapshot complete, stale, cancelled, or invalid?
- Can the consumer route it to one panel, several panels, a non-visual observer, or a file artifact?

These are design questions for the contract audit, not assertions that every field or status currently exists in the public API.

### Frame availability is not the same as frame contents

An empty `RenderFrame` is a valid snapshot containing zero draw commands. It is not evidence that upstream observation completed successfully, that every required source was available, or that the result is current. Likewise, a missing frame, a cancelled preparation, an invalid result, and a failed source must not be silently converted into an empty frame: those states communicate different things to a consumer.

The current `RenderFrame` contract snapshots an ordered command sequence, rejects a null sequence, and optionally carries source provenance (`SourceId` + `SourceRevision` + optional `SourceRevisionId`) and host-supplied observer provenance (`ObserverId` + `ObserverRevision`). The observer fields are present only when a source-and-observer-provenanced constructor is used; legacy and source-only constructors remain compatible. These are producer-supplied correlation values, not independent verification of authority or freshness. `RenderFrame` still does **not** carry an explicit completeness, freshness/acceptance, cancellation, or failure status. Consumers must not infer completeness or success from `Commands.Count`, or infer that the recorded observer revision is still current. A future end-to-end contract should preserve at least these distinctions:

| Condition | Meaning for the consumer | Current `RenderFrame` support |
|---|---|---|
| Complete, non-empty snapshot | The reported commands are the produced frame contents | Command snapshot only; completeness is not encoded |
| Complete, empty snapshot | The producer intentionally produced no draw commands | Valid empty frame |
| Missing or cancelled output | No frame was delivered for this request | No explicit status |
| Stale output | A frame exists but refers to an older source or observer revision | Source and (when supplied) observer revisions can be correlated; Renderer does not independently validate currentness or acceptance |
| Partial or failed source data | The frame may omit required inputs or be unsuitable for display | Not encoded on `RenderFrame` |

This is a contract gap, not a request to add speculative fields to the public API. Define ownership, revision/provenance rules, and consumer behavior first; then implement and test the smallest API that expresses those semantics.

## 4. Evidence boundaries

**Verified synthetic observer CPU path:** `samples/EventHorizonFrameHandoffProof` composes observer selection, the FSM-backed coordinator, refresh-ticket acceptance/rejection, hysteresis, source/observer revision invalidation, gap-free representation handoff, unrelated cache reuse, and selected `RenderFrame` output. Visualize's [observer handoff proof](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/blob/development/integrations/GuiSvg/ObserverFrameProof/README.md) consumes the pending and committed frames through its GUI.SVG adapter.

**Verified consumer-owned Capsule Clinic path:** Experiences `development` owns `integrations/CapsuleClinic.VisualizeIntegration`. `CapsuleClinicLocalSession.CapturePresentationSnapshot()` captures an immutable arena snapshot with its monotonic source revision; `CapsuleClinicRenderFrameFactory` preserves that revision in the detailed Renderer frame and creates a Visualize resource catalog; `CapsuleClinicCoarseFrameFactory` creates a lower-detail semantic frame from the same snapshot. `CapsuleClinicRepresentationHandoff` keeps the coarse frame selected while detailed geometry is prepared, requires the matching bucket refresh to complete, requires fixed four-pane coverage, and commits only while source and observer revisions still match. The Experiences exact-head build/test run [#1865](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/actions/runs/47934267263) passed, including the Capsule Clinic and source-integration test jobs. This is a source-linked CPU/SVG integration proof; the resource catalog is a deterministic fixture catalog, not a production GPU resource residency system. The Visualize repository's current independent build/proof lane is separately blocked by a checked-out FSM_API compile mismatch (`FSMHandle.HasExitedCurrentState` is unavailable in that source revision), so that lane is not described as green.

**Remaining integration gap:** Visualize's `RendererFrameAdapter` must map the new image references into its retained-image composition contract and carry the expected descriptor/revision tuple so its image resource planner can reject stale payloads. That adapter-side work is intentionally not implemented in Renderer core; Visualize owns the mapping and payload validation. The Capsule Clinic fixture catalog still needs replacement with consumer/host-resolved resource preparation. Multi-observer workload measurement, avoided-work baselines, and visibility/semantic observation integration also remain open. The Capsule Clinic proof is a real Experience snapshot consumer, not a complete production world runtime.

**Not proven by SVG output:** native/GPU execution, depth testing, general clipping, production lighting, hardware cost, or a performance improvement on a real graphics device.

Use the [living Renderer guide](LIVING_RENDERER.md), [SVG living documentation guide](SVG_LIVING_DOCUMENTATION.md), [GPU boundary](GPU_BOUNDARY.md), and [implementation roadmap](IMPLEMENTATION_ROADMAP.md) for executable evidence and next steps.

## 5. Consumer rule of thumb

If the question is *what must be represented for this observer?*, ask Renderer.

If the question is *how do I convert this frame into GUI nodes, SVG, native controls, or GPU work?*, ask a presentation adapter.

If the question is *which source rectangle should be projected to which destination, and how should that destination be arranged?*, ask the presentation adapter and GUI/application host.

TheSingularityWorkshop

## Representation identity lifetime

`HorizonRepresentationHandoff` requires every representation instance ID to be unique for the lifetime of that handoff. A cancelled or superseded ID cannot be staged again. This prevents a late asynchronous completion from an abandoned preparation from matching a newer candidate that reuses the same ID (the ABA problem). The handoff remains responsible only for atomic selection; it does not schedule preparation or own resources.

## 5. Interactive 2D Experiences: the Capsule Clinic boundary

A 2D Experience does not need a game-specific Renderer API. The Experience remains authoritative for board state, legal moves, matching rules, score, timing, and player intent. Its presentation adapter captures a stable source snapshot and translates the visual facts into Renderer-owned scene/frame inputs.

A practical mapping using the current contracts is:

| Experience fact | Renderer-facing representation | Owner / limit |
|---|---|---|
| Stable piece, capsule, board-cell, or effect identity | Semantic entity identity on scene/draw parts | Experience assigns identity; Renderer preserves it |
| One semantic object with multiple visual layers or material parts | Distinct draw commands with stable `PartId` values | Renderer carries identity; Visualize resolves resources |
| Near board and immediate effects | `Interactive` / `Near` representation selected by observer policy | This is a visual-detail tier, not permission to mutate game state |
| Reduced contextual or spectator view | `Aggregate` / `Distant` representation, or retained image composition | Experience defines what may be summarized; Renderer selects policy |
| Pre-rendered board/effect layer | `RenderImageComposition` reference with source bucket, content, source, observer revisions, extent, and layer | Image provider owns pixels and lifetime; Renderer owns only the immutable reference |
| Source/observer context used to build the frame | `RenderFrame.SourceId`, `SourceRevision`, optional `SourceRevisionId`, and optional `ObserverId` / `ObserverRevision` | Producer/host supplies provenance; these fields do not prove completeness, currentness, or acceptance by themselves |

The current public frame is deliberately not an input or interaction protocol. Pointer coordinates, hit testing, keyboard/gamepad actions, focus, accessibility semantics, legal-action validation, and authoritative state transitions remain with GUI and the Experience. A GUI adapter may use the stable entity/part identity associated with a presented object to correlate a hit-tested visual with an Experience-owned action target, but it must not treat a draw command as authorization to perform that action.

For a Capsule Clinic-style puzzle, the useful first transition is not a distant-world simulation. It is a bounded, testable change in presentation cost: retain the same authoritative board snapshot and semantic identities while selecting a coarse board/context representation versus a detailed active-board representation. Any promotion of prepared detail must be gated by the Experience's source revision and observer/view revision; an older prepared image or frame must not replace a newer active state. The existing bucket and prepared-handoff contracts can coordinate that transition, but the Experience owns the meaning of its state and the GUI owns player interaction.

This keeps the three presentation responsibilities distinct:

- **GUI** receives player input, exposes focus/accessibility, performs hit testing, and routes an intent to the Experience.
- **Renderer** selects observer-relative visual representation and emits stable, renderer-neutral frame semantics.
- **Visualize** resolves geometry, materials, retained images, and backend resources into an actual visual output.

A CPU/SVG fixture can prove the identity, revision, representation, and handoff contract. It cannot prove production GPU residency, frame pacing, pixel-perfect board composition, or game-rule correctness. Those require their respective owning integration and runtime evidence.



## 6. Immersive retail observer projection: contract proof

Renderer issue [#42](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/42) defines a consumer-shaped retail projection without moving retail semantics into this repository. The SingularityCo source owns the storefront, aisle, shelf-bay, product-display identities, layout, catalog facts, and interaction targets. Renderer consumes a source-owned snapshot and emits observer-relative frame commands; it does not decide product availability, pricing, legal actions, or store workflow.

The retail evidence now has two complementary layers:

- `RetailConsumerFrameContractTests` remains the narrow source/frame contract fixture: stable storefront, aisle, shelf-bay, and featured-product identities; two observer-specific views; shared numeric and opaque source revision; and rejection of a resource claiming a future source revision. It deliberately supplies tiers and isolates the frame boundary.
- `RetailObserverPolicyFrameIntegrationTests` now drives the real `DeterministicRepresentationPolicy` → explicit `RepresentationCandidateTargetMap` → `ObserverRepresentationPipeline` → `ObserverRepresentationCoordinator` path for separate aisle and product-inspection observer contexts. The actual evaluation selects Near for the aisle candidate and Interactive for product inspection, admits the corresponding horizon buckets, and only then feeds those selected targets into source/observer-provenanced `RenderFrame` creation. Both frames retain the same source ID, numeric revision, opaque revision token, and stable semantic entity IDs while carrying distinct observer identities/revisions.
- General `ObserverRepresentationPolicyTests` and `ObserverRepresentationCoordinatorTests` continue to cover lower-level policy and bucket/FSM behavior independently; they are not substitutes for the retail-shaped integrated fixture.

The verified retail evidence now includes a deterministic candidate-to-policy/coordinator-to-frame path. It still does not include a live SingularityCo projection or observer feed, an automatically wired consumer adapter, Visualize resource resolution/browser-host composition, or GPU/backend manifestation. The test uses source-shaped fixture data and explicit host-supplied observer inputs; it does not transfer retail semantics into Renderer. Host composition, browser input, resource lifetime, and backend manifestation remain separate proof obligations.

The supported ownership chain remains: SingularityCo projects retail facts; Renderer selects representation and emits `RenderFrame`; Visualize resolves resources and manifests the scene; the host/GUI owns camera controls, pointer hit-testing, and player intent; StoryBuilder owns the visitor journey.


## Observer-to-frame bucket provenance — design gate

The detailed proposal is now recorded in [Observer-to-frame bucket provenance contract](OBSERVER_FRAME_BUCKET_CONTRACT.md). It defines a companion immutable batch around one shared `RenderFrame`, with stable observer/horizon/bucket identities, separate source/observer/membership revisions, explicit refresh/reuse/invalidation/pending disposition, and frame-local command association. It is deliberately a design proposal, not an implemented API. The acceptance tests and policy-composition gate must pass before public types or constructors are added. This keeps the current frame guarantee honest while giving Visualize a concrete consumer contract and StoryBuilder a truthful exhibit target.
