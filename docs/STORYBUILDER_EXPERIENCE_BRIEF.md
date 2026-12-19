# StoryBuilder experience brief — The Observer's Edge

> Renderer is not a graphics engine demo. It is the observer's computational lens: the world remains authoritative while the work needed to reveal it changes with the observer.

## StoryBuilder coordination

Cross-repository narrative handoff: [StoryBuilder issue #35 — Compose Renderer’s Observer’s Edge as a Pages experience](https://github.com/TrentBest/StoryBuilder/issues/35). StoryBuilder owns the visitor journey and Pages artifact; Renderer remains the source of implementation evidence and ownership boundaries. The issue is a coordination handoff, not a deployment authorization.

## Experience premise

**Working title:** The Observer's Edge  
**Format:** A short, explorable observatory / holodeck experience that teaches the Event Horizon abstraction through visible cause and effect.

The visitor enters a dark orbital observation chamber. Beyond the glass is a living, layered world: a nearby research craft, a settlement, a distant city, and a broad planetary environment. A calm instrument voice frames the question:

> What must this observer know right now—and what work can safely wait?

The visitor is not shown a generic dashboard. They are invited to change the observer's relationship to the world and watch the representation respond.

## Visitor journey

1. **Arrival — establish the world.** A cinematic reveal moves from the chamber to the world beyond. Keep the scene readable and alive; use restrained lighting, motion, and spatial audio rather than a wall of explanatory text.
2. **First observation — distant context.** The visitor sees the broad world as a coherent low-detail representation. Important silhouettes, motion, and semantic context remain present; distance must not be presented as a visibility cutoff.
3. **Approach — spend detail where it matters.** The visitor approaches or selects a craft / settlement. The representation promotes through a prepared handoff. The previous representation remains visible until the replacement is ready and covers the current observer view.
4. **Change the observer — invalidate only what changed.** The visitor turns, moves, or changes viewpoint. Show the relevant representation refreshing while unrelated world activity remains stable. Avoid implying that every object or horizon recomputes on every display frame.
5. **Compare observers — one world, different computational lenses.** A second observation station reveals the same source revision from a different viewpoint. The visitor sees stable entity identities but different selected representations and frame commands; each observer owns independent refresh/reuse state.
6. **Inspect the instrument — reveal the mechanism.** A diegetic projection explains Event Horizon selection, per-domain buckets, refresh tickets, source/observer revisions, and safe cache reuse. Use a small number of linked visual traces, not a generic metrics grid.
7. **Exit — leave with the principle.** Close on the world continuing to live beyond the visitor's immediate view. The message is continuity with bounded work, not simply fewer polygons.

## Interaction language

- Support keyboard movement (WASD / arrows) and pointer interaction where the host experience supports them.
- Make the important experiment possible with a simple click: select a distant object, then approach or change observer view.
- Keep explanatory projections optional and diegetic. Do not block the primary scene with a conventional landing-page hero or README-like wall of text.
- Provide a clear reduced-motion / skip-intro path if the host experience supports it.
- Audio, voice, and effects are presentation assets. StoryBuilder / the host may source them through CreatorNetwork; Renderer does not own audio playback or the cinematic timeline.

## What the experience should make observable

| Visitor action | Intended lesson | Evidence boundary |
|---|---|---|
| Observe the broad world | Representation detail can vary while meaningful context remains | Renderer has distance/horizon policy contracts and deterministic CPU proofs; do not imply a production world feed |
| Approach or inspect an entity | A minimum representation requirement can promote detail beyond the distance baseline | Policy and coordinator behavior are tested |
| Watch a representation change | Prepared output must not replace the current view until ready and view-covering | HorizonRepresentationHandoff tests cover readiness, coverage, source identity, and source/observer revision matching |
| Move the observer during preparation | Old coverage cannot be committed as if it covered the new view | Handoff tests require coverage confirmation for the current observer revision |
| Compare two observer stations | One immutable source snapshot can produce distinct observer-relative frames without changing source identity | MultiObserverSceneSnapshotIntegrationTests exercises two independent coordinators, stable entity IDs, source provenance, independent refresh/reuse, and revision-7-to-8 invalidation/rebuild using a deterministic fixture; it is not a live world adapter or shared-computation benchmark |
| Change one source or visibility input | Relevant cached work is invalidated; unrelated work can remain reusable | Bucket dependency and visibility invalidation tests prove declared cache dependencies, not a production scene database |
| Submit an invalid bucket batch (duplicate bucket or wrong horizon) | The admission boundary rejects the whole batch before any bucket cadence or refresh state advances | `EventHorizonBucketWorkSchedulerTests` prove duplicate and mismatched-horizon batches leave bucket metrics unchanged; this is a deterministic CPU contract, not live scheduler telemetry |
| Inspect a frame trace | Renderer emits a neutral ordered frame; a presentation adapter consumes it | CPU/SVG integration exists; native/GPU execution remains unproven |

### Existing executable presentation evidence

StoryBuilder can use the [Observer-driven Renderer → Visualize → GUI.SVG proof](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/tree/development/integrations/GuiSvg/ObserverFrameProof) as the source-backed presentation slice rather than inventing telemetry. It produces observer-position SVGs, pending and committed handoff SVGs, and a JSON report from the deterministic CPU/SVG path. Its README defines the boundary: no GPU submission, native presentation, browser-host adoption, pixel-quality guarantee, performance result, or production fade. The Visualize repository documents the repeatable cross-repository check alongside the proof's run instructions.

A stronger consumer-owned source beat is available in Experiences' [Capsule Clinic Visualize integration](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/tree/development/integrations/CapsuleClinic.VisualizeIntegration). It captures an immutable arena snapshot with a session-issued source revision, derives coarse and detailed Renderer frames from the same captured state, and gates detailed promotion on completed bucket work, fixed four-pane coverage, and matching source/observer revisions. The exact-head Experiences workflow documented in [Renderer's presentation handoff](PRESENTATION_HANDOFF.md) passed its Capsule Clinic and source-integration tests. This is an authoritative Experience-owned snapshot integration and CPU/SVG proof, but its resource catalog is deterministic fixture data; it is not a production resource residency system, native renderer, or GPU proof.



