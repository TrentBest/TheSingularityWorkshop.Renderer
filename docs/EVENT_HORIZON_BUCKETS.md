# Event Horizon Buckets

## What a bucket is

An **Event Horizon** chooses the computational detail and freshness policy appropriate to an observer. A **bucket** partitions the work inside that horizon by a domain or population that can be refreshed independently.

A horizon is not one indivisible image, and a bucket is not necessarily one texture.

```text
Event Horizon: Near
├── Environment     geometry + static resources
├── Constructs      authored structures
├── Motion          transforms and animation samples
├── Lighting        light lists and derived lighting
├── Shadows         visibility/shadow representation
└── Zombies         individual or cohort representation

Event Horizon: Far
├── Environment     reusable distant representation
├── Motion          sampled or aggregate movement
├── Lighting        simplified/aggregated light contribution
├── Shadows         lower-cost shadow representation
└── Zombies         instanced or population aggregate
```

The names are examples, not a fixed enum. An experience can define its own domains. A zombie-survival game may have a Zombies cohort; an architectural viewer need not.

## Why buckets are independent

Geometry, motion, lighting, shadows, and population do not necessarily change at the same time or at the same rate.

- A transform can change while geometry resources remain valid.
- A light can change while object geometry remains valid.
- A far population can retain an aggregate representation while near entities are animated individually.
- A freshness deadline can request work without making a still-valid cached result disappear.
- A membership change should invalidate the buckets whose contents changed, not every bucket in the scene.

The governing rule is **invalidate by dependency, not by proximity or habit**. A far representation remains visible and reusable until a correctness-relevant change makes it stale or a replacement is safely ready.

## How membership works

`EventHorizonBucketMembershipIndex` tracks stable member IDs for one visual domain. Within that index, one member belongs to at most one bucket at a time. `Move` transfers a member between buckets and marks both affected buckets dirty. This supports near/far cohort transitions without leaving the same membership in both buckets.

Use a separate index for each domain. The same soldier may have independent memberships in Geometry, Motion, Lighting, and Semantics because those are separate computational responsibilities.

```csharp
var near = new EventHorizonBucket(
    "Zombies",
    new EventHorizon("Near", maximumDistance: 100, updatesPerSecond: 30),
    updatesPerSecond: 30);

var far = new EventHorizonBucket(
    "Zombies",
    new EventHorizon("Far", maximumDistance: 10_000, updatesPerSecond: 1),
    updatesPerSecond: 1);

var population = new EventHorizonBucketMembershipIndex();
population.Add("cohort:42", near);

// When policy decides this cohort belongs to the far horizon:
population.Move("cohort:42", far);
```

The membership index is not a spatial partitioner, a horizon-selection algorithm, or a population simulator. The caller decides when a member should move. Simulation, collision, damage, and authoritative gameplay must not silently inherit a bucket's visual refresh rate.

## Evaluating multiple buckets in one horizon

A single observer coordinator may contain several named buckets for the same selected horizon. Each bucket receives its own FSM representation context, observer-revision tracking, refresh tickets, cadence, invalidation state, and reuse metrics. Evaluate each visual domain independently by its bucket name:

```csharp
var coordinator = new ObserverRepresentationCoordinator(
    policy,
    [geometryBucket, motionBucket, lightingBucket],
    contextName: "player-observer");

// Each call selects the same observer-relative horizon, but advances
// and evaluates only the named bucket's independent state.
var geometry = coordinator.Evaluate(
    distance, sourceRevision, observerRevision, now, bucketName: "Geometry");
var motion = coordinator.Evaluate(
    distance, sourceRevision, observerRevision, now, bucketName: "Motion");
var lighting = coordinator.Evaluate(
    distance, sourceRevision, observerRevision, now, bucketName: "Lighting");
```

When a horizon contains exactly one bucket, `bucketName` may be omitted for compatibility with the simple case. When it contains multiple buckets, the name is required; silently choosing one would leave other visual domains unevaluated. Bucket names must be unique within their horizon, but may be reused in another horizon.

This coordinator evaluates policy and bucket state; it does not build images or schedule GPU work. The returned ticket identifies only the selected bucket's refresh attempt. The host/Visualize adapter owns the produced image or other resource and reports completion only after the replacement is ready.

## Bucket-level work admission before member traversal

`EventHorizonBucketWorkScheduler` adds a deliberately small host-facing admission pass. The host supplies the buckets for one already-selected horizon and one visual domain. The scheduler performs one cadence/validity check per bucket. If a bucket is not due and its cached output is still valid, it records reuse and returns an empty member list. It snapshots stable member IDs only for buckets that actually receive a refresh ticket. The returned snapshot is read-only and remains stable if live membership changes later; that later change invalidates the bucket generation and prevents the old ticket from publishing.

