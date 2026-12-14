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

        var result = new EventHorizonBucketWorkScheduler()
            .Admit(horizon, [bucket], membership, Epoch.AddMilliseconds(100));

        var admission = Assert.Single(result);
        Assert.False(admission.RefreshRequired);
        Assert.True(admission.CanReuseCachedRepresentation);
        Assert.False(admission.RequiresRetry);
        Assert.Empty(admission.Members);
        Assert.Equal(1, bucket.Metrics.RefreshChecks);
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

        var admissions = new EventHorizonBucketWorkScheduler()
            .Admit(horizon, [geometry, motion], membership, Epoch.AddMilliseconds(10));

        var geometryAdmission = admissions[0];
        var motionAdmission = admissions[1];
        Assert.True(geometryAdmission.RefreshRequired);
        Assert.Equal(new[] { "tree:1", "tree:2" }, geometryAdmission.Members);
        Assert.False(geometryAdmission.CanReuseCachedRepresentation);
        Assert.False(motionAdmission.RefreshRequired);
        Assert.True(motionAdmission.CanReuseCachedRepresentation);
        Assert.Empty(motionAdmission.Members);
        Assert.Equal(1, geometry.Metrics.RefreshChecks);
        Assert.Equal(1, motion.Metrics.RefreshChecks);
    }

    [Fact]
    public void MembershipChangeRejectsAnAlreadyAdmittedCohortSnapshot()
    {
        var horizon = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Population", horizon, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        membership.Add("cohort:1", bucket);

        var admission = Assert.Single(new EventHorizonBucketWorkScheduler()
            .Admit(horizon, [bucket], membership, Epoch));
        var ticket = Assert.IsType<BucketRefreshTicket>(admission.RefreshTicket);

        membership.Add("cohort:2", bucket);

        Assert.Equal(new[] { "cohort:1" }, admission.Members);
        Assert.False(bucket.TryCompleteRefresh(ticket, Epoch.AddMilliseconds(1)));
        Assert.True(bucket.IsRefreshDue(Epoch.AddMilliseconds(1)));
    }

    [Fact]
    public void RejectsBucketsFromAnotherHorizonAndDuplicateBuckets()
    {
        var horizon = new EventHorizon("Near", 100, 30);
        var other = new EventHorizon("Far", 10_000, 1);
        var bucket = new EventHorizonBucket("Geometry", horizon, 30);
        var otherBucket = new EventHorizonBucket("Population", other, 1);
        var membership = new EventHorizonBucketMembershipIndex();
        var scheduler = new EventHorizonBucketWorkScheduler();

        Assert.Throws<ArgumentException>(() =>
            scheduler.Admit(horizon, [bucket, otherBucket], membership, Epoch));
        Assert.Throws<ArgumentException>(() =>
            scheduler.Admit(horizon, [bucket, bucket], membership, Epoch));
    }

    private static void Complete(EventHorizonBucket bucket, DateTimeOffset now)
    {
        Assert.True(bucket.TryBeginRefresh(now, out var ticket));
        Assert.True(bucket.TryCompleteRefresh(ticket, now));
    }
}
