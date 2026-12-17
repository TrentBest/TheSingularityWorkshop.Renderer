namespace TheSingularityWorkshop.Renderer;

/// <summary>Identifies why a cached bucket representation may no longer be reused.</summary>
[Flags]
public enum BucketDirtyReason
{
    /// <summary>No known invalidation reason.</summary>
    None = 0,
    /// <summary>The bucket has not yet produced a valid representation.</summary>
    Initial = 1 << 0,
    /// <summary>Source state used to build the representation changed.</summary>
    SourceChanged = 1 << 1,
    /// <summary>Entities or cohorts entered or left the bucket.</summary>
    MembershipChanged = 1 << 2,
    /// <summary>Observer movement or orientation invalidated this representation.</summary>
    ObserverChanged = 1 << 3,
    /// <summary>A referenced geometry, material, texture, or other resource changed.</summary>
    ResourceChanged = 1 << 4,
    /// <summary>A dependency changed and invalidated this bucket's derived output.</summary>
    DependencyChanged = 1 << 5,
    /// <summary>An explicit policy or caller request invalidated the representation.</summary>
    Explicit = 1 << 6,
    /// <summary>The configured freshness deadline elapsed.</summary>
    FreshnessDeadline = 1 << 7
}

/// <summary>Identifies one attempt to refresh one specific bucket instance.</summary>
/// <param name="BucketId">Unique identity of the bucket that issued the ticket.</param>
/// <param name="BucketName">Human-readable name of the bucket.</param>
/// <param name="InvalidationGeneration">Generation observed when refresh work began.</param>
/// <param name="SourceRevision">Source revision captured when refresh work began.</param>
/// <param name="StartedAt">Time at which the refresh attempt began.</param>
public readonly record struct BucketRefreshTicket(
    Guid BucketId,
    string BucketName,
    long InvalidationGeneration,
    long SourceRevision,
    DateTimeOffset StartedAt);

/// <summary>Low-cost counters describing bucket reuse, invalidation, and refresh outcomes.</summary>
/// <param name="RefreshChecks">Number of cadence/validity checks made by the bucket API.</param>
/// <param name="RefreshDueChecks">Checks that reported refresh work as due.</param>
/// <param name="RefreshNotDueChecks">Checks that reported a valid cached representation was not yet due.</param>
/// <param name="RefreshAttempts">Refresh tickets successfully issued.</param>
/// <param name="AcceptedRefreshes">Refresh results accepted as current output.</param>
/// <param name="RejectedRefreshes">Refresh results rejected because their ticket or revisions were stale/invalid.</param>
/// <param name="Invalidations">Number of explicit or source-revision invalidations applied.</param>
/// <param name="ReuseCount">Number of times a consumer explicitly confirmed reuse of the valid cached representation.</param>
/// <param name="ObservedInvalidationReasons">Bitwise union of invalidation reasons observed since construction.</param>
public readonly record struct EventHorizonBucketMetrics(
    long RefreshChecks,
    long RefreshDueChecks,
    long RefreshNotDueChecks,
    long RefreshAttempts,
    long AcceptedRefreshes,
    long RejectedRefreshes,
    long Invalidations,
    long ReuseCount,
    BucketDirtyReason ObservedInvalidationReasons);

/// <summary>Backend-free validity and cadence state for one named visual bucket within an Event Horizon.</summary>
/// <remarks>
/// This is a deterministic policy primitive, not a scheduler or a graphics resource. FSM_API remains
/// responsible for orchestrating meaningful processing groups. A horizon may contain multiple
/// independent buckets, each with its own cadence and invalidation history.
/// </remarks>
public sealed class EventHorizonBucket
{
    private readonly object _gate = new();
    private readonly Guid _bucketId = Guid.NewGuid();
    private BucketDirtyReason _dirtyReasons = BucketDirtyReason.Initial;
    private long _invalidationGeneration;
    private long _sourceRevision;
    private long _cachedSourceRevision;
    private DateTimeOffset? _lastRefreshAt;
    private bool _hasValidRepresentation;
    private long _refreshChecks;
    private long _refreshDueChecks;
    private long _refreshNotDueChecks;
    private long _refreshAttempts;
    private long _acceptedRefreshes;
    private long _rejectedRefreshes;
    private long _invalidations;
    private long _reuseCount;
    private BucketDirtyReason _observedInvalidationReasons;

