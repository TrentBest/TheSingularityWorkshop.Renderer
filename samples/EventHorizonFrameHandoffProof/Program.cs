using System.Numerics;
using TheSingularityWorkshop.Renderer;

const string sourceId = "survey-drone-501";
const long initialSourceRevision = 1;
var epoch = new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

var horizons = new[]
{
    new EventHorizon(nameof(RepresentationTarget.Interactive), 5, 60),
    new EventHorizon(nameof(RepresentationTarget.Near), 20, 30),
    new EventHorizon(nameof(RepresentationTarget.Distant), 100, 1),
    new EventHorizon(nameof(RepresentationTarget.Semantic), 1_000, 0.5)
};
var rules = horizons.Select(horizon => new RepresentationHorizonRule(
    horizon,
    Enum.Parse<RepresentationTarget>(horizon.Name))).ToArray();
var policy = new ObserverRepresentationPolicy(rules);
var buckets = horizons.Select(horizon => new EventHorizonBucket(
    $"{sourceId}:{horizon.Name}",
    horizon,
    horizon.UpdatesPerSecond)).ToArray();

using var coordinator = new ObserverRepresentationCoordinator(
    policy,
    buckets,
    "event-horizon-frame-handoff-proof");

var handoff = new HorizonRepresentationHandoff(new HorizonRepresentation(
    "initial-semantic",
    nameof(RepresentationTarget.Semantic),
    initialSourceRevision,
    ObserverRevision: 1,
    IsReady: true,
    CoversObserverView: true)
{
    SourceId = sourceId
});

// First observer evaluation: a distant replacement is prepared while the old semantic
// representation remains the only selected frame content.
var firstEvaluation = coordinator.Evaluate(
    distance: 50,
    initialSourceRevision,
    observerRevision: 1,
    epoch);
var firstTicket = firstEvaluation.RefreshTicket
    ?? throw new InvalidOperationException("The initial distant representation must require refresh.");
var distantId = "distant-observer-1";
handoff.Stage(new HorizonRepresentation(
    distantId,
    nameof(RepresentationTarget.Distant),
    initialSourceRevision,
    ObserverRevision: 1,
    IsReady: false,
    CoversObserverView: false)
{
    SourceId = sourceId
});

var duringFirstPreparation = BuildFrame(new Vector3(50, 0, 0), handoff.Snapshot.Current);
RequireSingleCommand(duringFirstPreparation, RendererRepresentation.Semantic);
if (!firstEvaluation.Bucket.TryCompleteRefresh(firstTicket, epoch.AddMilliseconds(2)))
    throw new InvalidOperationException("The current distant refresh should be accepted.");
if (!handoff.UpdatePending(distantId, isReady: true, coversObserverView: true, observerRevision: 1) ||
    !handoff.TryCommit(initialSourceRevision, currentObserverRevision: 1))
{
    throw new InvalidOperationException("The ready distant representation should commit.");
}

var afterDistantCommit = BuildFrame(new Vector3(50, 0, 0), handoff.Snapshot.Current);
RequireSingleCommand(afterDistantCommit, RendererRepresentation.Distant);

// Prepare a separately sourced lighting bucket before geometry changes. It is not a
// dependency of the survey-drone geometry representation and should remain reusable.
const long lightingSourceRevision = 7;
var lightingBucket = new EventHorizonBucket(
    "environment-lighting:weather",
    horizons[2],
    updatesPerSecond: 2);
lightingBucket.SetSourceRevision(lightingSourceRevision);
if (!lightingBucket.TryBeginRefresh(epoch, out var lightingTicket) ||
    !lightingBucket.TryCompleteRefresh(lightingTicket, epoch.AddMilliseconds(1)))
{
    throw new InvalidOperationException("The independent lighting bucket should accept its initial refresh.");
}

// Move toward the Near boundary. A sample inside the hysteresis band must retain
// Distant; crossing the inward margin selects Near. The caller carries the prior horizon.
var movedAt = epoch.AddSeconds(1);
var withinHysteresisBand = coordinator.Evaluate(
    distance: 19,
    initialSourceRevision,
    observerRevision: 1,
    movedAt,
    currentHorizon: firstEvaluation.Decision.Horizon,
    hysteresisDistance: 2);
