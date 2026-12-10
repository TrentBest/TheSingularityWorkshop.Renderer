using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

/// <summary>
/// Exercises the Renderer-owned contract expected by a Physics volumetric-world consumer.
/// The mesh/resource values are deterministic fixtures; this test does not reference Physics or
/// claim to convert a live VoxelSurfaceMesh3d.
/// </summary>
public sealed class PhysicsVolumetricRepresentationContractTests
{
    private static readonly RenderView View = new(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity);
    private const string SourceId = "physics:geological-volume:mountain-01";

    [Fact]
    public void NearAndDistantPoliciesReduceDrawDetailWithoutChangingSemanticOrMaterialIdentity()
    {
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(
                new EventHorizon("Near", 100, 10),
                RepresentationTarget.Near),
            new RepresentationHorizonRule(
                new EventHorizon("Distant", 10_000, 2),
                RepresentationTarget.Distant)
        ]);

        var nearDecision = policy.Select(25);
        var distantDecision = policy.Select(2_500);
        var near = CreateSnapshot(7, "geology-revision-7", RendererRepresentation.Near, 120, 60);
        var distant = CreateSnapshot(7, "geology-revision-7", RendererRepresentation.Distant, 24, 12);

        var nearFrame = near.CreateFrame(View);
        var distantFrame = distant.CreateFrame(View);

        Assert.Equal(RepresentationTarget.Near, nearDecision.Representation);
        Assert.Equal(RepresentationTarget.Distant, distantDecision.Representation);
        Assert.Equal(RendererRepresentation.Near, nearFrame.Commands[0].Representation);
        Assert.Equal(RendererRepresentation.Distant, distantFrame.Commands[0].Representation);

        Assert.Equal(2, nearFrame.Commands.Count);
        Assert.Equal(2, distantFrame.Commands.Count);
        Assert.All(nearFrame.Commands, command => Assert.Equal(new RenderEntityId(5001), command.Entity));
        Assert.All(distantFrame.Commands, command => Assert.Equal(new RenderEntityId(5001), command.Entity));
        Assert.Equal(
            nearFrame.Commands.Select(command => command.PartId),
            distantFrame.Commands.Select(command => command.PartId));
        Assert.Equal(
            nearFrame.Commands.Select(command => command.Material),
            distantFrame.Commands.Select(command => command.Material));
        Assert.All(near.Entities, entity => Assert.Equal("terrain.chunk", entity.SemanticRole));
        Assert.All(distant.Entities, entity => Assert.Equal("terrain.chunk", entity.SemanticRole));

        var nearIndexCount = nearFrame.Commands.Sum(command => command.IndexCount);
        var distantIndexCount = distantFrame.Commands.Sum(command => command.IndexCount);
        Assert.True(distantIndexCount < nearIndexCount);
        Assert.Equal(7, distantFrame.SourceRevision);
        Assert.Equal("geology-revision-7", distantFrame.SourceRevisionId);
    }

    [Fact]
    public void PreparedVolumetricRepresentationCannotCommitAfterSourceRevisionAdvances()
    {
        var handoff = new HorizonRepresentationHandoff(
            new HorizonRepresentation("near-r7", "Near", 7, 3, true, true)
            {
                SourceId = SourceId
            });

        handoff.Stage(new HorizonRepresentation("distant-r7", "Distant", 7, 3, false, false)
        {
            SourceId = SourceId
        });
        Assert.True(handoff.UpdatePending("distant-r7", true, true, observerRevision: 3));

        Assert.False(handoff.TryCommit(currentSourceRevision: 8, currentObserverRevision: 3));
        Assert.Equal("near-r7", handoff.Snapshot.Current.Id);
        Assert.Equal("distant-r7", handoff.Snapshot.Pending?.Id);
    }

    private static RenderSceneSnapshot CreateSnapshot(
        long sourceRevision,
        string sourceRevisionId,
        RendererRepresentation representation,
        int firstPartIndexCount,
        int secondPartIndexCount)
    {
        var entity = new RenderEntityId(5001);
        var firstGeometry = new RenderResourceId(101);
        var secondGeometry = new RenderResourceId(102);
        var firstMaterial = new RenderResourceId(201);
        var secondMaterial = new RenderResourceId(202);

        return new RenderSceneSnapshot(
            SourceId,
            sourceRevision,
            "physics-model-frame",
            "meters",
            [
                new RenderSceneEntity(
                    entity, "terrain.chunk", Matrix4x4.Identity,
                    firstGeometry, firstMaterial, firstPartIndexCount, 0, 0,
                    representation, partId: new RenderEntityPartId(1)),
                new RenderSceneEntity(
                    entity, "terrain.chunk", Matrix4x4.Identity,
                    secondGeometry, secondMaterial, secondPartIndexCount, firstPartIndexCount, 0,
                    representation, partId: new RenderEntityPartId(2))
            ],
            [
                new RenderSceneResource(firstGeometry, RenderSceneResourceKind.Geometry, sourceRevision),
                new RenderSceneResource(secondGeometry, RenderSceneResourceKind.Geometry, sourceRevision),
                new RenderSceneResource(firstMaterial, RenderSceneResourceKind.Material, sourceRevision),
                new RenderSceneResource(secondMaterial, RenderSceneResourceKind.Material, sourceRevision)
            ],
            sourceRevisionId: sourceRevisionId);
    }
}