The [Observer-driven frame proof sample](../samples/ObserverDrivenFrameProof/Program.cs) now makes the provenance axis visible in its paired SVG panels: both frames must carry the same source ID, numeric revision, and opaque revision token, while observer IDs and view revisions must differ. The sample fails closed if those relationships are not present, and prints the same provenance to its console report. This is a small deterministic contract instrument built from actual `RenderFrame` instances; the selected index counts remain illustrative fixture work, not measured GPU or runtime performance. The sample does not decide whether a frame is current or acceptable—that remains the host's responsibility.

Renderer's [multi-observer scene snapshot regression](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/blob/development/tests/TheSingularityWorkshop.Renderer.Tests/MultiObserverSceneSnapshotIntegrationTests.cs) supplies a separate contract check for the comparison beat: two independent observers render one immutable source snapshot with stable identities, invalidate/rebuild independently when its revision advances, and reuse only their own cached output. The fixture now also compares selected index work across both views (1,488) with an all-Interactive baseline (5,400), a deterministic 72% reduction in this small scenario. Label this as index-work accounting—not a timing, allocation, GPU, shared-cache, scaling, or live-city result. It remains a synthetic source fixture, not the Capsule Clinic source adapter and not a live city feed.

The Renderer Pages review site now includes a dedicated [multi-observer evidence exhibit](../site/tutorials/multi-observer.html). It visualizes one shared source and two independent observer stations, then compares 1,488 selected indices with a 5,400 all-Interactive baseline (72% fewer) using exact fixture accounting. The orbital illustration is explanatory only; the numbers are test-derived, not live telemetry. This is a source-backed teaching chapter for the eventual Observer's Edge journey, not a substitute for StoryBuilder's cinematic orchestration or a deployment authorization.

## Candidate volumetric-world scene

Physics now offers a particularly strong future world substrate for this experience: a provenance-bearing sparse material voxel volume and a derived exposed block-face surface mesh. A memorable Pages sequence could begin with a distant terrain mass, move through regional geological forms, then approach an industrial site where material boundaries and individual facilities become inspectable. The scene should make the change in observer-relative work visible without pretending the geometry itself changed.

