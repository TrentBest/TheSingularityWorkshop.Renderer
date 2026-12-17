using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class EventHorizonBucketWorkSchedulerTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NotDueCohortReusesCacheWithoutEnumeratingItsMembers()
    {
        var horizon = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Population", horizon, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        membership.Add("cohort:1", bucket);
        membership.Add("cohort:2", bucket);
        Complete(bucket, Epoch);
        var checksBeforeAdmission = bucket.Metrics.RefreshChecks;
        var output = new EventHorizonBucketWorkAdmission[1];

        var count = new EventHorizonBucketWorkScheduler()
            .Admit(horizon, [bucket], membership, Epoch.AddMilliseconds(100), output);

        Assert.Equal(1, count);
        var admission = output[0];
        Assert.False(admission.RefreshRequired);
        Assert.True(admission.CanReuseCachedRepresentation);
        Assert.False(admission.RequiresRetry);
        Assert.Empty(admission.Members);
        Assert.Null(admission.MembershipSnapshot);
        Assert.Equal(checksBeforeAdmission + 1, bucket.Metrics.RefreshChecks);
        Assert.Equal(1, bucket.Metrics.ReuseCount);
    }

    [Fact]
    public void OnlyDueBucketsExposeMembersForPreparation()
    {
        var horizon = new EventHorizon("Near", 100, 30);
        var geometry = new EventHorizonBucket("Geometry", horizon, 30);
        var motion = new EventHorizonBucket("Motion", horizon, 30);
        var membership = new EventHorizonBucketMembershipIndex();
        membership.Add("tree:1", geometry);
        membership.Add("tree:2", geometry);
        membership.Add("soldier:9", motion);
        Complete(geometry, Epoch);
        Complete(motion, Epoch);
        geometry.MarkDirty(BucketDirtyReason.ResourceChanged);
        var geometryChecksBeforeAdmission = geometry.Metrics.RefreshChecks;
        var motionChecksBeforeAdmission = motion.Metrics.RefreshChecks;
        var buckets = new[] { geometry, motion };
        var output = new EventHorizonBucketWorkAdmission[buckets.Length];

        var count = new EventHorizonBucketWorkScheduler()
            .Admit(horizon, buckets, membership, Epoch.AddMilliseconds(10), output);

        Assert.Equal(2, count);
        var geometryAdmission = output[0];
        var motionAdmission = output[1];
        Assert.True(geometryAdmission.RefreshRequired);
        Assert.Equal(new[] { "tree:1", "tree:2" }, geometryAdmission.Members);
        Assert.NotNull(geometryAdmission.MembershipSnapshot);
        Assert.Equal(geometryAdmission.Members, geometryAdmission.MembershipSnapshot!.Members);
        Assert.Equal(membership.GetMembershipRevision(geometry), geometryAdmission.MembershipSnapshot.Revision);
        Assert.False(geometryAdmission.CanReuseCachedRepresentation);
        Assert.False(motionAdmission.RefreshRequired);
        Assert.True(motionAdmission.CanReuseCachedRepresentation);
        Assert.Empty(motionAdmission.Members);
        Assert.Equal(geometryChecksBeforeAdmission + 1, geometry.Metrics.RefreshChecks);
        Assert.Equal(motionChecksBeforeAdmission + 1, motion.Metrics.RefreshChecks);
    }

    [Fact]
    public void DueAdmissionSnapshotCanFenceSuccessfulRefreshAcceptance()
    {
        var horizon = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Population", horizon, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        membership.Add("cohort:1", bucket);
        var output = new EventHorizonBucketWorkAdmission[1];

        Assert.Equal(1, new EventHorizonBucketWorkScheduler()
            .Admit(horizon, [bucket], membership, Epoch, output));
        var admission = output[0];
        var ticket = Assert.IsType<BucketRefreshTicket>(admission.RefreshTicket);
        var snapshot = Assert.IsType<EventHorizonBucketMembershipSnapshot>(admission.MembershipSnapshot);

        Assert.True(membership.TryCompleteRefresh(bucket, snapshot, ticket, Epoch.AddMilliseconds(1)));
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(1, bucket.Metrics.AcceptedRefreshes);
        Assert.Equal(0, bucket.Metrics.RejectedRefreshes);
    }

    [Fact]
    public void MembershipChangeRejectsAnAlreadyAdmittedCohortSnapshot()
    {
        var horizon = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Population", horizon, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        membership.Add("cohort:1", bucket);
        var output = new EventHorizonBucketWorkAdmission[1];

        Assert.Equal(1, new EventHorizonBucketWorkScheduler()
            .Admit(horizon, [bucket], membership, Epoch, output));
        var admission = output[0];
        var ticket = Assert.IsType<BucketRefreshTicket>(admission.RefreshTicket);
        var membershipSnapshot = Assert.IsType<EventHorizonBucketMembershipSnapshot>(admission.MembershipSnapshot);
        Assert.Same(membershipSnapshot, admission.MembershipSnapshot);

        membership.Add("cohort:2", bucket);

        Assert.Equal(new[] { "cohort:1" }, admission.Members);
        Assert.NotNull(admission.MembershipSnapshot);
        Assert.False(membership.TryCompleteRefresh(
            bucket,
            admission.MembershipSnapshot!,
            ticket,
            Epoch.AddMilliseconds(1)));
        Assert.True(bucket.IsRefreshDue(Epoch.AddMilliseconds(1)));
        Assert.Equal(1, bucket.Metrics.RejectedRefreshes);
    }

    [Fact]
    public void RequiresCallerOwnedOutputCapacityAndMatchingHorizon()
    {
        var horizon = new EventHorizon("Near", 100, 30);
        var other = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Geometry", horizon, 30);
        var otherBucket = new EventHorizonBucket("Population", other, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        var scheduler = new EventHorizonBucketWorkScheduler();
        var tooSmall = Array.Empty<EventHorizonBucketWorkAdmission>();
        var output = new EventHorizonBucketWorkAdmission[2];

        Assert.Throws<ArgumentException>(() =>
            scheduler.Admit(horizon, new[] { bucket }, membership, Epoch, tooSmall));
        Assert.Throws<ArgumentException>(() =>
            scheduler.Admit(horizon, new[] { bucket, otherBucket }, membership, Epoch, output));
    }

    [Fact]
    public void DuplicateBucketIsRejectedBeforeAnyBucketStateChanges()
    {
        var horizon = new EventHorizon("Near", 100, 30);
        var first = new EventHorizonBucket("Geometry", horizon, 30);
        var second = new EventHorizonBucket("Motion", horizon, 30);
        var membership = new EventHorizonBucketMembershipIndex();
        Complete(first, Epoch);
        Complete(second, Epoch);
        first.MarkDirty(BucketDirtyReason.ResourceChanged);
        var firstMetrics = first.Metrics;
        var secondMetrics = second.Metrics;
        var output = new EventHorizonBucketWorkAdmission[3];
        var scheduler = new EventHorizonBucketWorkScheduler();

        Assert.Throws<ArgumentException>(() =>
            scheduler.Admit(horizon, [first, second, first], membership, Epoch.AddSeconds(1), output));

        Assert.Equal(firstMetrics, first.Metrics);
        Assert.Equal(secondMetrics, second.Metrics);
    }

    [Fact]
    public void MismatchedLaterBucketIsRejectedBeforeEarlierBucketIsAdmitted()
    {
        var horizon = new EventHorizon("Near", 100, 30);
        var other = new EventHorizon("Far", 10_000, 1);
        var first = new EventHorizonBucket("Geometry", horizon, 30);
        var mismatched = new EventHorizonBucket("Population", other, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        var firstMetrics = first.Metrics;
        var output = new EventHorizonBucketWorkAdmission[2];

        Assert.Throws<ArgumentException>(() =>
            new EventHorizonBucketWorkScheduler()
                .Admit(horizon, [first, mismatched], membership, Epoch, output));

        Assert.Equal(firstMetrics, first.Metrics);
    }

    [Fact]
    public void ReusesCallerOutputBufferAcrossAdmissions()
    {
        var horizon = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Population", horizon, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        Complete(bucket, Epoch);
        var output = new EventHorizonBucketWorkAdmission[1];
        var scheduler = new EventHorizonBucketWorkScheduler();

        scheduler.Admit(horizon, [bucket], membership, Epoch.AddMilliseconds(1), output);
        Assert.True(output[0].CanReuseCachedRepresentation);

        bucket.MarkDirty(BucketDirtyReason.SourceChanged);
        scheduler.Admit(horizon, [bucket], membership, Epoch.AddMilliseconds(2), output);
        Assert.True(output[0].RefreshRequired);
    }

    private static void Complete(EventHorizonBucket bucket, DateTimeOffset now)
    {
        Assert.True(bucket.TryBeginRefresh(now, out var ticket));
        Assert.True(bucket.TryCompleteRefresh(ticket, now));
    }
}
