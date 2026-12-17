namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Tracks membership for one visual domain across Event Horizon buckets.
/// </summary>
/// <remarks>
/// One index represents one membership dimension (for example, the Zombies cohort or
/// environment geometry). A member can therefore belong to Geometry and Motion at the same
/// time by being tracked in separate indexes. Within one index, a member occupies at most one
/// bucket; use <see cref="Move"/> to transfer it between horizons without duplicating membership.
/// Membership operations invalidate only the bucket or buckets whose membership changed.
/// Each bucket also receives an independent monotonic membership revision within this index;
/// that revision is separate from source, observer, and refresh-invalidation generations.
/// </remarks>
public sealed class EventHorizonBucketMembershipIndex
{
    private readonly object _gate = new();
    private readonly Guid _indexId = Guid.NewGuid();
    private readonly Dictionary<string, EventHorizonBucket> _bucketByMember =
        new(StringComparer.Ordinal);
    private readonly Dictionary<EventHorizonBucket, SortedSet<string>> _membersByBucket = new();
    private readonly Dictionary<EventHorizonBucket, long> _membershipRevisionByBucket = new();

    /// <summary>Adds a member to a bucket in this membership domain.</summary>
    /// <returns>False if the member already belongs to the supplied bucket.</returns>
    /// <exception cref="InvalidOperationException">
    /// The member already belongs to a different bucket; use <see cref="Move"/> instead.
    /// </exception>
    public bool Add(string memberId, EventHorizonBucket bucket)
    {
        ValidateMemberId(memberId);
        ArgumentNullException.ThrowIfNull(bucket);

        lock (_gate)
        {
            if (_bucketByMember.TryGetValue(memberId, out var current))
            {
                if (ReferenceEquals(current, bucket))
                    return false;

                throw new InvalidOperationException(
                    $"Member '{memberId}' already belongs to bucket '{current.Name}'. Use Move to transfer it.");
            }

            var nextRevision = NextMembershipRevisionUnderLock(bucket);
            _bucketByMember.Add(memberId, bucket);
            GetOrCreateMembersUnderLock(bucket).Add(memberId);
            _membershipRevisionByBucket[bucket] = nextRevision;
            bucket.MarkDirty(BucketDirtyReason.MembershipChanged);
            return true;
        }
    }

    /// <summary>Removes a member from its current bucket.</summary>
    /// <returns>False if the member is not currently tracked.</returns>
    public bool Remove(string memberId)
    {
        ValidateMemberId(memberId);

        lock (_gate)
        {
            if (!_bucketByMember.TryGetValue(memberId, out var bucket))
                return false;

            var nextRevision = NextMembershipRevisionUnderLock(bucket);
            _bucketByMember.Remove(memberId);
            _membersByBucket[bucket].Remove(memberId);
            _membershipRevisionByBucket[bucket] = nextRevision;
            bucket.MarkDirty(BucketDirtyReason.MembershipChanged);
            return true;
        }
    }

    /// <summary>
    /// Moves a member to another bucket in this domain. Both affected buckets are invalidated
    /// before the operation releases the index lock, so another membership operation cannot
    /// observe the transfer as complete while either cached representation remains valid.
    /// </summary>
    /// <returns>False if the member is unknown or already belongs to the destination bucket.</returns>
    public bool Move(string memberId, EventHorizonBucket destination)
    {
        ValidateMemberId(memberId);
        ArgumentNullException.ThrowIfNull(destination);

        lock (_gate)
        {
            if (!_bucketByMember.TryGetValue(memberId, out var source))
                return false;

            if (ReferenceEquals(source, destination))
                return false;

            // Calculate both revisions before mutating membership so overflow cannot leave
            // the transfer half-applied.
            var sourceRevision = NextMembershipRevisionUnderLock(source);
            var destinationRevision = NextMembershipRevisionUnderLock(destination);

            _membersByBucket[source].Remove(memberId);
            GetOrCreateMembersUnderLock(destination).Add(memberId);
            _bucketByMember[memberId] = destination;
            _membershipRevisionByBucket[source] = sourceRevision;
            _membershipRevisionByBucket[destination] = destinationRevision;

            source.MarkDirty(BucketDirtyReason.MembershipChanged);
            destination.MarkDirty(BucketDirtyReason.MembershipChanged);
            return true;
        }
    }