This is a **candidate integration narrative**, not a claim that Renderer currently consumes Physics meshes. Physics owns voxel truth, geological provenance, and mesh extraction; Renderer owns observer-relative representation and frame semantics; Visualize owns resource realization and presentation. The new Renderer entity-part contract permits multiple material draw partitions to retain one semantic entity identity, and optional `SourceRevisionId` preserves the source's exact opaque revision token alongside the monotonic numeric revision. The current regressions are deterministic Renderer contract fixtures—not a Physics-to-Renderer adapter or GPU proof. Keep any prototype labels explicit until that adapter and Visualize resource path are tested.

## Visual direction

- **Environment:** cinematic orbital observatory / holodeck, large spatial composition, strong depth cues, restrained high-contrast instrument projections.
- **World:** several distinct spatial scales in one coherent environment—near craft, mid-range structures, far settlement, planetary context.
- **Transitions:** continuity-preserving crossfade / overlap is a presentation choice. The essential behavior is that the current representation remains available until the replacement is ready and valid; Renderer does not implement fades.
- **Instrumentation:** use observer position, selected horizon/representation, source and observer revisions, refresh/reuse state, and command-level frame evidence only where those values are genuinely supplied by the demo.
- **Motion:** distant activity should remain perceptible without forcing every detail to update at the same cadence.
- **Typography:** concise, diegetic labels. Keep the full technical explanation in an optional instrument panel or companion documentation.

## Ownership and integration contract

| Concern | Owner |
|---|---|
| Authoritative world entities, identity, and simulation state | Experience / world owner |
| Observer position, intent, and source revisions | Experience / observer provider |
| Event Horizon policy, representation selection, cache/refresh contracts, neutral frame | Renderer |
| Mapping Renderer frames to visual output, resource residency, GPU execution, and effects | Visualize / presentation backend |
| Panel arrangement and host interaction shell | GUI / application host |
| Narrative pacing, scene composition, cinematics, and Pages orchestration | StoryBuilder |
| Voice, music, and sound-effect assets | CreatorNetwork / host audio layer |

Renderer must remain free of Visualize, GUI, browser, WPF, Unity, and FSM_COS dependencies. Do not move panel layout, resource lifecycle, pixel payloads, GPU handles, audio, or cinematic sequencing into Renderer to make the demo easier.

## Truthfulness guardrails

The current repository establishes tested policy primitives and deterministic CPU integration proofs. The StoryBuilder experience may visualize those proofs, but it must not present them as a live production city, autonomous background scheduler, native renderer, GPU execution, hardware performance benchmark, or proof of population-scale behavior.

Use explicit labels such as **CPU policy proof**, **synthetic observer fixture**, and **presentation concept** where appropriate. A rendered illustration is not telemetry. A zero-command frame is not proof that upstream observation completed successfully.

## Acceptance checklist

- [ ] Opens with a memorable spatial reveal, not a generic documentation page.
- [ ] The visitor can change observer distance or viewpoint and see a meaningful representation transition.
- [ ] The old representation remains visible while replacement work is pending.
- [ ] The replacement commits only when ready and valid for the current source and observer revisions.
- [ ] The scene preserves distant semantic/living context instead of making distance synonymous with invisibility.
- [ ] A comparison beat shows one source revision feeding distinct observer-relative frames without implying shared caches.
- [ ] Instrumentation distinguishes refresh requested, refresh completed, cache reused, and unknown/unavailable data.
- [ ] The experience labels CPU/SVG evidence honestly and does not claim GPU or production-world integration.
- [ ] Renderer, Visualize, GUI, StoryBuilder, and CreatorNetwork ownership boundaries remain intact.
- [ ] The Pages experience is keyboard-usable and offers a skip/reduced-motion path where supported.

## Source-backed references

- [Renderer implementation roadmap](IMPLEMENTATION_ROADMAP.md)
- [Source-owned scene snapshots and multi-observer proof](SCENE_SNAPSHOT.md)
- [Theory-to-implementation map](THEORY_IMPLEMENTATION_MAP.md)
- [Renderer-to-presentation handoff](PRESENTATION_HANDOFF.md)
- [Living Renderer guide](LIVING_RENDERER.md)
- [Visual gallery](GALLERY.md)


## Consumer candidate: SingularityCo immersive retail floor

