namespace TheSingularityWorkshop.Renderer;

/// <summary>One host/domain-owned mapping from a selected candidate to a computational representation target.</summary>
/// <remarks>
/// Candidate fidelity is multidimensional and intentionally has no implicit conversion to a target.
/// The host supplies this mapping because only the host/domain knows which candidate satisfies
/// the semantic work represented by a Renderer target.
/// </remarks>
public sealed record RepresentationCandidateTargetRule
{
    /// <summary>Creates an explicit candidate-to-target mapping.</summary>
    public RepresentationCandidateTargetRule(string candidateId, RepresentationTarget target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(candidateId);
        if (!Enum.IsDefined(target))
            throw new ArgumentOutOfRangeException(nameof(target));

        CandidateId = candidateId;
        Target = target;
    }

    /// <summary>Gets the stable candidate identifier.</summary>
    public string CandidateId { get; }

    /// <summary>Gets the explicitly configured computational target.</summary>
    public RepresentationTarget Target { get; }
}

/// <summary>
/// Immutable, deterministic host/domain mapping from multidimensional candidates to Renderer targets.
/// </summary>
/// <remarks>
/// This map deliberately does not infer target from candidate names, profile enum values, or policy
/// scores. A host must provide one rule for every candidate it offers to a composed evaluation.
/// </remarks>
public sealed class RepresentationCandidateTargetMap
{
    private readonly IReadOnlyDictionary<string, RepresentationTarget> _targets;

    /// <summary>Creates a complete mapping from unique candidate IDs to explicit Renderer targets.</summary>
    public RepresentationCandidateTargetMap(IEnumerable<RepresentationCandidateTargetRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var targets = new Dictionary<string, RepresentationTarget>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            ArgumentNullException.ThrowIfNull(rule);
            if (!targets.TryAdd(rule.CandidateId, rule.Target))
                throw new ArgumentException(
                    $"Candidate '{rule.CandidateId}' has more than one target mapping.", nameof(rules));
        }

        if (targets.Count == 0)
            throw new ArgumentException("At least one candidate target mapping is required.", nameof(rules));

        _targets = targets;
    }

    /// <summary>Gets the explicitly mapped target for a selected candidate.</summary>
    public RepresentationTarget Resolve(RepresentationCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!_targets.TryGetValue(candidate.Id, out var target))
            throw new InvalidOperationException(
                $"Candidate '{candidate.Id}' has no explicit Renderer target mapping.");
        return target;
    }

    /// <summary>Ensures every candidate in an offered set has exactly one explicit target mapping.</summary>
    public void ValidateCoverage(IEnumerable<RepresentationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            ArgumentNullException.ThrowIfNull(candidate);
            if (!seen.Add(candidate.Id))
                throw new ArgumentException(
                    $"Candidate identifiers must be unique; '{candidate.Id}' was supplied more than once.",
                    nameof(candidates));
            _ = Resolve(candidate);
        }
    }

    /// <summary>
    /// Combines a distance baseline, candidate target, and correctness floor without demoting any input.
    /// </summary>
    public static RepresentationTarget Promote(
        RepresentationTarget distanceBaseline,
        RepresentationTarget candidateTarget,
        RepresentationTarget correctnessFloor)
    {
        ValidateTarget(distanceBaseline, nameof(distanceBaseline));
        ValidateTarget(candidateTarget, nameof(candidateTarget));
        ValidateTarget(correctnessFloor, nameof(correctnessFloor));

        return (RepresentationTarget)Math.Max(
            (int)distanceBaseline,
            Math.Max((int)candidateTarget, (int)correctnessFloor));
    }

    private static void ValidateTarget(RepresentationTarget target, string parameterName)
    {
        if (!Enum.IsDefined(target))
            throw new ArgumentOutOfRangeException(parameterName);
    }
}
