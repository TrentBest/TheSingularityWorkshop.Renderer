using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

[Collection(FsmApiSharedRegistryCollection.Name)]
public sealed class IndependentVisualDomainHandoffIntegrationTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IndependentlyCompletedDomainsGateHandoffUntilCurrentViewCoverageIsConfirmed()
    {
        const long sourceRevision = 4;
        const long observerRevision = 21;
        const string sourceId = "world:tree-1";
        var horizon = new EventHorizon("Near", 100, 30);
        var domains = new[] { "Geometry", "Motion", "Lighting", "Shadows", "Effects", "Population" }
            .Select((name, index) => new DomainWork(
                name,
                new EventHorizonBucket(name, horizon, 30 + index)))
            .ToArray();

        foreach (var domain in domains)
        {
            domain.Bucket.SetSourceRevision(sourceRevision);
            Assert.True(domain.Bucket.TryBeginRefresh(Epoch, out var ticket));
            domain.Ticket = ticket;
        }

        var handoff = new HorizonRepresentationHandoff(new HorizonRepresentation(
            "distant-current", "Distant", sourceRevision, observerRevision, true, true)
        {
            SourceId = sourceId
        });
        handoff.Stage(new HorizonRepresentation(
            "near-candidate", "Near", sourceRevision, observerRevision, false, false)
        {
            SourceId = sourceId
        });

        // Each visual domain owns its own bucket and FSM execution. Complete them at
        // deliberately different times; no domain waits for another domain's cadence.
        using var geometry = CreateExecution(domains[0], Epoch.AddMilliseconds(1));
        using var motion = CreateExecution(domains[1], Epoch.AddMilliseconds(2));
        using var lighting = CreateExecution(domains[2], Epoch.AddMilliseconds(3));
        using var shadows = CreateExecution(domains[3], Epoch.AddMilliseconds(4));
        using var effects = CreateExecution(domains[4], Epoch.AddMilliseconds(5));
        using var population = CreateExecution(domains[5], Epoch.AddMilliseconds(6));

        Complete(geometry);
        Complete(lighting);
        Complete(population);
        Assert.Equal("distant-current", handoff.Snapshot.Current.Id);
        Assert.False(handoff.TryCommit(sourceRevision, observerRevision));

        Complete(motion);
        Complete(effects);
        Assert.Equal("distant-current", handoff.Snapshot.Current.Id);
        Assert.False(handoff.TryCommit(sourceRevision, observerRevision));

        Complete(shadows);
        Assert.All(domains, domain => Assert.True(domain.Bucket.HasValidRepresentation));
        Assert.Equal(6, domains.Sum(domain => domain.Bucket.Metrics.AcceptedRefreshes));

        // Resource readiness is not geometric coverage. A moved/reprojected view must
        // be explicitly covered at the current observer revision before promotion.
        Assert.True(handoff.UpdatePending(
            "near-candidate",
            isReady: true,
            coversObserverView: false,
            observerRevision: observerRevision));
        Assert.False(handoff.TryCommit(sourceRevision, observerRevision));
        Assert.Equal("distant-current", handoff.Snapshot.Current.Id);

        Assert.True(handoff.UpdatePending(
            "near-candidate",
            isReady: true,
            coversObserverView: true,
            observerRevision: observerRevision));
        Assert.True(handoff.TryCommit(sourceRevision, observerRevision));
        Assert.Equal("near-candidate", handoff.Snapshot.Current.Id);
    }

    private static PreparedBucketPipelineExecution CreateExecution(
        DomainWork domain,
        DateTimeOffset completedAt)
    {
        var pipeline = PreparedBucketPipeline.Prepare(
            domain.Name,
            [new RendererPipelineStage("Prepare")]);

        return new PreparedBucketPipelineExecution(
            $"Near.{domain.Name}.Independent",
            pipeline,
            new Dictionary<string, Action> { ["Prepare"] = () => { } },
            () => domain.Bucket.TryCompleteRefresh(domain.Ticket, completedAt));
    }

    private static void Complete(PreparedBucketPipelineExecution execution)
    {
        Assert.Equal(PreparedBucketPipelineExecutionState.Finalization, execution.Advance());
        Assert.Equal(PreparedBucketPipelineExecutionState.Completed, execution.Advance());
        Assert.True(execution.IsFinalized);
    }

    private sealed class DomainWork(string name, EventHorizonBucket bucket)
    {
        public string Name { get; } = name;
        public EventHorizonBucket Bucket { get; } = bucket;
        public BucketRefreshTicket Ticket { get; set; }
    }

    [Fact]
    public void StaleRefreshInOneDomainCannotSatisfyHandoffReadiness()
    {
        const long sourceRevision = 4;
        const long observerRevision = 21;
        const string sourceId = "world:tree-1";
        var horizon = new EventHorizon("Near", 100, 30);
        var domains = new[] { "Geometry", "Motion", "Lighting", "Shadows", "Effects", "Population" }
            .Select((name, index) => new EventHorizonBucket(name, horizon, 30 + index))
            .ToArray();

        foreach (var bucket in domains)
        {
            bucket.SetSourceRevision(sourceRevision);
            Assert.True(bucket.TryBeginRefresh(Epoch, out var initialTicket));
            Assert.True(bucket.TryCompleteRefresh(initialTicket, Epoch.AddMilliseconds(1)));
        }

        var handoff = new HorizonRepresentationHandoff(new HorizonRepresentation(
            "distant-current", "Distant", sourceRevision, observerRevision, true, true)
        {
            SourceId = sourceId
        });
        handoff.Stage(new HorizonRepresentation(
            "near-candidate", "Near", sourceRevision, observerRevision, false, false)
        {
            SourceId = sourceId
        });

        // A geometry refresh begins, then a second invalidation supersedes its ticket.
        // The other five domains remain independently reusable.
        var geometry = domains[0];
        geometry.MarkDirty(BucketDirtyReason.ObserverChanged);
        Assert.True(geometry.TryBeginRefresh(Epoch.AddMilliseconds(2), out var staleTicket));
        geometry.MarkDirty(BucketDirtyReason.ResourceChanged);

        Assert.False(geometry.TryCompleteRefresh(staleTicket, Epoch.AddMilliseconds(3)));
        Assert.False(geometry.HasValidRepresentation);
        Assert.All(domains.Skip(1), bucket => Assert.True(bucket.HasValidRepresentation));
        Assert.False(handoff.TryCommit(sourceRevision, observerRevision));
        Assert.Equal("distant-current", handoff.Snapshot.Current.Id);

        // Only the current generation can restore geometry readiness.
        Assert.True(geometry.TryBeginRefresh(Epoch.AddMilliseconds(4), out var currentTicket));
        Assert.True(geometry.TryCompleteRefresh(currentTicket, Epoch.AddMilliseconds(5)));
        Assert.All(domains, bucket => Assert.True(bucket.HasValidRepresentation));
        Assert.True(handoff.UpdatePending(
            "near-candidate",
            isReady: true,
            coversObserverView: true,
            observerRevision: observerRevision));
        Assert.True(handoff.TryCommit(sourceRevision, observerRevision));
        Assert.Equal("near-candidate", handoff.Snapshot.Current.Id);
    }

}
