using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

[Collection(FsmApiSharedRegistryCollection.Name)]
public sealed class ObserverRepresentationPipelineTests
{
    [Fact]
    public void Evaluate_RejectsMismatchedAuthorityBeforeCoordinatorMutation()
    {
        var (pipeline, coordinator, bucket, authority, observation, profile, candidate) =
            CreatePipeline("pipeline-authority-mismatch", cadenceHz: 2, bucketCadenceHz: 10);

        using (coordinator)
        {
            var metricsBefore = bucket.Metrics;
            var dirtyBefore = bucket.DirtyReasons;
            var cachedRevisionBefore = bucket.CachedSourceRevision;
            var activeBefore = coordinator.ActiveRepresentation;

            var mismatchedAuthority = new RepresentationEvaluationAuthority(
                authority.ObserverId,
                authority.ObserverKind,
                authority.ObserverRevision,
                authority.SourceId,
                authority.SourceRevision + 1);

            Assert.Throws<InvalidOperationException>(() => pipeline.Evaluate(
                mismatchedAuthority,
                observation,
                profile,
                Budget(),
                [candidate],
                RepresentationTarget.Semantic,
                distance: 5,
                now: DateTimeOffset.Parse("2026-01-01T00:00:00Z")));

            Assert.Equal(metricsBefore, bucket.Metrics);
            Assert.Equal(dirtyBefore, bucket.DirtyReasons);
            Assert.Equal(cachedRevisionBefore, bucket.CachedSourceRevision);
            Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
            Assert.False(bucket.HasValidRepresentation);
        }
    }

    [Fact]
    public void Evaluate_ComposesCandidateMappingCorrectnessFloorAndBucketAdmission()
    {
        var (pipeline, coordinator, bucket, authority, observation, profile, candidate) =
            CreatePipeline("pipeline-composed-success", cadenceHz: 2, bucketCadenceHz: 10);

        using (coordinator)
        {
            var result = pipeline.Evaluate(
                authority,
                observation,
                profile,
                Budget(),
                [candidate],
                RepresentationTarget.Semantic,
                distance: 5,
                now: DateTimeOffset.Parse("2026-01-01T00:00:00Z"));

            Assert.True(result.HasSelection);
            Assert.True(result.WasEvaluated);
            Assert.Equal("near-candidate", result.Selection.Selected!.Id);
            Assert.Equal(RepresentationTarget.Near, result.CandidateTarget);
            Assert.Equal(RepresentationTarget.Near, result.RequiredTarget);
            Assert.Equal(RepresentationTarget.Near, result.Evaluation!.Decision.Representation);
            Assert.Same(bucket, result.Evaluation.Bucket);
            Assert.True(result.Evaluation.RefreshRequired);
            Assert.Equal(authority.SourceRevision, result.Evaluation.RefreshTicket!.Value.SourceRevision);
        }
    }

    [Fact]
    public void Evaluate_RejectsCandidateCadenceBeforeCoordinatorMutation()
    {
        var (pipeline, coordinator, bucket, authority, observation, profile, candidate) =
            CreatePipeline("pipeline-cadence-rejection", cadenceHz: 20, bucketCadenceHz: 10);

        using (coordinator)
        {
            var metricsBefore = bucket.Metrics;
            var dirtyBefore = bucket.DirtyReasons;
            var cachedRevisionBefore = bucket.CachedSourceRevision;
            var activeBefore = coordinator.ActiveRepresentation;

            var error = Assert.Throws<InvalidOperationException>(() => pipeline.Evaluate(
                authority,
                observation,
                profile,
                Budget(),
                [candidate],
                RepresentationTarget.Semantic,
                distance: 5,
                now: DateTimeOffset.Parse("2026-01-01T00:00:00Z")));

            Assert.Contains("below the selected candidate's required 20 Hz", error.Message);
            Assert.Equal(metricsBefore, bucket.Metrics);
            Assert.Equal(dirtyBefore, bucket.DirtyReasons);
            Assert.Equal(cachedRevisionBefore, bucket.CachedSourceRevision);
            Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
            Assert.False(bucket.HasValidRepresentation);
        }
    }

