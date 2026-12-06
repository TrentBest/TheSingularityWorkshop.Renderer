using System.Collections.Generic;

namespace TheSingularityWorkshop.Renderer;

/// <summary>The platform-neutral result of observer-relative rendering decisions for one frame.</summary>
public sealed class RenderFrame
{
    /// <summary>Creates a frame without source provenance.</summary>
    public RenderFrame(RenderView view, IEnumerable<RenderDrawCommand> commands)
        : this(view, commands, null, 0, true)
    {
    }

    /// <summary>Creates a frame associated with the exact source snapshot revision it consumes.</summary>
    /// <remarks>
    /// The frame owns a stable command snapshot. The source sequence may be reused or mutated by its
    /// producer after construction without changing this frame. Backends should consume the snapshot
    /// directly and avoid making another copy unless their own lifetime or threading contract requires it.
    /// </remarks>
    public RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string sourceId,
        long sourceRevision)
        : this(view, commands, sourceId, sourceRevision, true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
    }

    private RenderFrame(
        RenderView view,
        IEnumerable<RenderDrawCommand> commands,
        string? sourceId,
        long sourceRevision,
        bool _)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        if (sourceId is null && sourceRevision != 0)
            throw new ArgumentException("A source revision requires a source identifier.", nameof(sourceRevision));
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
        SourceId = sourceId;
        SourceRevision = sourceRevision;
    }

    /// <summary>Gets the observer-relative view.</summary>
    public RenderView View { get; }

    /// <summary>Gets the immutable ordered command snapshot selected for this frame.</summary>
    public IReadOnlyList<RenderDrawCommand> Commands { get; }

    /// <summary>Gets the authoritative source identifier, or null for an unprovenanced frame.</summary>
    public string? SourceId { get; }

    /// <summary>Gets the exact source revision used to build this frame.</summary>
    public long SourceRevision { get; }

    /// <summary>Gets whether this frame carries explicit source provenance.</summary>
    public bool HasSourceProvenance => SourceId is not null;
}
