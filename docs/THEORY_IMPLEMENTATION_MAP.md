![The Singularity Workshop animated moniker](assets/moniker.svg)

# Theory-to-Implementation Map

This is the source-backed companion to the [modular Renderer Theory learning path](RENDERING_THEORY.md). It connects the ideas taught in the theory chapters to the current public implementation and its focused tests. It is intentionally conservative: a passing unit test proves the behavior exercised by that test, not a complete production rendering pipeline.

## Reading the evidence

- **Executable contract** means a public type or method implements a bounded behavior.
- **Focused test** means the named test file exercises a slice of that behavior.
- **Integration proof** means a runnable sample connects multiple stages.
- **Unproven** means the repository does not yet establish that capability end to end.

## Current traceability matrix

| Theory concept | Current implementation | Focused evidence | Boundary / limitation |
|---|---|---|---|
| Event Horizon as a policy boundary | [EventHorizon.cs](../EventHorizon.cs), [ObserverRepresentationPolicy.SelectHorizonSquaredDistance](../ObserverRepresentationPolicy.cs) | [EventHorizonTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonTests.cs), [ObserverRepresentationPolicyTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/ObserverRepresentationPolicyTests.cs) | The precomputed squared-distance gate uses lower-bound binary search and returns only the horizon, with no square root or decision allocation. It is an admission primitive; callers must retain horizon state and defer downstream work until transition, invalidation, event, or cadence. Performance remains unbenchmarked. |
| Distance → explicit representation decision | [ObserverRepresentationPolicy.cs](../ObserverRepresentationPolicy.cs), [ObserverDistance.cs](../ObserverDistance.cs) | [ObserverRepresentationPolicyTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/ObserverRepresentationPolicyTests.cs), [ObserverDistanceDeterminismTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/ObserverDistanceDeterminismTests.cs) | The bridge selects from ordered distance/horizon rules and can apply a caller-supplied minimum representation. Decisions now explicitly report when no configured rule can satisfy that floor. Other observer signals remain outside this policy. |
| FSM-backed representation state | [RendererComputationMachine.cs](../RendererComputationMachine.cs) | [RendererComputationMachineTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RendererComputationMachineTests.cs) | The FSM represents computational target state; it is not itself a graphics backend or a universal scheduler. |
| Cadence, validity, refresh tickets, and stale-result rejection | [EventHorizonBucket.cs](../EventHorizonBucket.cs) | [EventHorizonBucketTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonBucketTests.cs), [EventHorizonWorkloadScenarioTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonWorkloadScenarioTests.cs) | The bucket is a policy/validity primitive. A host or scheduling capability must actually request and perform work. |
| Targeted dependency invalidation | [EventHorizonBucketDependencyGraph.cs](../EventHorizonBucketDependencyGraph.cs) | [EventHorizonBucketDependencyGraphTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonBucketDependencyGraphTests.cs) | Declared dependencies control invalidation; the graph does not automatically discover arbitrary data dependencies. |
| Observer/obstruction revision fan-in for visibility caches | [EventHorizonBucket.cs](../EventHorizonBucket.cs), [EventHorizonBucketDependencyGraph.cs](../EventHorizonBucketDependencyGraph.cs) | [VisibilityBucketInvalidationTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/VisibilityBucketInvalidationTests.cs) | Independent observer-projection and obstruction-set source revisions invalidate visibility and transitive geometry outputs, reject stale refreshes, and preserve unrelated reuse. This is deterministic cache-policy evidence, not production visibility resolution or a live world feed. |
| Bucket membership and cohort lookup | [EventHorizonBucketMembershipIndex.cs](../EventHorizonBucketMembershipIndex.cs) | [EventHorizonBucketMembershipIndexTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/EventHorizonBucketMembershipIndexTests.cs) | Membership/indexing is not proof of an optimized scene database or GPU culling. |
| Retail-shaped observer policy and frame contract | [ObserverRepresentationPolicy.cs](../ObserverRepresentationPolicy.cs), [ObserverRepresentationCoordinator.cs](../ObserverRepresentationCoordinator.cs), [RenderSceneSnapshot.cs](../RenderSceneSnapshot.cs), [RenderFrame.cs](../RenderFrame.cs) | [RetailConsumerFrameContractTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RetailConsumerFrameContractTests.cs) | The synthetic aisle observer selects `Near` and the close observer selects `Interactive` through the actual policy/coordinator; companion frame tests preserve stable retail-shaped IDs and numeric/opaque source revisions and reject future-revision resources. This is not a live SingularityCo adapter, integrated source-to-frame pipeline, Visualize browser host, or GPU proof. |
| Observer change and representation coordination | [ObserverRepresentationCoordinator.cs](../ObserverRepresentationCoordinator.cs) | [ObserverRepresentationCoordinatorTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/ObserverRepresentationCoordinatorTests.cs), [ObserverHorizonFrameHandoffIntegrationTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/ObserverHorizonFrameHandoffIntegrationTests.cs), [EventHorizonFrameHandoffProof](../samples/EventHorizonFrameHandoffProof/README.md), [Visualize observer handoff proof](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/blob/development/integrations/GuiSvg/ObserverFrameProof/README.md) | The coordinator applies distance selection, optional hysteresis, and a caller-supplied minimum representation floor; a required floor can promote immediately through the hysteresis band, and an unsatisfied floor is reported on the decision. It then connects the selected horizon to FSM-backed state and bucket refresh/reuse. The Visualize integration consumes the coordinator, bucket refresh ticket, handoff, and selected RenderFrame through the adapter and emits pending/committed CPU/SVG artifacts. The source fixture is deterministic and synthetic; this is not a production world feed or GPU presentation. |
| Gap-free promotion/demotion handoff | [HorizonRepresentationHandoff.cs](../HorizonRepresentationHandoff.cs) | [HorizonRepresentationHandoffTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/HorizonRepresentationHandoffTests.cs) | This coordinates selection of prepared representations, preserves the current output until readiness/coverage/revision checks pass, and requires representation instance IDs to be unique for the handoff lifetime so late asynchronous completions cannot attach to a reused candidate identity (ABA). It does not create resources, schedule preparation, or perform fades. |
| Neutral frame and ordered commands | [RenderView.cs](../RenderView.cs), [RenderDrawCommand.cs](../RenderDrawCommand.cs), [RenderFrame.cs](../RenderFrame.cs) | [RenderViewTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RenderViewTests.cs), [RenderDrawCommandTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RenderDrawCommandTests.cs), [GpuBoundaryTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/GpuBoundaryTests.cs), [Visualize observer handoff proof](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/blob/development/integrations/GuiSvg/ObserverFrameProof/README.md) | A frame is an immutable ordered command snapshot with optional source ID/revision provenance; it does not encode observer revision, completeness, cancellation, or failure. The cross-repository CPU/SVG proof confirms the selected frame reaches Visualize/GUI.SVG; it does not prove GPU execution, native presentation, clipping, shader correctness, pixel quality, or performance. |
| Reducing compatible commands | [RenderCommandReducer.cs](../RenderCommandReducer.cs) | [RenderCommandReducerTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RenderCommandReducerTests.cs) | Command reduction is not equivalent to geometry-buffer compaction or a guaranteed performance gain. |
| Obstruction and sensor-specific visibility | [ObstructionVisibility.cs](../ObstructionVisibility.cs) | [ObstructionVisibilityTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/ObstructionVisibilityTests.cs), [Multi-obstruction Observatory proof](../samples/MultiObstructionObservatoryProof/README.md), [VisibilityBucketInvalidationTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/VisibilityBucketInvalidationTests.cs) | Pairwise tests remain available; `AssessAgainstMany` computes clipped rectangle-union coverage without double-counting overlaps, respects depth and channel masks, and only culls when known-filled opaque union coverage is complete. This is a CPU broad-phase policy proof, not pixel masks, mesh silhouettes, thermal rendering, or production render-path integration. |
| Semantic anchors/forms | [SemanticAnchor.cs](../SemanticAnchor.cs), [SemanticForm.cs](../SemanticForm.cs) | [SemanticFormTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/SemanticFormTests.cs) | Semantic structure is not a complete AI observation pipeline. Authoritative facts remain owned by the source domain. |
| Backend-neutral MicroBundle capability | [RendererMicroBundle.cs](../RendererMicroBundle.cs) | [RendererMicroBundleTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RendererMicroBundleTests.cs) | This makes the capability composable; it does not make Renderer depend on FSM_COS or prove an experience has loaded and executed a production rendering backend. |
| Cost model and measurement vocabulary | [RendererPerformanceModel.cs](../RendererPerformanceModel.cs) | [RendererPerformanceModelTests.cs](../tests/TheSingularityWorkshop.Renderer.Tests/RendererPerformanceModelTests.cs) | Estimates and model outputs must be labeled as estimates. Hardware cost requires actual measurements on a specified backend. |
| Living documentation artifacts | [LivingRenderer sample](../samples/LivingRenderer/Program.cs), [RenderFrame SVG proof](../samples/RenderFrameSvgProof/Program.cs), [bucket invalidation proof](../samples/BucketInvalidationReuseProof/Program.cs) | Build workflow checks samples and generated artifacts | Generated SVGs are snapshots from executable samples, not live telemetry and not proof of GPU rendering. |

