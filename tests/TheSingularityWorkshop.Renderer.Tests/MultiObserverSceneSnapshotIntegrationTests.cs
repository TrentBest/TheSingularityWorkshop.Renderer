using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

[Collection(FsmApiSharedRegistryCollection.Name)]
public sealed class MultiObserverSceneSnapshotIntegrationTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    private static readonly EventHorizon[] Horizons =
    [
        new("Interactive", 5, 60),
        new("Near", 25, 30),
        new("Distant", 100, 1)
    ];

    private static readonly ObserverRepresentationPolicy Policy = new(
    [
        new RepresentationHorizonRule(Horizons[0], RepresentationTarget.Interactive),
        new RepresentationHorizonRule(Horizons[1], RepresentationTarget.Near),
        new RepresentationHorizonRule(Horizons[2], RepresentationTarget.Distant)
    ]);

    [Fact]
    public void OneSourceSnapshotProducesDistinctObserverFramesWithIndependentRefreshAndReuse()
    {
        var source = CreateSourceSnapshot();
        var observerA = CreateObserver("observer-A", source.Entities);
        var observerB = CreateObserver("observer-B", source.Entities);

        var firstA = BuildObserverFrame(source, observerA, "observer-A", new Vector3(0, 0, 0), observerRevision: 1, Epoch);
        var firstB = BuildObserverFrame(source, observerB, "observer-B", new Vector3(60, 0, 0), observerRevision: 1, Epoch);

        AssertFrameProvenance(source, firstA.Frame, "observer-A", 1);
        AssertFrameProvenance(source, firstB.Frame, "observer-B", 1);
        Assert.Equal(source.Entities.Select(entity => entity.Entity),
            firstA.Frame.Commands.Select(command => command.Entity));
        Assert.Equal(source.Entities.Select(entity => entity.Entity),
            firstB.Frame.Commands.Select(command => command.Entity));

        Assert.Equal(
            [RendererRepresentation.Interactive, RendererRepresentation.Near, RendererRepresentation.Distant],
            firstA.Frame.Commands.Select(command => command.Representation));
        Assert.Equal(
            [RendererRepresentation.Distant, RendererRepresentation.Distant, RendererRepresentation.Near],
            firstB.Frame.Commands.Select(command => command.Representation));

        // Compare the two observer-selected frames with an equivalent all-interactive
        // baseline over the same entities. This is deterministic index-work accounting,
        // not a wall-clock benchmark or a claim about GPU cost.
        var selectedIndexWork = firstA.Frame.Commands.Sum(command => command.IndexCount)
            + firstB.Frame.Commands.Sum(command => command.IndexCount);
        var allInteractiveBaseline = source.Entities.Count
            * IndexCount(RendererRepresentation.Interactive)
            * 2;
        Assert.Equal(1_488, selectedIndexWork);
        Assert.Equal(5_400, allInteractiveBaseline);
        Assert.True(selectedIndexWork < allInteractiveBaseline);
        Assert.Equal(72, (int)Math.Round(
            100d * (1d - (double)selectedIndexWork / allInteractiveBaseline)));

        // Both views consume the same immutable source revision. Only observer-relative
        // representation/resource choices differ; source entity identity and transforms do not.
        for (var index = 0; index < source.Entities.Count; index++)
        {
            Assert.Equal(source.Entities[index].Entity, firstA.Frame.Commands[index].Entity);
            Assert.Equal(source.Entities[index].Entity, firstB.Frame.Commands[index].Entity);
            Assert.Equal(source.Entities[index].WorldTransform, firstA.Frame.Commands[index].WorldTransform);
            Assert.Equal(source.Entities[index].WorldTransform, firstB.Frame.Commands[index].WorldTransform);
        }

        Assert.All(firstA.Evaluations, evaluation =>
        {
            Assert.True(evaluation.RefreshRequired);
            Assert.NotNull(evaluation.RefreshTicket);
            Assert.Equal(1, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(0, evaluation.Bucket.Metrics.ReuseCount);
        });
        Assert.All(firstB.Evaluations, evaluation =>
        {
            Assert.True(evaluation.RefreshRequired);
            Assert.NotNull(evaluation.RefreshTicket);
            Assert.Equal(1, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(0, evaluation.Bucket.Metrics.ReuseCount);
        });

        // A second evaluation inside every bucket's cadence window must reuse A's own
        // cached outputs. It must not accidentally reuse B's observer-relative result.
        var reusedA = BuildObserverFrame(
            source, observerA, "observer-A", new Vector3(0, 0, 0), observerRevision: 1, Epoch.AddMilliseconds(10));

        AssertFrameProvenance(source, reusedA.Frame, "observer-A", 1);
        Assert.Equal(firstA.Frame.Commands.Select(command => command.Representation),
            reusedA.Frame.Commands.Select(command => command.Representation));
        Assert.All(reusedA.Evaluations, evaluation =>
        {
            Assert.False(evaluation.RefreshRequired);
            Assert.True(evaluation.CanReuseCachedRepresentation);
            Assert.Equal(1, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(1, evaluation.Bucket.Metrics.ReuseCount);
        });

        // Observer B owns different bucket instances and has not inherited A's reuse count.
        Assert.All(firstB.Evaluations, evaluation =>
        {
            Assert.Equal(1, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(0, evaluation.Bucket.Metrics.ReuseCount);
        });
    }

    [Fact]
    public void SourceRevisionChangeInvalidatesBothObserversThenAllowsIndependentReuse()
    {
        var sourceV1 = CreateSourceSnapshot(sourceRevision: 7);
        using var observerA = CreateObserver("observer-A-revision", sourceV1.Entities);
        using var observerB = CreateObserver("observer-B-revision", sourceV1.Entities);

        var initialA = BuildObserverFrame(
            sourceV1, observerA, "observer-A-revision", new Vector3(0, 0, 0), observerRevision: 1, Epoch);
        var initialB = BuildObserverFrame(
            sourceV1, observerB, "observer-B-revision", new Vector3(60, 0, 0), observerRevision: 1, Epoch);

        AssertFrameProvenance(sourceV1, initialA.Frame, "observer-A-revision", 1);
        AssertFrameProvenance(sourceV1, initialB.Frame, "observer-B-revision", 1);

        // The producer advances the authoritative source. Entity identities remain stable,
        // but both observer caches must reject their previous revision as current output.
        var sourceV2 = CreateSourceSnapshot(sourceRevision: 8);
        var refreshedA = BuildObserverFrame(
            sourceV2, observerA, "observer-A-revision", new Vector3(0, 0, 0), observerRevision: 1, Epoch.AddMilliseconds(20));
        var refreshedB = BuildObserverFrame(
            sourceV2, observerB, "observer-B-revision", new Vector3(60, 0, 0), observerRevision: 1, Epoch.AddMilliseconds(20));

        AssertFrameProvenance(sourceV2, refreshedA.Frame, "observer-A-revision", 1);
        AssertFrameProvenance(sourceV2, refreshedB.Frame, "observer-B-revision", 1);
        Assert.Equal(sourceV1.Entities.Select(entity => entity.Entity),
            refreshedA.Frame.Commands.Select(command => command.Entity));
        Assert.Equal(sourceV1.Entities.Select(entity => entity.Entity),
            refreshedB.Frame.Commands.Select(command => command.Entity));

        Assert.All(refreshedA.Evaluations, evaluation =>
        {
            Assert.True(evaluation.RefreshRequired);
            Assert.Equal(2, evaluation.Bucket.Metrics.Invalidations);
            Assert.Equal(BucketDirtyReason.SourceChanged,
                evaluation.Bucket.Metrics.ObservedInvalidationReasons & BucketDirtyReason.SourceChanged);
            Assert.Equal(2, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(0, evaluation.Bucket.Metrics.ReuseCount);
        });
        Assert.All(refreshedB.Evaluations, evaluation =>
        {
            Assert.True(evaluation.RefreshRequired);
            Assert.Equal(2, evaluation.Bucket.Metrics.Invalidations);
            Assert.Equal(BucketDirtyReason.SourceChanged,
                evaluation.Bucket.Metrics.ObservedInvalidationReasons & BucketDirtyReason.SourceChanged);
            Assert.Equal(2, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(0, evaluation.Bucket.Metrics.ReuseCount);
        });

        // Once each observer has completed revision-8 work, each may reuse only its own
        // valid cache. Reuse by A cannot satisfy or increment B's buckets.
        var reusedA = BuildObserverFrame(
            sourceV2, observerA, "observer-A-revision", new Vector3(0, 0, 0), observerRevision: 1, Epoch.AddMilliseconds(30));
        Assert.All(reusedA.Evaluations, evaluation =>
        {
            Assert.False(evaluation.RefreshRequired);
            Assert.True(evaluation.CanReuseCachedRepresentation);
            Assert.Equal(1, evaluation.Bucket.Metrics.ReuseCount);
        });
        Assert.All(refreshedB.Evaluations, evaluation =>
        {
            Assert.Equal(2, evaluation.Bucket.Metrics.AcceptedRefreshes);
            Assert.Equal(0, evaluation.Bucket.Metrics.ReuseCount);
        });

        var reusedB = BuildObserverFrame(
            sourceV2, observerB, "observer-B-revision", new Vector3(60, 0, 0), observerRevision: 1, Epoch.AddMilliseconds(30));
        Assert.All(reusedB.Evaluations, evaluation =>
        {
            Assert.False(evaluation.RefreshRequired);
            Assert.True(evaluation.CanReuseCachedRepresentation);
            Assert.Equal(1, evaluation.Bucket.Metrics.ReuseCount);
        });

        // A camera/observer revision change against the same source must invalidate A's
        // observer-relative representation and stamp the replacement frame with revision 2.
        var movedA = BuildObserverFrame(
            sourceV2, observerA, "observer-A-revision", new Vector3(0, 0, 0),
            observerRevision: 2, Epoch.AddMilliseconds(25));
        AssertFrameProvenance(sourceV2, movedA.Frame, "observer-A-revision", 2);
        Assert.All(movedA.Evaluations, evaluation =>
        {
            Assert.True(evaluation.RefreshRequired);
            Assert.Equal(BucketDirtyReason.ObserverChanged,
                evaluation.Bucket.Metrics.ObservedInvalidationReasons & BucketDirtyReason.ObserverChanged);
            Assert.Equal(3, evaluation.Bucket.Metrics.AcceptedRefreshes);
        });

    }

    private static RenderSceneSnapshot CreateSourceSnapshot(long sourceRevision = 7)
    {
        var entities = new[]
        {
            CreateSourceEntity(101, "survey.drone", new Vector3(2, 0, 0)),
            CreateSourceEntity(102, "cargo.lifter", new Vector3(18, 0, 0)),
            CreateSourceEntity(103, "landing.beacon", new Vector3(80, 0, 0))
        };

        var resources = new List<RenderSceneResource>();
        foreach (var entity in entities)
        {
            foreach (var representation in Enum.GetValues<RendererRepresentation>())
            {
                resources.Add(new RenderSceneResource(
                    GeometryId(entity.Entity, representation),
                    RenderSceneResourceKind.Geometry,
                    sourceRevision: sourceRevision));
            }

            resources.Add(new RenderSceneResource(
                MaterialId(entity.Entity),
                RenderSceneResourceKind.Material,
                sourceRevision: sourceRevision));
        }

        return new RenderSceneSnapshot(
            "multi-observer-proof-world",
            sourceRevision,
            "world-right-handed-y-up",
            "meters",
            entities,
            resources);
    }

    private static RenderSceneEntity CreateSourceEntity(ulong id, string role, Vector3 position) =>
        new(
            new RenderEntityId(id),
            role,
            Matrix4x4.CreateTranslation(position),
            GeometryId(new RenderEntityId(id), RendererRepresentation.Distant),
            MaterialId(new RenderEntityId(id)),
            IndexCount(RendererRepresentation.Distant),
            firstIndex: 0,
            baseVertex: 0,
            RendererRepresentation.Distant);

    private static ObserverRepresentationCoordinator CreateObserver(
        string contextName,
        IReadOnlyList<RenderSceneEntity> entities)
    {
        var buckets = Horizons.SelectMany(horizon => entities.Select(entity =>
            new EventHorizonBucket(
                BucketName(entity.Entity),
                horizon,
                horizon.UpdatesPerSecond)));

        return new ObserverRepresentationCoordinator(Policy, buckets, contextName);
    }

    private static ObserverFrame BuildObserverFrame(
        RenderSceneSnapshot source,
        ObserverRepresentationCoordinator observer,
        string observerId,
        Vector3 observerPosition,
        long observerRevision,
        DateTimeOffset now)
    {
        var view = new RenderView(observerPosition, Matrix4x4.Identity, Matrix4x4.Identity);
        var projectedEntities = new List<RenderSceneEntity>();
        var evaluations = new List<ObserverRepresentationEvaluation>();

        foreach (var sourceEntity in source.Entities)
        {
            var entityPosition = new Vector3(
                sourceEntity.WorldTransform.M41,
                sourceEntity.WorldTransform.M42,
                sourceEntity.WorldTransform.M43);
            var distance = Vector3.Distance(observerPosition, entityPosition);
            var evaluation = observer.Evaluate(
                distance,
                source.SourceRevision,
                observerRevision,
                now,
                bucketName: BucketName(sourceEntity.Entity));

            if (evaluation.RefreshTicket is { } ticket)
                Assert.True(evaluation.Bucket.TryCompleteRefresh(ticket, now.AddMilliseconds(1)));
            else
                Assert.True(evaluation.CanReuseCachedRepresentation);

            var representation = Enum.Parse<RendererRepresentation>(
                evaluation.ActiveRepresentation.ToString());

            projectedEntities.Add(new RenderSceneEntity(
                sourceEntity.Entity,
                sourceEntity.SemanticRole,
                sourceEntity.WorldTransform,
                GeometryId(sourceEntity.Entity, representation),
                sourceEntity.Material,
                IndexCount(representation),
                sourceEntity.FirstIndex,
                sourceEntity.BaseVertex,
                representation,
                sourceEntity.Instances,
                sourceEntity.InstanceCount,
                sourceEntity.FirstInstance));
            evaluations.Add(evaluation);
        }

        var observerSnapshot = new RenderSceneSnapshot(
            source.SourceId,
            source.SourceRevision,
            source.CoordinateFrame,
            source.SpatialUnit,
            projectedEntities,
            source.Resources,
            source.ImageCompositions);

        return new ObserverFrame(observerSnapshot.CreateFrame(view, observerId, observerRevision), evaluations);
    }

    private static void AssertFrameProvenance(
        RenderSceneSnapshot source,
        RenderFrame frame,
        string observerId,
        long observerRevision)
    {
        Assert.True(frame.HasSourceProvenance);
        Assert.Equal(source.SourceId, frame.SourceId);
        Assert.Equal(source.SourceRevision, frame.SourceRevision);
        Assert.True(frame.HasObserverProvenance);
        Assert.Equal(observerId, frame.ObserverId);
        Assert.Equal(observerRevision, frame.ObserverRevision);
        Assert.True(frame.HasSpatialProvenance);
        Assert.Equal(source.CoordinateFrame, frame.CoordinateFrame);
        Assert.Equal(source.SpatialUnit, frame.SpatialUnit);
    }

    private static string BucketName(RenderEntityId entity) => $"entity-{entity.Value}";

    private static RenderResourceId GeometryId(
        RenderEntityId entity,
        RendererRepresentation representation) =>
        new(10_000 + (entity.Value * 10) + (ulong)representation);

    private static RenderResourceId MaterialId(RenderEntityId entity) =>
        new(20_000 + entity.Value);

    private static int IndexCount(RendererRepresentation representation) =>
        representation switch
        {
            RendererRepresentation.Interactive => 900,
            RendererRepresentation.Near => 240,
            RendererRepresentation.Distant => 36,
            RendererRepresentation.Aggregate => 12,
            RendererRepresentation.Semantic => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(representation))
        };

    private sealed record ObserverFrame(
        RenderFrame Frame,
        IReadOnlyList<ObserverRepresentationEvaluation> Evaluations);
}