    // Dependency graphs observe invalidation only after the bucket lock is released.
    internal event Action<EventHorizonBucket>? Invalidated;

    /// <summary>Creates a bucket with its own refresh cadence.</summary>
    /// <param name="name">Domain-defined bucket name.</param>
    /// <param name="horizon">Event Horizon that contains this bucket.</param>
    /// <param name="updatesPerSecond">Preferred refresh frequency, representable as a positive TimeSpan interval.</param>
    public EventHorizonBucket(string name, EventHorizon horizon, double updatesPerSecond)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A bucket name is required.", nameof(name));
        ArgumentNullException.ThrowIfNull(horizon);
        if (!double.IsFinite(updatesPerSecond) || updatesPerSecond <= 0)
            throw new ArgumentOutOfRangeException(nameof(updatesPerSecond));

        var intervalSeconds = 1d / updatesPerSecond;
        // TimeSpan has 100 ns resolution. Reject frequencies that round the interval to zero;
        // otherwise an ostensibly rate-limited bucket becomes due on every scheduling check.
        if (!double.IsFinite(intervalSeconds) ||
            intervalSeconds > TimeSpan.MaxValue.TotalSeconds ||
            intervalSeconds < 1d / TimeSpan.TicksPerSecond)
        {
            throw new ArgumentOutOfRangeException(nameof(updatesPerSecond));
        }

