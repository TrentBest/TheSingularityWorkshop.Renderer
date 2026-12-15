# Multidimensional Observer Pipeline — Composition Contract

> Status: partial executable foundations plus an open composition gate. The distance-policy coordinator now has an explicit fail-closed outcome for an unachievable minimum representation. The multidimensional candidate-to-horizon/bucket composition described below is still not implemented as one public pipeline.

## Current executable pieces

Renderer currently has two distinct decision paths:

1. `DeterministicRepresentationPolicy` ranks host-supplied candidates using projected size, visibility confidence, semantic salience, observer role, task intent, component-wise minimum fidelity, and independent estimated resource ceilings. It returns a selected candidate or an explicit no-selection decision. Candidate IDs are unique within a selection; candidate hysteresis is scoped to observer ID, observer role, and authoritative source identity. `RepresentationObservation` now carries both authoritative source revision and observer/view revision, and `RepresentationSelectionDecision` preserves both revisions so a future composition boundary can compare the exact inputs used for selection with the revisions admitted by the bucket coordinator.
2. `ObserverRepresentationCoordinator` applies distance-based `ObserverRepresentationPolicy` selection, retains the selected Event Horizon identity, advances the bucket's FSM representation state, and requests refresh work or confirms valid cache reuse. Each bucket has independent cadence, invalidation, and refresh-ticket generations.

These paths are tested independently. The distance-policy coordinator additionally rejects an unachievable minimum before any bucket revision, invalidation, cadence metric, refresh ticket, or FSM state is changed; the result reports `IsFeasible == false` and does not claim cache reuse. Renderer now also provides `RepresentationCandidateTargetMap`: an immutable host/domain-owned mapping that requires unique explicit candidate-ID-to-`RepresentationTarget` rules, validates coverage of an offered candidate set, and combines distance baseline, candidate target, and correctness floor monotonically. Its tests cover missing mappings, duplicate mappings, order-independent resolution, and non-demoting floor composition. This is an executable mapping primitive—not yet the public composition that connects selection to horizon, bucket, cadence, and refresh lifecycle.

## Required composition order

The composed path must preserve the distinct responsibility of each policy:

1. **Validate provenance.** The observation's source ID/revision and observer ID/role/revision must describe the same evaluation. The candidate policy now carries observer revision alongside source revision, but the composed boundary must still compare both identities and revisions against the authoritative request before mutating coordinator/FSM/bucket state.
2. **Select a feasible candidate.** Run the multidimensional policy against the caller's component-wise minimum profile and independent resource budget. Costs remain host-supplied estimates, not measured GPU results.
3. **Resolve candidate-to-target mapping explicitly.** Use `RepresentationCandidateTargetMap` supplied by the host/domain. It rejects duplicate rules, resolves by exact candidate identity, and can validate complete coverage of the offered candidate set. Do not infer a target from candidate ID text, enum ordering hidden in a profile, or score. The mapping primitive now exists; wiring it into the coordinator is still outstanding.
4. **Combine floors monotonically.** `RepresentationCandidateTargetMap.Promote` combines the distance baseline, mapped candidate target, and caller correctness floor by choosing the most demanding target. No input can demote another. The composed coordinator must resolve that promoted target through the existing horizon rules so horizon identity and cadence travel together.
5. **Resolve the bucket explicitly.** The selected horizon and any domain bucket mapping identify the bucket. If multiple buckets exist within a horizon, bucket selection must not depend on dictionary enumeration or a display name parsed from a string.
6. **Apply cadence and refresh state.** `ObserverRepresentationCoordinator.Evaluate` now accepts `minimumUpdateCadenceHz` (zero by default for compatibility), resolves the selected bucket, and rejects a bucket whose `UpdatesPerSecond` is below that requirement before source/observer revisions, invalidation, cadence counters, refresh tickets, or FSM state can change. Exact-match and fail-closed/no-mutation regression tests cover this boundary. The multidimensional caller must pass the selected candidate profile's `UpdateCadenceHz`; the candidate selector/map are not yet wired into one public pipeline. Only after all preflight checks pass may the coordinator advance FSM state and issue a refresh ticket or confirm valid reuse.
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
- [x] The coordinator rejects a selected bucket whose cadence is slower than a caller-supplied candidate minimum cadence before any bucket/FSM mutation; exact-match cadence is accepted. The full candidate-to-coordinator call path remains to be composed.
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
