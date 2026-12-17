namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Admits work at the Event Horizon bucket boundary before enumerating bucket members.
/// </summary>
/// <remarks>
/// Hosts call this once for the buckets belonging to one selected horizon and visual domain.
/// The caller supplies reusable input and output buffers. Each bucket performs one cadence/validity
/// check. A valid, not-due bucket reports cache reuse without enumerating or copying its members.
/// Only buckets that issue a refresh ticket produce an immutable membership snapshot for preparation;
/// the admission carries that exact snapshot alongside its member list and refresh ticket so the
/// host can pass the same generation to the membership-fenced completion gate.
///
/// This avoids repeating per-member policy and preparation decisions merely to discover that a
/// cohort is not due. It does not eliminate the host's cost of discovering the relevant buckets,
/// maintain spatial membership, or decide which source events invalidate a bucket. Supply each
/// bucket at most once per pass. Membership changes invalidate the bucket and make in-flight tickets stale.
/// </remarks>
public sealed class EventHorizonBucketWorkScheduler
{
    /// <summary>
    /// Checks each supplied bucket once and captures membership snapshots only for buckets whose refresh is due.
    /// </summary>
    /// <param name="horizon">The single Event Horizon whose buckets are being admitted.</param>
    /// <param name="buckets">The visual-domain buckets belonging to that horizon.</param>
    /// <param name="membership">The stable member-to-bucket index for this visual domain.</param>
    /// <param name="now">Deterministic time used for cadence evaluation.</param>
    /// <param name="destination">Caller-owned reusable result buffer, with at least one slot per bucket.</param>
    /// <returns>The number of populated result slots, equal to the number of supplied buckets.</returns>
    public int Admit(
        EventHorizon horizon,
        ReadOnlySpan<EventHorizonBucket> buckets,
        EventHorizonBucketMembershipIndex membership,
        DateTimeOffset now,
        Span<EventHorizonBucketWorkAdmission> destination)
    {
        ArgumentNullException.ThrowIfNull(horizon);
        ArgumentNullException.ThrowIfNull(membership);
        if (destination.Length < buckets.Length)
            throw new ArgumentException("The destination must have at least one slot per bucket.", nameof(destination));

        // Validate the complete batch before the first cadence check can mutate bucket state.
        // Bucket collections are intentionally small (one visual domain within one horizon), so
        // this duplicate check itself does not allocate; due membership snapshots are captured only after admission.
        for (var i = 0; i < buckets.Length; i++)
        {
            var bucket = buckets[i] ??
                throw new ArgumentException($"Bucket at index {i} is null.", nameof(buckets));
            if (!ReferenceEquals(bucket.Horizon, horizon))
            {
                throw new ArgumentException(
                    $"Bucket '{bucket.Name}' belongs to horizon '{bucket.Horizon.Name}', not '{horizon.Name}'.",
                    nameof(buckets));
            }

            for (var previous = 0; previous < i; previous++)
            {
                if (ReferenceEquals(buckets[previous], bucket))
                {
                    throw new ArgumentException(
                        $"Bucket '{bucket.Name}' appears more than once in this admission pass.",
                        nameof(buckets));
                }
            }
        }

        for (var i = 0; i < buckets.Length; i++)
        {
            var bucket = buckets[i];
            if (bucket.TryBeginRefresh(now, out var ticket))
            {
                // Capture the exact cohort and revision together after the bucket admits work.
                // A membership change before capture invalidates the ticket; a change after capture
                // is rejected by the membership-fenced completion gate.
                var membershipSnapshot = membership.CaptureSnapshot(bucket);
                destination[i] = new EventHorizonBucketWorkAdmission(
                    bucket,
                    ticket,
                    membershipSnapshot.Members,
                    CanReuseCachedRepresentation: false)
                {
                    MembershipSnapshot = membershipSnapshot
                };
                continue;
            }

            var canReuse = bucket.TryRecordReuse();
            destination[i] = new EventHorizonBucketWorkAdmission(
                bucket,
                RefreshTicket: null,
                Members: Array.Empty<string>(),
                CanReuseCachedRepresentation: canReuse);
        }

        return buckets.Length;
    }
}

/// <summary>The work-admission result for one Event Horizon bucket.</summary>
/// <param name="Bucket">The bucket whose cadence and validity were checked.</param>
/// <param name="RefreshTicket">A ticket and member snapshot when preparation is due; otherwise null.</param>
/// <param name="Members">Stable member IDs to prepare; empty when no refresh was admitted.</param>
/// <param name="CanReuseCachedRepresentation">Whether valid cached output was explicitly reused.</param>
public readonly record struct EventHorizonBucketWorkAdmission(
    EventHorizonBucket Bucket,
    BucketRefreshTicket? RefreshTicket,
    IReadOnlyList<string> Members,
    bool CanReuseCachedRepresentation)
{
    /// <summary>
    /// Gets the exact immutable membership generation used to populate <see cref="Members"/>.
    /// Supply this snapshot to <see cref="EventHorizonBucketMembershipIndex.TryCompleteRefresh"/>
    /// when attempting to accept the prepared output.
    /// </summary>
    public EventHorizonBucketMembershipSnapshot? MembershipSnapshot { get; init; }

    /// <summary>Gets whether this admission requires host preparation.</summary>
    public bool RefreshRequired => RefreshTicket.HasValue;

    /// <summary>
    /// Gets whether the bucket became invalid between its cadence check and reuse attempt.
    /// The host should retry admission rather than treating this result as reusable.
    /// </summary>
    public bool RequiresRetry => !RefreshRequired && !CanReuseCachedRepresentation;
}
