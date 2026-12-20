using System.Collections.Generic;

namespace TheSingularityWorkshop.Renderer;

/// <summary>The platform-neutral result of observer-relative rendering decisions for one frame.</summary>
public sealed class RenderFrame
{
    /// <summary>Creates a frame without source provenance or retained-image compositions.</summary>
    public RenderFrame(RenderView view, IEnumerable<RenderDrawCommand> commands)
        : this(view, commands, null, 0, Array.Empty<RenderImageComposition>(), null, null, 0, null, null, true)
    {
    }

    /// <summary>Creates a frame with ordered retained-image compositions and no scene-source provenance.</summary>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        IEnumerable<RenderImageComposition> imageCompositions)
        : this(view, commands, null, 0, imageCompositions, null, null, 0, null, null, true)
    {
    }

    /// <summary>Creates a frame associated with the exact source snapshot revision it consumes.</summary>
    /// <remarks>
    /// The frame owns stable command and image-composition snapshots. Source sequences may be reused or
    /// mutated by their producer after construction without changing this frame. Image pixel payloads
    /// remain owned by the image provider/visualization layer and are not copied into Renderer.
    /// </remarks>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision,
        string? sourceRevisionId = null)
        : this(view, commands, sourceId, sourceRevision, Array.Empty<RenderImageComposition>(), sourceRevisionId, null, 0, null, null, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
    }

    /// <summary>Creates a source-provenanced frame with ordered retained-image references.</summary>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision,
        IEnumerable<RenderImageComposition> imageCompositions,
        string? sourceRevisionId = null)
        : this(view, commands, sourceId, sourceRevision, imageCompositions, sourceRevisionId, null, 0, null, null, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
    }

    /// <summary>Creates a frame carrying both authoritative source and observer-view provenance.</summary>
    /// <remarks>The observer identity/revision are supplied by the host; Renderer does not own observer state.</remarks>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision,
        string observerId,
        long observerRevision,
        string? sourceRevisionId = null)
        : this(view, commands, sourceId, sourceRevision, Array.Empty<RenderImageComposition>(),
            sourceRevisionId, observerId, observerRevision, null, null, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
    }

    /// <summary>Creates a source- and observer-provenanced frame with retained-image references.</summary>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision,
        IEnumerable<RenderImageComposition> imageCompositions,
        string observerId,
        long observerRevision,
        string? sourceRevisionId = null)
        : this(view, commands, sourceId, sourceRevision, imageCompositions,
            sourceRevisionId, observerId, observerRevision, null, null, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
    }

    /// <summary>Creates a source-provenanced frame that also preserves the source coordinate frame and spatial unit.</summary>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision,
        IEnumerable<RenderImageComposition> imageCompositions,
        string coordinateFrame,
        string spatialUnit,
        string? sourceRevisionId = null)
        : this(view, commands, sourceId, sourceRevision, imageCompositions,
            sourceRevisionId, null, 0, coordinateFrame, spatialUnit, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
    }

    /// <summary>Creates a source- and observer-provenanced frame with coordinate-frame and spatial-unit metadata.</summary>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision,
        IEnumerable<RenderImageComposition> imageCompositions,
        string observerId,
        long observerRevision,
        string coordinateFrame,
        string spatialUnit,
        string? sourceRevisionId = null)
        : this(view, commands, sourceId, sourceRevision, imageCompositions,
            sourceRevisionId, observerId, observerRevision, coordinateFrame, spatialUnit, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
    }

    private RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string? sourceId,
        long sourceRevision,
        IEnumerable<RenderImageComposition> imageCompositions,
        string? sourceRevisionId,
        string? observerId,
        long observerRevision,
        string? coordinateFrame,
        string? spatialUnit,
        bool _)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        if (sourceId is null && sourceRevision != 0)
            throw new ArgumentException("A source revision requires a source identifier.", nameof(sourceRevision));
        if (sourceRevisionId is not null && string.IsNullOrWhiteSpace(sourceRevisionId))
            throw new ArgumentException("A source revision identifier cannot be empty or whitespace.", nameof(sourceRevisionId));
        if (sourceId is null && sourceRevisionId is not null)
            throw new ArgumentException("A source revision identifier requires a source identifier.", nameof(sourceRevisionId));
        ArgumentOutOfRangeException.ThrowIfNegative(observerRevision);
        if (observerId is null && observerRevision != 0)
            throw new ArgumentException("An observer revision requires an observer identifier.", nameof(observerRevision));
        if (observerId is not null && string.IsNullOrWhiteSpace(observerId))
            throw new ArgumentException("An observer identifier cannot be empty or whitespace.", nameof(observerId));
        if (observerId is not null && sourceId is null)
            throw new ArgumentException("Observer provenance requires source provenance.", nameof(observerId));
        if ((coordinateFrame is null) != (spatialUnit is null))
            throw new ArgumentException("Coordinate-frame and spatial-unit provenance must be supplied together.", nameof(coordinateFrame));
        if (coordinateFrame is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
            ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
            if (sourceId is null)
                throw new ArgumentException("Spatial provenance requires source provenance.", nameof(coordinateFrame));
        }
        if (!view.IsValid)
            throw new ArgumentException("A valid, explicitly initialized render view is required.", nameof(view));

        var snapshot = commands.ToArray();
        for (var index = 0; index < snapshot.Length; index++)
        {
            if (!snapshot[index].IsValid)
                throw new ArgumentException($"Draw command at index {index} is invalid.", nameof(commands));
        }

        View = view;
        Commands = Array.AsReadOnly(snapshot);
        ImageCompositions = RenderImageCompositionValidation.Snapshot(imageCompositions, nameof(imageCompositions));
        SourceId = sourceId;
        SourceRevision = sourceRevision;
        SourceRevisionId = sourceRevisionId;
        ObserverId = observerId;
        ObserverRevision = observerRevision;
        CoordinateFrame = coordinateFrame;
        SpatialUnit = spatialUnit;
    }

    /// <summary>Gets the observer-relative view.</summary>
    public RenderView View { get; }

    /// <summary>Gets the immutable ordered command snapshot selected for this frame.</summary>
    public IReadOnlyList<RenderDrawCommand> Commands { get; }

    /// <summary>Gets retained-image references in back-to-front composition order; no pixel payloads are stored here.</summary>
    public IReadOnlyList<RenderImageComposition> ImageCompositions { get; }

    /// <summary>Gets the authoritative source identifier, or null for an unprovenanced frame.</summary>
    public string? SourceId { get; }

    /// <summary>Gets the exact source revision used to build this frame.</summary>
    public long SourceRevision { get; }

    /// <summary>Gets the optional opaque source-owned revision token alongside the monotonic revision number.</summary>
    /// <remarks>This preserves exact upstream revision identity when it is not naturally numeric.</remarks>
    public string? SourceRevisionId { get; }

    /// <summary>Gets whether this frame carries explicit source provenance.</summary>
    public bool HasSourceProvenance => SourceId is not null;

    /// <summary>Gets the authoritative observer identifier, or null when observer provenance was not supplied.</summary>
    public string? ObserverId { get; }

    /// <summary>Gets the observer/view revision used to evaluate this frame.</summary>
    public long ObserverRevision { get; }

    /// <summary>Gets whether this frame carries explicit observer provenance.</summary>
    public bool HasObserverProvenance => ObserverId is not null;

    /// <summary>Gets the source coordinate-frame identity, or null when spatial provenance was not supplied.</summary>
    public string? CoordinateFrame { get; }

    /// <summary>Gets the source spatial unit, or null when spatial provenance was not supplied.</summary>
    public string? SpatialUnit { get; }

    /// <summary>Gets whether this frame carries both coordinate-frame and spatial-unit provenance.</summary>
    public bool HasSpatialProvenance => CoordinateFrame is not null;
}
