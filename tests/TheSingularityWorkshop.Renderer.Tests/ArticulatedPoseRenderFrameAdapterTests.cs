using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class ArticulatedPoseRenderFrameAdapterTests
{
    private static readonly RenderView View = new(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity);

    private static IReadOnlyDictionary<string, ArticulatedPoseRenderBinding> Bindings() =>
        new Dictionary<string, ArticulatedPoseRenderBinding>(StringComparer.Ordinal)
        {
            ["root"] = new(new RenderEntityId(100), "creature.root",
                new RenderResourceId(1), new RenderResourceId(2), 36, 0, 0,
                RendererRepresentation.Near),
            ["forearm"] = new(new RenderEntityId(101), "creature.forearm",
                new RenderResourceId(3), new RenderResourceId(2), 24, 0, 0,
                RendererRepresentation.Interactive)
        };

    private static RenderSceneResource[] Resources() =>
    [
        new(new RenderResourceId(1), RenderSceneResourceKind.Geometry, 7),
        new(new RenderResourceId(2), RenderSceneResourceKind.Material, 7),
        new(new RenderResourceId(3), RenderSceneResourceKind.Geometry, 7)
    ];

    private static ArticulatedPoseSnapshot Pose(
        long revision = 7,
        string? revisionId = "pose-revision:7/12",
        string sourceId = "gestures:actor-7",
        Matrix4x4? rootWorld = null,
        Matrix4x4? forearmWorld = null) =>
        new(sourceId, revision,
        [
            new("root", rootWorld ?? Matrix4x4.Identity),
            new("forearm", forearmWorld ?? Matrix4x4.Identity)
        ], revisionId);

    [Fact]
    public void CopiesResolvedWorldMatricesAndPreservesCallerIdentityAndProvenance()
    {
        var rootWorld = Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(10, 0, 0);
        var forearmWorld = Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(12, 0, 0);
        var pose = Pose(rootWorld: rootWorld, forearmWorld: forearmWorld);

        var frame = ArticulatedPoseRenderFrameAdapter.CreateFrame(
            View, "observer:quest-left-eye", 19,
            "gestures:actor-7", 7, "world-right-handed-y-up", "meters",
            pose, Bindings(), Resources(), "pose-revision:7/12");

        Assert.Equal("gestures:actor-7", frame.SourceId);
        Assert.Equal(7, frame.SourceRevision);
        Assert.Equal("pose-revision:7/12", frame.SourceRevisionId);
        Assert.Equal("observer:quest-left-eye", frame.ObserverId);
        Assert.Equal(19, frame.ObserverRevision);
        Assert.Equal(new RenderEntityId(100), frame.Commands[0].Entity);
        Assert.Equal(new RenderEntityId(101), frame.Commands[1].Entity);
        Assert.Equal(RendererRepresentation.Interactive, frame.Commands[1].Representation);
        Assert.Equal(rootWorld, frame.Commands[0].WorldTransform);
        Assert.Equal(forearmWorld, frame.Commands[1].WorldTransform);
    }

    [Fact]
    public void RejectsPoseEvaluatedAgainstStaleNumericSourceRevision()
    {
        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "gestures:actor-7", 8, "world", "meters",
            Pose(revision: 7), Bindings(), Resources(), "pose-revision:7/12"));
    }

    [Fact]
    public void RejectsMismatchedOpaqueRevisionTokenWithoutRewritingIt()
    {
        var pose = Pose(revisionId: "pose-revision:7/12");

        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "gestures:actor-7", 7, "world", "meters",
            pose, Bindings(), Resources(), "pose-revision:7/13"));

        Assert.Equal("pose-revision:7/12", pose.SourceRevisionId);
    }

    [Fact]
    public void RejectsPoseFromAnotherAuthoritativeSource()
    {
        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "gestures:actor-8", 7, "world", "meters",
            Pose(), Bindings(), Resources(), "pose-revision:7/12"));
    }

    [Fact]
    public void RejectsMissingAndUnusedBindings()
    {
        var pose = new ArticulatedPoseSnapshot("source", 1,
            [new ArticulatedPosePartSnapshot("root", Matrix4x4.Identity)]);

        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "source", 1, "world", "meters", pose,
            new Dictionary<string, ArticulatedPoseRenderBinding>(), Resources()));

        var existing = Bindings();
        var extra = new Dictionary<string, ArticulatedPoseRenderBinding>(StringComparer.Ordinal)
        {
            ["root"] = existing["root"],
            ["forearm"] = existing["forearm"]
        };
        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "source", 1, "world", "meters", pose, extra, Resources()));
    }

    [Fact]
    public void RejectsDuplicatePosePartIdsAndDuplicateSemanticPartMappings()
    {
        var duplicatePose = new ArticulatedPoseSnapshot("source", 1,
        [
            new("root", Matrix4x4.Identity),
            new("root", Matrix4x4.Identity)
        ]);
        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "source", 1, "world", "meters", duplicatePose, Bindings(), Resources()));

        var duplicateSemanticPart = new Dictionary<string, ArticulatedPoseRenderBinding>(StringComparer.Ordinal)
        {
            ["root"] = new(new RenderEntityId(100), "creature", new RenderResourceId(1),
                new RenderResourceId(2), 36, 0, 0, RendererRepresentation.Near),
            ["forearm"] = new(new RenderEntityId(100), "creature", new RenderResourceId(3),
                new RenderResourceId(2), 24, 0, 0, RendererRepresentation.Near)
        };
        var pose = new ArticulatedPoseSnapshot("source", 1,
        [
            new("root", Matrix4x4.Identity),
            new("forearm", Matrix4x4.Identity)
        ]);
        Assert.Throws<ArgumentException>(() => ArticulatedPoseRenderFrameAdapter.CreateSnapshot(
            "source", 1, "world", "meters", pose, duplicateSemanticPart, Resources()));
    }
}
