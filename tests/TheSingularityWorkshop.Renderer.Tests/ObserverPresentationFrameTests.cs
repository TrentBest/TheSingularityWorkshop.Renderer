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
        Assert.Equal(semanticRoles, natural.Frame.Commands.Select(command => command.SemanticRole));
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
                Assert.Equal(sourceCommand.SemanticRole, command.SemanticRole);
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

    [Fact]
    public void PreservesMultiPartAndInstancedSubjectIdentityAcrossObserverModes()
    {
        var entityId = new RenderEntityId(7200);
        var instanceResource = new RenderResourceId(303);
        var entities = new[]
        {
            new RenderSceneEntity(
                entityId, "warren.occupant",
                Matrix4x4.CreateTranslation(0, -3, 0),
                new RenderResourceId(301), new RenderResourceId(302),
                36, 0, 0, RendererRepresentation.Near,
                instanceResource, instanceCount: 2, firstInstance: 0,
                partId: new RenderEntityPartId(1)),
            new RenderSceneEntity(
                entityId, "warren.occupant",
                Matrix4x4.CreateTranslation(0, -3, 0),
                new RenderResourceId(304), new RenderResourceId(302),
                24, 36, 0, RendererRepresentation.Near,
                instanceResource, instanceCount: 2, firstInstance: 2,
                partId: new RenderEntityPartId(2))
        };
        var resources = new[]
        {
            new RenderSceneResource(new RenderResourceId(301), RenderSceneResourceKind.Geometry, 12),
            new RenderSceneResource(new RenderResourceId(302), RenderSceneResourceKind.Material, 12),
            new RenderSceneResource(instanceResource, RenderSceneResourceKind.InstanceData, 12),
            new RenderSceneResource(new RenderResourceId(304), RenderSceneResourceKind.Geometry, 12)
        };
        var snapshot = new RenderSceneSnapshot(
            "warren-world", 12, "world-right-handed-y-up", "meters",
            entities, resources, sourceRevisionId: "world-revision:12");
        var naturalRequest = new ObserverPresentationRequest(
            "observer:surface-station", "warren-world", 12,
            "world-right-handed-y-up", "meters",
            ObserverPresentationMode.NaturalOpaque, PerceptionChannel.Visible);
        var cutawayRequest = new ObserverPresentationRequest(
            "observer:surface-station", "warren-world", 12,
            "world-right-handed-y-up", "meters",
            ObserverPresentationMode.SectionalCutaway, PerceptionChannel.PenetratingSensor,
            sectionPlane: new ObservationSectionPlane(Vector3.UnitY, -2));

        var natural = new ObserverPresentationFrame(snapshot, View, naturalRequest, 8).Frame;
        var cutaway = new ObserverPresentationFrame(snapshot, View, cutawayRequest, 8).Frame;

        Assert.Equal(2, natural.Commands.Count);
        Assert.Equal(2, cutaway.Commands.Count);
        for (var index = 0; index < natural.Commands.Count; index++)
        {
            var expected = natural.Commands[index];
            var actual = cutaway.Commands[index];
            Assert.Equal(entityId, actual.Entity);
            Assert.Equal("warren.occupant", actual.SemanticRole);
            Assert.Equal(new RenderEntityPartId((ulong)(index + 1)), actual.PartId);
            Assert.Equal(expected.PartId, actual.PartId);
            Assert.Equal(expected.Geometry, actual.Geometry);
            Assert.Equal(expected.Material, actual.Material);
            Assert.Equal(instanceResource, actual.Instances);
            Assert.Equal(2, actual.InstanceCount);
            Assert.Equal(index * 2, actual.FirstInstance);
            Assert.Equal(expected.IndexCount, actual.IndexCount);
            Assert.Equal(expected.Representation, actual.Representation);
        }
        Assert.Equal(snapshot.SourceRevision, cutaway.SourceRevision);
        Assert.Equal(snapshot.SourceRevisionId, cutaway.SourceRevisionId);
        Assert.Equal(natural.ObserverId, cutaway.ObserverId);
        Assert.Equal(natural.ObserverRevision, cutaway.ObserverRevision);
    }


    [Fact]
    public void IndependentlyCommittedCandidateAndPresentationFrameExposeMatchingProvenance()
    {
        var snapshot = Snapshot();
        var handoff = new HorizonRepresentationHandoff(
            new HorizonRepresentation("far-initial", "Far", 12, 8, true, true)
            {
                SourceId = snapshot.SourceId
            });
        handoff.Stage(new HorizonRepresentation("near-ready", "Near", 12, 8, true, true)
        {
            SourceId = snapshot.SourceId
        });

        Assert.True(handoff.TryCommit(currentSourceRevision: snapshot.SourceRevision, currentObserverRevision: 8));
        var committed = handoff.Snapshot.Current;
        var presentation = new ObserverPresentationFrame(snapshot, View, Request(), observerRevision: 8);

        // This test checks that independently created artifacts expose matching provenance.
        // It does not bind the committed candidate to the frame or prove atomic host publication.
        Assert.Equal(snapshot.SourceId, committed.SourceId);
        Assert.Equal(snapshot.SourceRevision, committed.SourceRevision);
        Assert.Equal(presentation.Frame.SourceId, committed.SourceId);
        Assert.Equal(presentation.Frame.SourceRevision, committed.SourceRevision);
        Assert.Equal(presentation.Frame.ObserverId, "observer:surface-station");
        Assert.Equal(presentation.Frame.ObserverRevision, committed.ObserverRevision);
        Assert.Equal("world-revision:12", presentation.Frame.SourceRevisionId);

        // A later observer revision invalidates the old prepared candidate; it cannot be
        // promoted and then mislabeled as a frame for the newer observer view.
        handoff.Stage(new HorizonRepresentation("next-candidate", "Near", 12, 8, true, true)
        {
            SourceId = snapshot.SourceId
        });
        Assert.False(handoff.TryCommit(currentSourceRevision: 12, currentObserverRevision: 9));
        Assert.Equal("near-ready", handoff.Snapshot.Current.Id);
        Assert.Equal(8, handoff.Snapshot.Current.ObserverRevision);
    }
}
