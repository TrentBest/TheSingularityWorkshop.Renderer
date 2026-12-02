# Renderer MicroBundle

## Capability and composition boundary

Renderer is intended to be discovered and composed by FSM_COS as a **MicroBundle**. NuGet packages may be used to build Renderer and resolve ordinary build-time dependencies; a NuGet package is not, by itself, proof of the runtime capability-delivery path.

FSM_COS owns discovery, resolution, verification, loading, composition, and runtime lifecycle. Renderer owns its capability implementation and renderer-facing contracts. Renderer must not depend upward on FSM_COS.

## Current identity contracts

There are two compatibility surfaces today:

- **Published-package compatibility path:** the shared released MicroBundleDomain contract does not yet expose `IPortableMicroBundle`. This build path retains the numeric `RendererMicroBundle.BundleId` passed to `MicroBundleDescriptor`, with descriptor version and provider label `Renderer`. The existing numeric FSM_COS catalog/reference path remains usable.
- **Repository-source integration path:** when built with `WorkshopUseRepositorySources=true`, Renderer additionally implements `IPortableMicroBundle`. It exposes canonical ontology `TheSingularityWorkshop.Renderer`, exact declared artifact version `0.1.0-alpha.2`, and an empty portable dependency list matching its current descriptor/runtime dependency projections.

The portable identity declaration does **not** embed a SHA-256 digest. The immutable repository artifact resolver must supply and verify the digest for the exact artifact bytes. A source-declared version is not a content digest and must not be treated as immutable artifact proof.

The existing numeric `BundleId` is retained as the Domain-level runtime identity for compatibility with current MicroBundleDomain/FSM_COS contracts. It is **not** a repository blob index and is **not** an FSM_COS platform-local slot. The portable ontology, repository artifact address, Domain runtime ID, and platform-local slot are distinct identities and must be explicitly bound by the host.

## Portable ontology and repository composition status

The portable semantic identity for this capability is:

    TheSingularityWorkshop.Renderer

The portable reference shape is:

    (ontology string, exact artifact version, verified SHA-256)

The source integration currently declares the ontology and version and proves the portable contract/dependency projections. It does not yet retrieve an immutable artifact, verify its digest, resolve the ontology to a platform-local slot, bind that slot to the Domain runtime ID, or prove repository-backed FSM_COS composition. Those responsibilities belong to the owning repository/catalog/materializer and host boundary, coordinated in AnyApp.

A repository may use a local numeric handle for efficient blob lookup, but that handle must remain storage-local and distinct from both the portable ontology and runtime identities.

## Capability family

The core Renderer capability can grow related capabilities under its intended ontology:

    TheSingularityWorkshop.Renderer
    ├── Renderer core
    ├── Renderer.Cartoon
    ├── Renderer.Reality
    ├── Renderer.LowPoly
    ├── Renderer.Semantic
    ├── Renderer.Terrain
    └── future rendering capabilities

These names illustrate possible capability boundaries, not a commitment to create a separate artifact for each one. A capability should become an independently resolved MicroBundle when it has a distinct composition, configuration, lifecycle, dependency, versioning, or arbitration reason to exist.

## Ownership

The Renderer MicroBundle provides observer-relative representation, semantic observation contracts, and computational-detail policy. It does not own FSM_COS composition or runtime lifecycle; authoritative Experience/world meaning or persistent world storage; GUI interaction semantics; Visualize's pixel/scene manifestation; or CPU/GPU provider execution and native graphics APIs.

The intended responsibility flow is:

    Experience: authoritative meaning and state
            |
            v
    Renderer: observer-relative representation
              and semantic observation contracts
            |
            v
    Computation: workload description and provider selection
            |
            +--> CPU execution MicroBundle
            +--> GPU execution MicroBundle
            |
            v
    Visualize / host: manifestation

## Implementation status

Implemented in Renderer:

- Numeric MicroBundle compatibility behavior remains intact.
- Repository-source builds expose `IPortableMicroBundle`.
- Portable ontology and exact declared version are tested.
- Current empty portable, descriptor, and runtime dependency projections are tested for parity.

Still outstanding at the host/repository boundary:

- Immutable repository artifact acquisition and SHA-256 verification.
- Portable ontology/version/digest resolution through the existing repository catalog and materializer.
- Explicit ontology → FSM_COS platform-local slot → Domain runtime-ID binding.
- Atomic, fail-closed preload and complete repository-backed Renderer → Visualize composition proof.

The portable declaration is therefore a completed Renderer-side contract slice, not a claim that the complete durable artifact publisher, portable resolver, or end-to-end repository-to-FSM_COS loading path is complete. Ordinary NuGet dependencies remain build-time implementation concerns, not proof of runtime MicroBundle consumption.

## Rule for future work

> Does this belong to Renderer’s implementation, the portable MicroBundle artifact, repository resolution, FSM_COS composition, or a neighboring execution/presentation capability?

Keep each responsibility on its owning side of the boundary, and keep current executable behavior distinct from target architecture.