    /// <summary>Finds the bucket currently assigned to a member, or null when it is untracked.</summary>
    public EventHorizonBucket? FindBucket(string memberId)
    {
        ValidateMemberId(memberId);
        lock (_gate)
            return _bucketByMember.GetValueOrDefault(memberId);
    }

    /// <summary>Returns a deterministic, read-only snapshot of the members in a bucket.</summary>
    public IReadOnlyList<string> GetMembers(EventHorizonBucket bucket)
    {
        ArgumentNullException.ThrowIfNull(bucket);

        lock (_gate)
        {
            return _membersByBucket.TryGetValue(bucket, out var members)
                ? Array.AsReadOnly(members.ToArray())
                : Array.Empty<string>();
        }
    }

    /// <summary>
    /// Gets the monotonic membership revision for a bucket in this index.
    /// A bucket not yet observed by this index has revision zero.
    /// </summary>
    public long GetMembershipRevision(EventHorizonBucket bucket)
    {
        ArgumentNullException.ThrowIfNull(bucket);
        lock (_gate)
            return _membershipRevisionByBucket.GetValueOrDefault(bucket);
    }

    /// <summary>
    /// Captures the bucket's membership revision and deterministic member list under one lock.
    /// The returned snapshot remains stable after subsequent membership changes.
    /// </summary>
    public EventHorizonBucketMembershipSnapshot CaptureSnapshot(EventHorizonBucket bucket)
    {
        ArgumentNullException.ThrowIfNull(bucket);

        lock (_gate)
        {
            var members = _membersByBucket.TryGetValue(bucket, out var currentMembers)
                ? currentMembers.ToArray()
                : Array.Empty<string>();
            return new EventHorizonBucketMembershipSnapshot(
                _indexId,
                bucket.Horizon.Id,
                bucket.Horizon.Name,
                bucket.Id,
                bucket.Name,
                _membershipRevisionByBucket.GetValueOrDefault(bucket),
                members);
        }
    }

    /// <summary>
    /// Accepts a completed bucket refresh only while the membership generation used to prepare it
    /// is still current. The membership revision check and bucket completion gate execute while
    /// holding this index's lock, so Add, Remove, and Move cannot change membership between them.
    /// </summary>
    /// <param name="bucket">The bucket whose prepared output is being accepted.</param>
    /// <param name="membershipSnapshot">The immutable membership snapshot captured when preparation began.</param>
    /// <param name="ticket">The bucket refresh ticket issued before preparation.</param>
    /// <param name="completedAt">The time at which preparation completed.</param>
    /// <returns>True only when both membership and bucket refresh generations are current.</returns>
    /// <remarks>
    /// This gate is atomic only for this membership index and the supplied bucket. It does not
    /// validate observer state, other membership indexes, host preparation ownership, or frame
    /// publication. Lock ordering is index then bucket, matching membership mutation paths.
    /// </remarks>
    public bool TryCompleteRefresh(
        EventHorizonBucket bucket,
        EventHorizonBucketMembershipSnapshot membershipSnapshot,
        BucketRefreshTicket ticket,
        DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(bucket);
        ArgumentNullException.ThrowIfNull(membershipSnapshot);

        lock (_gate)
        {
            if (membershipSnapshot.MembershipIndexId != _indexId ||
                membershipSnapshot.HorizonId != bucket.Horizon.Id ||
                membershipSnapshot.BucketId != bucket.Id ||
                _membershipRevisionByBucket.GetValueOrDefault(bucket) != membershipSnapshot.Revision)
            {
                bucket.RecordRejectedRefresh();
                return false;
            }

            return bucket.TryCompleteRefresh(ticket, completedAt);
        }
    }