```csharp
var buckets = new[] { farGeometry, farMotion, farPopulation };
var admissions = new EventHorizonBucketWorkAdmission[buckets.Length];
var count = new EventHorizonBucketWorkScheduler().Admit(
    farHorizon, buckets, populationMembership, now, admissions);

for (var i = 0; i < count; i++)
{
    var admission = admissions[i];
    if (admission.CanReuseCachedRepresentation)
        continue;
    if (admission.RequiresRetry)
        continue; // invalidated between the due check and reuse check

    // Only due buckets expose their stable member snapshot.
    Prepare(admission.Bucket, admission.Members, admission.RefreshTicket!.Value);
}
```

This is the next level after the squared-distance horizon gate: classify cheaply, retain the horizon, check each domain bucket, and enumerate a cohort only when its own cadence or invalidation admits work. A not-due distant population does not incur a member-list copy or per-member preparation decision in this pass. Buckets remain independent; one dirty geometry bucket does not force motion or population work.

The admission is a snapshot, not a lock held across preparation. If membership changes after a ticket is issued or while the member snapshot is being captured, the membership index invalidates the bucket generation and `TryCompleteRefresh` rejects the stale ticket. The host must retry from current membership. `RequiresRetry` covers the narrower race where invalidation lands between the cadence check and the cache-reuse check.

The scheduler still enumerates the supplied bucket collection, does not maintain a spatial index, and does not discover which source events matter. The host must already know the relevant horizon/domain buckets. This is a deterministic work-admission primitive, not proof of population-scale speedup; benchmark bucket checks, member snapshots, allocations, and preparation work against an always-enumerate baseline.

## Lighting and shadow buckets as independent domains

Lighting and Shadows are separate buckets, even when they share one Event Horizon. Give each its own configured cadence, membership index, source revisions, and refresh ticket. A light-source update should invalidate only the derived outputs that declare a dependency on it; it should not rebuild geometry or unrelated horizons.

The [Lighting and Shadow Event Horizon proof](../samples/LightingShadowHorizonProof/README.md) runs this boundary with a fixed perimeter light and two soldiers carrying two headlamps each. Its fixture uses 30 Hz near lighting, 15 Hz near shadows, 2 Hz far lighting, and 0.5 Hz far shadows. These values demonstrate independent configuration; they are not recommended defaults.

The proof also moves one headlamp between horizon cohorts using separate membership indexes for lighting sources and shadow casters. The dependency graph propagates lighting invalidation to the matching shadow bucket. Far caches remain reusable after a near-only source revision, while a genuine horizon crossing invalidates both affected cohorts.

Renderer controls only presentation work admission and cache validity. Physics continues at its authoritative cadence for collision, damage, hazards, and physical state. Visualize owns backend-facing illumination, shadowing, and resource execution.

**Evidence boundary:** the sample proves CPU-side cadence, cache reuse, membership transfer, and selective invalidation. It does not calculate illumination, visibility, geometric occlusion, shadow maps, or GPU performance.

## Validity, cadence, and safe refresh

Each bucket owns its cadence, dirty reasons, source revision, cache validity, and refresh history. A due refresh does not itself invalidate a valid representation.

```text
valid cached representation
          |
          +-- cadence not due --> reuse
          |
          +-- cadence due ------> keep old output visible
                                   |
                                   v
                              build candidate
                                   |
                      +------------+-----------+
                      |                        |
                 ticket current            ticket stale
                      |                        |
                 accept output            reject output
```

A refresh ticket captures the bucket identity, invalidation generation, and source revision. If the source or dependencies change during processing, the result is rejected rather than published as current. The previous cache is not overwritten by stale work.

`EventHorizonBucketDependencyGraph` declares input-to-dependent relationships. Invalidation propagates transitively across horizons, and cycles are rejected. A newly added dependency also invalidates any dependent result that may have been built before that dependency was declared.

`HorizonRepresentationHandoff` applies the corresponding presentation rule: the current representation remains selected while a candidate is prepared. A handoff can commit only when the candidate is ready, covers the observer view, and matches the current source and observer revisions. The code represents coverage as an input; it does not yet calculate reprojection or disocclusion coverage.

## Connecting refresh tickets to visible representation handoff

The two validity checks solve different problems and must both succeed before a host treats replacement output as current:

1. `EventHorizonBucket.TryCompleteRefresh` accepts the work only if its bucket identity, invalidation generation, and source revision still match the issued ticket.
2. `HorizonRepresentationHandoff.TryCommit` promotes the candidate only if it is ready, covers the current observer view, and matches the current source and observer revisions.

