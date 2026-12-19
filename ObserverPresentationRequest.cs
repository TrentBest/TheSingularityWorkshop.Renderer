using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>Observer-facing presentation modes, independent of representation detail tiers.</summary>
public enum ObserverPresentationMode
{
    /// <summary>Ordinary opaque presentation.</summary>
    NaturalOpaque,
    /// <summary>Presentation with explicitly selected ground opacity.</summary>
    Translucent,
    /// <summary>Section selected by an explicit plane.</summary>
    SectionalCutaway,
    /// <summary>Inclusive depth interval in the declared source coordinate frame.</summary>
    DepthSlice,
    /// <summary>Thermal/occupancy channel supplied by the authoritative domain source.</summary>
    ThermalOccupancyOverlay
}

/// <summary>A normalized plane: dot(normal, position) + offset = 0.</summary>
public readonly record struct ObservationSectionPlane
{
    /// <summary>Creates a finite plane and normalizes its normal and offset.</summary>
    public ObservationSectionPlane(Vector3 normal, float offset)
    {
        if (!float.IsFinite(normal.X) || !float.IsFinite(normal.Y) ||
            !float.IsFinite(normal.Z) || !float.IsFinite(offset))
            throw new ArgumentOutOfRangeException(nameof(normal), "Plane components must be finite.");
        var lengthSquared = normal.LengthSquared();
        if (!float.IsFinite(lengthSquared) || lengthSquared <= 1e-12f)
            throw new ArgumentOutOfRangeException(nameof(normal), "A section plane requires a non-zero normal.");
        var length = MathF.Sqrt(lengthSquared);
        Normal = normal / length;
        Offset = offset / length;
    }

    /// <summary>Gets the unit-length plane normal.</summary>
    public Vector3 Normal { get; }
    /// <summary>Gets the normalized plane offset.</summary>
    public float Offset { get; }
    /// <summary>Gets whether this value is a fully initialized finite plane.</summary>
    public bool IsValid =>
        float.IsFinite(Normal.X) && float.IsFinite(Normal.Y) && float.IsFinite(Normal.Z) &&
        float.IsFinite(Offset) && MathF.Abs(Normal.LengthSquared() - 1f) <= 1e-5f;
}

/// <summary>
/// Immutable observer/source-bound presentation request. This is policy metadata only:
/// it does not clip geometry, synthesize sensor data, mutate source state, or produce pixels.
/// </summary>
public sealed class ObserverPresentationRequest
{
    private const PerceptionChannel AllowedChannels =
        PerceptionChannel.Visible | PerceptionChannel.Thermal |
        PerceptionChannel.LowLight | PerceptionChannel.PenetratingSensor;

    /// <summary>Creates a validated request for one exact source revision.</summary>
    public ObserverPresentationRequest(
        string observerId, string sourceId, long sourceRevision,
        string coordinateFrame, string spatialUnit,
        ObserverPresentationMode mode, PerceptionChannel channel,
        float groundOpacity = 1f, ObservationSectionPlane? sectionPlane = null,
        double? minimumDepth = null, double? maximumDepth = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        var channelValue = (int)channel;
        if (channelValue == 0 || (channelValue & (channelValue - 1)) != 0 ||
            (channel & ~AllowedChannels) != 0)
            throw new ArgumentOutOfRangeException(nameof(channel), "Exactly one defined perception channel is required.");
        if (!float.IsFinite(groundOpacity) || groundOpacity is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(groundOpacity));
        if (mode == ObserverPresentationMode.NaturalOpaque && groundOpacity != 1f)
            throw new ArgumentException("Natural opaque mode requires opacity 1.", nameof(groundOpacity));
        if (mode == ObserverPresentationMode.Translucent && groundOpacity is <= 0 or >= 1)
            throw new ArgumentException("Translucent mode requires opacity strictly between zero and one.", nameof(groundOpacity));

        if (mode == ObserverPresentationMode.ThermalOccupancyOverlay)
        {
            if (channel != PerceptionChannel.Thermal)
                throw new ArgumentException("Thermal overlay requires the Thermal channel.", nameof(channel));
        }
        else if (channel == PerceptionChannel.Thermal)
            throw new ArgumentException("The Thermal channel requires ThermalOccupancyOverlay mode.", nameof(channel));

        if (mode == ObserverPresentationMode.SectionalCutaway)
        {
            if (sectionPlane is not { IsValid: true })
                throw new ArgumentException("Sectional cutaway requires a valid section plane.", nameof(sectionPlane));
            if (minimumDepth.HasValue || maximumDepth.HasValue)
                throw new ArgumentException("Sectional cutaway does not accept depth bounds.", nameof(minimumDepth));
        }
        else if (mode == ObserverPresentationMode.DepthSlice)
        {
            if (sectionPlane.HasValue)
                throw new ArgumentException("Depth slice uses an interval, not a section plane.", nameof(sectionPlane));
            if (!minimumDepth.HasValue || !maximumDepth.HasValue ||
                !double.IsFinite(minimumDepth.Value) || !double.IsFinite(maximumDepth.Value) ||
                minimumDepth.Value > maximumDepth.Value)
                throw new ArgumentException("Depth slice requires finite ordered bounds.", nameof(minimumDepth));
        }
        else if (sectionPlane.HasValue || minimumDepth.HasValue || maximumDepth.HasValue)
            throw new ArgumentException("This mode does not accept section or depth-slice parameters.");

        ObserverId = observerId;
        SourceId = sourceId;
        SourceRevision = sourceRevision;
        CoordinateFrame = coordinateFrame;
        SpatialUnit = spatialUnit;
        Mode = mode;
        Channel = channel;
        GroundOpacity = groundOpacity;
        SectionPlane = sectionPlane;
        MinimumDepth = minimumDepth;
        MaximumDepth = maximumDepth;
    }

    /// <summary>Gets the observer identity.</summary>
    public string ObserverId { get; }
    /// <summary>Gets the authoritative source identity.</summary>
    public string SourceId { get; }
    /// <summary>Gets the exact source revision.</summary>
    public long SourceRevision { get; }
    /// <summary>Gets the source coordinate frame.</summary>
    public string CoordinateFrame { get; }
    /// <summary>Gets the source spatial unit.</summary>
    public string SpatialUnit { get; }
    /// <summary>Gets the selected presentation mode.</summary>
    public ObserverPresentationMode Mode { get; }
    /// <summary>Gets the single active perception channel.</summary>
    public PerceptionChannel Channel { get; }
    /// <summary>Gets the requested ground opacity.</summary>
    public float GroundOpacity { get; }
    /// <summary>Gets the explicit section plane, when required.</summary>
    public ObservationSectionPlane? SectionPlane { get; }
    /// <summary>Gets the inclusive lower depth bound, when required.</summary>
    public double? MinimumDepth { get; }
    /// <summary>Gets the inclusive upper depth bound, when required.</summary>
    public double? MaximumDepth { get; }

    /// <summary>Checks exact source identity, revision, coordinate frame, and unit compatibility.</summary>
    public bool Matches(RenderSceneSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return string.Equals(SourceId, snapshot.SourceId, StringComparison.Ordinal) &&
            SourceRevision == snapshot.SourceRevision &&
            string.Equals(CoordinateFrame, snapshot.CoordinateFrame, StringComparison.Ordinal) &&
            string.Equals(SpatialUnit, snapshot.SpatialUnit, StringComparison.Ordinal);
    }
}