## The currently honest end-to-end picture

The repository has meaningful executable foundations, including selection, buckets, invalidation, FSM-backed state, handoff, visibility models, semantic anchors, and a neutral frame/command contract. The remaining gap is not “no implementation”; it is **integration completeness and evidence depth**.

The following distinctions must remain visible in documentation and issue closure:

1. A tested policy decision is not the same as a scheduled refresh.
2. A valid bucket refresh is not the same as a selected frame.
3. A RenderFrame is not a backend execution.
4. An SVG generated from a frame is not a GPU-rendered scene.
5. A Renderer MicroBundle is not proof that an application host composes and presents it.
6. A reduction in command count is not, by itself, proof of lower end-to-end cost or preserved visual quality.

## The next vertical proof

The first deterministic CPU vertical proof is now in place. It composes observer movement, source and observer revision rejection, hysteresis, bucket refresh acceptance, gap-free handoff, unrelated cache reuse, ordered RenderFrame selection, and a Visualize/GUI.SVG adapter output. The Visualize proof renders both the pending frame (old representation retained) and committed frame (replacement selected) from that handoff.

A consumer-owned source/snapshot path now exists in Experiences' Capsule Clinic integration: it captures immutable authoritative session state with a monotonic revision, derives coarse and detailed Renderer frames from that same snapshot, and gates promotion through Renderer bucket/handoff contracts. Its resource catalog is still deterministic fixture data, so production resource resolution/residency remains open. Renderer also has a separate retail-shaped policy/frame fixture: the actual policy/coordinator selects `Near` for an aisle observer and `Interactive` for a close observer, while the frame contract preserves source identity/revisions and rejects future-revision resources. This retail fixture is not a live SingularityCo adapter. The next source-integration increment is therefore an additional domain-owned adapter (with explicit coordinate/resource contracts), plus host-resolved resource preparation and a trace that reports domain-specific refresh/reuse/invalidation and work counts. Keep CPU/SVG evidence distinct from native/GPU presentation and measured performance; do not expand public API until a real consumer seam requires it.

