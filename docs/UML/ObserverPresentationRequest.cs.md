# ObserverPresentationRequest.cs

**Source:** [ObserverPresentationRequest.cs](../../ObserverPresentationRequest.cs)  
**Tests:** [ObserverPresentationRequestTests.cs](../../tests/TheSingularityWorkshop.Renderer.Tests/ObserverPresentationRequestTests.cs)

## Types

- ObserverPresentationMode: five presentation modes, separate from RendererRepresentation detail tiers.
- ObservationSectionPlane: immutable normalized plane with finite normal/offset validation.
- ObserverPresentationRequest: immutable observer/source-bound request with mode-specific parameter validation.

## Contract behavior

- Requires nonblank observer/source/frame/unit identifiers and a nonnegative source revision.
- Requires exactly one defined perception channel.
- Natural opaque mode requires opacity 1; translucent mode requires opacity strictly between 0 and 1.
- Sectional cutaway requires a valid plane and rejects depth bounds.
- Depth slice requires finite ordered inclusive bounds and rejects a plane.
- Thermal/occupancy overlay requires the Thermal channel; other modes reject it.
- Matches(RenderSceneSnapshot) requires exact source ID, revision, coordinate frame, and spatial unit equality.

## Boundaries

This file describes a request, not a renderer. It does not mutate snapshots, generate sensor values, clip geometry, composite layers, schedule work, or produce pixels. The host/domain adapter supplies authoritative data; Visualize manifests it.

## Type sketch

~~~mermaid
classDiagram
    class ObserverPresentationMode {
      <<enumeration>>
      NaturalOpaque
      Translucent
      SectionalCutaway
      DepthSlice
      ThermalOccupancyOverlay
    }
    class ObservationSectionPlane {
      +Vector3 Normal
      +float Offset
      +bool IsValid
    }
    class ObserverPresentationRequest {
      +string ObserverId
      +string SourceId
      +long SourceRevision
      +string CoordinateFrame
      +string SpatialUnit
      +ObserverPresentationMode Mode
      +PerceptionChannel Channel
      +float GroundOpacity
      +ObservationSectionPlane? SectionPlane
      +double? MinimumDepth
      +double? MaximumDepth
      +bool Matches(RenderSceneSnapshot)
    }
    ObserverPresentationRequest --> ObserverPresentationMode
    ObserverPresentationRequest --> ObservationSectionPlane
    ObserverPresentationRequest --> RenderSceneSnapshot : exact revision compatibility
    ObserverPresentationRequest --> PerceptionChannel
~~~
