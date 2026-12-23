# Articulated Pose to Render Frame Adapter

The Renderer-owned `ArticulatedPoseRenderFrameAdapter` bridges an already-resolved articulated pose into the existing immutable scene and frame contracts without taking a dependency on Gestures.

## Boundary

The source domain (for example, Gestures) projects each resolved node into `ArticulatedPosePartSnapshot` values and packages them in an immutable `ArticulatedPoseSnapshot`:
- `PartId` is the exact source-owned articulated part key.
- `WorldTransform` is the already-composed world matrix.
- `ArticulatedPoseSnapshot.SourceId`, `SourceRevision`, and optional `SourceRevisionId` identify the authoritative source revision against which the pose was evaluated.
- `ArticulatedPoseRenderBinding` supplies the caller-owned semantic entity/part identity, semantic role, geometry/material/instance resources, draw range, and representation.

The adapter copies each world matrix verbatim. It does not apply the local transform again, derive geometry, create resources, manufacture semantic IDs, or select representation policy. The pose snapshot copies its input sequence into an immutable ordered collection.

## Revision-coherence fence

The caller supplies two independently sourced claims:
1. The authoritative scene source identity, numeric revision, and optional opaque revision token.
2. The articulated pose envelope's source identity, numeric revision, and optional opaque token, stamped by the pose producer for the revision it evaluated.

Before creating any `RenderSceneSnapshot` or `RenderFrame`, Renderer requires:
- source IDs to match using ordinal comparison;
- numeric source revisions to match exactly;
- opaque revision tokens to match exactly, including null-versus-present.

A stale numeric revision, a different source identity, or a mismatched opaque token throws `ArgumentException`. Renderer does not coerce, synthesize, hash, normalize, or replace revision tokens. The same exact token is then carried into the scene snapshot and resulting frame.

This is a coherence check, not proof that the pose producer truthfully evaluated the pose against the declared revision. The integration caller must bind the pose envelope to the revision supplied by the authoritative source; Renderer enforces equality at the final projection boundary.

## Ownership

- Gestures (or another source domain) owns procedural motion, parent-to-world kinematic resolution, and the pose-side source revision stamp.
- The authoritative scene provider owns scene identity/revision and resource catalog provenance.
- The integration caller binds the evaluated pose to the authoritative revision it consumed.
- The host owns observer identity, view matrices, and observer revision.
- Renderer owns the revision equality fence and neutral scene/frame projection.
- Visualize owns resource resolution and backend manifestation.
- Physics owns achieved physical state; this adapter makes no physical-achievement claim.

This is a typed value projection seam, not a new animation evaluator or a renderer/backend. It intentionally keeps the Renderer package independent of Gestures.