The integration regression `BucketRepresentationHandoffIntegrationTests` exercises both contracts in one deterministic sequence. It starts with visible geometry, changes the source twice while the first replacement is in flight, rejects that stale ticket, keeps the old geometry selected, then accepts and promotes a replacement built from the latest source revision. A separate lighting bucket remains valid and records reuse throughout.

These APIs intentionally remain separate: the bucket validates cached-work freshness; the handoff validates which prepared representation may be selected. The host coordinates them and must re-check the current revisions at promotion time. If observer movement or another invalidation occurs between cache acceptance and promotion, the host must keep the old visible representation and reprepare or invalidate the candidate as appropriate. This is not a cross-object atomic transaction and does not imply GPU resource synchronization.

## Prepared bucket pipelines and FSM execution

`PreparedBucketPipeline` is the runtime-facing contract for a bucket sequence already selected by the composition host. It snapshots the ordered stages and merges bundle-owned defaults with explicit experience overrides. An empty override set is valid; omitted values retain defaults.

`RendererPipelineStage` declares stable stage identity and prerequisites. Preparation rejects duplicate identities, missing prerequisites, and prerequisites placed after the dependent stage. Ordered `RendererPipelineStageContribution` values insert optional stages before an existing stage. The composition host supplies the base sequence and contributions; Renderer does not inspect the MicroBundle catalog or run arbitration.

`PreparedBucketPipelineExecution` executes the prepared sequence through an FSM_API instance. Each FSM update invokes at most one stage callback. The execution exposes `Advance()` for a deterministic single-bucket step, and its handle is registered in the named `Renderer.PreparedPipeline` processing group for host-driven group updates when appropriate. The host must choose one stepping path per tick rather than advancing the same handle twice. The runtime supplies one callback for each selected stage and a publication gate that returns whether the result was accepted. A missing stage callback is rejected before execution; a callback exception moves the FSM to `Failed`. The publication gate is reached only after every selected stage succeeds. A thrown exception or rejected publication gate leaves the execution failed rather than finalized; this lets a bucket refresh-ticket check veto stale output.

The FSM definition is shared; each bucket execution has its own context and handle. The prepared definition can therefore be reused for separate bucket instances without sharing their stage progress or failure state. Runtime data changes invalidate bucket outputs through the existing bucket/dependency APIs; they do not rerun forge-time preparation or change the prepared stage order.

This is a backend-free execution proof. It does not claim GPU scheduling, cross-bucket resource synchronization, or an end-to-end frame-time improvement. The host still owns arbitration, convergence, and deciding when these prepared FSM instances are advanced.

## Measuring the work

The bucket exposes a diagnostic snapshot with counts for cadence checks, due/not-due results, refresh attempts, accepted/rejected refreshes, invalidations, observed invalidation reasons, and explicit cache reuse.

A consumer calls `TryRecordReuse` only when it actually reused a valid cached representation. The counter is not inferred from a low refresh rate. These counts make it possible to distinguish “the cache could have been reused” from “the pipeline did reuse it.”

They are **work-accounting signals, not proof of a frame-time or energy improvement**. End-to-end performance still needs repeatable workloads measuring CPU preparation/scheduling, allocations, transferred bytes, GPU stage timings, cache memory, and frame-time percentiles on recorded hardware.

## A complete selective-refresh scenario

The regression scenario in `EventHorizonWorkloadScenarioTests` exercises the policy as one chain rather than testing each primitive in isolation:

1. Prepare valid representations for near geometry, near lighting, far shadows, and an unrelated far population.
2. Declare geometry → lighting → shadows dependencies.
3. Change the geometry source revision.
4. Verify lighting and shadows become invalid, while the unrelated far population remains valid and records explicit cache reuse.
5. Refresh the invalidated chain and verify the resulting representations are accepted.

This demonstrates the intended correctness boundary: **a source change propagates to declared dependents, not every bucket in the scene**. The scenario uses the real Renderer bucket APIs and deterministic timestamps. It is a policy regression test—not a live renderer, a GPU execution test, or a performance benchmark.

## Current boundaries

Implemented in the backend-free Renderer model:

- independently named buckets with separate cadence and validity;
- source-revision and dirty-reason tracking;
- stale refresh rejection;
- per-domain member-to-bucket tracking and membership invalidation;
- transitive dependency invalidation and cycle prevention;
- explicit cache-reuse and refresh outcome counters;
- safe candidate handoff checks for readiness, coverage, and revisions.

Not implemented by these primitives:

- spatial indexing or automatic horizon assignment;
- actual GPU resources, drawing, or persistent rendered textures;
- observer reprojection, parallax reconstruction, or filling newly exposed regions;
- forge-time MicroBundle arbitration and convergence (owned by the composition host);
- a measured end-to-end performance result.

Those boundaries are deliberate: the validity model can be tested without selecting a graphics API, while the eventual backend must prove that its cache representation remains correct as the observer moves.
