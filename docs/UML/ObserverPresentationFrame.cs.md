# ObserverPresentationFrame

Implementation: [ObserverPresentationFrame.cs](../../ObserverPresentationFrame.cs)  
Tests: [ObserverPresentationFrameTests.cs](../../tests/TheSingularityWorkshop.Renderer.Tests/ObserverPresentationFrameTests.cs)  
Contract: [Observer presentation frame handoff](../OBSERVER_PRESENTATION_FRAME.md)

```mermaid
classDiagram
    class RenderSceneSnapshot {
        +SourceId
        +SourceRevision
        +CoordinateFrame
        +SpatialUnit
        +CreateFrame(view, observerId, observerRevision)
    }
    class ObserverPresentationRequest {
        +ObserverId
        +SourceId
        +SourceRevision
        +CoordinateFrame
        +SpatialUnit
        +Mode
        +Matches(snapshot) bool
    }
    class ObserverPresentationFrame {
        +Request
        +Frame
    }
    class RenderFrame {
        +SourceId
        +SourceRevision
        +ObserverId
        +ObserverRevision
        +Commands
    }
    ObserverPresentationFrame --> RenderSceneSnapshot : validates
    ObserverPresentationFrame --> ObserverPresentationRequest : retains
    ObserverPresentationFrame --> RenderFrame : creates
```

The wrapper validates provenance and retains intent; it does not alter geometry or produce pixels.
