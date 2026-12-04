# Event Horizon frame handoff proof

This deterministic CPU-side sample composes the existing Renderer primitives into one executable vertical slice:

1. `ObserverRepresentationPolicy` selects a horizon and representation for an observer distance.
2. `ObserverRepresentationCoordinator` advances the FSM-backed representation state and issues a bucket refresh ticket.
3. `EventHorizonBucket` accepts completed preparation only while its source and invalidation generation remain current.
4. `HorizonRepresentationHandoff` keeps the outgoing representation selected until the replacement is ready and covers the current observer revision.
5. `RenderFrame` snapshots exactly one selected draw command during preparation and after commit.

The sample also supplies the previously selected horizon and a caller-owned hysteresis distance to the coordinator. A distance sample inside the inward threshold band retains the Distant representation; crossing the margin selects Near. It then deliberately invalidates a near-field refresh by advancing the observer revision while that work is pending. The sample verifies that the stale ticket is rejected and that the old representation remains in the frame. Before the replacement commits, it advances the authoritative source revision as well: the old candidate cannot commit, its bucket ticket is rejected, and a new refresh must complete for the current source and observer revisions. Only then can the Near representation replace Distant in the frame. The sample also refreshes a separately sourced lighting bucket and confirms that the geometry source revision change does not invalidate or prevent reuse of that unrelated cache.

Run from the repository root:

```sh
dotnet run --project samples/EventHorizonFrameHandoffProof/EventHorizonFrameHandoffProof.csproj
```

## Evidence boundary

This is a deterministic CPU-side orchestration proof using the public Renderer APIs. The draw command uses fixture resource identifiers and an identity view/projection matrix. It does not create geometry, schedule asynchronous work, submit to a graphics backend, produce pixels, or measure performance. The host remains responsible for preparing real representation resources and reporting readiness/coverage only after that work is complete.