if (withinHysteresisBand.Decision.Representation != RepresentationTarget.Distant)
    throw new InvalidOperationException("Threshold jitter inside the hysteresis band must retain the distant representation.");

// The first near-field build becomes stale while it is being prepared.
// A second observer revision supersedes it; neither path may replace the visible distant frame.
var nearEvaluation = coordinator.Evaluate(
    distance: 17.9,
    initialSourceRevision,
    observerRevision: 2,
    movedAt.AddMilliseconds(1),
    currentHorizon: withinHysteresisBand.Decision.Horizon,
    hysteresisDistance: 2);
var staleNearTicket = nearEvaluation.RefreshTicket
    ?? throw new InvalidOperationException("The first near-field candidate must require refresh.");
var staleNearId = "near-observer-2";
handoff.Stage(new HorizonRepresentation(
    staleNearId,
    nameof(RepresentationTarget.Near),
    initialSourceRevision,
    ObserverRevision: 2,
    IsReady: false,
    CoversObserverView: false)
{
    SourceId = sourceId
});

var newerObserverEvaluation = coordinator.Evaluate(
    distance: 18.1,
    initialSourceRevision,
    observerRevision: 3,
    movedAt.AddMilliseconds(2),
    currentHorizon: nearEvaluation.Decision.Horizon,
    hysteresisDistance: 2);
var currentNearTicket = newerObserverEvaluation.RefreshTicket
    ?? throw new InvalidOperationException("Observer movement must invalidate in-flight near-field work.");

if (nearEvaluation.Bucket.TryCompleteRefresh(staleNearTicket, movedAt.AddMilliseconds(2)))
    throw new InvalidOperationException("A refresh ticket invalidated by observer movement must be rejected.");
if (handoff.TryCommit(initialSourceRevision, currentObserverRevision: 3))
    throw new InvalidOperationException("An unready candidate for an older observer revision must not commit.");

var whileNearRefreshes = BuildFrame(new Vector3(18.1f, 0, 0), handoff.Snapshot.Current);
RequireSingleCommand(whileNearRefreshes, RendererRepresentation.Distant);

// Advance the authoritative source while the current near-field refresh is pending.
// The candidate and its bucket ticket were built from the old source revision and must be rejected.
const long currentSourceRevision = 2;
if (handoff.TryCommit(currentSourceRevision, currentObserverRevision: 3))
    throw new InvalidOperationException("A candidate built from an older source revision must not commit.");

var sourceChangedEvaluation = coordinator.Evaluate(
    distance: 18.1,
    sourceRevision: currentSourceRevision,
    observerRevision: 3,
    now: movedAt.AddMilliseconds(3),
    currentHorizon: newerObserverEvaluation.Decision.Horizon,
    hysteresisDistance: 2);
var currentSourceTicket = sourceChangedEvaluation.RefreshTicket
    ?? throw new InvalidOperationException("A source revision change must require a fresh near-field refresh.");
if (newerObserverEvaluation.Bucket.TryCompleteRefresh(currentNearTicket, movedAt.AddMilliseconds(4)))
    throw new InvalidOperationException("A refresh ticket invalidated by a source revision change must be rejected.");

// Rebuild against both the current source and observer revisions, then commit only
// after the bucket accepts the completed work and coverage is confirmed.
var currentNearId = "near-source-2-observer-3";
handoff.Stage(new HorizonRepresentation(
    currentNearId,
    nameof(RepresentationTarget.Near),
    currentSourceRevision,
    ObserverRevision: 3,
    IsReady: false,
    CoversObserverView: false)
{
    SourceId = sourceId
});
if (!sourceChangedEvaluation.Bucket.TryCompleteRefresh(currentSourceTicket, movedAt.AddMilliseconds(5)))
    throw new InvalidOperationException("The current source and observer near-field refresh should be accepted.");
if (!handoff.UpdatePending(currentNearId, isReady: true, coversObserverView: true, observerRevision: 3) ||
    !handoff.TryCommit(currentSourceRevision, currentObserverRevision: 3))
{
    throw new InvalidOperationException("The current source and observer near-field representation should commit.");
}

