namespace TheSingularityWorkshop.Renderer;

/// <summary>Stable identity for a retained presentation image, distinct from geometry/material resources.</summary>
/// <param name="Value">The stable retained-image identifier.</param>
public readonly record struct RenderImageId(ulong Value)
{
    /// <summary>Gets whether this identity is assigned.</summary>
    public bool IsValid => Value != 0;
}

/// <summary>
/// References a retained image for observer-relative frame composition without owning its pixel payload.
/// </summary>
/// <remarks>
/// Source, content, and observer revisions are independent provenance dimensions. They must not be
/// substituted for one another or for <see cref="RenderFrame.SourceRevision"/>. The image provider
/// owns pixel bytes, storage, patch application, and resource lifetime.
/// </remarks>
public readonly record struct RenderImageComposition
{
    /// <summary>Creates an immutable retained-image composition reference.</summary>
    /// <param name="image">Stable retained-image identity.</param>
    /// <param name="sourceBucket">Opaque identity of the source bucket that owns this image representation.</param>
    /// <param name="contentRevision">Revision of the rendered pixel content.</param>
    /// <param name="sourceRevision">Revision of the source data used to produce the image.</param>
    /// <param name="observerRevision">Observer/view revision for which the image was produced.</param>
    /// <param name="pixelWidth">Image width in pixels.</param>
    /// <param name="pixelHeight">Image height in pixels.</param>
    /// <param name="layer">Back-to-front composition layer; lower values are composed first.</param>
    public RenderImageComposition(
        RenderImageId image,
        ulong sourceBucket,
        ulong contentRevision,
        ulong sourceRevision,
        ulong observerRevision,
        int pixelWidth,
        int pixelHeight,
        int layer)
    {
        if (!image.IsValid)
            throw new ArgumentException("A valid retained-image identity is required.", nameof(image));
        if (sourceBucket == 0)
            throw new ArgumentOutOfRangeException(nameof(sourceBucket));
        if (pixelWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(pixelWidth));
        if (pixelHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(pixelHeight));

        Image = image;
        SourceBucket = sourceBucket;
        ContentRevision = contentRevision;
        SourceRevision = sourceRevision;
        ObserverRevision = observerRevision;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        Layer = layer;
    }

    /// <summary>Gets the stable retained-image identity.</summary>
    public RenderImageId Image { get; }
    /// <summary>Gets the opaque source-bucket identity.</summary>
    public ulong SourceBucket { get; }
    /// <summary>Gets the rendered pixel-content revision.</summary>
    public ulong ContentRevision { get; }
    /// <summary>Gets the source-data revision used to produce this image.</summary>
    public ulong SourceRevision { get; }
    /// <summary>Gets the observer/view revision for which this image was produced.</summary>
    public ulong ObserverRevision { get; }
    /// <summary>Gets the image width in pixels.</summary>
    public int PixelWidth { get; }
    /// <summary>Gets the image height in pixels.</summary>
    public int PixelHeight { get; }
    /// <summary>Gets the back-to-front composition layer.</summary>
    public int Layer { get; }

    /// <summary>Gets whether the image identity, source bucket, and pixel extent are valid.</summary>
    public bool IsValid => Image.IsValid && SourceBucket != 0 && PixelWidth > 0 && PixelHeight > 0;

    internal bool HasSameDescriptor(RenderImageComposition other) =>
        Image == other.Image &&
        SourceBucket == other.SourceBucket &&
        ContentRevision == other.ContentRevision &&
        SourceRevision == other.SourceRevision &&
        ObserverRevision == other.ObserverRevision &&
        PixelWidth == other.PixelWidth &&
        PixelHeight == other.PixelHeight;
}

internal static class RenderImageCompositionValidation
{
    public static IReadOnlyList<RenderImageComposition> Snapshot(
        IEnumerable<RenderImageComposition> compositions,
        string parameterName)
    {
        ArgumentNullException.ThrowIfNull(compositions);
        var values = compositions.ToArray();
        var descriptors = new Dictionary<RenderImageId, RenderImageComposition>();

        for (var index = 0; index < values.Length; index++)
        {
            var composition = values[index];
            if (!composition.IsValid)
                throw new ArgumentException($"Image composition at index {index} is invalid.", parameterName);

            if (index > 0 && composition.Layer < values[index - 1].Layer)
                throw new ArgumentException(
                    "Image compositions must be supplied in back-to-front layer order.",
                    parameterName);

            if (descriptors.TryGetValue(composition.Image, out var existing))
            {
                if (!existing.HasSameDescriptor(composition))
                    throw new ArgumentException(
                        $"Repeated image identity {composition.Image.Value} has conflicting descriptor or revision metadata.",
                        parameterName);
            }
            else
            {
                descriptors.Add(composition.Image, composition);
            }
        }

        return Array.AsReadOnly(values);
    }
}