    [Fact]
    public void Evaluate_WhenNoCandidateIsFeasible_DoesNotInvokeCoordinator()
    {
        var (pipeline, coordinator, bucket, authority, observation, profile, candidate) =
            CreatePipeline("pipeline-no-feasible-candidate", cadenceHz: 2, bucketCadenceHz: 10);

        using (coordinator)
        {
            var metricsBefore = bucket.Metrics;
            var dirtyBefore = bucket.DirtyReasons;
            var cachedRevisionBefore = bucket.CachedSourceRevision;
            var activeBefore = coordinator.ActiveRepresentation;
            var noResources = new RepresentationResourceBudget(0, 0, 0, 0, 0, 0);

            var result = pipeline.Evaluate(
                authority,
                observation,
                profile,
                noResources,
                [candidate],
                RepresentationTarget.Semantic,
                distance: 5,
                now: DateTimeOffset.Parse("2026-01-01T00:00:00Z"));

            Assert.False(result.HasSelection);
            Assert.False(result.WasEvaluated);
            Assert.Null(result.Selection.Selected);
            Assert.Null(result.CandidateTarget);
            Assert.Null(result.RequiredTarget);
            Assert.Null(result.Evaluation);
            Assert.Contains(result.Selection.RejectedCandidates, reason =>
                reason.Contains("exceeds", StringComparison.Ordinal));
            Assert.Equal(metricsBefore, bucket.Metrics);
            Assert.Equal(dirtyBefore, bucket.DirtyReasons);
            Assert.Equal(cachedRevisionBefore, bucket.CachedSourceRevision);
            Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
            Assert.False(bucket.HasValidRepresentation);
        }
    }

    private static (
        ObserverRepresentationPipeline Pipeline,
        ObserverRepresentationCoordinator Coordinator,
        EventHorizonBucket Bucket,
        RepresentationEvaluationAuthority Authority,
        RepresentationObservation Observation,
        RepresentationDimensionProfile Profile,
        RepresentationCandidate Candidate) CreatePipeline(
            string contextName,
            double cadenceHz,
            double bucketCadenceHz)
    {
        var horizon = new EventHorizon("Near", 10, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(horizon, RepresentationTarget.Near)
        ]);
        var bucket = new EventHorizonBucket("geometry", horizon, bucketCadenceHz);
        var coordinator = new ObserverRepresentationCoordinator(policy, [bucket], contextName);
        var candidatePolicy = new DeterministicRepresentationPolicy();
        var targetMap = new RepresentationCandidateTargetMap(
        [
            new RepresentationCandidateTargetRule("near-candidate", RepresentationTarget.Near)
        ]);
        var pipeline = new ObserverRepresentationPipeline(candidatePolicy, targetMap, coordinator);

        var authority = new RepresentationEvaluationAuthority(
            "observer-1", RepresentationObserverKind.FirstPerson, 7, "world-1", 9);
        var observation = new RepresentationObservation(
            "observer-1", RepresentationObserverKind.FirstPerson, "world-1", 9,
            projectedSize: 0.5, visibility: 1, semanticSalience: 0.5,
            observerRevision: 7);
        var profile = Profile(cadenceHz);
        var candidate = new RepresentationCandidate(
            "near-candidate",
            profile,
            new RepresentationResourceCost(1, 1, 128, 64, 10, 0.1));

        return (pipeline, coordinator, bucket, authority, observation, profile, candidate);
    }

    private static RepresentationDimensionProfile Profile(double cadenceHz) =>
        new(
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            cadenceHz,
            RepresentationResidency.Resident,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced);

    private static RepresentationResourceBudget Budget() =>
        new(1_000, 1_000, long.MaxValue, long.MaxValue, 1_000, 1);
}
