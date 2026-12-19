namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// A source-revision-validated pairing of an observer presentation request and its neutral render frame.
/// </summary>
/// <remarks>
/// This is the first handoff boundary between presentation intent and the existing frame contract.
/// It proves that the request and frame refer to the same source identity, revision, coordinate frame,
/// spatial unit, and observer identity. It does not perform clipping, depth filtering, opacity blending,
/// sensor derivation, layer composition, or backend execution. Those remain downstream responsibilities.
/// </remarks>
public sealed class ObserverPresentationFrame
{
    /// <summary>
    /// Creates a frame only when the presentation request matches the exact immutable source snapshot.
    /// </summary>
    /// <param name="snapshot">Authoritative immutable scene projection.</param>
    /// <param name="view">Explicit observer view and projection matrices.</param>
    /// <param name="request">Presentation intent bound to the exact source revision.</param>
    /// <param name="observerRevision">Host-owned observer/view revision used for frame provenance.</param>
    public ObserverPresentationFrame(
        RenderSceneSnapshot snapshot,
        RenderView view,
        ObserverPresentationRequest request,
        long observerRevision)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(observerRevision);

        if (!request.Matches(snapshot))
        {
            throw new InvalidOperationException(
                "Observer presentation request does not match the scene snapshot source, revision, coordinate frame, or spatial unit.");
        }

        Request = request;
        Frame = snapshot.CreateFrame(view, request.ObserverId, observerRevision);
    }

    /// <summary>Gets the validated, immutable presentation request.</summary>
    public ObserverPresentationRequest Request { get; }

    /// <summary>Gets the neutral frame stamped with the same source and observer provenance.</summary>
    public RenderFrame Frame { get; }
}
