using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class HorizonRepresentationHandoffTests
{
    [Fact]
    public void StagingUnreadyCandidateKeepsCurrentRepresentationVisible()
    {
        var handoff = CreateHandoff();
        var initial = handoff.Snapshot;

        handoff.Stage(Representation("near", "Near", ready: false, covers: false));

        var staged = handoff.Snapshot;
        Assert.Equal("far", staged.Current.Id);
        Assert.Equal("near", staged.Pending!.Id);
        Assert.True(staged.Generation > initial.Generation);
        Assert.False(handoff.TryCommit(currentSourceRevision: 7, currentObserverRevision: 12));
        Assert.Equal("far", handoff.Snapshot.Current.Id);
    }

    [Fact]
    public void CandidateCommitsOnlyAfterReadyAndViewCoverageAreConfirmed()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: false, covers: false));

        Assert.True(handoff.UpdatePending("near", isReady: true, coversObserverView: false, observerRevision: 12));
        Assert.False(handoff.TryCommit(7, 12));
        Assert.Equal("far", handoff.Snapshot.Current.Id);

        Assert.True(handoff.UpdatePending("near", isReady: true, coversObserverView: true, observerRevision: 12));
        Assert.True(handoff.TryCommit(7, 12));
        Assert.Equal("near", handoff.Snapshot.Current.Id);
        Assert.Null(handoff.Snapshot.Pending);
    }

    [Theory]
    [InlineData(8, 12)]
    [InlineData(7, 13)]
    public void StaleSourceOrObserverRevisionCannotCommit(long sourceRevision, long observerRevision)
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: true, covers: true));

        Assert.False(handoff.TryCommit(sourceRevision, observerRevision));
        Assert.Equal("far", handoff.Snapshot.Current.Id);
        Assert.Equal("near", handoff.Snapshot.Pending!.Id);
    }

    [Fact]
    public void ObserverMovementRequiresCoverageToBeReconfirmedForNewRevision()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: true, covers: true));

        // The candidate was prepared for observer revision 12, but the observer has moved.
        Assert.False(handoff.TryCommit(currentSourceRevision: 7, currentObserverRevision: 13));
        Assert.Equal("far", handoff.Snapshot.Current.Id);

        // Reprojection/preparation reports the new revision but cannot yet cover the whole view.
        Assert.True(handoff.UpdatePending("near", isReady: true, coversObserverView: false, observerRevision: 13));
        Assert.False(handoff.TryCommit(currentSourceRevision: 7, currentObserverRevision: 13));
        Assert.Equal("far", handoff.Snapshot.Current.Id);

        // Only after coverage is confirmed for the moved observer may the handoff commit.
        Assert.True(handoff.UpdatePending("near", isReady: true, coversObserverView: true, observerRevision: 13));
        Assert.True(handoff.TryCommit(currentSourceRevision: 7, currentObserverRevision: 13));
        Assert.Equal("near", handoff.Snapshot.Current.Id);
        Assert.Null(handoff.Snapshot.Pending);
    }

    [Fact]
    public void NearwardAndFarwardCrossingsKeepOneCurrentRepresentationAtEveryHandoff()
    {
        var handoff = CreateHandoff();

        handoff.Stage(Representation("near", "Near", ready: true, covers: true));
        var preparingNear = handoff.Snapshot;
        Assert.Equal("far", preparingNear.Current.Id);
        Assert.Equal("near", preparingNear.Pending!.Id);
        Assert.True(handoff.TryCommit(7, 12));

        var nearActive = handoff.Snapshot;
        Assert.Equal("near", nearActive.Current.Id);
        Assert.Null(nearActive.Pending);

        handoff.Stage(Representation("far-refreshed", "Far", ready: false, covers: false));
        var preparingFar = handoff.Snapshot;
        Assert.Equal("near", preparingFar.Current.Id);
        Assert.Equal("far-refreshed", preparingFar.Pending!.Id);
        Assert.False(handoff.TryCommit(7, 12));
        Assert.Equal("near", handoff.Snapshot.Current.Id);

        Assert.True(handoff.UpdatePending("far-refreshed", isReady: true, coversObserverView: true, observerRevision: 12));
        Assert.True(handoff.TryCommit(7, 12));

        var farActive = handoff.Snapshot;
        Assert.Equal("far-refreshed", farActive.Current.Id);
        Assert.Null(farActive.Pending);
    }

    [Fact]
    public void NewCandidateSupersedesOldPendingWorkWhenObserverReversesDirection()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: false, covers: false));
        handoff.Stage(Representation("far-refreshed", "Far", ready: true, covers: true));

        var snapshot = handoff.Snapshot;
        Assert.Equal("far", snapshot.Current.Id);
        Assert.Equal("far-refreshed", snapshot.Pending!.Id);
        Assert.False(handoff.UpdatePending("near", true, true, 12));
        Assert.True(handoff.TryCommit(7, 12));
        Assert.Equal("far-refreshed", handoff.Snapshot.Current.Id);
    }

    [Fact]
    public void OldCandidateCannotCommitAfterPendingWorkWasCancelledOrReplaced()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: true, covers: true));

        Assert.False(handoff.CancelPending("different"));
        Assert.True(handoff.CancelPending("near"));
        Assert.False(handoff.TryCommit(7, 12));
        Assert.Equal("far", handoff.Snapshot.Current.Id);
    }

    [Fact]
    public void CancelledCandidateIdentityCannotBeReused()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: false, covers: false));

        Assert.True(handoff.CancelPending("near"));
        Assert.Throws<ArgumentException>(() =>
            handoff.Stage(Representation("near", "Near", ready: true, covers: true)));
        Assert.False(handoff.UpdatePending("near", isReady: true, coversObserverView: true, observerRevision: 12));
        Assert.Equal("far", handoff.Snapshot.Current.Id);
        Assert.Null(handoff.Snapshot.Pending);
    }

    [Fact]
    public void SupersededCandidateIdentityCannotBeReused()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: false, covers: false));
        handoff.Stage(Representation("far-refreshed", "Far", ready: true, covers: true));

        Assert.Throws<ArgumentException>(() =>
            handoff.Stage(Representation("near", "Near", ready: true, covers: true)));
        Assert.True(handoff.TryCommit(7, 12));
        Assert.Equal("far-refreshed", handoff.Snapshot.Current.Id);
    }

    [Fact]
    public void CandidateFromDifferentAuthoritativeSourceCannotBeStaged()
    {
        var handoff = CreateHandoff();
        var foreignSource = Representation("other", "Near", ready: true, covers: true) with { SourceId = "world:other-entity" };

        Assert.Throws<ArgumentException>(() => handoff.Stage(foreignSource));
        Assert.Null(handoff.Snapshot.Pending);
        Assert.Equal("world:tree-1", handoff.Snapshot.Current.SourceId);
    }

    [Fact]
    public void SourceIdentitySurvivesPromotionAndDemotion()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: true, covers: true));
        Assert.True(handoff.TryCommit(7, 12));
        Assert.Equal("world:tree-1", handoff.Snapshot.Current.SourceId);

        handoff.Stage(Representation("far-refreshed", "Far", ready: true, covers: true));
        Assert.True(handoff.TryCommit(7, 12));
        Assert.Equal("world:tree-1", handoff.Snapshot.Current.SourceId);
    }

    [Fact]
    public void CurrentRepresentationCannotAlsoBeStagedAsPending()
    {
        var handoff = CreateHandoff();

        Assert.Throws<ArgumentException>(() => handoff.Stage(Representation("far", "Far", true, true)));
    }

    [Fact]
    public void InitialRepresentationMustAlreadyBeReadyAndCoverTheView()
    {
        Assert.Throws<ArgumentException>(() => new HorizonRepresentationHandoff(
            Representation("far", "Far", ready: false, covers: true)));
        Assert.Throws<ArgumentException>(() => new HorizonRepresentationHandoff(
            Representation("far", "Far", ready: true, covers: false)));
    }

    [Fact]
    public void RepresentationRequiresIdentityAndHorizon()
    {
        Assert.Throws<ArgumentException>(() => new HorizonRepresentationHandoff(
            new HorizonRepresentation(" ", "Far", 7, 12, true, true)));
        Assert.Throws<ArgumentException>(() => new HorizonRepresentationHandoff(
            new HorizonRepresentation("far", " ", 7, 12, true, true) { SourceId = "world:tree-1" }));
        Assert.Throws<ArgumentException>(() => new HorizonRepresentationHandoff(
            new HorizonRepresentation("far", "Far", 7, 12, true, true)));
    }


    [Theory]
    [InlineData(-1, 12)]
    [InlineData(7, -1)]
    public void InitialRepresentationRejectsNegativeProvenance(long sourceRevision, long observerRevision)
    {
        var invalid = Representation("far", "Far", ready: true, covers: true) with
        {
            SourceRevision = sourceRevision,
            ObserverRevision = observerRevision
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => new HorizonRepresentationHandoff(invalid));
    }

    [Fact]
    public void StagingRejectsNegativeProvenanceWithoutReplacingPendingCandidate()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("valid-pending", "Near", ready: false, covers: false));
        var invalid = Representation("invalid", "Near", ready: true, covers: true) with { ObserverRevision = -1 };

        Assert.Throws<ArgumentOutOfRangeException>(() => handoff.Stage(invalid));
        Assert.Equal("valid-pending", handoff.Snapshot.Pending!.Id);
    }

    [Fact]
    public void PendingUpdateRejectsNegativeObserverRevisionWithoutMutation()
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: false, covers: false));
        var before = handoff.Snapshot;

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            handoff.UpdatePending("near", isReady: true, coversObserverView: true, observerRevision: -1));

        Assert.Equal(before, handoff.Snapshot);
    }

    [Theory]
    [InlineData(-1, 12)]
    [InlineData(7, -1)]
    public void CommitRejectsNegativeCurrentProvenance(long sourceRevision, long observerRevision)
    {
        var handoff = CreateHandoff();
        handoff.Stage(Representation("near", "Near", ready: true, covers: true));
        var before = handoff.Snapshot;

        Assert.Throws<ArgumentOutOfRangeException>(() => handoff.TryCommit(sourceRevision, observerRevision));

        Assert.Equal(before, handoff.Snapshot);
    }

    private static HorizonRepresentationHandoff CreateHandoff() =>
        new(Representation("far", "Far", ready: true, covers: true));

    private static HorizonRepresentation Representation(
        string id,
        string horizon,
        bool ready,
        bool covers) =>
        new(id, horizon, SourceRevision: 7, ObserverRevision: 12, IsReady: ready, CoversObserverView: covers)
        {
            SourceId = "world:tree-1"
        };
}
