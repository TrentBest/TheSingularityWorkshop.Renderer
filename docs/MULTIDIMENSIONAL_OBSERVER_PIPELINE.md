# Multidimensional Observer Pipeline — Composition Contract

> Status: partial executable foundations plus an open composition gate. The distance-policy coordinator now has an explicit fail-closed outcome for an unachievable minimum representation. The multidimensional candidate-to-horizon/bucket composition described below is still not implemented as one public pipeline.

## Current executable pieces

Renderer currently has two distinct decision paths:

1. `DeterministicRepresentationPolicy` ranks host-supplied candidates using projected size, visibility confidence, semantic salience, observer role, task intent, component-wise minimum fidelity, and independent estimated resource ceilings. It returns a selected candidate or an explicit no-selection decision. Candidate IDs are unique within a selection; candidate hysteresis is scoped to observer ID, observer role, and authoritative source identity. `RepresentationObservation` now carries both authoritative source revision and observer/view revision, and `RepresentationSelectionDecision` preserves both revisions so a future composition boundary can compare the exact inputs used for selection with the revisions admitted by the bucket coordinator.
2. `ObserverRepresentationCoordinator` applies distance-based `ObserverRepresentationPolicy` selection, retains the selected Event Horizon identity, advances the bucket's FSM representation state, and requests refresh work or confirms valid cache reuse. Each bucket has independent cadence, invalidation, and refresh-ticket generations.

These paths are tested independently. The distance-policy coordinator additionally rejects an unachievable minimum before any bucket revision, invalidation, cadence metric, refresh ticket, or FSM state is changed; the result reports `IsFeasible == false` and does not claim cache reuse. The missing seam remains an explicit, tested composition that connects a selected multidimensional candidate to a horizon, bucket, cadence, and refresh lifecycle.

## Required composition order

The composed path must preserve the distinct responsibility of each policy:

1. **Validate provenance.** The observation's source ID/revision and observer ID/role/revision must describe the same evaluation. The candidate policy now carries observer revision alongside source revision, but the composed boundary must still compare both identities and revisions against the authoritative request before mutating coordinator/FSM/bucket state.
2. **Select a feasible candidate.** Run the multidimensional policy against the caller's component-wise minimum profile and independent resource budget. Costs remain host-supplied estimates, not measured GPU results.
3. **Resolve candidate-to-target mapping explicitly.** A selected candidate must map to a `RepresentationTarget` through explicit host/domain configuration or explicit candidate metadata. Do not infer a target from candidate ID, enum ordering hidden in a profile, or score. This mapping is the missing domain decision and must be validated for completeness and determinism.
4. **Combine floors monotonically.** The distance policy supplies the baseline target. The candidate's explicit target and the caller's correctness floor may promote that baseline; neither may silently demote it. Resolve the promoted target through the existing horizon rules so horizon identity and its cadence travel together.
5. **Resolve the bucket explicitly.** The selected horizon and any domain bucket mapping identify the bucket. If multiple buckets exist within a horizon, bucket selection must not depend on dictionary enumeration or a display name parsed from a string.
6. **Apply cadence and refresh state.** The selected candidate profile's minimum update cadence must be compatible with the selected bucket's `UpdatesPerSecond`. A bucket that cannot meet the required rate is not a valid execution choice. Only after all preflight checks pass may the coordinator advance FSM state and issue a refresh ticket or confirm valid reuse.
7. **Publish only current work.** Refresh completion must continue to pass the bucket ticket/generation and source-revision checks. Observer revision and membership revision must also be validated by the eventual immutable frame/bucket publication contract. A stale result must not replace current output. `HorizonRepresentationHandoff` rejects negative source and observer revisions at construction/staging and rejects negative update/commit revisions before mutating the pending or current selection.

## No-feasible-candidate behavior

A no-selection result is a first-class outcome, not a reason to pick the cheapest rejected candidate or lower the requested fidelity.

- Do not advance the selected representation FSM, issue a replacement refresh ticket, or report a successful candidate selection.
- Do not claim a cached representation is reusable unless its own provenance, membership, observer revision, and component-wise fidelity are independently known to satisfy the current request. The current bucket cache contract does not yet carry the full candidate profile needed to prove that.
- Preserve the last committed visible representation where the presentation handoff can safely do so; continuity is not proof that the requested fidelity floor is met.
- The distance-only coordinator now returns an explicit unsatisfied evaluation (`IsFeasible == false`, `Decision.MinimumRepresentationSatisfied == false`) with no refresh ticket and no cache-reuse claim. It resolves the diagnostic bucket but leaves its source/observer revisions, dirty reasons, metrics, and FSM state untouched. The multidimensional candidate pipeline still needs richer rejection reasons and provenance-aware feasibility. The coordinator also rejects negative source or observer revisions before policy selection, bucket lookup, cadence checks, or FSM mutation; regression coverage verifies that invalid provenance leaves bucket metrics, dirty reasons, cached revision, and FSM state unchanged.

## Acceptance tests required before public API

- Candidate mapping is complete, deterministic, and independent of collection enumeration order.
- Distance baseline, candidate target, and correctness floor combine monotonically; a floor promotion selects the corresponding horizon and bucket.
- A selected candidate cannot be routed to a bucket whose cadence is slower than its required update cadence.
- Candidate selection with mismatched source identity/revision or observer identity/role/revision is rejected before FSM or bucket mutation. The handoff also rejects negative source/observer revisions at every ingress and commit boundary without changing the visible or pending selection.
- [x] An unachievable distance-policy minimum returns `IsFeasible == false`, issues no refresh ticket, does not advance FSM state, does not mutate bucket revisions/dirty reasons/metrics, and does not claim cache reuse. The multidimensional no-feasible path still needs candidate rejection reasons and provenance/fidelity evidence.
- [ ] No feasible multidimensional candidate issues no refresh ticket, does not advance FSM state, and does not silently reuse output whose fidelity/provenance cannot be proven.
- A feasible candidate selects the expected horizon/bucket and preserves its identity through refresh and publication.
- A source, observer, or membership change during preparation rejects stale output without invalidating unrelated bucket work.
- Reuse and refresh outcomes are distinguishable and observable; estimates are never described as measured backend execution.

## Ownership boundaries

- **Renderer:** candidate ranking, target/horizon/bucket policy, fidelity and cadence compatibility, refresh validity, neutral provenance and publication contracts.
- **FSM_API:** state-machine execution and processing-group mechanics; it does not decide domain meaning or candidate quality.
- **Host/world/experience:** authoritative state, observer facts, candidate supply, resource estimates, and explicit domain mapping from candidate to target/bucket.
- **Visualize:** presentation realization, retained-image mapping, GPU/resource execution, and consumer-side cache implementation.
- **StoryBuilder:** visitor journey, narrative pacing, Pages artifact, and truthful presentation of the current proof versus future work.

No dependency on Visualize, GUI, browser, WPF, Unity, or FSM_COS is introduced into Renderer by this contract.
