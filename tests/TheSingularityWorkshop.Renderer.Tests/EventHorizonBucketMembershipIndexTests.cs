using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class EventHorizonBucketMembershipIndexTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AddingMemberInvalidatesOnlyItsAssignedBucket()
    {
        var environment = Bucket("Environment", "Far", 1);
        var zombies = Bucket("Zombies", "Far", 1);
        Complete(environment);
        Complete(zombies);
        var index = new EventHorizonBucketMembershipIndex();

        Assert.True(index.Add("tree:42", environment));

        Assert.False(environment.HasValidRepresentation);
        Assert.True(zombies.HasValidRepresentation);
        Assert.Equal(new[] { "tree:42" }, index.GetMembers(environment));
        Assert.Empty(index.GetMembers(zombies));
        Assert.Equal(1, index.Count);
    }

    [Fact]
    public void ReaddingSameMemberToSameBucketIsANoOp()
    {
        var bucket = Bucket("Zombies", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();

        Assert.True(index.Add("zombie-cohort:9", bucket));
        Complete(bucket);

        Assert.False(index.Add("zombie-cohort:9", bucket));
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(1, index.Count);
    }

    [Fact]
    public void MemberCannotBeDuplicatedAcrossBucketsWithinOneDomain()
    {
        var near = Bucket("Zombies", "Near", 30);
        var far = Bucket("Zombies", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:9", near);

        Assert.Throws<InvalidOperationException>(() => index.Add("cohort:9", far));
        Assert.Same(near, index.FindBucket("cohort:9"));
        Assert.Empty(index.GetMembers(far));
    }

    [Fact]
    public void MovingMemberInvalidatesOnlySourceAndDestinationBuckets()
    {
        var near = Bucket("Zombies", "Near", 30);
        var far = Bucket("Zombies", "Far", 1);
        var environment = Bucket("Environment", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:9", near);
        Complete(near);
        Complete(far);
        Complete(environment);

        Assert.True(index.Move("cohort:9", far));

        Assert.False(near.HasValidRepresentation);
        Assert.False(far.HasValidRepresentation);
        Assert.True(environment.HasValidRepresentation);
        Assert.Empty(index.GetMembers(near));
        Assert.Equal(new[] { "cohort:9" }, index.GetMembers(far));
        Assert.Same(far, index.FindBucket("cohort:9"));
    }

    [Fact]
    public void MovingMemberRejectsBothInFlightMembershipGenerationsButLeavesUnrelatedWorkPublishable()
    {
        var near = Bucket("Zombies", "Near", 30);
        var far = Bucket("Zombies", "Far", 1);
        var environment = Bucket("Environment", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:9", near);
        Complete(near);
        Complete(far);
        Complete(environment);
        var acceptedEnvironmentRefreshesBeforeMove = environment.Metrics.AcceptedRefreshes;

        // Start replacement work for both affected buckets and cadence-due work for
        // an unrelated bucket. The move must invalidate both membership generations.
        near.MarkDirty(BucketDirtyReason.Explicit);
        far.MarkDirty(BucketDirtyReason.Explicit);
        var refreshAt = Epoch.AddSeconds(2);
        Assert.True(near.TryBeginRefresh(refreshAt, out var nearTicket));
        Assert.True(far.TryBeginRefresh(refreshAt, out var farTicket));
        Assert.True(environment.TryBeginRefresh(refreshAt, out var environmentTicket));

        Assert.True(index.Move("cohort:9", far));

        Assert.False(near.TryCompleteRefresh(nearTicket, refreshAt.AddMilliseconds(1)));
        Assert.False(far.TryCompleteRefresh(farTicket, refreshAt.AddMilliseconds(1)));
        Assert.True(environment.TryCompleteRefresh(environmentTicket, refreshAt.AddMilliseconds(1)));

        Assert.False(near.HasValidRepresentation);
        Assert.False(far.HasValidRepresentation);
        Assert.True(environment.HasValidRepresentation);
        Assert.Equal(1, near.Metrics.RejectedRefreshes);
        Assert.Equal(1, far.Metrics.RejectedRefreshes);
        Assert.Equal(acceptedEnvironmentRefreshesBeforeMove + 1, environment.Metrics.AcceptedRefreshes);
        Assert.Empty(index.GetMembers(near));
        Assert.Equal(new[] { "cohort:9" }, index.GetMembers(far));
    }

    [Fact]
    public void UnknownOrSameBucketMoveDoesNotMutateMembership()
    {
        var bucket = Bucket("Motion", "Near", 30);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("soldier:12", bucket);
        Complete(bucket);

        Assert.False(index.Move("unknown", bucket));
        Assert.False(index.Move("soldier:12", bucket));
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(new[] { "soldier:12" }, index.GetMembers(bucket));
    }

    [Fact]
    public void RemovingMemberInvalidatesItsFormerBucketOnly()
    {
        var near = Bucket("Motion", "Near", 30);
        var far = Bucket("Motion", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("soldier:12", near);
        Complete(near);
        Complete(far);

        Assert.True(index.Remove("soldier:12"));

        Assert.False(near.HasValidRepresentation);
        Assert.True(far.HasValidRepresentation);
        Assert.Null(index.FindBucket("soldier:12"));
        Assert.Empty(index.GetMembers(near));
        Assert.Equal(0, index.Count);
        Assert.False(index.Remove("soldier:12"));
    }

    [Fact]
    public void SeparateDomainIndexesCanTrackSameEntityIndependently()
    {
        var geometry = Bucket("Geometry", "Near", 30);
        var motion = Bucket("Motion", "Near", 30);
        var geometryIndex = new EventHorizonBucketMembershipIndex();
        var motionIndex = new EventHorizonBucketMembershipIndex();

        Assert.True(geometryIndex.Add("soldier:12", geometry));
        Assert.True(motionIndex.Add("soldier:12", motion));

        Assert.Same(geometry, geometryIndex.FindBucket("soldier:12"));
        Assert.Same(motion, motionIndex.FindBucket("soldier:12"));
    }

    [Fact]
    public void MemberIdentityMustBeNonEmpty()
    {
        var index = new EventHorizonBucketMembershipIndex();
        var bucket = Bucket("Environment", "Far", 1);

        Assert.Throws<ArgumentException>(() => index.Add(" ", bucket));
        Assert.Throws<ArgumentException>(() => index.Remove(""));
        Assert.Throws<ArgumentException>(() => index.FindBucket(" "));
        Assert.Throws<ArgumentNullException>(() => index.Add("tree:1", null!));
    }

    [Fact]
    public void MemberSnapshotsAreReadOnlyAndRemainStableAfterMembershipChanges()
    {
        var bucket = Bucket("Population", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:1", bucket);

        var snapshot = index.GetMembers(bucket);
        index.Add("cohort:2", bucket);

        Assert.Equal(new[] { "cohort:1" }, snapshot);
        var readOnlyList = Assert.IsAssignableFrom<IList<string>>(snapshot);
        Assert.True(readOnlyList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => readOnlyList[0] = "cohort:mutated");
        Assert.Equal(new[] { "cohort:1", "cohort:2" }, index.GetMembers(bucket));
    }


    [Fact]
    public void MembershipRevisionAdvancesOnlyForBucketsWhoseMembershipChanges()
    {
        var near = Bucket("Zombies", "Near", 30);
        var far = Bucket("Zombies", "Far", 1);
        var unrelated = Bucket("Environment", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();

        Assert.Equal(0, index.GetMembershipRevision(near));
        Assert.Equal(0, index.GetMembershipRevision(far));
        Assert.True(index.Add("cohort:1", near));
        Assert.Equal(1, index.GetMembershipRevision(near));
        Assert.Equal(0, index.GetMembershipRevision(far));

        Assert.False(index.Add("cohort:1", near));
        Assert.Equal(1, index.GetMembershipRevision(near));

        Assert.True(index.Move("cohort:1", far));
        Assert.Equal(2, index.GetMembershipRevision(near));
        Assert.Equal(1, index.GetMembershipRevision(far));
        Assert.Equal(0, index.GetMembershipRevision(unrelated));

        Assert.True(index.Remove("cohort:1"));
        Assert.Equal(2, index.GetMembershipRevision(far));
        Assert.Equal(2, index.GetMembershipRevision(near));
    }

    [Fact]
    public void EventHorizonsHaveStableIdentityDistinctFromTheirNames()
    {
        var first = new EventHorizon("Near", 10, 30);
        var second = new EventHorizon("Near", 10, 30);

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.Name, second.Name);
    }

    [Fact]
    public void CapturedMembershipSnapshotKeepsRevisionAndMembersFromOneGeneration()
    {
        var bucket = Bucket("Population", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:1", bucket);
        index.Add("cohort:2", bucket);

        var snapshot = index.CaptureSnapshot(bucket);

        Assert.Equal(bucket.Horizon.Id, snapshot.HorizonId);
        Assert.Equal(bucket.Horizon.Name, snapshot.HorizonName);
        Assert.Equal(bucket.Id, snapshot.BucketId);
        Assert.Equal(bucket.Name, snapshot.BucketName);
        Assert.Equal(2, snapshot.Revision);
        Assert.Equal(new[] { "cohort:1", "cohort:2" }, snapshot.Members);

        index.Remove("cohort:1");
        index.Add("cohort:3", bucket);

        Assert.Equal(2, snapshot.Revision);
        Assert.Equal(new[] { "cohort:1", "cohort:2" }, snapshot.Members);
        Assert.Equal(4, index.CaptureSnapshot(bucket).Revision);
        Assert.Equal(new[] { "cohort:2", "cohort:3" }, index.CaptureSnapshot(bucket).Members);

        var readOnlyMembers = Assert.IsAssignableFrom<IList<string>>(snapshot.Members);
        Assert.True(readOnlyMembers.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => readOnlyMembers[0] = "cohort:mutated");
    }

    [Fact]
    public void RefreshAcceptanceRequiresTheMembershipRevisionUsedForPreparation()
    {
        var bucket = Bucket("Population", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:1", bucket);
        bucket.SetSourceRevision(4);
        var initialMembership = index.CaptureSnapshot(bucket);
        Assert.True(bucket.TryBeginRefresh(Epoch, out var initialTicket));
        Assert.True(index.TryCompleteRefresh(bucket, initialMembership, initialTicket, Epoch.AddMilliseconds(1)));

        bucket.SetSourceRevision(5);
        var refreshAt = Epoch.AddSeconds(1);
        Assert.True(bucket.TryBeginRefresh(refreshAt, out var ticket));
        var preparationMembership = index.CaptureSnapshot(bucket);
        Assert.Equal(1, preparationMembership.Revision);

        index.Add("cohort:2", bucket);

        Assert.False(index.TryCompleteRefresh(
            bucket,
            preparationMembership,
            ticket,
            refreshAt.AddMilliseconds(1)));

        var state = bucket.CaptureStateSnapshot();
        Assert.Equal(4, state.CachedSourceRevision);
        Assert.Equal(5, state.SourceRevision);
        Assert.False(state.HasValidRepresentation);
        Assert.Equal(1, state.Metrics.AcceptedRefreshes);
        Assert.Equal(1, state.Metrics.RejectedRefreshes);
        Assert.Equal(2, index.GetMembershipRevision(bucket));
    }

    [Fact]
    public void RefreshAcceptanceSucceedsWhenMembershipRevisionRemainsCurrent()
    {
        var bucket = Bucket("Geometry", "Near", 30);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("tree:42", bucket);
        bucket.SetSourceRevision(12);
        Assert.True(bucket.TryBeginRefresh(Epoch, out var ticket));
        var membership = index.CaptureSnapshot(bucket);

        Assert.True(index.TryCompleteRefresh(bucket, membership, ticket, Epoch.AddMilliseconds(1)));
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(12, bucket.CachedSourceRevision);
        Assert.Equal(1, bucket.Metrics.AcceptedRefreshes);
        Assert.Equal(0, bucket.Metrics.RejectedRefreshes);
    }

    [Fact]
    public void DiagnosticSnapshotPairsMembershipAndBucketStateFromOneCaptureBoundary()
    {
        var bucket = Bucket("Population", "Far", 1);
        var index = new EventHorizonBucketMembershipIndex();
        index.Add("cohort:1", bucket);
        bucket.SetSourceRevision(17);
        var membership = index.CaptureSnapshot(bucket);
        Assert.True(bucket.TryBeginRefresh(Epoch, out var ticket));
        Assert.True(index.TryCompleteRefresh(bucket, membership, ticket, Epoch.AddMilliseconds(1)));

        var captured = index.CaptureDiagnosticSnapshot(bucket);

        Assert.Equal(1, captured.Membership.Revision);
        Assert.Equal(new[] { "cohort:1" }, captured.Membership.Members);
        Assert.Equal(bucket.Id, captured.Membership.BucketId);
        Assert.Equal(bucket.Id, captured.State.BucketId);
        Assert.Equal(17, captured.State.SourceRevision);
        Assert.Equal(17, captured.State.CachedSourceRevision);
        Assert.True(captured.State.HasValidRepresentation);

        index.Add("cohort:2", bucket);
        bucket.SetSourceRevision(18);

        Assert.Equal(1, captured.Membership.Revision);
        Assert.Equal(new[] { "cohort:1" }, captured.Membership.Members);
        Assert.Equal(17, captured.State.SourceRevision);
        Assert.Equal(17, captured.State.CachedSourceRevision);
        Assert.True(captured.State.HasValidRepresentation);

        var later = index.CaptureDiagnosticSnapshot(bucket);
        Assert.Equal(2, later.Membership.Revision);
        Assert.Equal(new[] { "cohort:1", "cohort:2" }, later.Membership.Members);
        Assert.Equal(18, later.State.SourceRevision);
        Assert.Equal(17, later.State.CachedSourceRevision);
        Assert.False(later.State.HasValidRepresentation);
    }

    [Fact]
    public void RefreshAcceptanceRejectsMembershipSnapshotsFromAnotherIndexOrBucket()
    {
        var bucket = Bucket("Population", "Far", 1);
        var otherBucket = Bucket("Population", "Far", 1);
        var firstIndex = new EventHorizonBucketMembershipIndex();
        var secondIndex = new EventHorizonBucketMembershipIndex();
        firstIndex.Add("cohort:first", bucket);
        secondIndex.Add("cohort:second", bucket);
        firstIndex.Add("cohort:other-bucket", otherBucket);
        bucket.SetSourceRevision(3);
        Assert.True(bucket.TryBeginRefresh(Epoch, out var ticket));

        var foreignIndexSnapshot = secondIndex.CaptureSnapshot(bucket);
        var foreignBucketSnapshot = firstIndex.CaptureSnapshot(otherBucket);

        Assert.False(firstIndex.TryCompleteRefresh(bucket, foreignIndexSnapshot, ticket, Epoch.AddMilliseconds(1)));
        Assert.False(firstIndex.TryCompleteRefresh(bucket, foreignBucketSnapshot, ticket, Epoch.AddMilliseconds(1)));
        Assert.False(bucket.HasValidRepresentation);
        Assert.Equal(2, bucket.Metrics.RejectedRefreshes);
        Assert.Equal(0, bucket.Metrics.AcceptedRefreshes);
    }

    private static EventHorizonBucket Bucket(string name, string horizon, double frequency) =>
        new(name, new EventHorizon(horizon, 100, frequency), frequency);

    private static void Complete(EventHorizonBucket bucket)
    {
        Assert.True(bucket.TryBeginRefresh(Epoch, out var ticket));
        Assert.True(bucket.TryCompleteRefresh(ticket, Epoch.AddMilliseconds(1)));
    }
}
