# Obstruction and sensor-specific visibility

**Status:** Pairwise and multi-obstruction CPU visibility-policy models plus deterministic bucket-invalidation contract. The visibility policy is not yet wired to the production render path.

## Why it exists

Event Horizon selection alone does not answer whether an observer can see or interact with an entity. A soldier behind a wall, inside a vehicle, or behind another soldier can exist and remain relevant while ordinary sight, interaction, and thermal presentation disagree about what is available.

The first step is a cheap projected-rectangle test. It answers whether an obstruction is a plausible occluder before the Renderer pays for more detailed visibility work. It must not become the final authority for pixel-perfect silhouettes, collision, or all-obstruction composition.

## Pairwise data contract

- Subject: stable entity/representation identity, projected bounds, depth, exactly one selected perception channel.
- Obstruction: stable identity, projected bounds, depth, opacity, and zero or more defined perception channels it blocks.
- Observer: projection and channel policy; changing observer pose invalidates affected projected bounds.
- Result: no occlusion, partial occlusion, full rectangle occlusion, or invalid input; include the covered fraction and whether the subject may be skipped for that channel.

The active channel is one defined flag, not a combined mask. The obstruction's blocked-channel mask may combine defined flags. Unknown bits, an empty active channel, or a multi-channel active value produce an explicit invalid result and **must not cull the subject**. ProjectedRect uses a caller-defined projection-space coordinate system. Depth is also caller-defined, with the contract that smaller depth values mean nearer. This keeps the core independent of a graphics API and avoids introducing engine-specific vector types.

## Ordering and rejection

1. Detect invalid rectangles, depths, opacity, or perception-channel values. Invalid data is reported explicitly and **must not cull the subject**; preserve it conservatively until a valid visibility result is available.
2. If the obstruction is farther away, does not overlap, or does not block the active channel, retain the subject.
3. A bounding rectangle alone never proves full occlusion. Only when a nearer opaque obstruction is explicitly marked as a known filled coverage rectangle and contains the complete subject rectangle may the subject be omitted for that perception channel.
4. If the rectangles overlap only partially, keep the subject eligible and composite the obstruction after its behind-subject contribution, or use an equivalent depth/mask solution in the selected backend.
5. If the sensor channel is not blocked, the subject remains eligible even when visible-light presentation is fully occluded.

The pairwise API remains available for one obstruction. `AssessAgainstMany` now computes the geometric union of multiple clipped, opaque, known-filled rectangles using an X-sweep and merged vertical intervals. It never adds per-obstruction percentages: overlapping area is counted once. Only nearer, channel-blocking rectangles contribute; translucent or uncertain bounds keep the subject eligible. Full suppression is permitted only when the known-filled union covers every part of the subject rectangle.

## Sensor policy

Blocking is channel-specific, not a single global IsVisible flag. A wall may block ordinary visible light but permit a fictional thermal sensor to present a heat signature. Another material may attenuate or block both. A penetrating sensor is only a policy channel here; it does not claim realistic radar physics.

Sensor output is a different representation of the same source entity. It must not create a second authoritative entity or silently change the entity's underlying world state.

## Relationship to Event Horizons

Obstruction results are inputs to work selection:

- fully occluded for the active channel: skip channel-specific geometry/shading work where no other obligation requires it;
- partially occluded: retain the subject and resolve the obstruction using masks, depth, or compositing;
- visible through a sensor: use that sensor's representation and quality policy;
- newly exposed after observer movement or obstruction change: invalidate affected visibility results and refresh eligible representations.

Visibility does not automatically delete an entity, disable simulation, or remove interaction. Those are separate policies. For example, thermal gear may reveal an entity visually while interaction remains unavailable through a sealed wall.

## Current limits and proof

The C# contract provides projected-rectangle overlap, containment, pairwise coverage, depth ordering, opacity handling, per-channel blocking, and an explicit full-coverage guarantee required before a subject may be culled. `AssessAgainstMany` adds deterministic rectangle-union coverage across multiple obstructions. Focused tests cover overlapping walls whose naive summed coverage exceeds 100%, disjoint coverage with a gap, complete union coverage, thermal-channel bypass, behind-subject and translucent obstructions, malformed channel masks, and conservative invalid-input handling. The runnable [Multi-obstruction Observatory proof](../samples/MultiObstructionObservatoryProof/README.md) writes a JSON trace and SVG from the public API.

`VisibilityBucketInvalidationTests` now composes the existing `EventHorizonBucket` source revisions with `EventHorizonBucketDependencyGraph`: observer-projection and obstruction-set revisions independently invalidate a visibility result and its transitive geometry output, stale in-flight visibility work is rejected, and unrelated simulation work remains reusable. This proves the cache-invalidation policy seam only; it does not wire visibility into a production render path.

Camera projection, pixel masks, depth-buffer integration, thermal rendering, interaction reachability, and a real consumer-owned observer/obstruction feed remain unimplemented. The rectangle-union resolver is a deterministic broad-phase policy proof, not a pixel-perfect or production render-path implementation. The next vertical slice is a consumer-owned observer/obstruction feed with stable identities and source revisions, followed by a Visualize manifestation.