var afterNearCommit = BuildFrame(new Vector3(18.1f, 0, 0), handoff.Snapshot.Current);
RequireSingleCommand(afterNearCommit, RendererRepresentation.Near);

if (!lightingBucket.HasValidRepresentation ||
    lightingBucket.CachedSourceRevision != lightingSourceRevision ||
    !lightingBucket.TryRecordReuse())
{
    throw new InvalidOperationException("An unrelated valid lighting cache should remain reusable after the geometry source changes.");
}

var lightingMetrics = lightingBucket.Metrics;
if (lightingMetrics.AcceptedRefreshes != 1 || lightingMetrics.ReuseCount != 1)
    throw new InvalidOperationException("The lighting bucket reuse metrics should record one accepted refresh and one reuse.");

// Prepare a separately sourced lighting bucket before geometry changes. It is not a
// dependency of the survey-drone geometry representation and should remain reusable.
const long lightingSourceRevision = 7;
var lightingBucket = new EventHorizonBucket(
    "environment-lighting:weather",
    horizons[2],
    updatesPerSecond: 2);
lightingBucket.SetSourceRevision(lightingSourceRevision);
if (!lightingBucket.TryBeginRefresh(epoch, out var lightingTicket) ||
    !lightingBucket.TryCompleteRefresh(lightingTicket, epoch.AddMilliseconds(1)))
{
    throw new InvalidOperationException("The independent lighting bucket should accept its initial refresh.");
}

Console.WriteLine("Event Horizon → observer policy → FSM/bucket → prepared handoff → RenderFrame: PASS");
Console.WriteLine($"Initial pending frame: {duringFirstPreparation.Commands[0].Representation}; commands={duringFirstPreparation.Commands.Count}");
Console.WriteLine($"After first commit: {afterDistantCommit.Commands[0].Representation}; commands={afterDistantCommit.Commands.Count}");
Console.WriteLine($"Stale observer-2 candidate rejected: {staleNearTicket.BucketName}");
Console.WriteLine("Stale source-revision candidate and bucket ticket rejected: PASS");
Console.WriteLine($"Unrelated lighting cache reused at source revision {lightingBucket.CachedSourceRevision}: reuse={lightingMetrics.ReuseCount}");
Console.WriteLine($"Frame remained visible during observer-3 preparation: {whileNearRefreshes.Commands[0].Representation}; commands={whileNearRefreshes.Commands.Count}");
Console.WriteLine($"After current commit: {afterNearCommit.Commands[0].Representation}; commands={afterNearCommit.Commands.Count}");
Console.WriteLine("Evidence boundary: deterministic CPU-side orchestration proof; no graphics backend, GPU submission, or pixel output.");

static RenderFrame BuildFrame(Vector3 observerPosition, HorizonRepresentation representation)
{
    var selected = Enum.Parse<RendererRepresentation>(representation.HorizonName);
    var indexCount = selected switch
    {
        RendererRepresentation.Semantic => 3,
        RendererRepresentation.Aggregate => 12,
        RendererRepresentation.Distant => 36,
        RendererRepresentation.Near => 240,
        RendererRepresentation.Interactive => 900,
        _ => throw new ArgumentOutOfRangeException(nameof(representation))
    };

    var command = new RenderDrawCommand(
        new RenderResourceId(1),
        new RenderResourceId(2),
        Matrix4x4.CreateTranslation(2, 0, 0),
        indexCount,
        firstIndex: 0,
        baseVertex: 0,
        representation: selected,
        entity: new RenderEntityId(501));

    return new RenderFrame(
        new RenderView(observerPosition, Matrix4x4.Identity, Matrix4x4.Identity),
        new[] { command });
}

static void RequireSingleCommand(RenderFrame frame, RendererRepresentation expected)
{
    if (frame.Commands.Count != 1 || frame.Commands[0].Representation != expected)
    {
        throw new InvalidOperationException(
            $"Expected exactly one {expected} command; got {frame.Commands.Count} command(s).");
    }
}
