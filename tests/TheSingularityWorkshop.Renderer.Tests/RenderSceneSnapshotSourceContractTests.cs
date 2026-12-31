using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class RenderSceneSnapshotSourceContractTests
{
    [Fact]
    public void ProviderExposesItsExactImmutableSourceSnapshot()
    {
        var snapshot = new RenderSceneSnapshot(
            "experience:history-museum", 17, "museum-world", "meters",
            new[]
            {
                new RenderSceneEntity(
                    new RenderEntityId(501), "exhibit.case", Matrix4x4.Identity,
                    new RenderResourceId(1), new RenderResourceId(2), 36, 0, 0,
                    RendererRepresentation.Near)
            },
            new[]
            {
                new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 17),
                new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Material, 17)
            });
        IRenderSceneSnapshotSource source = new TestSceneSource(snapshot);

        var captured = source.CaptureSnapshot();

        Assert.Same(snapshot, captured);
        Assert.Equal("experience:history-museum", captured.SourceId);
        Assert.Equal(17, captured.SourceRevision);
        Assert.Equal(new RenderEntityId(501), Assert.Single(captured.Entities).Entity);
    }

    private sealed class TestSceneSource(RenderSceneSnapshot snapshot) : IRenderSceneSnapshotSource
    {
        public RenderSceneSnapshot CaptureSnapshot() => snapshot;
    }
}
