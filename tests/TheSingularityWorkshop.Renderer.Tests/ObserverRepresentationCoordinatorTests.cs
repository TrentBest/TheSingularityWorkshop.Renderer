using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

[Collection(FsmApiSharedRegistryCollection.Name)]
public sealed class ObserverRepresentationCoordinatorTests
{
    [Fact]
    public void Evaluate_SelectsHorizon_AdvancesFsm_AndIssuesInitialRefreshTicket()
    {
        var (coordinator, _) = CreateCoordinator();

        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var evaluation = coordinator.Evaluate(0.5, sourceRevision: 1, observerRevision: 1, now);

            Assert.Equal(RepresentationTarget.Interactive, evaluation.Decision.Representation);
            Assert.Equal("Interactive", evaluation.Decision.HorizonName);
            Assert.Equal(RepresentationTarget.Interactive, evaluation.ActiveRepresentation);
            Assert.Equal(RepresentationTarget.Interactive, coordinator.ActiveRepresentation);
            Assert.True(evaluation.RefreshRequired);
            Assert.NotNull(evaluation.RefreshTicket);
            Assert.False(evaluation.CanReuseCachedRepresentation);
        }
    }

    [Fact]
    public void Evaluate_AppliesCallerSuppliedHysteresisBeforeSelectingBucketAndAdvancingFsm()
    {
        var (coordinator, _) = CreateCoordinator("observer-hysteresis-integration");
        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var initial = coordinator.Evaluate(0.95, 1, 1, now);
            Assert.Equal(RepresentationTarget.Interactive, initial.Decision.Representation);

            var withinMargin = coordinator.Evaluate(
                distance: 1.5,
                sourceRevision: 1,
                observerRevision: 1,
                now: now.AddMilliseconds(1),
                currentHorizon: initial.Decision.Horizon,
                hysteresisDistance: 1);

            Assert.Equal(RepresentationTarget.Interactive, withinMargin.Decision.Representation);
            Assert.Equal("bucket-Interactive", withinMargin.Bucket.Name);

            var beyondMargin = coordinator.Evaluate(
                distance: 2.01,
                sourceRevision: 1,
                observerRevision: 1,
                now: now.AddMilliseconds(2),
                currentHorizon: withinMargin.Decision.Horizon,
                hysteresisDistance: 1);

            Assert.Equal(RepresentationTarget.Near, beyondMargin.Decision.Representation);
            Assert.Equal("bucket-Near", beyondMargin.Bucket.Name);
            Assert.Equal(RepresentationTarget.Near, beyondMargin.ActiveRepresentation);
        }
    }

    [Fact]
    public void Evaluate_AppliesMinimumRepresentationAndSelectsItsBucket()
    {
        var (coordinator, _) = CreateCoordinator("observer-minimum-representation");
        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var evaluation = coordinator.Evaluate(
                distance: 45,
                sourceRevision: 1,
                observerRevision: 1,
                now: now,
                minimumRepresentation: RepresentationTarget.Interactive);

            Assert.Equal(RepresentationTarget.Interactive, evaluation.Decision.Representation);
            Assert.Equal("Interactive", evaluation.Decision.HorizonName);
            Assert.Equal("bucket-Interactive", evaluation.Bucket.Name);
            Assert.Equal(RepresentationTarget.Interactive, evaluation.ActiveRepresentation);
            Assert.True(evaluation.RefreshRequired);
        }
    }

    [Fact]
    public void Evaluate_MinimumRepresentationOverridesHysteresisAndSelectsPromotedBucket()
    {
        var (coordinator, _) = CreateCoordinator("observer-hysteresis-minimum-integration");
        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var initial = coordinator.Evaluate(8, 1, 1, now);
            Assert.Equal(RepresentationTarget.Distant, initial.Decision.Representation);

            var promoted = coordinator.Evaluate(
                distance: 4.5,
                sourceRevision: 1,
                observerRevision: 1,
                now: now.AddMilliseconds(1),
                minimumRepresentation: RepresentationTarget.Interactive,
                currentHorizon: initial.Decision.Horizon,
                hysteresisDistance: 1);

            Assert.Equal(RepresentationTarget.Interactive, promoted.Decision.Representation);
            Assert.True(promoted.Decision.MinimumRepresentationSatisfied);
            Assert.Equal("bucket-Interactive", promoted.Bucket.Name);
            Assert.Equal(RepresentationTarget.Interactive, promoted.ActiveRepresentation);
        }
    }

    [Fact]
    public void Evaluate_ReusesValidCacheUntilCadenceExpires()
    {
        var (coordinator, _) = CreateCoordinator();
        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var initial = coordinator.Evaluate(0.5, 1, 1, now);
            Assert.True(initial.RefreshTicket.HasValue);
            Assert.True(initial.Bucket.TryCompleteRefresh(initial.RefreshTicket!.Value, now));

            var reused = coordinator.Evaluate(0.5, 1, 1, now.AddMilliseconds(20));
            Assert.False(reused.RefreshRequired);
            Assert.True(reused.CanReuseCachedRepresentation);
            Assert.Equal(1, reused.Bucket.Metrics.ReuseCount);

            var due = coordinator.Evaluate(0.5, 1, 1, now.AddMilliseconds(100));
            Assert.True(due.RefreshRequired);
            Assert.False(due.CanReuseCachedRepresentation);
        }
    }

    [Fact]
    public void Evaluate_RejectsAnInFlightTicketWhenSourceRevisionChanges()
    {
        var (coordinator, _) = CreateCoordinator();
        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var initial = coordinator.Evaluate(0.5, 1, 1, now);
            var revised = coordinator.Evaluate(0.5, 2, 1, now.AddMilliseconds(1));

            Assert.True(initial.RefreshTicket.HasValue);
            Assert.True(revised.RefreshTicket.HasValue);
            Assert.False(initial.Bucket.TryCompleteRefresh(
                initial.RefreshTicket.Value,
                now.AddMilliseconds(2)));
            Assert.True(revised.Bucket.TryCompleteRefresh(
                revised.RefreshTicket.Value,
                now.AddMilliseconds(3)));
        }
    }

    [Fact]
    public void Evaluate_InvalidatesSelectedBucketWhenObserverRevisionChanges()
    {
        var (coordinator, _) = CreateCoordinator();
        using (coordinator)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            var initial = coordinator.Evaluate(2.5, 1, 7, now);
            Assert.True(initial.RefreshTicket.HasValue);
            Assert.True(initial.Bucket.TryCompleteRefresh(initial.RefreshTicket!.Value, now));

            var changedObserver = coordinator.Evaluate(2.5, 1, 8, now.AddMilliseconds(1));
            Assert.True(changedObserver.RefreshRequired);
            Assert.True(changedObserver.Bucket.DirtyReasons.HasFlag(BucketDirtyReason.ObserverChanged));
        }
    }

    [Fact]
    public void IndependentObserversKeepIndependentActiveRepresentations()
    {
        var (nearObserver, _) = CreateCoordinator("observer-near");
        var (distantObserver, _) = CreateCoordinator("observer-distant");
        using (nearObserver)
        using (distantObserver)
        {
            var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
            nearObserver.Evaluate(0.5, 1, 1, now);
            distantObserver.Evaluate(45, 1, 1, now);

            Assert.Equal(RepresentationTarget.Interactive, nearObserver.ActiveRepresentation);
            Assert.Equal(RepresentationTarget.Semantic, distantObserver.ActiveRepresentation);
        }
    }

    [Fact]
    public void Evaluate_RejectsPolicyHorizonsWithoutBuckets()
    {
        var interactive = new EventHorizon("Interactive", 1, 10);
        var semantic = new EventHorizon("Semantic", 100, 1);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(interactive, RepresentationTarget.Interactive),
            new RepresentationHorizonRule(semantic, RepresentationTarget.Semantic)
        ]);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy,
            [new EventHorizonBucket("interactive", interactive, 10)],
            "missing-bucket-test");

        Assert.Throws<InvalidOperationException>(() =>
            coordinator.Evaluate(45, 1, 1, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Evaluate_TracksNamedBucketsWithinOneHorizonIndependently()
    {
        var horizon = new EventHorizon("Interactive", 1, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Interactive)
        ]);
        var geometry = new EventHorizonBucket("geometry", horizon, 10);
        var motion = new EventHorizonBucket("motion", horizon, 2);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy,
            [geometry, motion],
            "independent-horizon-buckets");

        var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var geometryInitial = coordinator.Evaluate(0.5, 1, 1, now, bucketName: "geometry");
        Assert.Same(geometry, geometryInitial.Bucket);
        Assert.True(geometryInitial.RefreshTicket.HasValue);
        Assert.True(geometry.TryCompleteRefresh(geometryInitial.RefreshTicket!.Value, now));

        var geometryReuse = coordinator.Evaluate(
            0.5, 1, 1, now.AddMilliseconds(10), bucketName: "geometry");
        Assert.False(geometryReuse.RefreshRequired);
        Assert.True(geometryReuse.CanReuseCachedRepresentation);

        var motionInitial = coordinator.Evaluate(
            0.5, 1, 1, now.AddMilliseconds(10), bucketName: "motion");
        Assert.Same(motion, motionInitial.Bucket);
        Assert.True(motionInitial.RefreshRequired);
        Assert.False(motionInitial.CanReuseCachedRepresentation);

        Assert.Equal(1, geometry.Metrics.ReuseCount);
        Assert.Equal(0, motion.Metrics.ReuseCount);
        Assert.NotEqual(geometryInitial.RefreshTicket!.Value.BucketId, motionInitial.RefreshTicket!.Value.BucketId);
    }

    [Fact]
    public void Evaluate_RequiresBucketNameWhenSelectedHorizonHasMultipleBuckets()
    {
        var horizon = new EventHorizon("Interactive", 1, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Interactive)
        ]);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy,
            [
                new EventHorizonBucket("geometry", horizon, 10),
                new EventHorizonBucket("motion", horizon, 10)
            ],
            "ambiguous-bucket-test");

        Assert.Throws<InvalidOperationException>(() =>
            coordinator.Evaluate(0.5, 1, 1, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Constructor_RejectsDuplicateBucketNamesWithinOneHorizon()
    {
        var horizon = new EventHorizon("Interactive", 1, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Interactive)
        ]);
        var buckets = new[]
        {
            new EventHorizonBucket("geometry", horizon, 10),
            new EventHorizonBucket("geometry", horizon, 2)
        };

        Assert.Throws<ArgumentException>(() =>
            new ObserverRepresentationCoordinator(policy, buckets, "duplicate-bucket-name-test"));
    }

    [Fact]
    public void Evaluate_RejectsUnachievableMinimumWithoutMutatingBucketOrFsm()
    {
        var horizon = new EventHorizon("Semantic", 100, 1);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Semantic)
        ]);
        var bucket = new EventHorizonBucket("semantic", horizon, 1);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy,
            [bucket],
            "unachievable-minimum-no-mutation");

        var now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var initial = coordinator.Evaluate(10, sourceRevision: 1, observerRevision: 7, now);
        Assert.True(initial.RefreshTicket.HasValue);
        Assert.True(bucket.TryCompleteRefresh(initial.RefreshTicket!.Value, now));
        Assert.Equal(RepresentationTarget.Semantic, coordinator.ActiveRepresentation);

        var metricsBefore = bucket.Metrics;
        var dirtyReasonsBefore = bucket.DirtyReasons;
        var cachedRevisionBefore = bucket.CachedSourceRevision;
        var activeBefore = coordinator.ActiveRepresentation;

        var rejected = coordinator.Evaluate(
            distance: 10,
            sourceRevision: 2,
            observerRevision: 8,
            now: now.AddMilliseconds(10),
            minimumRepresentation: RepresentationTarget.Interactive);

        Assert.False(rejected.IsFeasible);
        Assert.False(rejected.Decision.MinimumRepresentationSatisfied);
        Assert.Null(rejected.RefreshTicket);
        Assert.False(rejected.RefreshRequired);
        Assert.False(rejected.CanReuseCachedRepresentation);
        Assert.Same(bucket, rejected.Bucket);
        Assert.Equal(activeBefore, rejected.ActiveRepresentation);
        Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
        Assert.Equal(metricsBefore, bucket.Metrics);
        Assert.Equal(dirtyReasonsBefore, bucket.DirtyReasons);
        Assert.Equal(cachedRevisionBefore, bucket.CachedSourceRevision);
        Assert.True(bucket.HasValidRepresentation);
    }

    [Theory]
    [InlineData(-1, 7)]
    [InlineData(1, -1)]
    public void Evaluate_RejectsNegativeProvenanceBeforeMutatingBucketOrFsm(
        long sourceRevision,
        long observerRevision)
    {
        var horizon = new EventHorizon("Semantic", 100, 1);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Semantic)
        ]);
        var bucket = new EventHorizonBucket("semantic", horizon, 1);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy,
            [bucket],
            "negative-provenance-no-mutation");

        var metricsBefore = bucket.Metrics;
        var dirtyReasonsBefore = bucket.DirtyReasons;
        var cachedRevisionBefore = bucket.CachedSourceRevision;
        var activeBefore = coordinator.ActiveRepresentation;

        Assert.Throws<ArgumentOutOfRangeException>(() => coordinator.Evaluate(
            distance: 10,
            sourceRevision: sourceRevision,
            observerRevision: observerRevision,
            now: DateTimeOffset.Parse("2026-01-01T00:00:00Z")));

        Assert.Equal(metricsBefore, bucket.Metrics);
        Assert.Equal(dirtyReasonsBefore, bucket.DirtyReasons);
        Assert.Equal(cachedRevisionBefore, bucket.CachedSourceRevision);
        Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
        Assert.False(bucket.HasValidRepresentation);
    }

    private static (ObserverRepresentationCoordinator Coordinator, EventHorizonBucket[] Buckets) CreateCoordinator(string contextName = "observer-coordinator-test")
    {
        var rules = new[]
        {
            new RepresentationHorizonRule(new EventHorizon("Interactive", 1, 10), RepresentationTarget.Interactive),
            new RepresentationHorizonRule(new EventHorizon("Near", 5, 8), RepresentationTarget.Near),
            new RepresentationHorizonRule(new EventHorizon("Distant", 15, 4), RepresentationTarget.Distant),
            new RepresentationHorizonRule(new EventHorizon("Aggregate", 30, 2), RepresentationTarget.Aggregate),
            new RepresentationHorizonRule(new EventHorizon("Semantic", 100, 1), RepresentationTarget.Semantic)
        };
        var policy = new ObserverRepresentationPolicy(rules);
        var buckets = rules.Select(rule =>
            new EventHorizonBucket($"bucket-{rule.Horizon.Name}", rule.Horizon, rule.Horizon.UpdatesPerSecond))
            .ToArray();

        return (new ObserverRepresentationCoordinator(policy, buckets, contextName), buckets);
    }

    [Fact]
    public void Evaluate_RejectsCandidateCadenceAboveBucketBeforeAnyMutation()
    {
        var horizon = new EventHorizon("Near", 10, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Near)
        ]);
        var bucket = new EventHorizonBucket("geometry", horizon, 1);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy, [bucket], "candidate-cadence-preflight");

        var metricsBefore = bucket.Metrics;
        var dirtyBefore = bucket.DirtyReasons;
        var activeBefore = coordinator.ActiveRepresentation;
        var cachedRevisionBefore = bucket.CachedSourceRevision;

        var exception = Assert.Throws<InvalidOperationException>(() =>
            coordinator.Evaluate(
                distance: 5,
                sourceRevision: 9,
                observerRevision: 4,
                now: DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
                minimumUpdateCadenceHz: 2));

        Assert.Contains("below the selected candidate's required 2 Hz", exception.Message);
        Assert.Equal(metricsBefore, bucket.Metrics);
        Assert.Equal(dirtyBefore, bucket.DirtyReasons);
        Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
        Assert.Equal(cachedRevisionBefore, bucket.CachedSourceRevision);
        Assert.False(bucket.HasValidRepresentation);
    }

    [Fact]
    public void Evaluate_AcceptsCandidateCadenceExactlyMetByBucket()
    {
        var horizon = new EventHorizon("Near", 10, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Near)
        ]);
        var bucket = new EventHorizonBucket("geometry", horizon, 2);
        using var coordinator = new ObserverRepresentationCoordinator(
            policy, [bucket], "candidate-cadence-exact-match");

        var evaluation = coordinator.Evaluate(
            distance: 5,
            sourceRevision: 9,
            observerRevision: 4,
            now: DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            minimumUpdateCadenceHz: 2);

        Assert.Equal(2, evaluation.Bucket.UpdatesPerSecond);
        Assert.True(evaluation.RefreshRequired);
        Assert.NotNull(evaluation.RefreshTicket);
        Assert.Equal(9, evaluation.RefreshTicket!.Value.SourceRevision);
    }

}