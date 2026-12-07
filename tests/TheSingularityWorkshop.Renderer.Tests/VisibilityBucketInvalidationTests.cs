using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class VisibilityBucketInvalidationTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ObserverAndObstructionRevisionsInvalidateOnlyVisibilityDerivedBuckets()
    {
        var observerProjection = Bucket("Observer projection");
        var obstructionSet = Bucket("Obstruction set");
        var visibility = Bucket("Visibility result");
        var visibleGeometry = Bucket("Visible geometry");
        var unrelatedSimulation = Bucket("Unrelated simulation");

        using var graph = new EventHorizonBucketDependencyGraph();
        graph.AddDependency(observerProjection, visibility);
        graph.AddDependency(obstructionSet, visibility);
        graph.AddDependency(visibility, visibleGeometry);

        observerProjection.SetSourceRevision(1);
        obstructionSet.SetSourceRevision(1);
        foreach (var bucket in new[]
                 {
                     observerProjection, obstructionSet, visibility,
                     visibleGeometry, unrelatedSimulation
                 })
        {
            Complete(bucket, Epoch);
        }

        Assert.All(
            new[] { observerProjection, obstructionSet, visibility, visibleGeometry, unrelatedSimulation },
            bucket => Assert.True(bucket.HasValidRepresentation));

        // Start visibility work against observer revision 1. A later observer revision
        // must reject this in-flight result and invalidate only its declared dependents.
        var refreshStarted = Epoch.AddSeconds(1);
        Assert.True(visibility.TryBeginRefresh(refreshStarted, out var staleVisibilityTicket));
        observerProjection.SetSourceRevision(2);

        Assert.False(visibility.TryCompleteRefresh(staleVisibilityTicket, refreshStarted.AddMilliseconds(1)));
        Assert.False(observerProjection.HasValidRepresentation);
        Assert.True(obstructionSet.HasValidRepresentation);
        Assert.False(visibility.HasValidRepresentation);
        Assert.False(visibleGeometry.HasValidRepresentation);
        Assert.True(unrelatedSimulation.HasValidRepresentation);
        Assert.Equal(1, visibility.Metrics.RejectedRefreshes);

        // Rebuild the observer input and visibility result. Repeating the same revision
        // is a no-op; a changed obstruction revision invalidates the same derived path.
        Complete(observerProjection, refreshStarted.AddMilliseconds(2));
        Complete(visibility, refreshStarted.AddMilliseconds(4));
        Complete(visibleGeometry, refreshStarted.AddMilliseconds(6));

        var visibilityInvalidationsBefore = visibility.Metrics.Invalidations;
        obstructionSet.SetSourceRevision(2);

        Assert.False(obstructionSet.HasValidRepresentation);
        Assert.True(observerProjection.HasValidRepresentation);
        Assert.False(visibility.HasValidRepresentation);
        Assert.False(visibleGeometry.HasValidRepresentation);
        Assert.True(unrelatedSimulation.HasValidRepresentation);
        Assert.Equal(visibilityInvalidationsBefore + 1, visibility.Metrics.Invalidations);

        obstructionSet.SetSourceRevision(2);
        Assert.Equal(visibilityInvalidationsBefore + 1, visibility.Metrics.Invalidations);
    }

    private static EventHorizonBucket Bucket(string name) =>
        new(name, new EventHorizon("Visibility", 100, 60), 60);

    private static void Complete(EventHorizonBucket bucket, DateTimeOffset now)
    {
        Assert.True(bucket.TryBeginRefresh(now, out var ticket));
        Assert.True(bucket.TryCompleteRefresh(ticket, now.AddMilliseconds(1)));
    }
}
