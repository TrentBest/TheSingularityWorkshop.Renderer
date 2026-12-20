![The Singularity Workshop animated moniker](https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Renderer/development/docs/assets/moniker.svg)

# ✳️ 00 TheSingularityWorkshop.Renderer

[![Build](https://img.shields.io/github/actions/workflow/status/TrentBest/TheSingularityWorkshop.Renderer/build.yml?branch=development)](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/actions/workflows/build.yml)
[![CiAi evidence](https://img.shields.io/github/actions/workflow/status/TrentBest/TheSingularityWorkshop.Renderer/ciai-evidence.yml?branch=development&label=CiAi%20evidence)](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/actions/workflows/ciai-evidence.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

[![Sith Policy](assets/sith-policy.svg)](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/actions/workflows/sith-policy.yml)

## Branch policy

This repository follows the two-branch Sith policy:

- **`development`** is the active integration branch for current source, dependency integration, builds, tests, and documentation.
- **`master`** is the release-aligned branch and preserves the last published/released state. It is not the place for ongoing development work.

Keep routine changes on `development`. Promotion to `master`, package publication, releases, and deployments are separate governed actions and are never implied by a passing build.
> **Choose the computational representation an observer needs—not just the detail a graphics API can draw.**

TheSingularityWorkshop.Renderer is a graphics-API-independent set of observer, representation, visibility, and computational-detail foundations. Its central idea is the **Event Horizon**: a boundary where the work needed to represent something can change with the observer and context.

**[Theory textbook](docs/RENDERING_THEORY.md)** — teachable chapters from first principles to evidence · **[Gallery](docs/GALLERY.md)** — short visual index · [Detailed SVG proof guide](docs/SVG_LIVING_DOCUMENTATION.md) · [Presentation handoff](docs/PRESENTATION_HANDOFF.md) — Renderer’s boundary with Visualize and GUI · [Cinematic flight observer](docs/CINEMATIC_FLIGHT_OBSERVER.md) — cockpit-attached observer inputs, descent horizons, and continuity requirements · [StoryBuilder experience brief](docs/STORYBUILDER_EXPERIENCE_BRIEF.md) — cinematic Pages concept, interaction beats, ownership boundaries, and evidence guardrails · [Observer/frame/bucket contract](docs/OBSERVER_FRAME_BUCKET_CONTRACT.md) — implemented provenance foundations and the still-proposed atomic frame envelope · [Observer presentation handoff](docs/OBSERVER_PRESENTATION_FRAME.md) — source-bound presentation intent to RenderFrame · [Theory implementation map](docs/THEORY_IMPLEMENTATION_MAP.md) — source-linked implementation status

~~~mermaid
flowchart TD
    W["World / experience state"] --> O["Observer context"]
    O --> H["Event Horizon policy"]
    H --> R["Representation and visibility contracts"]
    R --> C["Selected computational work"]
    C --> A["Host or presentation adapter"]
    A --> P["Pixels, a device view, or another observation"]
~~~

*The diagram describes the intended responsibility flow. It is not a claim that every stage is already wired into one end-to-end renderer.*

## 🟦 01 What

Renderer provides reusable .NET contracts and models for deciding **what representation is appropriate to an observer, and what computational work belongs with it**. At runtime, the capability is resolved and composed by FSM_COS as a MicroBundle; NuGet is not the Renderer capability-consumption contract. See the [MicroBundle identity and composition boundary](docs/MICROBUNDLE.md).

An Event Horizon can affect more than polygon count. Depending on policy, a representation may change geometry or material detail, animation/update cadence, simulation participation, interaction availability, semantic detail, visibility, or representation type.

The horizon count and thresholds are policy—not fixed constants imposed by Renderer.

## 🟣 02 Why

A distant object usually does not need the same continuously updated detail as something the observer is inspecting or manipulating. Conventional visual Level of Detail addresses only part of this problem.

Renderer explores reducing unnecessary work **before presentation** while preserving the information needed to promote an entity to a richer representation later. The intended benefit is more useful computation per available budget, not a blanket promise of a particular speedup.

Renderer is deliberately separate from a graphics engine: a decision about what must be represented should not require the world model to depend on WPF, Unity, WebGPU, DirectX, Vulkan, or another presentation API.

## 🔺 03 How

The working model separates responsibilities:

- **World or experience** owns authoritative meaning and state.
- **Observer context** describes the viewpoint, intent, visibility needs, and other inputs relevant to a representation.
- **Renderer** provides selection, representation, projection/visibility, and computational-policy contracts.
- **FSM_API** can supply state and scheduling primitives for Renderer computation.
- **Host or visualizer** turns selected representation data into a device-specific presentation.

Renderer does not own the composition operating system, a complete world simulation, or a production graphics backend. It must remain independently usable; **FSM_COS may compose Renderer capabilities, but Renderer must not depend upward on FSM_COS**.

The current library contains executable foundations for Event Horizon selection and buckets, an explicit distance-to-representation policy bridge, an FSM-to-bucket refresh coordinator (including an explicit no-feasible outcome when a requested minimum cannot be met, without mutating bucket or FSM state), a deterministic multidimensional candidate policy whose decisions preserve both source and observer/view revisions, an explicit host/domain candidate-to-target map with complete-coverage validation and monotonic target-floor composition, a composed `ObserverRepresentationPipeline` that validates authoritative observer/source identity and revisions before selecting a feasible candidate and passing its mapped target and minimum cadence into the coordinator, and a coordinator cadence preflight that rejects incompatible buckets before bucket/FSM mutation, membership-indexed buckets with stable identities, immutable cohort/state and composite diagnostic snapshots, and scheduler admissions that carry the exact immutable cohort snapshot through membership-revision-fenced refresh acceptance, a gap-free representation handoff that rejects invalid provenance revisions at every ingress and commit boundary, observer geometry, semantic anchors, obstruction/sensor visibility contracts, FSM-backed computational representation state, and a neutral `RenderFrame` contract for geometry draws plus optional retained-image references. Image references carry identity, source-bucket, content/source/observer revisions, pixel extent, and composition layer; they never carry pixel bytes or Visualize resource-lifecycle state. Some adapter and host handoffs remain integration work rather than a complete production rendering pipeline.

## 🟢 04 See it in a minute

The [Lighting and Shadow Event Horizon proof](samples/LightingShadowHorizonProof/README.md) exercises independent per-horizon lighting/shadow cadence, fixed and moving light-source membership, selective invalidation, and far-cache reuse using the production CPU-side bucket contracts. It is policy/cache evidence—not illumination, shadow-map, GPU, or performance proof.


Renderer is a library, not a standalone windowed demo. The quickest source-level proof is to run its tests from a checkout with the .NET 10 SDK:

~~~bash
dotnet test tests/TheSingularityWorkshop.Renderer.Tests/TheSingularityWorkshop.Renderer.Tests.csproj
~~~

The tests exercise the current contracts and their edge cases; they do **not** prove pixel output, GPU performance, or a complete host-to-renderer integration.

The first living documentation proof runs the real `RendererComputationMachine` through FSM_API and writes the resulting representation states into an SVG. The pulse is presentation-only; the state choices come from FSM transitions.

A separate cross-repository proof now renders a deterministic three-skin city fixture through Visualize's CPU/SVG path and verifies that distant representations submit fewer face commands: [open the generated SVG/report artifact](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/actions/runs/39003350163/artifacts/12089384831). This is command-level detail reduction—not GPU output, geometry-buffer compaction, or production city rendering.

The broader [living Renderer composition explainer](docs/assets/renderer-composition.svg) shows how observer context, Event Horizons, independent work buckets, and frame assembly fit together. It is an animated architecture guide, not live telemetry. A deterministic CPU vertical proof now connects observer selection, FSM-backed bucket refresh, gap-free representation handoff, and selected `RenderFrame` output; the Visualize observer proof consumes pending and committed frames through its Renderer adapter and GUI.SVG. A separate Experience-owned Capsule Clinic integration captures an authoritative presentation snapshot, preserves its session-issued source revision, and gates promotion from a coarse semantic frame to detailed interactive output. These are CPU/SVG and source-linked proofs—not a native/GPU runtime or a production graphics backend. See the [living Renderer guide](docs/LIVING_RENDERER.md) for the implementation evidence and next proofs. The [SVG living-documentation guide](docs/SVG_LIVING_DOCUMENTATION.md) maps each generated visual to its executable source, command, and evidence boundary.

![Living Event Horizons generated from FSM_API representation states](docs/assets/living-event-horizons.svg)

![RenderFrame inspector generated from actual ordered Renderer frame commands](docs/assets/render-frame-inspector.svg)

The frame inspector is generated from a real `RenderFrame` instance. It shows observer position, command order, representation decisions, semantic entity IDs, resource IDs, and index ranges; it does not claim to render geometry or produce GPU pixels. Regenerate it with:

~~~bash
dotnet run --project samples/RenderFrameSvgProof/RenderFrameSvgProof.csproj --configuration Release -- docs/assets/render-frame-inspector.svg
~~~

Regenerate it from the repository root with:

~~~bash
dotnet run --project samples/LivingRenderer/LivingRenderer.csproj --configuration Release -- docs/assets/living-event-horizons.svg
~~~

This is a generated snapshot, not a live process monitor. CI checks that the committed SVG matches the runnable sample.

Want to see a soldier instead of a model test? Open the [Soldier Field WebGPU lab](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/tree/development/samples/SoldierField/WebGpuRunner) in the Visualize repository. Its first policy bridge now generates a deterministic browser manifest from Renderer’s real .NET `ObserverRepresentationPolicy` and `EventHorizon` contracts, then advances each selected representation through `RendererComputationMachine`/FSM_API and records the resulting state. The browser consumes the verified Renderer/FSM state and policy-derived refresh intervals; observer controls select one horizon for actual WebGPU update/draw work, with an optional all-horizon stress mode. This is a real policy-and-FSM-to-browser workload handoff, but it is **not yet live camera-driven per-entity selection, geometry/mesh promotion, the live FSM bucket scheduler, or a GPU timestamp benchmark**. Follow its [run instructions](https://github.com/TrentBest/TheSingularityWorkshop.Visualize/blob/development/samples/SoldierField/WebGpuRunner/README.md); a browser with WebGPU support is required.

## 🟪 05 Available documentation and theory

- [Rendering Theory index](docs/RENDERING_THEORY.md) — a modular ten-chapter learning path with independent chapter pages.
- [Documentation index](docs/DOCUMENTATION_INDEX.md) — the map for learning, using, and verifying Renderer.
- [Theory practice and traceability](docs/THEORY_PRACTICE_AND_TRACEABILITY.md) — exercises and the theory-to-evidence discipline.
- [Start here](docs/START_HERE.md) — a guided explanation of the model and its place in the Workshop.
- [Living Renderer guide](docs/LIVING_RENDERER.md) — visual teaching path, what is executable today, and the next proofs.
- [What Event Horizons mean](docs/EVENT_HORIZON_THEORY.md) — the conceptual rationale behind observer-relative computational detail.
- [Event Horizon contracts](docs/EVENT_HORIZONS.md) and [bucket model](docs/EVENT_HORIZON_BUCKETS.md) — selection and grouping behavior, with the policy boundaries made explicit.
- [Observable phenomena and effect budgets](docs/OBSERVABLE_PHENOMENA_AND_EFFECT_BUDGETS.md) — observer-relative representation budgets and perceptual effects, with implementation limits stated explicitly.
- [Contribution aggregation](docs/CONTRIBUTION_AGGREGATION.md) — CPU-side compatible grouping with source/revision provenance, explicit error bounds, and hazard/interaction safeguards.
- [Architecture](docs/ARCHITECTURE.md) — component ownership and dependency direction.
- [Rendering model](docs/RENDERING_MODEL.md) and [representation](docs/REPRESENTATION.md) — how stable identity can outlive a particular materialized form.
- [Observation model](docs/OBSERVATION_MODEL.md) and [obstruction/sensor visibility](docs/OBSTRUCTION_AND_SENSOR_VISIBILITY.md), and [observer presentation modes](docs/OBSERVER_PRESENTATION_MODES.md) — observer geometry and channel-specific visibility contracts.
- [Semantic observation](docs/SEMANTIC_OBSERVATION.md) — Event Horizons as structured observations for AI/FSM agents, including horizon summaries, relations, uncertainty, and freshness.
- [Semantic world-perception exhibit](docs/gallery/semantic-world-perception.md) — executable blacksmith fixture: production semantic observation contracts, independent FSM-backed Event Horizon decisions for two observers, and a player RenderFrame derived from the same world revisions; includes the [sample and run instructions](samples/BlacksmithSemanticPerceptionProof/README.md).
- [Natural phenomena Event Horizon proof](samples/NaturalPhenomenaEventHorizonProof/README.md) — first-person, distant-camera, and AI/map budgets plus task intents select different multidimensional ash representations; provenance-safe aggregation protects hazard/interaction sources; lightning, ash-field, camera, and persistent-aftermath dependencies invalidate only their declared outputs.
- [Spatial semantics and affordances](docs/SPATIAL_SEMANTICS_AND_AFFORDANCES.md) — spatially grounded concepts, named geometry anchors, visible widgets, and pose-aware interactions.
- [FSM integration](docs/FSM_INTEGRATION.md) and [scheduling model](docs/FSM_SCHEDULING_MODEL.md) — where FSM_API fits without making it a graphics engine.
- [GPU boundary](docs/GPU_BOUNDARY.md) — the intended division between CPU-side meaning/policy and GPU-facing execution.
- [Rendering mathematics](docs/RENDERING_MATH.md) and [benchmarking](docs/BENCHMARKING.md) — cost hypotheses, measurements, and how to interpret their limits.
- [Theory-to-implementation map](docs/THEORY_IMPLEMENTATION_MAP.md) — source-backed links from core concepts to public types, tests, samples, and remaining evidence gaps.
- [MicroBundle boundary](docs/MICROBUNDLE.md) — how Renderer capabilities may participate in composition without requiring FSM_COS.
- [Start Here](docs/START_HERE.md) — a concise orientation to the model and Workshop boundaries.
- [Implementation roadmap](docs/IMPLEMENTATION_ROADMAP.md) — prioritized completeness criteria, integration proofs, and benchmark milestones.

## Current status and evidence

Renderer is **alpha software**. The project has a .NET 10 library and automated tests for its current pure-model contracts. Repository-source integration now exposes the portable ontology **TheSingularityWorkshop.Renderer** and exact declared artifact version through `IPortableMicroBundle`. The existing numeric `BundleId` remains the Domain runtime identity for the legacy/published-package compatibility path; it is not a repository blob index or an FSM_COS platform slot. The portable declaration does not embed a content digest: immutable artifact resolution, digest verification, ontology-to-platform-local binding, and repository-backed FSM_COS runtime loading remain host-integration work. Its benchmark suite provides machine-specific measurements for selected operations; those measurements are calibration evidence, not proof that the complete system outperforms an established production renderer.

Current implementation, design intent, and exploratory demonstrations are not interchangeable. The documentation linked above identifies the relevant contracts and known boundaries. The Soldier Field browser lab is a separate Visualize consumer of Renderer policy and FSM-derived state; it demonstrates horizon-selected browser workloads, but not live camera-driven per-entity selection, geometry/mesh promotion, the live FSM bucket scheduler, or GPU timestamp benchmarking.

### CiAi evidence lane

The [CiAi Renderer Evidence workflow](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/actions/workflows/ciai-evidence.yml) is a separate, read-only observer. It checks out CiAi at an immutable source commit, observes the authoritative `build.yml` run for the exact Renderer commit, and retains JSON/Markdown evidence as a workflow artifact. The Renderer build/test workflow remains authoritative; CiAi evidence is advisory and cannot authorize merges, NuGet publication, releases, or deployment. The integration is verified on `development`: exact-head CiAi observation [#164](https://github.com/TrentBest/TheSingularityWorkshop.Renderer/actions/runs/47947976739) retained an artifact for `ea2b934c81d15fe70cb883a07ed91c4c64946be0`, with complete discovery and successful required build evidence. This remains read-only workflow observation, not release certification or publication authorization.

## Build and contribute

- SDK: .NET 10.
- Build: dotnet build TheSingularityWorkshop.Renderer.csproj
- Test: dotnet test TheSingularityWorkshop.Renderer.slnx
- Benchmark laboratory: [TheSingularityWorkshop.Renderer.Benchmarks](https://github.com/TrentBest/TheSingularityWorkshop.Renderer.Benchmarks).

Read [Architecture](docs/ARCHITECTURE.md) before changing responsibility boundaries. Keep changes measurable, preserve the library's graphics-API independence, and distinguish verified behavior from proposed architecture.

---

<p align="center">
  <img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" width="180" alt="The Singularity Workshop">
  <br>
  <a href="https://github.com/TrentBest">GitHub</a> ·
  <a href="https://github.com/TrentBest/TheSingularityWorkshop.Renderer">Renderer</a> ·
  <a href="https://github.com/TrentBest/TheSingularityWorkshop.FSM_COS/blob/development/DOCUMENTATION_STANDARD.md">Workshop documentation standard</a>
</p>