        Name = name;
        Horizon = horizon;
        UpdatesPerSecond = updatesPerSecond;
        RefreshInterval = TimeSpan.FromSeconds(intervalSeconds);
    }

    /// <summary>Gets the stable identity of this bucket instance; distinct from its domain-defined name.</summary>
    public Guid Id => _bucketId;

    /// <summary>Gets the domain-defined bucket name.</summary>
    public string Name { get; }

    /// <summary>Gets the containing Event Horizon.</summary>
    public EventHorizon Horizon { get; }

    /// <summary>Gets the preferred refresh frequency for this bucket.</summary>
    public double UpdatesPerSecond { get; }

    /// <summary>Gets the derived minimum interval between scheduled refreshes.</summary>
    public TimeSpan RefreshInterval { get; }

    /// <summary>
    /// Captures one internally consistent diagnostic snapshot of this bucket's identity,
    /// freshness state, invalidation generation, cadence, and metrics.
    /// </summary>
    public EventHorizonBucketStateSnapshot CaptureStateSnapshot()
    {
        lock (_gate)
        {
            return new EventHorizonBucketStateSnapshot(
                Horizon.Id,
                Horizon.Name,
                _bucketId,
                Name,
                UpdatesPerSecond,
                RefreshInterval,
                _sourceRevision,
                _cachedSourceRevision,
                _invalidationGeneration,
                _dirtyReasons,
                _hasValidRepresentation && _dirtyReasons == BucketDirtyReason.None,
                _lastRefreshAt,
                new EventHorizonBucketMetrics(
                    _refreshChecks,
                    _refreshDueChecks,
                    _refreshNotDueChecks,
                    _refreshAttempts,
                    _acceptedRefreshes,
                    _rejectedRefreshes,
                    _invalidations,
                    _reuseCount,
                    _observedInvalidationReasons));
        }
    }

    /// <summary>Gets the current reasons that prevent cached output from being reused.</summary>
    public BucketDirtyReason DirtyReasons
    {
        get { lock (_gate) return _dirtyReasons; }
    }

    /// <summary>Gets whether a completed representation is currently reusable.</summary>
    public bool HasValidRepresentation
    {
        get { lock (_gate) return _hasValidRepresentation && _dirtyReasons == BucketDirtyReason.None; }
    }

    /// <summary>Gets the source revision represented by the most recently accepted refresh.</summary>
    public long CachedSourceRevision
    {
        get { lock (_gate) return _cachedSourceRevision; }
    }

    /// <summary>Gets a consistent snapshot of diagnostic counters for this bucket.</summary>
    public EventHorizonBucketMetrics Metrics
    {
        get
        {
            lock (_gate)
            {
                return new EventHorizonBucketMetrics(
                    _refreshChecks,
                    _refreshDueChecks,
                    _refreshNotDueChecks,
                    _refreshAttempts,
                    _acceptedRefreshes,
                    _rejectedRefreshes,
                    _invalidations,
                    _reuseCount,
                    _observedInvalidationReasons);
            }
        }
    }

    /// <summary>
    /// Records that a consumer reused the cached representation for a display/processing opportunity.
    /// Returns false without incrementing the counter if the representation is currently invalid.
    /// This is an explicit consumer signal, not an estimate based on elapsed cadence.
    /// </summary>
    public bool TryRecordReuse()
    {
        lock (_gate)
        {
            if (!_hasValidRepresentation || _dirtyReasons != BucketDirtyReason.None)
                return false;

            _reuseCount++;
            return true;
        }
    }

    /// <summary>Gets the time at which the last refresh was accepted, if any.</summary>
    public DateTimeOffset? LastRefreshAt
    {
        get { lock (_gate) return _lastRefreshAt; }
    }

    /// <summary>Marks this bucket stale without invalidating unrelated buckets.</summary>
    /// <param name="reason">One or more defined reasons that invalidate the current representation.</param>
    public void MarkDirty(BucketDirtyReason reason)
    {
        const BucketDirtyReason allReasons =
            BucketDirtyReason.Initial |
            BucketDirtyReason.SourceChanged |
            BucketDirtyReason.MembershipChanged |
            BucketDirtyReason.ObserverChanged |
            BucketDirtyReason.ResourceChanged |
            BucketDirtyReason.DependencyChanged |
            BucketDirtyReason.Explicit |
            BucketDirtyReason.FreshnessDeadline;

        if (reason == BucketDirtyReason.None || (reason & ~allReasons) != 0)
            throw new ArgumentOutOfRangeException(nameof(reason));

        lock (_gate)
        {
            _dirtyReasons |= reason;
            _invalidationGeneration++;
            _invalidations++;
            _observedInvalidationReasons |= reason;
        }

        Invalidated?.Invoke(this);
    }

    /// <summary>
    /// Records a new authoritative source revision and invalidates output built from an older one.
    /// Repeating the same revision does not invalidate the cache.
    /// </summary>
    /// <param name="sourceRevision">Current authoritative source revision.</param>
    public void SetSourceRevision(long sourceRevision)
    {
        lock (_gate)
        {
            if (_sourceRevision == sourceRevision)
                return;

            _sourceRevision = sourceRevision;
            _dirtyReasons |= BucketDirtyReason.SourceChanged;
            _invalidationGeneration++;
            _invalidations++;
            _observedInvalidationReasons |= BucketDirtyReason.SourceChanged;
        }

        Invalidated?.Invoke(this);
    }

    /// <summary>Returns whether a refresh is required at the supplied deterministic time.</summary>
    /// <param name="now">Time against which the bucket cadence is evaluated.</param>
    public bool IsRefreshDue(DateTimeOffset now)
    {
        lock (_gate)
            return IsRefreshDueUnderLock(now);
    }

    /// <summary>
    /// Starts a refresh attempt if work is due. Build into separate output and publish it only
    /// if <see cref="TryCompleteRefresh"/> accepts the returned ticket.
    /// </summary>
    /// <param name="now">Time at which the refresh attempt starts.</param>
    /// <param name="ticket">Receives a ticket that must accompany the completed output.</param>
    /// <returns>True if refresh work is due and a ticket was issued.</returns>
    public bool TryBeginRefresh(DateTimeOffset now, out BucketRefreshTicket ticket)
    {
        lock (_gate)
        {
            if (!IsRefreshDueUnderLock(now))
            {
                ticket = default;
                return false;
            }

            _refreshAttempts++;
            ticket = new BucketRefreshTicket(_bucketId, Name, _invalidationGeneration, _sourceRevision, now);
            return true;
        }
    }

    /// <summary>
    /// Accepts completed output only if no invalidation or source revision change occurred
    /// while it was being produced. Rejected output must not replace the last valid cache.
    /// </summary>
    /// <param name="ticket">Ticket issued for this bucket's refresh attempt.</param>
    /// <param name="completedAt">Time at which refresh work completed.</param>
    /// <returns>True if the output is accepted as the current representation.</returns>
    public bool TryCompleteRefresh(BucketRefreshTicket ticket, DateTimeOffset completedAt)
    {
        lock (_gate)
        {
            if (ticket.BucketId != _bucketId ||
                !string.Equals(ticket.BucketName, Name, StringComparison.Ordinal) ||
                completedAt < ticket.StartedAt ||
                ticket.InvalidationGeneration != _invalidationGeneration ||
                ticket.SourceRevision != _sourceRevision)
            {
                _rejectedRefreshes++;
                return false;
            }

            _cachedSourceRevision = ticket.SourceRevision;
            _lastRefreshAt = completedAt;
            _hasValidRepresentation = true;
            _dirtyReasons = BucketDirtyReason.None;
            _acceptedRefreshes++;

            // Invalidate duplicate/in-flight tickets from the same generation. Only one
            // completion may publish for a given invalidation generation.
            _invalidationGeneration++;
            return true;
        }
    }

    /// <summary>Records a refresh rejected by a membership-generation acceptance gate.</summary>
    /// <remarks>The caller must hold the owning membership-index lock before calling this method.</remarks>
    internal void RecordRejectedRefresh()
    {
        lock (_gate)
            _rejectedRefreshes++;
    }

    private bool IsRefreshDueUnderLock(DateTimeOffset now)
    {
        _refreshChecks++;
        var due = !_hasValidRepresentation ||
                  _dirtyReasons != BucketDirtyReason.None ||
                  !_lastRefreshAt.HasValue ||
                  now - _lastRefreshAt.Value >= RefreshInterval;

        if (due)
            _refreshDueChecks++;
        else
            _refreshNotDueChecks++;

        return due;
    }
}


