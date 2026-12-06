using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public class GpuBoundaryTests
{
    [Fact]
    public void RenderResourceId_ZeroIsInvalid()
    {
        Assert.False(new RenderResourceId(0).IsValid);
        Assert.True(new RenderResourceId(1).IsValid);
    }

    [Fact]
    public void RenderDrawCommand_PreservesGpuFacingFields()
    {
        var transform = Matrix4x4.CreateTranslation(1, 2, 3);
        var command = new RenderDrawCommand(
            new RenderResourceId(7),
            new RenderResourceId(11),
            transform,
            36,
            4,
            8,
            RendererRepresentation.Near);

        Assert.True(command.IsValid);
        Assert.Equal(new RenderResourceId(7), command.Geometry);
        Assert.Equal(new RenderResourceId(11), command.Material);
        Assert.Equal(transform, command.WorldTransform);
        Assert.Equal(36, command.IndexCount);
        Assert.Equal(4, command.FirstIndex);
        Assert.Equal(8, command.BaseVertex);
        Assert.Equal(RendererRepresentation.Near, command.Representation);
    }

    [Fact]
    public void RenderView_RejectsDefaultMatrices()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderView(
            Vector3.Zero,
            default,
            Matrix4x4.Identity));

        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderView(
            Vector3.Zero,
            Matrix4x4.Identity,
            default));

        Assert.True(new RenderView(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity).IsValid);
    }

    [Fact]
    public void RenderDrawCommand_RejectsUndefinedRepresentation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderDrawCommand(
            new RenderResourceId(1),
            new RenderResourceId(2),
            Matrix4x4.Identity,
            3,
            0,
            0,
            (RendererRepresentation)int.MaxValue));
    }

    [Fact]
    public void RenderFrame_SnapshotsCommandSequence()
    {
        var view = new RenderView(
            Vector3.Zero,
            Matrix4x4.Identity,
            Matrix4x4.Identity);
        var commands = new[]
        {
            new RenderDrawCommand(
                new RenderResourceId(1),
                new RenderResourceId(2),
                Matrix4x4.Identity,
                3,
                0,
                0,
                RendererRepresentation.Distant)
        };

        var frame = new RenderFrame(view, commands);

        Assert.Single(frame.Commands);
        Assert.Equal(RendererRepresentation.Distant, frame.Commands[0].Representation);

        // The producer may reuse its array for a later frame; this snapshot must remain stable.
        commands[0] = new RenderDrawCommand(
            new RenderResourceId(3),
            new RenderResourceId(4),
            Matrix4x4.CreateTranslation(10, 0, 0),
            6,
            2,
            1,
            RendererRepresentation.Interactive);

        Assert.Equal(new RenderResourceId(1), frame.Commands[0].Geometry);
        Assert.Equal(RendererRepresentation.Distant, frame.Commands[0].Representation);
        Assert.IsNotType<RenderDrawCommand[]>(frame.Commands);
    }

    [Fact]
    public void RenderDrawCommand_RejectsInvalidResource()
    {
        Assert.Throws<ArgumentException>(() => new RenderDrawCommand(
            new RenderResourceId(0),
            new RenderResourceId(2),
            Matrix4x4.Identity,
            3,
            0,
            0,
            RendererRepresentation.Near));
    }
}
