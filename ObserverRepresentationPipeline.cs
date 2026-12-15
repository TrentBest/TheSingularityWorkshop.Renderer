namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Authoritative identity and revision boundary for one composed observer evaluation.
/// </summary>
/// <remarks>
/// The Experience/host supplies this value from its authoritative source and observer state.
/// Renderer compares the candidate-selection observation against it before any coordinator
/// state, bucket revision, cadence counter, refresh ticket, or FSM can be changed.
/// </remarks>
public sealed record RepresentationEvaluationAuthority
{
    /// <summary>Creates the authoritative identity/revision tuple for one evaluation.</summary>
    public RepresentationEvaluationAuthority(
        string observerId,
        RepresentationObserverKind observerKind,
        long observerRevision,
        string sourceId,
        long sourceRevision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        if (!Enum.IsDefined(observerKind))
            throw new ArgumentOutOfRangeException(nameof(observerKind));
        ArgumentOutOfRangeException.ThrowIfNegative(observerRevision);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);

        ObserverId = observerId;
        ObserverKind = observerKind;
        ObserverRevision = observerRevision;
        SourceId = sourceId;
        SourceRevision = sourceRevision;
    }

    /// <summary>Stable authoritative observer identity.</summary>
    public string ObserverId { get; }
    /// <summary>Authoritative observer role.</summary>
    public RepresentationObserverKind ObserverKind { get; }
    /// <summary>Current authoritative observer/view revision.</summary>
    public long ObserverRevision { get; }
    /// <summary>Stable authoritative source identity.</summary>
    public string SourceId { get; }
    /// <summary>Current authoritative source revision.</summary>
    public long SourceRevision { get; }

    internal void Validate(RepresentationObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (!StringComparer.Ordinal.Equals(ObserverId, observation.ObserverId) ||
            ObserverKind != observation.ObserverKind ||
            ObserverRevision != observation.ObserverRevision ||
            !StringComparer.Ordinal.Equals(SourceId, observation.SourceId) ||
            SourceRevision != observation.SourceRevision)
        {
            throw new InvalidOperationException(
                "Representation observation identity or revisions do not match the authoritative evaluation context.");
        }
    }
}

/// <summary>
/// Composes multidimensional candidate selection, explicit target mapping, correctness floors,
/// horizon/bucket admission, and cadence preflight into one fail-closed evaluation.
/// </summary>
/// <remarks>
/// Candidate selection and mapping are pure preflight stages. The coordinator is invoked only
/// after authoritative identity/revision validation, candidate-map coverage, feasible selection,
/// and target-floor resolution succeed. The distance-selected horizon remains the coordinator's
/// responsibility; its configured representation is never demoted by the mapped candidate target
/// or correctness floor. Candidate cadence is passed to the coordinator as a hard bucket gate.
/// This class does not prepare output, schedule work, publish frames, or own authoritative state.
/// </remarks>
public sealed class ObserverRepresentationPipeline
{
    private readonly DeterministicRepresentationPolicy _candidatePolicy;
    private readonly RepresentationCandidateTargetMap _targetMap;
    private readonly ObserverRepresentationCoordinator _coordinator;

    /// <summary>Creates the composed observer pipeline from its independently owned policy components.</summary>
    public ObserverRepresentationPipeline(
        DeterministicRepresentationPolicy candidatePolicy,
        RepresentationCandidateTargetMap targetMap,
        ObserverRepresentationCoordinator coordinator)
    {
        ArgumentNullException.ThrowIfNull(candidatePolicy);
        ArgumentNullException.ThrowIfNull(targetMap);
        ArgumentNullException.ThrowIfNull(coordinator);
        _candidatePolicy = candidatePolicy;
        _targetMap = targetMap;
        _coordinator = coordinator;
    }