## Issue ownership and cross-repository boundaries

- [Renderer issue #29 — observer-to-presentation handoff](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/29) tracks the source-backed contract audit.
- [Renderer issue #17 — multidimensional Event Horizons](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/17) tracks the policy proof for phenomena, dependencies, and budgets.
- [Renderer issue #30 — interactive 2D Experience contract](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/issues/30) tracks the small consumer-facing proof.
- [GUI issue #52](https://github.com/TrentBest/TheSingularityWorkshop.GUI/issues/52) owns semantic UI and human interaction.
- [Visualize issue #31](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/issues/31) owns scene/image manifestation.
- [Experiences issue #22](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/22) owns Capsule Clinic rules and authoritative state.

These are active work items, not claims that the acceptance criteria are already complete.

---

<p align="center">
  <img src="https://avatars.githubusercontent.com/u/16405167?v=4" width="48" alt="The Singularity Workshop maintainer avatar">
  <br>
  <a href="https://github.com/TrentBest">GitHub</a> ·
  <a href="https://github.com/TrentBest/TheSingularityWorkshop.Renderer">Renderer</a> ·
  <a href="https://www.nuget.org/packages/TheSingularityWorkshop.Renderer">NuGet</a> ·
  <a href="https://github.com/TrentBest/TheSingularityWorkshop.FSM_COS/blob/development/DOCUMENTATION_STANDARD.md">Workshop documentation standard</a>
</p>