Renderer issue [#42](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/42) and Visualize issue [#60](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/60) define a promising visitor journey: enter a connected storefront, move down a broad aisle, approach a shelf bay, and inspect one featured product. The lesson is not a retail dashboard—it is one authoritative store projection viewed at different observer distances and attention levels.

Renderer now has two distinct retail-shaped proofs. `RetailConsumerFrameContractTests` isolates the frame boundary: stable storefront, aisle, shelf-bay, and product-display identities across observer-specific projections; numeric and opaque source provenance; observer identity/revision; and rejection of a resource stamped with a future source revision. Separately, `RetailObserverPolicyFrameIntegrationTests` drives aisle and product-inspection candidates through the actual deterministic candidate policy, explicit candidate-to-target map, composed observer pipeline, and horizon/bucket coordinator, then creates two source/observer-provenanced frames from the same immutable retail-shaped source revision. The fixture verifies Near and Interactive selections for the distinct observers and preserves semantic entity identity. This is an integrated synthetic CPU policy-to-frame proof, not a live SingularityCo projection, production store adapter, Visualize browser host, or GPU proof. StoryBuilder may show the candidate-to-frame sequence as source-backed CPU evidence, but must label any storefront imagery as staged illustration until a real consumer and presentation path are integrated.

Narrative opportunity: make the storefront remain legible as the visitor walks inward; then let the shelf bay and featured product gain detail without changing their source identity. A diegetic instrument panel can reveal which source revision and representation each view consumed. The host owns movement, interaction, and camera; Visualize owns resource manifestation; Renderer owns only observer-relative representation and neutral frame semantics. Do not present this as live until the consumer and Visualize integration tests exist.


## StoryBuilder authored-scene/beat v1: Renderer adapter boundary

StoryBuilder now publishes the provider-neutral `storybuilder.authored-scene-beat.v1` manifest. Renderer should consume it only through an explicit Experience/host adapter; the manifest is authored narrative data, not a RenderFrame and not a renderer-command list.

Recommended mapping rules:

- Scope `RenderSceneSnapshot.SourceId` to the StoryBuilder workspace + logical `sceneId`, so the revision counter is scoped to one stable scene.
- Map positive `sceneRevisionNumber` to the monotonic numeric `SourceRevision`; preserve the exact `sceneRevisionId` UUID in the opaque `SourceRevisionId`. Retain the exact exported manifest bytes and a content digest in the consumer, because StoryBuilder's mutable workspace retains only the current scene body.
- Preserve every authored beat UUID and authored sequence in the consumer adapter. If the current Renderer entity identifier requires a numeric key, use a collision-checked, stable identity registry; never truncate a UUID or derive a potentially colliding integer hash.
- Treat beat kind, actor references, action/reaction/dialogue, pose, intent, and emotional tone as authored semantics for the Experience/StoryBuilder narrative layer. They do not become geometry or interaction permission merely because they are represented in a frame.
- Treat `intendedDurationMilliseconds` as editorial timing intent. The Experience/host owns playback and simulation scheduling; Renderer does not become a story playback scheduler.
- Resolve `mediaReferences` by exact `visualAssetId` + `visualAssetRevisionId`. Preserve the manifest's asset source IDs, content digest, rights status, attribution, license, and rights-evidence reference in the consumer/media resolver. Rights metadata is author-declared provenance, not a legal determination or permission grant. Do not render restricted, unspecified, or review-required assets as cleared media.
- A visual asset may become a retained Renderer image composition only when it actually represents a precomposed visual layer with the required source-bucket/revision and observer metadata. Ordinary beat media references remain media references; they are not automatically geometry resources.
- Preserve `eventIds` as links to StoryBuilder canonical world events. They are not proof that an event occurred and must not mutate source-world state.

The v1 schema deliberately has no camera, transform, coordinate frame, geometry, material, observer policy, renderer tier, playback scheduler, or input contract. The Experience supplies its own spatial composition and stable source entities; Renderer then applies observer-relative representation and emits neutral frame semantics. Visualize resolves resources and manifests the frame. GUI/host owns camera, controls, permissions, and lifecycle.

Contract source: [StoryBuilder authored scene/beat v1](https://github.com/TrentBest/StoryBuilder/blob/development/docs/AUTHORED_SCENE_BEAT_CONTRACT.md) and [normative JSON schema](https://github.com/TrentBest/StoryBuilder/blob/development/contracts/authored-scene-beat.v1.schema.json). This mapping is an adapter design, not a claim that Renderer currently imports StoryBuilder or consumes a live manifest.


## Event Horizon as computational admission, not distant detail reduction

The next architectural teaching beat should make the distinction explicit: Renderer is not trying to submit every distant entity as a lower-detail draw. An Event Horizon is the first computational admission boundary. The cheapest test identifies the observer-relative horizon; the selected horizon's bucket then determines whether work is due, cached output remains valid, a dependency was invalidated, or work can be deferred.

Renderer now exposes [SelectHorizonSquaredDistance](../ObserverRepresentationPolicy.cs), which compares a caller-supplied squared displacement against precomputed squared horizon thresholds and returns only the selected horizon. This avoids a square root and full decision-object construction. It is not yet a measured speedup and does not eliminate upstream candidate traversal. The host should retain horizon state and reopen expensive evaluation only for a horizon transition, relevant invalidation, domain event, or horizon cadence.

The visitor story should show the far city remaining coherent while its geometry/semantic preparation is not needlessly repeated. A nearby inspection or interaction can promote required detail; a source or observer change should invalidate only dependent work. Do not imply distance alone culls visibility, that every distant subject is omitted, or that the complete production event-driven pipeline is already integrated. The new [Horizon Is a Gate field note](../site/tutorials/computational-horizons.html) provides the current source-backed teaching diagram and labels the larger event-driven workload as unproven pending integration and benchmarks.


## Bucket admission: the city does not need to be re-counted every frame

The next explorable proof should move beyond showing the squared-distance gate. After the observer selects a horizon, the host should check the relevant domain buckets before touching their member lists. Renderer now provides `EventHorizonBucketWorkScheduler.Admit`: the host supplies reusable input/output spans; a valid, not-due bucket records cache reuse without allocating a result object or returning a member snapshot; a bucket whose cadence or invalidation admits work receives a refresh ticket and an immutable, read-only member snapshot. The snapshot remains stable while live membership changes; those changes invalidate in-flight work, so stale snapshots cannot publish as current output. Focused tests also prove callers cannot mutate the snapshot through its public interface.

A strong diegetic beat: the observatory identifies the Far horizon, then the district's Geometry, Motion, and Population instruments each report their own cadence. Geometry may request a rebuild while Motion and Population remain cached. The display should show that only the admitted bucket opens its cohort manifest; unchanged cohorts are not walked merely to learn they are not due. A nearby inspection can still promote an interaction-critical subject, and dependency invalidation can reopen only affected work.

This is executable Renderer bucket/membership logic with deterministic tests, not yet a connected world scheduler or measured population-scale win. The host still supplies the relevant bucket set, owns event routing and preparation, and retries when an admission races with invalidation. Do not animate fabricated counters as runtime telemetry. Link the [bucket admission implementation](../EventHorizonBucketWorkScheduler.cs), [focused tests](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonBucketWorkSchedulerTests.cs), and [bucket contract](EVENT_HORIZON_BUCKETS.md) as source-backed evidence.

The completion rail now carries the actual membership fence end to end: a due `EventHorizonBucketWorkAdmission` contains the exact immutable membership snapshot used to supply its preparation member list, plus the matching refresh ticket. The host keeps that snapshot through preparation and passes it unchanged to `EventHorizonBucketMembershipIndex.TryCompleteRefresh`. The gate accepts prepared output only if the snapshot came from the same index and bucket and its exact membership revision is still current. A valid, not-due reuse admission carries no cohort snapshot because no preparation was requested. The revision comparison and the bucket's own refresh-ticket/source/invalidation-generation gate are performed under the membership index's lock. A cohort add/remove/move that wins the race first causes the old completion to be rejected; the prior cached source revision is not replaced. Show this as a **membership-fenced completion** beat, not as global frame acceptance: it covers one membership index and one bucket, not observer freshness, other domains, host preparation ownership, or Visualize resource publication. The broader multi-bucket publication envelope is still a design proposal. Its final acceptance must be one host-owned serialized commit decision across authoritative source, observer, all participating membership generations, and preparation ownership; sequential snapshot checks are not atomic. Do not depict that future transaction as implemented or animate it as a verified global lock/commit. Evidence: [membership-index implementation](../EventHorizonBucketMembershipIndex.cs) and [focused acceptance tests](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonBucketMembershipIndexTests.cs).

For the bucket inspector, use `EventHorizonBucketMembershipIndex.CaptureDiagnosticSnapshot(bucket)` rather than separately sampling membership and bucket properties. It returns the immutable membership cohort/revision together with the bucket's source/cache revisions, invalidation generation, validity, cadence, and counters from one capture boundary. This is a real coherent **bucket + cohort** observation; it still does not include observer state, other membership domains, host preparation, or frame publication. Link the [composite snapshot API](../EventHorizonBucketMembershipIndex.cs) and its focused test as the instrument's evidence.

## Composed observer evaluation: candidate choice meets horizon admission

The Renderer implementation now has a single fail-closed entry point for composing multidimensional candidate selection with the existing observer/horizon coordinator: [ObserverRepresentationPipeline](../ObserverRepresentationPipeline.cs). The host supplies a separate [RepresentationEvaluationAuthority](../ObserverRepresentationPipeline.cs) containing the authoritative observer identity/kind/revision and source identity/revision. Renderer validates those values against the candidate-policy observation before coordinator state can change.

The pipeline snapshots the offered candidate list once, requires explicit target-map coverage for that exact snapshot, selects a feasible candidate under the supplied fidelity/resource budget, maps the selected candidate to a Renderer target, and promotes that target against the domain/interaction correctness floor. The coordinator still owns distance-selected horizon policy; the candidate/correctness requirement cannot demote its configured baseline. The selected candidate's update cadence is passed as a hard bucket preflight gate.

This creates a strong instrument-panel beat for StoryBuilder: show the observer/source revision check, candidate feasibility, explicit target mapping, correctness floor, horizon baseline, and bucket cadence admission as one trace. When the authority is stale or the candidate cadence exceeds the bucket's supported cadence, the evaluation fails before bucket metrics, dirty reasons, cached revision, active representation, or refresh state are mutated. When no candidate is feasible, the result reports no selection and does not invoke the coordinator.

Evidence: [focused composed-pipeline tests](../tests/TheSingularityWorkshop.Renderer.Tests/ObserverRepresentationPipelineTests.cs) cover successful composition, authority mismatch with no coordinator mutation, cadence rejection with no coordinator mutation, and no-feasible-candidate return without coordinator evaluation. The retail-specific [policy-to-frame integration test](../tests/TheSingularityWorkshop.Renderer.Tests/RetailObserverPolicyFrameIntegrationTests.cs) now adds a concrete paired-observer exhibit: an aisle candidate is selected through the real policy/coordinator as Near, while a product-inspection candidate is selected as Interactive; both selected targets are then used to create frames from the same retail source revision with distinct observer provenance. This is source-shaped deterministic fixture evidence, not a live SingularityCo adapter. The test slice does not establish resource preparation, asynchronous scheduling, frame publication, a live world feed, native/GPU execution, or a performance improvement. Those remain separate host/presentation responsibilities and must not be animated as live telemetry.


## Frame provenance instrument: one source, two observer identities

Renderer now exposes an explicit `RenderSceneSnapshot.CreateFrame(view, observerId, observerRevision)` overload. It carries the snapshot's authoritative source ID, monotonic source revision, optional opaque source revision token, and the host-supplied observer ID/revision into the same immutable frame. The original overload remains available for consumers that do not yet supply observer provenance.

A useful instrument-panel beat is to hold one source snapshot constant and produce frames for two observer identities/revisions. Show the shared source provenance beside the distinct observer provenance, then deliberately present a frame whose observer revision is stale and have the host/handoff reject it. Renderer supplies the provenance fields; the Experience/host remains authoritative for observer revisions and must perform the acceptance check. Do not depict this as automatic frame cancellation, completeness validation, or a live scheduler.

Evidence: [RenderFrameTests](../tests/TheSingularityWorkshop.Renderer.Tests/RenderFrameTests.cs) covers source+observer provenance capture and invalid combinations; [RenderSceneSnapshot](../RenderSceneSnapshot.cs) supplies the convenience overload. This is a deterministic CPU contract proof, not a presentation backend or GPU result.
