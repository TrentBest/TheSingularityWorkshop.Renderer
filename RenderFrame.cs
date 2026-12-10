using System.Collections.Generic;

namespace TheSingularityWorkshop.Renderer;

/// <summary>The platform-neutral result of observer-relative rendering decisions for one frame.</summary>
public sealed class RenderFrame
{
    /// <summary>Creates a frame without source provenance or retained-image compositions.</summary>
    public RenderFrame(RenderView view, IEnumerable<RenderDrawCommand> commands)
        : this(view, commands, null, 0, Array.Empty<RenderImageComposition>(), null, true)
    {
    }

    /// <summary>Creates a frame with ordered retained-image compositions and no scene-source provenance.</summary>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        IEnumerable<RenderImageComposition> imageCompositions)
        : this(view, commands, null, 0, imageCompositions, null, true)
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
        : this(view, commands, sourceId, sourceRevision, Array.Empty<RenderImageComposition>(), sourceRevisionId, true)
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
        : this(view, commands, sourceId, sourceRevision, imageCompositions, sourceRevisionId, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
    }

    private RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string? sourceId,
        long sourceRevision,
        IEnumerable<RenderImageComposition> imageCompositions,
        string? sourceRevisionId,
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
}
