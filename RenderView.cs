using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>Describes observer-relative view state required to produce a render frame.</summary>
/// <remarks>
/// Matrices use the conventions of <see cref="Matrix4x4"/> and must be supplied by the host
/// in one consistent coordinate system. Renderer does not prescribe world handedness, world
/// units, or a graphics API's clip-space depth range.
/// </remarks>
public readonly record struct RenderView
{
    /// <summary>Initializes a new view.</summary>
    public RenderView(Vector3 observerPosition, Matrix4x4 view, Matrix4x4 projection)
    {
        if (!float.IsFinite(observerPosition.X) || !float.IsFinite(observerPosition.Y) || !float.IsFinite(observerPosition.Z))
            throw new ArgumentOutOfRangeException(nameof(observerPosition), "Observer position components must be finite.");
        if (!RenderMatrixValidation.IsFinite(view))
            throw new ArgumentOutOfRangeException(nameof(view), "View matrix components must be finite.");
        if (view == default)
            throw new ArgumentOutOfRangeException(nameof(view), "A non-default view matrix is required.");
        if (!RenderMatrixValidation.IsFinite(projection))
            throw new ArgumentOutOfRangeException(nameof(projection), "Projection matrix components must be finite.");
        if (projection == default)
            throw new ArgumentOutOfRangeException(nameof(projection), "A non-default projection matrix is required.");

        ObserverPosition = observerPosition;
        View = view;
        Projection = projection;
    }

    /// <summary>Gets whether this value contains a usable, explicitly initialized view and projection.</summary>
    /// <remarks>The default value of this struct is invalid because it contains zero matrices.</remarks>
    public bool IsValid =>
        float.IsFinite(ObserverPosition.X) &&
        float.IsFinite(ObserverPosition.Y) &&
        float.IsFinite(ObserverPosition.Z) &&
        RenderMatrixValidation.IsFinite(View) &&
        View != default &&
        RenderMatrixValidation.IsFinite(Projection) &&
        Projection != default;

    /// <summary>Gets the observer position in world coordinates.</summary>
    public Vector3 ObserverPosition { get; }

    /// <summary>Gets the world-to-view transform.</summary>
    public Matrix4x4 View { get; }

    /// <summary>Gets the view-to-clip transform.</summary>
    public Matrix4x4 Projection { get; }
}