/// <summary>
/// An immutable, internally consistent diagnostic snapshot of one Event Horizon bucket.
/// </summary>
public sealed record EventHorizonBucketStateSnapshot
{
    internal EventHorizonBucketStateSnapshot(
        Guid horizonId,
        string horizonName,
        Guid bucketId,
        string bucketName,
        double updatesPerSecond,
        TimeSpan refreshInterval,
        long sourceRevision,
        long cachedSourceRevision,
        long invalidationGeneration,
        BucketDirtyReason dirtyReasons,
        bool hasValidRepresentation,
        DateTimeOffset? lastRefreshAt,
        EventHorizonBucketMetrics metrics)
    {
        HorizonId = horizonId;
        HorizonName = horizonName;
        BucketId = bucketId;
        BucketName = bucketName;
        UpdatesPerSecond = updatesPerSecond;
        RefreshInterval = refreshInterval;
        SourceRevision = sourceRevision;
        CachedSourceRevision = cachedSourceRevision;
        InvalidationGeneration = invalidationGeneration;
        DirtyReasons = dirtyReasons;
        HasValidRepresentation = hasValidRepresentation;
        LastRefreshAt = lastRefreshAt;
        Metrics = metrics;
    }

    /// <summary>Gets the stable identity of the containing Event Horizon.</summary>
    public Guid HorizonId { get; }
    /// <summary>Gets the descriptive name of the containing Event Horizon.</summary>
    public string HorizonName { get; }
    /// <summary>Gets the stable identity of this bucket instance.</summary>
    public Guid BucketId { get; }
    /// <summary>Gets the descriptive name of this bucket.</summary>
    public string BucketName { get; }
    /// <summary>Gets the configured preferred refresh frequency.</summary>
    public double UpdatesPerSecond { get; }
    /// <summary>Gets the configured minimum refresh interval.</summary>
    public TimeSpan RefreshInterval { get; }
    /// <summary>Gets the latest authoritative source revision observed by this bucket.</summary>
    public long SourceRevision { get; }
    /// <summary>Gets the source revision represented by the last accepted refresh.</summary>
    public long CachedSourceRevision { get; }
    /// <summary>Gets the generation used to reject stale refresh completions.</summary>
    public long InvalidationGeneration { get; }
    /// <summary>Gets the current invalidation reasons.</summary>
    public BucketDirtyReason DirtyReasons { get; }
    /// <summary>Gets whether the cached representation is currently valid.</summary>
    public bool HasValidRepresentation { get; }
    /// <summary>Gets when the last refresh was accepted, if any.</summary>
    public DateTimeOffset? LastRefreshAt { get; }
    /// <summary>Gets the counters captured with this state.</summary>
    public EventHorizonBucketMetrics Metrics { get; }
}
