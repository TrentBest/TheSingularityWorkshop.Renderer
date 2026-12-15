using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

/// <summary>
/// Consumer-shaped contract fixture for an immersive retail floor. Retail semantics remain
/// source-owned; these tests verify only the Renderer snapshot/frame boundary.
/// </summary>
public sealed class RetailConsumerFrameContractTests
{
    private const string SourceId = "singularity-co:retail-store";
    private const long SourceRevision = 17;
    private const string CoordinateFrame = "retail-floor-local-v1";

    private static readonly RenderEntityId Storefront = new(100);
    private static readonly RenderEntityId Aisle = new(200);
    private static readonly RenderEntityId ShelfBay = new(300);
    private static readonly RenderEntityId FeaturedProduct = new(301);

    private static RenderSceneSnapshot CreateProjection(RendererRepresentation shelfRepresentation)
    {
        var entities = new[]
        {
            new RenderSceneEntity(Storefront, "store.structure", Matrix4x4.Identity,
                new RenderResourceId(1), new RenderResourceId(10), 900, 0, 0,
                RendererRepresentation.Distant),
            new RenderSceneEntity(Aisle, "store.aisle", Matrix4x4.CreateTranslation(0, 0, -12),
                new RenderResourceId(2), new RenderResourceId(10), 240, 0, 0,
                RendererRepresentation.Near),
            new RenderSceneEntity(ShelfBay, "store.shelf-bay", Matrix4x4.CreateTranslation(2, 0, -8),
                new RenderResourceId(3), new RenderResourceId(10), 480, 0, 0,
                shelfRepresentation),
            new RenderSceneEntity(FeaturedProduct, "catalog.product-display", Matrix4x4.CreateTranslation(2, 1, -8),
                new RenderResourceId(4), new RenderResourceId(11), 120, 0, 0,
                shelfRepresentation)
        };

        var resources = new[]
        {
            new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(3), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(4), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(10), RenderSceneResourceKind.Material, SourceRevision),
            new RenderSceneResource(new RenderResourceId(11), RenderSceneResourceKind.Material, SourceRevision)
        };

        return new RenderSceneSnapshot(SourceId, SourceRevision, CoordinateFrame, "meters",
            entities, resources, sourceRevisionId: "retail-session:17");
    }

    [Fact]
    public void ObserverSpecificProjectionsRetainStoreIdentityAndSourceRevision()
    {
        var aisleObserver = new RenderView(
            new Vector3(0, 1.7f, 0),
            Matrix4x4.CreateLookAt(new Vector3(0, 1.7f, 0), new Vector3(0, 1.7f, -12), Vector3.UnitY),
            Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, 16f / 9f, 0.1f, 500f));
        var productObserver = new RenderView(
            new Vector3(2, 1.6f, -6.5f),
            Matrix4x4.CreateLookAt(new Vector3(2, 1.6f, -6.5f), new Vector3(2, 1, -8), Vector3.UnitY),
            Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, 16f / 9f, 0.1f, 100f));

        var aisleFrame = CreateProjection(RendererRepresentation.Near).CreateFrame(aisleObserver, "observer:aisle", observerRevision: 4);
        var productFrame = CreateProjection(RendererRepresentation.Interactive).CreateFrame(productObserver, "observer:product-inspection", observerRevision: 11);

        Assert.NotEqual(aisleFrame.View.ObserverPosition, productFrame.View.ObserverPosition);
        Assert.Equal(SourceId, aisleFrame.SourceId);
        Assert.Equal(SourceId, productFrame.SourceId);
        Assert.Equal(SourceRevision, aisleFrame.SourceRevision);
        Assert.Equal(SourceRevision, productFrame.SourceRevision);
        Assert.Equal("retail-session:17", aisleFrame.SourceRevisionId);\n        Assert.True(aisleFrame.HasObserverProvenance);\n        Assert.True(productFrame.HasObserverProvenance);\n        Assert.Equal("observer:aisle", aisleFrame.ObserverId);\n        Assert.Equal("observer:product-inspection", productFrame.ObserverId);\n        Assert.Equal(4, aisleFrame.ObserverRevision);\n        Assert.Equal(11, productFrame.ObserverRevision);
        Assert.Equal(aisleFrame.SourceRevisionId, productFrame.SourceRevisionId);

        Assert.Equal(new[] { Storefront, Aisle, ShelfBay, FeaturedProduct },
            aisleFrame.Commands.Select(command => command.Entity).ToArray());
        Assert.Equal(
            aisleFrame.Commands.Select(command => command.Entity).ToArray(),
            productFrame.Commands.Select(command => command.Entity).ToArray());
        Assert.Equal(RendererRepresentation.Near, aisleFrame.Commands[2].Representation);
        Assert.Equal(RendererRepresentation.Interactive, productFrame.Commands[2].Representation);
        Assert.Equal(RendererRepresentation.Near, aisleFrame.Commands[3].Representation);
        Assert.Equal(RendererRepresentation.Interactive, productFrame.Commands[3].Representation);
    }

    [Fact]
    public void RetailProjectionRejectsResourcesFromFutureSourceRevision()
    {
        var snapshot = CreateProjection(RendererRepresentation.Near);
        var invalidResources = snapshot.Resources
            .Select(resource => resource.Id == new RenderResourceId(4)
                ? new RenderSceneResource(resource.Id, resource.Kind, SourceRevision + 1)
                : resource)
            .ToArray();

        Assert.Throws<ArgumentException>(() => new RenderSceneSnapshot(
            snapshot.SourceId, snapshot.SourceRevision, snapshot.CoordinateFrame, snapshot.SpatialUnit,
            snapshot.Entities, invalidResources, sourceRevisionId: snapshot.SourceRevisionId));
    }
}
