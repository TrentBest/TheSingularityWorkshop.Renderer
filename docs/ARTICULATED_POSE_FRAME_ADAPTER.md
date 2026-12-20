# Articulated Pose to Render Frame Adapter

The Renderer-owned `ArticulatedPoseRenderFrameAdapter` bridges an already-resolved articulated pose into the existing immutable scene and frame contracts without taking a dependency on Gestures.

## Boundary

The source domain (for example, Gestures) projects each resolved node into `ArticulatedPosePartSnapshot`:
- `PartId` is the exact source-owned articulated part key.
- `WorldTransform` is the already-composed world matrix.
- `ArticulatedPoseRenderBinding` supplies the caller-owned semantic entity/part identity, semantic role, geometry/material/instance resources, draw range, and representation.

The adapter copies the world matrix verbatim. It does not apply the local transform again, derive geometry, create resources, manufacture semantic IDs, or select representation policy.

## Provenance

`CreateSnapshot` requires the authoritative source ID, monotonic revision, coordinate frame, spatial unit, and resource catalog. An opaque source revision token may accompany the numeric revision. `CreateFrame` additionally requires the host-supplied observer ID and observer revision and stamps both onto the returned `RenderFrame`.

Missing or unused part mappings are rejected. Duplicate articulated part IDs are rejected. Duplicate semantic entity parts are validated by `RenderSceneSnapshot`, which requires explicit unique `RenderEntityPartId` values when one semantic entity expands into multiple draw parts. Resource kinds, ranges, and matrices are validated by the existing Renderer contracts.

## Ownership

- Gestures (or another source domain) owns procedural motion and parent-to-world kinematic resolution.
- The source/scene provider owns semantic identities, source revision, resource IDs, geometry, and materials.
- The host owns observer identity, view matrices, and observer revision.
- Renderer owns this projection adapter and its frame contract.
- Visualize owns resource resolution and backend manifestation.
- Physics owns achieved physical state; this adapter makes no physical-achievement claim.

This is a typed value projection seam, not a new animation evaluator or a renderer/backend. It intentionally keeps the Renderer package independent of Gestures.
