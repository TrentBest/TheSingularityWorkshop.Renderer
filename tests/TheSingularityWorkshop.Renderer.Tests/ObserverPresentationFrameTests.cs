using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class ObserverPresentationFrameTests
{
    private static RenderView View => new(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity);

    private static RenderSceneSnapshot Snapshot(
        string sourceId = "warren-world",
        long revision = 12,
        string coordinateFrame = "world-right-handed-y-up",
        string spatialUnit = "meters") =>
        new(
            sourceId,
            revision,
            coordinateFrame,
            spatialUnit,
            new[]
            {
                new RenderSceneEntity(
                    new RenderEntityId(7001),
                    "terrain.chunk",
                    Matrix4x4.Identity,
                    new RenderResourceId(1),
                    new RenderResourceId(2),
                    36,
                    0,
                    0,
                    RendererRepresentation.Near)
            },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, revision),
                new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Material, revision)
            },
            sourceRevisionId: $"world-revision:{revision}");

    private static ObserverPresentationRequest Request(
        string sourceId = "warren-world",
        long revision = 12,
        string coordinateFrame = "world-right-handed-y-up",
        string spatialUnit = "meters") =>
        new(
            "observer:surface-station",
            sourceId,
            revision,
            coordinateFrame,
            spatialUnit,
            ObserverPresentationMode.SectionalCutaway,
            PerceptionChannel.Visible,
            sectionPlane: new ObservationSectionPlane(Vector3.UnitY, -2));

    [Fact]
    public void BindsMatchingRequestToFrameWithExactSourceAndObserverProvenance()
    {
        var snapshot = Snapshot();
        var request = Request();

        var presentation = new ObserverPresentationFrame(snapshot, View, request, observerRevision: 8);

        Assert.Same(request, presentation.Request);
        Assert.Equal("warren-world", presentation.Frame.SourceId);
        Assert.Equal(12, presentation.Frame.SourceRevision);
        Assert.Equal("world-revision:12", presentation.Frame.SourceRevisionId);
        Assert.Equal("observer:surface-station", presentation.Frame.ObserverId);
        Assert.Equal(8, presentation.Frame.ObserverRevision);
        Assert.Equal("world-right-handed-y-up", presentation.Frame.CoordinateFrame);
        Assert.Equal("meters", presentation.Frame.SpatialUnit);
        Assert.True(presentation.Frame.HasSpatialProvenance);
        Assert.True(presentation.Frame.HasSourceProvenance);
        Assert.True(presentation.Frame.HasObserverProvenance);
        Assert.Single(presentation.Frame.Commands);
        Assert.Equal(new RenderEntityId(7001), presentation.Frame.Commands[0].Entity);
    }

    [Theory]
    [InlineData("other-world", 12, "world-right-handed-y-up", "meters")]
    [InlineData("warren-world", 13, "world-right-handed-y-up", "meters")]
    [InlineData("warren-world", 12, "world-left-handed-y-up", "meters")]
    [InlineData("warren-world", 12, "world-right-handed-y-up", "feet")]
    public void RejectsRequestWhenAnySourceCompatibilityFieldDiffers(
        string sourceId,
        long revision,
        string coordinateFrame,
        string spatialUnit)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ObserverPresentationFrame(Snapshot(), View, Request(sourceId, revision, coordinateFrame, spatialUnit), 8));

        Assert.Contains("does not match", exception.Message);
    }

    [Fact]
    public void RejectsNegativeObserverRevision()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ObserverPresentationFrame(Snapshot(), View, Request(), -1));
    }

    [Fact]
    public void RejectsNullSnapshotAndRequest()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ObserverPresentationFrame(null!, View, Request(), 0));
        Assert.Throws<ArgumentNullException>(() =>
            new ObserverPresentationFrame(Snapshot(), View, null!, 0));
    }

    [Fact]
    public void PreservesRequestWithoutClaimingGeometryWasModified()
    {
        var snapshot = Snapshot();
        var presentation = new ObserverPresentationFrame(snapshot, View, Request(), 8);

        Assert.Equal(snapshot.Entities[0].Geometry, presentation.Frame.Commands[0].Geometry);
        Assert.Equal(snapshot.Entities[0].WorldTransform, presentation.Frame.Commands[0].WorldTransform);
        Assert.Equal(snapshot.Entities[0].IndexCount, presentation.Frame.Commands[0].IndexCount);
    }

    [Fact]
    public void NaturalCutawayAndThermalModesPreserveTheSameAuthoritativeScene()
    {
        var semanticRoles = new[]
        {
            "terrain.surface",
            "terrain.stratum",
            "warren.tunnel",
            "warren.chamber",
            "warren.entrance",
            "warren.occupant"
        };
        var entities = semanticRoles.Select((role, index) =>
            new RenderSceneEntity(
                new RenderEntityId((ulong)(7100 + index)),
                role,
                Matrix4x4.CreateTranslation(index, -index * 0.5f, 0),
                new RenderResourceId((ulong)(101 + index)),
                new RenderResourceId((ulong)(201 + index)),
                36 + index * 6,
                0,
                0,
                RendererRepresentation.Near)).ToArray();
        var resources = Enumerable.Range(0, semanticRoles.Length)
            .SelectMany(index => new[]
            {
                new RenderSceneResource(new RenderResourceId((ulong)(101 + index)), RenderSceneResourceKind.Geometry, 12),
                new RenderSceneResource(new RenderResourceId((ulong)(201 + index)), RenderSceneResourceKind.Material, 12)
            }).ToArray();
        var snapshot = new RenderSceneSnapshot(
            "warren-world", 12, "world-right-handed-y-up", "meters",
            entities, resources, sourceRevisionId: "world-revision:12");
        var originalEntities = snapshot.Entities.ToArray();
        var originalResources = snapshot.Resources.ToArray();

        var naturalRequest = new ObserverPresentationRequest(
            "observer:surface-station", "warren-world", 12,
            "world-right-handed-y-up", "meters",
            ObserverPresentationMode.NaturalOpaque, PerceptionChannel.Visible);

        var cutawayRequest = new ObserverPresentationRequest(
            "observer:surface-station", "warren-world", 12,
            "world-right-handed-y-up", "meters",
            ObserverPresentationMode.SectionalCutaway, PerceptionChannel.PenetratingSensor,
            sectionPlane: new ObservationSectionPlane(Vector3.UnitY, -2));

        var thermalRequest = new ObserverPresentationRequest(
            "observer:surface-station", "warren-world", 12,
            "world-right-handed-y-up", "meters",
            ObserverPresentationMode.ThermalOccupancyOverlay, PerceptionChannel.Thermal);

        var natural = new ObserverPresentationFrame(snapshot, View, naturalRequest, observerRevision: 8);
        var cutaway = new ObserverPresentationFrame(snapshot, View, cutawayRequest, observerRevision: 8);
        var thermal = new ObserverPresentationFrame(snapshot, View, thermalRequest, observerRevision: 8);

        Assert.Equal(ObserverPresentationMode.NaturalOpaque, natural.Request.Mode);
        Assert.Equal(ObserverPresentationMode.SectionalCutaway, cutaway.Request.Mode);
        Assert.Equal(ObserverPresentationMode.ThermalOccupancyOverlay, thermal.Request.Mode);

        // This deterministic fixture spans surface, geology, tunnel, chamber, entrance,
        // and occupant identities. Modes remain observer-facing metadata here. Geometry
        // clipping, sensor derivation, layer composition, and pixel differences belong downstream.
        Assert.Equal(semanticRoles, snapshot.Entities.Select(entity => entity.SemanticRole));
        Assert.Equal(originalEntities, snapshot.Entities);
        Assert.Equal(originalResources, snapshot.Resources);
        Assert.Equal(semanticRoles.Length, natural.Frame.Commands.Count);
        Assert.Equal(natural.Frame.Commands.Count, cutaway.Frame.Commands.Count);
        Assert.Equal(natural.Frame.Commands.Count, thermal.Frame.Commands.Count);

        for (var index = 0; index < natural.Frame.Commands.Count; index++)
        {
            var sourceCommand = natural.Frame.Commands[index];
            foreach (var frame in new[] { cutaway.Frame, thermal.Frame })
            {
                var command = frame.Commands[index];
                Assert.Equal(sourceCommand.Entity, command.Entity);
                Assert.Equal(sourceCommand.Geometry, command.Geometry);
                Assert.Equal(sourceCommand.Material, command.Material);
                Assert.Equal(sourceCommand.WorldTransform, command.WorldTransform);
                Assert.Equal(sourceCommand.IndexCount, command.IndexCount);
                Assert.Equal(sourceCommand.Representation, command.Representation);
                Assert.Equal(snapshot.SourceId, frame.SourceId);
                Assert.Equal(snapshot.SourceRevision, frame.SourceRevision);
                Assert.Equal(snapshot.SourceRevisionId, frame.SourceRevisionId);
            }
        }
    }
}