    /// <summary>
    /// Selects a feasible multidimensional candidate and evaluates its mapped target against the
    /// authoritative observer/source context and the selected horizon bucket.
    /// </summary>
    /// <param name="authority">Authoritative identities and revisions supplied by the host.</param>
    /// <param name="observation">Candidate-policy signals stamped with observer/source provenance.</param>
    /// <param name="minimumProfile">Component-wise minimum candidate fidelity.</param>
    /// <param name="budget">Independent resource ceilings for candidate selection.</param>
    /// <param name="candidates">All candidates offered for this evaluation; each requires an explicit target mapping.</param>
    /// <param name="correctnessFloor">Minimum Renderer target required by the domain or interaction.</param>
    /// <param name="distance">Observer-to-subject distance used by the coordinator's horizon policy.</param>
    /// <param name="now">Deterministic time supplied for bucket cadence admission.</param>
    /// <param name="previousDecision">Previous candidate decision for optional candidate hysteresis.</param>
    /// <param name="minimumSwitchAdvantage">Minimum quality advantage required to switch candidates.</param>
    /// <param name="bucketName">Optional explicit bucket name when the selected horizon has multiple buckets.</param>
    /// <param name="currentHorizon">Previously selected horizon for optional distance hysteresis.</param>
    /// <param name="hysteresisDistance">Distance hysteresis margin.</param>
    /// <returns>A selection and coordinator evaluation, or a no-selection result with no coordinator mutation.</returns>
    public ObserverRepresentationPipelineEvaluation Evaluate(
        RepresentationEvaluationAuthority authority,
        RepresentationObservation observation,
        RepresentationDimensionProfile minimumProfile,
        RepresentationResourceBudget budget,
        IReadOnlyList<RepresentationCandidate> candidates,
        RepresentationTarget correctnessFloor,
        double distance,
        DateTimeOffset now,
        RepresentationSelectionDecision? previousDecision = null,
        double minimumSwitchAdvantage = 0,
        string? bucketName = null,
        EventHorizon? currentHorizon = null,
        double hysteresisDistance = 0)
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(minimumProfile);
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(candidates);
        if (!Enum.IsDefined(correctnessFloor))
            throw new ArgumentOutOfRangeException(nameof(correctnessFloor));

        // All identity, coverage, and candidate-selection checks are side-effect free.
        authority.Validate(observation);
        // Snapshot once so coverage validation and candidate ranking operate on the exact same set,
        // even if the host supplied a mutable IReadOnlyList implementation.
        var offeredCandidates = candidates.ToArray();
        _targetMap.ValidateCoverage(offeredCandidates);
        var selection = _candidatePolicy.Select(
            observation, minimumProfile, budget, offeredCandidates, previousDecision, minimumSwitchAdvantage);

        if (!selection.HasSelection)
            return new ObserverRepresentationPipelineEvaluation(
                selection, CandidateTarget: null, RequiredTarget: null, Evaluation: null);

        var selected = selection.Selected!;
        var candidateTarget = _targetMap.Resolve(selected);

        // Semantic is the neutral lower bound here. The coordinator subsequently combines this
        // requirement with its own distance-selected baseline, preserving all three floors.
        var requiredTarget = RepresentationCandidateTargetMap.Promote(
            RepresentationTarget.Semantic, candidateTarget, correctnessFloor);

        var evaluation = _coordinator.Evaluate(
            distance: distance,
            sourceRevision: authority.SourceRevision,
            observerRevision: authority.ObserverRevision,
            now: now,
            minimumRepresentation: requiredTarget,
            bucketName: bucketName,
            currentHorizon: currentHorizon,
            hysteresisDistance: hysteresisDistance,
            minimumUpdateCadenceHz: selected.Profile.UpdateCadenceHz);

        return new ObserverRepresentationPipelineEvaluation(
            selection, candidateTarget, requiredTarget, evaluation);
    }
}

/// <summary>The result of one composed candidate-to-bucket evaluation.</summary>
/// <param name="Selection">The multidimensional candidate decision.</param>
/// <param name="CandidateTarget">The explicit target mapped to the selected candidate, if any.</param>
/// <param name="RequiredTarget">The promoted candidate/correctness floor passed to the coordinator, if any.</param>
/// <param name="Evaluation">The coordinator's horizon/bucket/FSM result; null when no candidate was feasible.</param>
public sealed record ObserverRepresentationPipelineEvaluation(
    RepresentationSelectionDecision Selection,
    RepresentationTarget? CandidateTarget,
    RepresentationTarget? RequiredTarget,
    ObserverRepresentationEvaluation? Evaluation)
{
    /// <summary>Gets whether candidate selection found a feasible candidate.</summary>
    public bool HasSelection => Selection.HasSelection;

    /// <summary>Gets whether the coordinator evaluated the selected candidate.</summary>
    public bool WasEvaluated => Evaluation is not null;
}
