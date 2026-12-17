using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class RenderFrameTests
{
    private static RenderDrawCommand CreateCommand(ulong entityId) =>
        new(
            new RenderResourceId(1),
            new RenderResourceId(2),
            Matrix4x4.Identity,
            indexCount: 3,
            firstIndex: 0,
            baseVertex: 0,
            RendererRepresentation.Near,
            entity: new RenderEntityId(entityId));

    private static RenderView CreateView() =>
        new(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity);

    [Fact]
    public void CapturesStableOrderedSnapshotWhenSourceChanges()
    {
        var source = new List<RenderDrawCommand>
        {
            CreateCommand(10),
            CreateCommand(20)
        };
        var frame = new RenderFrame(CreateView(), source);

        source.Clear();
        source.Add(CreateCommand(30));

        Assert.Equal(2, frame.Commands.Count);
        Assert.Equal(new RenderEntityId(10), frame.Commands[0].Entity);
        Assert.Equal(new RenderEntityId(20), frame.Commands[1].Entity);
    }

    [Fact]
    public void ExposesSnapshotAsReadOnlyCollection()
    {
        var frame = new RenderFrame(CreateView(), new[] { CreateCommand(10) });

        var commands = Assert.IsAssignableFrom<IList<RenderDrawCommand>>(frame.Commands);

        Assert.Throws<NotSupportedException>(() => commands.Add(CreateCommand(20)));
        Assert.Throws<NotSupportedException>(() => commands[0] = CreateCommand(30));
    }

    [Fact]
    public void AllowsAnEmptyFrame()
    {
        var frame = new RenderFrame(CreateView(), Array.Empty<RenderDrawCommand>());

        Assert.Empty(frame.Commands);
    }

    [Fact]
    public void RejectsNullCommandSequence()
    {
        Assert.Throws<ArgumentNullException>(() => new RenderFrame(CreateView(), null!));
    }

    [Fact]
    public void RejectsDefaultRenderView()
    {
        Assert.False(default(RenderView).IsValid);

        Assert.Throws<ArgumentException>(() => new RenderFrame(
            default,
            Array.Empty<RenderDrawCommand>()));
    }

    [Fact]
    public void RejectsDefaultDrawCommandInsideFrame()
    {
        Assert.False(default(RenderDrawCommand).IsValid);

        var exception = Assert.Throws<ArgumentException>(() => new RenderFrame(
            CreateView(),
            new[] { CreateCommand(10), default }));

        Assert.Contains("index 1", exception.Message);
    }

    [Fact]
    public void CapturesSourceProvenance()
    {
        var frame = new RenderFrame(CreateView(), new[] { CreateCommand(10) }, "city-scene", 42);

        Assert.True(frame.HasSourceProvenance);
        Assert.Equal("city-scene", frame.SourceId);
        Assert.Equal(42, frame.SourceRevision);
    }

    [Fact]
    public void LegacyFrameConstructorLeavesObserverProvenanceAbsent()
    {
        var frame = new RenderFrame(CreateView(), new[] { CreateCommand(10) });

        Assert.False(frame.HasObserverProvenance);
        Assert.Null(frame.ObserverId);
        Assert.Equal(0, frame.ObserverRevision);
    }

    [Fact]
    public void SourceOnlyFrameConstructorLeavesObserverProvenanceAbsent()
    {
        var frame = new RenderFrame(
            CreateView(),
            new[] { CreateCommand(10) },
            "city-scene",
            42,
            "city-revision:42");

        Assert.True(frame.HasSourceProvenance);
        Assert.False(frame.HasObserverProvenance);
        Assert.Null(frame.ObserverId);
        Assert.Equal(0, frame.ObserverRevision);
    }

    [Fact]
    public void CapturesSourceAndObserverProvenanceTogether()
    {
        var frame = new RenderFrame(
            CreateView(),
            new[] { CreateCommand(10) },
            "city-scene",
            42,
            "observer:camera-a",
            9,
            "city-revision:42");

        Assert.True(frame.HasSourceProvenance);
        Assert.True(frame.HasObserverProvenance);
        Assert.Equal("city-scene", frame.SourceId);
        Assert.Equal(42, frame.SourceRevision);
        Assert.Equal("city-revision:42", frame.SourceRevisionId);
        Assert.Equal("observer:camera-a", frame.ObserverId);
        Assert.Equal(9, frame.ObserverRevision);
    }

    [Fact]
    public void RejectsObserverRevisionWithoutObserverIdentity()
    {
        Assert.Throws<ArgumentException>(() => new RenderFrame(
            CreateView(),
            Array.Empty<RenderDrawCommand>(),
            "city-scene",
            42,
            null!,
            9));
    }

    [Fact]
    public void RejectsObserverProvenanceWithoutSourceProvenance()
    {
        Assert.Throws<ArgumentException>(() => new RenderFrame(
            CreateView(),
            Array.Empty<RenderDrawCommand>(),
            null!,
            0,
            "observer:camera-a",
            9));
    }

    [Fact]
    public void RejectsNegativeObserverRevision()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderFrame(
            CreateView(),
            Array.Empty<RenderDrawCommand>(),
            "city-scene",
            42,
            "observer:camera-a",
            -1));
    }

    [Fact]
    public void RejectsSourceRevisionWithoutSourceIdentity()
    {
        Assert.Throws<ArgumentException>(() => new RenderFrame(
            CreateView(),
            Array.Empty<RenderDrawCommand>(),
            null!,
            1));
    }

    [Fact]
    public void RejectsNegativeSourceRevision()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderFrame(
            CreateView(),
            Array.Empty<RenderDrawCommand>(),
            "city-scene",
            -1));
    }

    [Fact]
    public void RejectsBlankSourceIdentity()
    {
        Assert.Throws<ArgumentException>(() => new RenderFrame(
            CreateView(),
            Array.Empty<RenderDrawCommand>(),
            " ",
            0));
    }
}
