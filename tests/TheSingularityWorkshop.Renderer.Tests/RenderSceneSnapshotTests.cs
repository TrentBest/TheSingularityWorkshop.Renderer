using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class RenderSceneSnapshotTests
{
    private static readonly RenderView View = new(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity);

    private static RenderSceneSnapshot CreateSnapshot() =>
        new(
            "city-world",
            42,
            "world-right-handed-y-up",
            "meters",
            new[]
            {
                new RenderSceneEntity(
                    new RenderEntityId(1001), "building.tower", Matrix4x4.CreateTranslation(10, 0, 5),
                    new RenderResourceId(1), new RenderResourceId(2), 360, 0, 0,
                    RendererRepresentation.Near),
                new RenderSceneEntity(
                    new RenderEntityId(1002), "road.segment", Matrix4x4.Identity,
                    new RenderResourceId(3), new RenderResourceId(2), 120, 0, 0,
                    RendererRepresentation.Distant)
            },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 40),
                new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Material, 42),
                new RenderSceneResource(new RenderResourceId(3), RenderSceneResourceKind.Geometry, 41)
            });

    [Fact]
    public void PreservesSourceIdentityRevisionSpatialContractAndStableEntityIds()
    {
        var snapshot = CreateSnapshot();

        Assert.Equal("city-world", snapshot.SourceId);
        Assert.Equal(42, snapshot.SourceRevision);
        Assert.Equal("world-right-handed-y-up", snapshot.CoordinateFrame);
        Assert.Equal("meters", snapshot.SpatialUnit);
        Assert.Equal(new RenderEntityId(1001), snapshot.Entities[0].Entity);
        Assert.Equal("building.tower", snapshot.Entities[0].SemanticRole);
    }

    [Fact]
    public void CreatesFrameWithExactSourceProvenanceAndEntityIdentity()
    {
        var frame = CreateSnapshot().CreateFrame(View);

        Assert.True(frame.HasSourceProvenance);
        Assert.Equal("city-world", frame.SourceId);
        Assert.Equal(42, frame.SourceRevision);
        Assert.Equal(2, frame.Commands.Count);
        Assert.Equal(new RenderEntityId(1001), frame.Commands[0].Entity);
        Assert.Equal(new RenderEntityId(1002), frame.Commands[1].Entity);
        Assert.Equal(RendererRepresentation.Distant, frame.Commands[1].Representation);
    }

    [Fact]
    public void PreservesEntityIdentityAcrossRepresentationAndResourceRevisionChanges()
    {
        var entityId = new RenderEntityId(7001);
        var materialId = new RenderResourceId(20);
        var firstSnapshot = new RenderSceneSnapshot(
            "city-world", 42, "world-right-handed-y-up", "meters",
            new[]
            {
                new RenderSceneEntity(
                    entityId, "building.tower", Matrix4x4.CreateTranslation(10, 0, 5),
                    new RenderResourceId(10), materialId, 360, 0, 0,
                    RendererRepresentation.Near)
            },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(10), RenderSceneResourceKind.Geometry, 42),
                new RenderSceneResource(materialId, RenderSceneResourceKind.Material, 40)
            });
        var nextSnapshot = new RenderSceneSnapshot(
            "city-world", 43, "world-right-handed-y-up", "meters",
            new[]
            {
                new RenderSceneEntity(
                    entityId, "building.tower", Matrix4x4.CreateTranslation(10, 0, 5),
                    new RenderResourceId(11), materialId, 48, 0, 0,
                    RendererRepresentation.Distant)
            },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(11), RenderSceneResourceKind.Geometry, 43),
                new RenderSceneResource(materialId, RenderSceneResourceKind.Material, 40)
            });

        var firstFrame = firstSnapshot.CreateFrame(View);
        var nextFrame = nextSnapshot.CreateFrame(View);

        Assert.Equal(firstFrame.Commands[0].Entity, nextFrame.Commands[0].Entity);
        Assert.Equal(entityId, nextFrame.Commands[0].Entity);
        Assert.Equal(RendererRepresentation.Near, firstFrame.Commands[0].Representation);
        Assert.Equal(RendererRepresentation.Distant, nextFrame.Commands[0].Representation);
        Assert.Equal(new RenderResourceId(10), firstFrame.Commands[0].Geometry);
        Assert.Equal(new RenderResourceId(11), nextFrame.Commands[0].Geometry);
        Assert.Equal(42, firstFrame.SourceRevision);
        Assert.Equal(43, nextFrame.SourceRevision);
    }

    [Fact]
    public void SnapshotCollectionsAreImmutableAndDetachedFromProducerCollections()
    {
        var entities = new List<RenderSceneEntity>
        {
            new(new RenderEntityId(1), "prop", Matrix4x4.Identity,
                new RenderResourceId(1), new RenderResourceId(2), 3, 0, 0, RendererRepresentation.Near)
        };
        var resources = new List<RenderSceneResource>
        {
            new(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 1),
            new(new RenderResourceId(2), RenderSceneResourceKind.Material, 1)
        };
        var snapshot = new RenderSceneSnapshot("source", 1, "world", "meters", entities, resources);

        entities.Clear();
        resources.Clear();

        Assert.Single(snapshot.Entities);
        Assert.Equal(2, snapshot.Resources.Count);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<RenderSceneEntity>)snapshot.Entities).Clear());
    }

    [Fact]
    public void RejectsDuplicateEntityIdentity()
    {
        var entity = new RenderSceneEntity(
            new RenderEntityId(1), "prop", Matrix4x4.Identity,
            new RenderResourceId(1), new RenderResourceId(2), 3, 0, 0, RendererRepresentation.Near);

        Assert.Throws<ArgumentException>(() => new RenderSceneSnapshot(
            "source", 1, "world", "meters", new[] { entity, entity },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 1),
                new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Material, 1)
            }));
    }

    [Fact]
    public void RejectsMissingOrWrongKindResourceReferences()
    {
        var entity = new RenderSceneEntity(
            new RenderEntityId(1), "prop", Matrix4x4.Identity,
            new RenderResourceId(1), new RenderResourceId(2), 3, 0, 0, RendererRepresentation.Near);

        Assert.Throws<ArgumentException>(() => new RenderSceneSnapshot(
            "source", 1, "world", "meters", new[] { entity },
            new[] { new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Material, 1) }));
    }

    [Fact]
    public void RejectsResourcesFromFutureSourceRevision()
    {
        Assert.Throws<ArgumentException>(() => new RenderSceneSnapshot(
            "source", 1, "world", "meters", Array.Empty<RenderSceneEntity>(),
            new[] { new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 2) }));
    }

    [Fact]
    public void RejectsInstancedEntityWithoutCataloguedInstanceData()
    {
        var entity = new RenderSceneEntity(
            new RenderEntityId(1), "forest.cohort", Matrix4x4.Identity,
            new RenderResourceId(1), new RenderResourceId(2), 3, 0, 0,
            RendererRepresentation.Aggregate, new RenderResourceId(3), instanceCount: 100);

        Assert.Throws<ArgumentException>(() => new RenderSceneSnapshot(
            "source", 1, "world", "meters", new[] { entity },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 1),
                new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Material, 1)
            }));
    }
}
