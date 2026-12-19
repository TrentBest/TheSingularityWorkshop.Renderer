using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class ObserverPresentationRequestTests
{
    private static RenderSceneSnapshot Snapshot(
        string source = "warren", long revision = 12,
        string frame = "world-local", string unit = "meters") =>
        new(source, revision, frame, unit, [], []);

    [Fact]
    public void NaturalAndTranslucentModesMatchExactSourceRevision()
    {
        var natural = new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.NaturalOpaque, PerceptionChannel.Visible);
        var translucent = new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.Translucent, PerceptionChannel.Visible, groundOpacity: 0.35f);
        Assert.True(natural.Matches(Snapshot()));
        Assert.True(translucent.Matches(Snapshot()));
        Assert.False(natural.Matches(Snapshot(revision: 13)));
        Assert.False(natural.Matches(Snapshot(unit: "centimeters")));
        Assert.Equal(0.35f, translucent.GroundOpacity);
    }

    [Fact]
    public void SectionPlaneIsNormalizedAndFrameBound()
    {
        var plane = new ObservationSectionPlane(new Vector3(0, 4, 0), -8);
        var request = new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.SectionalCutaway, PerceptionChannel.Visible, sectionPlane: plane);
        Assert.True(plane.IsValid);
        Assert.Equal(Vector3.UnitY, plane.Normal);
        Assert.Equal(-2f, plane.Offset);
        Assert.True(request.Matches(Snapshot()));
        Assert.False(request.Matches(Snapshot(frame: "other-frame")));
    }

    [Fact]
    public void DepthSliceRequiresFiniteOrderedBounds()
    {
        var request = new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.DepthSlice, PerceptionChannel.Visible,
            minimumDepth: -6, maximumDepth: -1);
        Assert.Equal(-6, request.MinimumDepth);
        Assert.Equal(-1, request.MaximumDepth);
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.DepthSlice, PerceptionChannel.Visible,
            minimumDepth: 2, maximumDepth: 1));
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.DepthSlice, PerceptionChannel.Visible,
            minimumDepth: double.NaN, maximumDepth: 1));
    }

    [Fact]
    public void ThermalOverlayRequiresThermalChannel()
    {
        var request = new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.ThermalOccupancyOverlay, PerceptionChannel.Thermal);
        Assert.Equal(PerceptionChannel.Thermal, request.Channel);
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.ThermalOccupancyOverlay, PerceptionChannel.Visible));
    }

    [Fact]
    public void ModesRejectIrrelevantAndMalformedParameters()
    {
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.NaturalOpaque, PerceptionChannel.Visible, groundOpacity: 0.5f));
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.Translucent, PerceptionChannel.Visible, groundOpacity: 1f));
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.SectionalCutaway, PerceptionChannel.Visible));
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.NaturalOpaque, PerceptionChannel.Visible,
            sectionPlane: new ObservationSectionPlane(Vector3.UnitY, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ObservationSectionPlane(Vector3.Zero, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ObservationSectionPlane(Vector3.UnitY, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.NaturalOpaque, PerceptionChannel.Visible | PerceptionChannel.Thermal));
    }

    [Fact]
    public void DefaultPlaneValueIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new ObserverPresentationRequest(
            "player", "warren", 12, "world-local", "meters",
            ObserverPresentationMode.SectionalCutaway, PerceptionChannel.Visible,
            sectionPlane: new ObservationSectionPlane()));
    }
}