    /// <summary>
    /// Captures membership and bucket-state diagnostics while holding the membership-index
    /// lock across both snapshots. Membership cannot change while the bucket state is captured.
    /// </summary>
    /// <param name="bucket">The bucket to inspect.</param>
    /// <returns>A stable composite snapshot of one membership generation and one bucket state.</returns>
    /// <remarks>
    /// The lock order is membership index then bucket, matching membership mutation and refresh
    /// acceptance. The snapshot does not include observer state, other indexes, host preparation,
    /// or frame publication.
    /// </remarks>
    public EventHorizonBucketDiagnosticSnapshot CaptureDiagnosticSnapshot(EventHorizonBucket bucket)
    {
        ArgumentNullException.ThrowIfNull(bucket);

        lock (_gate)
        {
            var membership = CaptureSnapshot(bucket);
            var state = bucket.CaptureStateSnapshot();
            return new EventHorizonBucketDiagnosticSnapshot(membership, state);
        }
    }

    /// <summary>Gets the number of tracked members in this membership domain.</summary>
    public int Count
    {
        get { lock (_gate) return _bucketByMember.Count; }
    }

    private long NextMembershipRevisionUnderLock(EventHorizonBucket bucket) =>
        checked(_membershipRevisionByBucket.GetValueOrDefault(bucket) + 1);

    private SortedSet<string> GetOrCreateMembersUnderLock(EventHorizonBucket bucket)
    {
        if (!_membersByBucket.TryGetValue(bucket, out var members))
        {
            members = new SortedSet<string>(StringComparer.Ordinal);
            _membersByBucket.Add(bucket, members);
        }

        return members;
    }

    private static void ValidateMemberId(string memberId)
    {
        if (string.IsNullOrWhiteSpace(memberId))
            throw new ArgumentException("A stable member identity is required.", nameof(memberId));
    }
}


/// <summary>
/// An immutable diagnostic observation pairing one membership generation with one bucket state.
/// </summary>
public sealed class EventHorizonBucketDiagnosticSnapshot
{
    internal EventHorizonBucketDiagnosticSnapshot(
        EventHorizonBucketMembershipSnapshot membership,
        EventHorizonBucketStateSnapshot state)
    {
        Membership = membership;
        State = state;
    }

    /// <summary>Gets the immutable membership generation captured with <see cref="State"/>.</summary>
    public EventHorizonBucketMembershipSnapshot Membership { get; }

    /// <summary>Gets the immutable bucket state captured while membership was held stable.</summary>
    public EventHorizonBucketStateSnapshot State { get; }
}

/// <summary>
/// An immutable, internally consistent snapshot of one bucket's membership generation.
/// </summary>
public sealed class EventHorizonBucketMembershipSnapshot
{
    internal EventHorizonBucketMembershipSnapshot(
        Guid membershipIndexId,
        Guid horizonId,
        string horizonName,
        Guid bucketId,
        string bucketName,
        long revision,
        string[] members)
    {
        MembershipIndexId = membershipIndexId;
        HorizonId = horizonId;
        HorizonName = horizonName;
        BucketId = bucketId;
        BucketName = bucketName;
        Revision = revision;
        Members = Array.AsReadOnly(members);
    }

    /// <summary>Gets the stable identity of the membership-index instance that captured this snapshot.</summary>
    public Guid MembershipIndexId { get; }

    /// <summary>Gets the stable identity of the containing Event Horizon instance.</summary>
    public Guid HorizonId { get; }

    /// <summary>Gets the descriptive name of the containing Event Horizon.</summary>
    public string HorizonName { get; }

    /// <summary>Gets the stable identity of the bucket instance.</summary>
    public Guid BucketId { get; }

    /// <summary>Gets the descriptive name of the bucket.</summary>
    public string BucketName { get; }

    /// <summary>Gets the per-index membership revision captured with <see cref="Members"/>.</summary>
    public long Revision { get; }

    /// <summary>Gets the deterministic, read-only member IDs for this exact revision.</summary>
    public IReadOnlyList<string> Members { get; }
}
