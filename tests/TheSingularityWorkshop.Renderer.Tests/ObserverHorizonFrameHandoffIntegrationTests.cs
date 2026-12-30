using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

[Collection(FsmApiSharedRegistryCollection.Name)]
public sealed class ObserverHorizonFrameHandoffIntegrationTests
{
    [Fact]
    public void ObserverMovementRejectsStalePreparationAndRetainsLastCommittedHorizonSelection()
    {
        const string sourceId = "integration-subject";
        const long sourceRevision = 1;
        var epoch = DateTimeOffset.Parse("2026-12-03T08:00:00Z");
        var horizons = new[]
        {
            new EventHorizon(nameof(RepresentationTarget.Interactive), 5, 60),
            new EventHorizon(nameof(RepresentationTarget.Near), 20, 30),
            new EventHorizon(nameof(RepresentationTarget.Distant), 100, 1),
            new EventHorizon(nameof(RepresentationTarget.Semantic), 1_000, 0.5)
        };
        var policy = new ObserverRepresentationPolicy(horizons.Select(horizon =>
            new RepresentationHorizonRule(horizon, Enum.Parse<RepresentationTarget>(horizon.Name))).ToArray());
        var buckets = horizons.Select(horizon =>
            new EventHorizonBucket($"{sourceId}:{horizon.Name}", horizon, horizon.UpdatesPerSecond)).ToArray();

        using var coordinator = new ObserverRepresentationCoordinator(policy, buckets, "handoff-integration");
        var handoff = new HorizonRepresentationHandoff(new HorizonRepresentation(
            "initial",
            nameof(RepresentationTarget.Semantic),
            sourceRevision,
            ObserverRevision: 1,
            IsReady: true,
            CoversObserverView: true)
        {
            SourceId = sourceId
        });

        var distant = coordinator.Evaluate(50, sourceRevision, 1, epoch);
        var distantTicket = Assert.IsType<BucketRefreshTicket>(distant.RefreshTicket);
        handoff.Stage(Candidate("distant", RepresentationTarget.Distant, 1, ready: false));
        AssertSelectionAndIndependentCommandFixture(handoff.Snapshot.Current, RendererRepresentation.Semantic);

        Assert.True(distant.Bucket.TryCompleteRefresh(distantTicket, epoch.AddMilliseconds(1)));
        Assert.True(handoff.UpdatePending("distant", true, true, 1));
        Assert.True(handoff.TryCommit(sourceRevision, 1));
        AssertSelectionAndIndependentCommandFixture(handoff.Snapshot.Current, RendererRepresentation.Distant);

        var movedAt = epoch.AddSeconds(1);
        var near = coordinator.Evaluate(10, sourceRevision, 2, movedAt);
        var staleTicket = Assert.IsType<BucketRefreshTicket>(near.RefreshTicket);
        handoff.Stage(Candidate("near-2", RepresentationTarget.Near, 2, ready: false));

        var movedAgain = coordinator.Evaluate(11, sourceRevision, 3, movedAt.AddMilliseconds(1));
        var currentTicket = Assert.IsType<BucketRefreshTicket>(movedAgain.RefreshTicket);

        Assert.False(near.Bucket.TryCompleteRefresh(staleTicket, movedAt.AddMilliseconds(2)));
        Assert.False(handoff.TryCommit(sourceRevision, 3));
        AssertSelectionAndIndependentCommandFixture(handoff.Snapshot.Current, RendererRepresentation.Distant);

        handoff.Stage(Candidate("near-3", RepresentationTarget.Near, 3, ready: false));
        Assert.True(movedAgain.Bucket.TryCompleteRefresh(currentTicket, movedAt.AddMilliseconds(3)));
        Assert.True(handoff.UpdatePending("near-3", true, true, 3));
        Assert.True(handoff.TryCommit(sourceRevision, 3));
        AssertSelectionAndIndependentCommandFixture(handoff.Snapshot.Current, RendererRepresentation.Near);
    }

    [Fact]
    public void UnrelatedBucketRemainsReusableWhenGeometrySourceRevisionChanges()
    {
        var horizon = new EventHorizon("Distant", 100, 1);
        var geometryBucket = new EventHorizonBucket("city:geometry", horizon, 1);
        var lightingBucket = new EventHorizonBucket("weather:lighting", horizon, 1);
        var epoch = DateTimeOffset.Parse("2026-12-03T08:00:00Z");

        geometryBucket.SetSourceRevision(1);
        lightingBucket.SetSourceRevision(7);

        Assert.True(geometryBucket.TryBeginRefresh(epoch, out var geometryTicket));
        Assert.True(lightingBucket.TryBeginRefresh(epoch, out var lightingTicket));
        Assert.True(geometryBucket.TryCompleteRefresh(geometryTicket, epoch.AddMilliseconds(1)));
        Assert.True(lightingBucket.TryCompleteRefresh(lightingTicket, epoch.AddMilliseconds(1)));

        geometryBucket.SetSourceRevision(2);

        Assert.False(geometryBucket.HasValidRepresentation);
        Assert.True(lightingBucket.HasValidRepresentation);
        Assert.Equal(7, lightingBucket.CachedSourceRevision);
        Assert.True(lightingBucket.TryRecordReuse());
        Assert.Equal(1, lightingBucket.Metrics.ReuseCount);
    }

    private static HorizonRepresentation Candidate(
        string id,
        RepresentationTarget representation,
        long observerRevision,
        bool ready) =>
        new(id, representation.ToString(), 1, observerRevision, ready, ready)
        {
            SourceId = "integration-subject"
        };

    private static void AssertSelectionAndIndependentCommandFixture(HorizonRepresentation selected, RendererRepresentation expected)
    {
        // The command below is an independent fixture. This helper validates the selected
        // horizon and basic command construction separately; it does not bind them together.
        var command = new RenderDrawCommand(
            new RenderResourceId(1),
            new RenderResourceId(2),
            Matrix4x4.Identity,
            indexCount: 3,
            firstIndex: 0,
            baseVertex: 0,
            representation: expected,
            entity: new RenderEntityId(1));
        var frame = new RenderFrame(
            new RenderView(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity),
            new[] { command });

        Assert.Equal(expected.ToString(), selected.HorizonName);
        Assert.Single(frame.Commands);
        Assert.Equal(expected, frame.Commands[0].Representation);
    }
}
