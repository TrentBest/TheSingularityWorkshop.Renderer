using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class RenderImageCompositionTests
{
    private static readonly RenderView View = new(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity);

    private static RenderDrawCommand CreateCommand() =>
        new(new RenderResourceId(1), new RenderResourceId(2), Matrix4x4.Identity,
            6, 0, 0, RendererRepresentation.Near);

    private static RenderImageComposition CreateImage(
        ulong image = 1,
        int layer = 0,
        ulong contentRevision = 7,
        ulong sourceRevision = 42,
        ulong observerRevision = 3) =>
        new(new RenderImageId(image), 11, contentRevision, sourceRevision, observerRevision, 1024, 768, layer);

    [Fact]
    public void CapturesImmutableOrderedImageCompositionReferences()
    {
        var source = new List<RenderImageComposition>
        {
            CreateImage(image: 1, layer: 0),
            CreateImage(image: 2, layer: 4)
        };

        var frame = new RenderFrame(View, new[] { CreateCommand() }, "canvas", 42, source);
        source.Clear();

        Assert.Equal(2, frame.ImageCompositions.Count);
        Assert.Equal(new RenderImageId(1), frame.ImageCompositions[0].Image);
        Assert.Equal(new RenderImageId(2), frame.ImageCompositions[1].Image);
        Assert.Equal(7UL, frame.ImageCompositions[0].ContentRevision);
        Assert.Equal(42UL, frame.ImageCompositions[0].SourceRevision);
        Assert.Equal(3UL, frame.ImageCompositions[0].ObserverRevision);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<RenderImageComposition>)frame.ImageCompositions).Clear());
    }

    [Fact]
    public void LegacyFrameConstructorsProduceAnEmptyImageCompositionSnapshot()
    {
        var plain = new RenderFrame(View, new[] { CreateCommand() });
        var provenanced = new RenderFrame(View, new[] { CreateCommand() }, "scene", 42);

        Assert.Empty(plain.ImageCompositions);
        Assert.Empty(provenanced.ImageCompositions);
    }

    [Fact]
    public void AllowsRepeatedImageAtDifferentLayersWhenDescriptorIsIdentical()
    {
        var frame = new RenderFrame(View, Array.Empty<RenderDrawCommand>(),
            new[] { CreateImage(layer: 0), CreateImage(layer: 5) });

        Assert.Equal(2, frame.ImageCompositions.Count);
        Assert.Equal(0, frame.ImageCompositions[0].Layer);
        Assert.Equal(5, frame.ImageCompositions[1].Layer);
    }

    [Fact]
    public void RejectsInvalidImageIdentity()
    {
        Assert.Throws<ArgumentException>(() => new RenderImageComposition(
            default, 11, 1, 1, 1, 16, 16, 0));
    }

    [Fact]
    public void RejectsZeroSourceBucket()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderImageComposition(
            new RenderImageId(1), 0, 1, 1, 1, 16, 16, 0));
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(16, 0)]
    [InlineData(-1, 16)]
    [InlineData(16, -1)]
    public void RejectsInvalidPixelExtent(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderImageComposition(
            new RenderImageId(1), 11, 1, 1, 1, width, height, 0));
    }

    [Fact]
    public void RejectsImageCompositionsOutOfLayerOrder()
    {
        Assert.Throws<ArgumentException>(() => new RenderFrame(
            View,
            Array.Empty<RenderDrawCommand>(),
            new[] { CreateImage(layer: 3), CreateImage(image: 2, layer: 2) }));
    }

    [Fact]
    public void RejectsRepeatedImageIdentityWithConflictingRevisionMetadata()
    {
        Assert.Throws<ArgumentException>(() => new RenderFrame(
            View,
            Array.Empty<RenderDrawCommand>(),
            new[] { CreateImage(layer: 0), CreateImage(layer: 1, contentRevision: 8) }));
    }

    [Fact]
    public void KeepsImageSourceRevisionIndependentFromFrameSourceRevision()
    {
        var frame = new RenderFrame(View, Array.Empty<RenderDrawCommand>(), "scene", 900,
            new[] { CreateImage(sourceRevision: 42) });

        Assert.Equal(900, frame.SourceRevision);
        Assert.Equal(42UL, frame.ImageCompositions[0].SourceRevision);
    }
    [Fact]
    public void SceneSnapshotPreservesImageReferencesAndForwardsThemToFrame()
    {
        var images = new[] { CreateImage(layer: 0), CreateImage(image: 2, layer: 3) };
        var snapshot = new RenderSceneSnapshot(
            "canvas-world", 900, "world-right-handed-y-up", "meters",
            Array.Empty<RenderSceneEntity>(),
            Array.Empty<RenderSceneResource>(),
            images);

        var frame = snapshot.CreateFrame(View);

        Assert.Equal(images, snapshot.ImageCompositions);
        Assert.Equal(images, frame.ImageCompositions);
        Assert.Equal(900, frame.SourceRevision);
        Assert.Equal(42UL, frame.ImageCompositions[0].SourceRevision);
    }

    [Fact]
    public void LegacySceneSnapshotConstructorProducesEmptyImageReferences()
    {
        var snapshot = new RenderSceneSnapshot(
            "scene", 1, "world", "meters",
            Array.Empty<RenderSceneEntity>(),
            Array.Empty<RenderSceneResource>());

        Assert.Empty(snapshot.ImageCompositions);
        Assert.Empty(snapshot.CreateFrame(View).ImageCompositions);
    }

}
