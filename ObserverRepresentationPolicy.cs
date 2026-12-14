namespace TheSingularityWorkshop.Renderer;

/// <summary>Associates an Event Horizon policy with the computational representation it selects.</summary>
/// <remarks>
/// This is an explicit bridge between distance/horizon selection and FSM representation state.
/// Horizon names remain descriptive; callers do not need to parse names to determine representation.
/// </remarks>
public sealed record RepresentationHorizonRule
{
    /// <summary>Creates a representation rule for one Event Horizon.</summary>
    public RepresentationHorizonRule(EventHorizon horizon, RepresentationTarget representation)
    {
        ArgumentNullException.ThrowIfNull(horizon);
        if (!Enum.IsDefined(representation))
            throw new ArgumentOutOfRangeException(nameof(representation));

        Horizon = horizon;
        Representation = representation;
    }

    /// <summary>Gets the horizon used to select this rule.</summary>
    public EventHorizon Horizon { get; }

    /// <summary>Gets the representation desired when this horizon is selected.</summary>
    public RepresentationTarget Representation { get; }
}

/// <summary>A stable result from observer representation selection.</summary>
/// <remarks>
/// The result retains horizon identity for downstream bucket/cadence lookup and reports whether
/// a caller-supplied minimum representation requirement could be met.
/// </remarks>
public readonly record struct ObserverRepresentationDecision
{
    /// <summary>Creates a distance/horizon/representation decision.</summary>
    /// <param name="distance">Observer-to-entity distance in caller-defined world units.</param>
    /// <param name="horizon">Selected horizon retained for downstream bucket and cadence lookup.</param>
    /// <param name="representation">Representation requested by the selected rule.</param>
    public ObserverRepresentationDecision(
        double distance,
        EventHorizon horizon,
        RepresentationTarget representation)
    {
        Distance = distance;
        Horizon = horizon;
        Representation = representation;
        MinimumRepresentationSatisfied = true;
    }

    /// <summary>Gets the observer-to-entity distance in caller-defined world units.</summary>
    public double Distance { get; }

    /// <summary>Gets the selected horizon object.</summary>
    public EventHorizon Horizon { get; }

    /// <summary>Gets the representation requested by the selected rule.</summary>
    public RepresentationTarget Representation { get; }

    /// <summary>
    /// Gets whether the configured policy can satisfy the caller's requested representation floor.
    /// Decisions made without a minimum requirement report true.
    /// </summary>
    public bool MinimumRepresentationSatisfied { get; internal init; }

    /// <summary>Gets the selected horizon's display name.</summary>
    public string HorizonName => Horizon.Name;

    /// <summary>Gets the selected horizon's preferred evaluation cadence.</summary>
    public double UpdatesPerSecond => Horizon.UpdatesPerSecond;

    /// <summary>Deconstructs the decision into its original three public values.</summary>
    public void Deconstruct(
        out double distance,
        out EventHorizon horizon,
        out RepresentationTarget representation)
    {
        distance = Distance;
        horizon = Horizon;
        representation = Representation;
    }
}

/// <summary>
/// Selects an explicit representation rule for an observer using distance and an optional
/// minimum representation requirement.
/// </summary>
/// <remarks>
/// Distance provides the baseline horizon. A caller-supplied minimum representation is an
/// independent observer/experience signal: it may promote a distant entity when interaction,
/// inspection, or another correctness requirement needs richer output. The selected rule's
/// horizon and cadence travel together, so a promotion also selects a compatible bucket/cadence.
/// This policy does not infer intent or domain importance; the caller owns those facts.
/// It does not advance FSM_API, schedule refreshes, determine occlusion, or create a RenderFrame.
/// </remarks>
public sealed class ObserverRepresentationPolicy
{
    private readonly EventHorizon[] _horizons;
    private readonly double[] _maximumDistanceSquared;
    private readonly RepresentationHorizonRule[] _rules;
    private readonly Dictionary<EventHorizon, int> _indexByHorizon;

    // The constructor validates and freezes horizon order. Revalidating the complete list on
    // every observer/entity query would turn a hot-path lookup into two linear scans.
    // Lower-bound binary search preserves first-match behavior for equal boundaries.
    private int FindHorizonIndex(double distance)
    {
        if (!double.IsFinite(distance) || distance < 0)
            throw new ArgumentOutOfRangeException(nameof(distance));

        var low = 0;
        var high = _horizons.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (_horizons[middle].MaximumDistance < distance)
                low = middle + 1;
            else
                high = middle;
        }

        return low == _horizons.Length ? _horizons.Length - 1 : low;
    }

    /// <summary>Creates a policy from horizons ordered from nearest to farthest.</summary>
    /// <param name="rules">Ordered horizon-to-representation rules.</param>
    public ObserverRepresentationPolicy(IReadOnlyList<RepresentationHorizonRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Count == 0)
            throw new ArgumentException("At least one representation horizon rule is required.", nameof(rules));

        _horizons = new EventHorizon[rules.Count];
        _maximumDistanceSquared = new double[rules.Count];
        _rules = new RepresentationHorizonRule[rules.Count];
        _indexByHorizon = new Dictionary<EventHorizon, int>();
        var previousMaximum = -1d;

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i] ?? throw new ArgumentException(
                $"Representation horizon rule at index {i} is null.", nameof(rules));
            var horizon = rule.Horizon;

            if (horizon.MaximumDistance < previousMaximum)
                throw new ArgumentException(
                    "Representation horizon rules must be ordered from nearest to farthest.",
                    nameof(rules));

            if (!_indexByHorizon.TryAdd(horizon, i))
                throw new ArgumentException(
                    $"Event Horizon '{horizon.Name}' appears more than once in the policy.",
                    nameof(rules));

            _horizons[i] = horizon;
            // Saturating overflow to +Infinity preserves the comparison for very large world radii.
            // The hot path then compares squared distance without taking a square root.
            _maximumDistanceSquared[i] = horizon.MaximumDistance * horizon.MaximumDistance;
            _rules[i] = rule;
            previousMaximum = horizon.MaximumDistance;
        }
    }

    /// <summary>
    /// Selects only the Event Horizon from a squared observer-to-subject distance.
    /// This hot-path gate avoids a square root, decision-object construction, and per-query allocation.
    /// </summary>
    /// <param name="distanceSquared">Squared distance in squared world units; compute from the displacement dot product.</param>
    /// <returns>The configured horizon containing the squared distance, or the farthest horizon as the open-ended fallback.</returns>
    /// <remarks>
    /// This is the cheap admission test, not a full representation evaluation. Callers should retain the
    /// selected horizon and only run downstream policy, bucket, semantic, visibility, or preparation work
    /// when a relevant event, horizon transition, invalidation, or horizon cadence makes that work due.
    /// </remarks>
    public EventHorizon SelectHorizonSquaredDistance(double distanceSquared)
    {
        if (!double.IsFinite(distanceSquared) || distanceSquared < 0)
            throw new ArgumentOutOfRangeException(nameof(distanceSquared));

        var low = 0;
        var high = _maximumDistanceSquared.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (_maximumDistanceSquared[middle] < distanceSquared)
                low = middle + 1;
            else
                high = middle;
        }

        return _horizons[low == _horizons.Length ? _horizons.Length - 1 : low];
    }

    /// <summary>Selects the horizon and its mapped representation for one observer distance.</summary>
    /// <param name="distance">Distance from the observer in world units.</param>
    /// <returns>The selected horizon, desired representation, and preferred evaluation cadence.</returns>
    public ObserverRepresentationDecision Select(double distance)
    {
        var index = FindHorizonIndex(distance);
        var rule = _rules[index];
        return new ObserverRepresentationDecision(distance, rule.Horizon, rule.Representation);
    }

    /// <summary>
    /// Selects a horizon while applying a caller-supplied hysteresis band around the boundary
    /// adjacent to the previously selected horizon.
    /// </summary>
    /// <param name="distance">Distance from the observer in world units.</param>
    /// <param name="currentHorizon">Previously selected horizon, or null when there is no prior selection.</param>
    /// <param name="hysteresisDistance">Non-negative distance margin required before changing horizons.</param>
    /// <returns>The retained prior rule while inside its hysteresis band; otherwise the distance-selected rule.</returns>
    /// <remarks>
    /// State remains with the caller: this method does not remember observers or entities. When
    /// moving outward, the current horizon is retained until distance exceeds its maximum plus
    /// the margin. When moving inward, it is retained until distance falls below the preceding
    /// horizon boundary minus the margin. A zero margin is equivalent to ordinary distance selection.
    /// </remarks>
    public ObserverRepresentationDecision Select(
        double distance,
        EventHorizon? currentHorizon,
        double hysteresisDistance)
    {
        if (double.IsNaN(hysteresisDistance) ||
            double.IsInfinity(hysteresisDistance) ||
            hysteresisDistance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(hysteresisDistance));
        }

        var distanceDecision = Select(distance);
        if (currentHorizon is null || hysteresisDistance == 0)
            return distanceDecision;

        if (!_indexByHorizon.TryGetValue(currentHorizon, out var currentIndex))
        {
            throw new ArgumentException(
                "The current horizon must be one of this policy's configured horizons.",
                nameof(currentHorizon));
        }

        var currentRule = _rules[currentIndex];
        var selectedIndex = _indexByHorizon[distanceDecision.Horizon];
        if (selectedIndex == currentIndex)
            return distanceDecision;

        if (selectedIndex > currentIndex)
        {
            // Moving outward: do not leave the current horizon until its upper
            // boundary has been crossed by the configured margin.
            if (distance <= currentHorizon.MaximumDistance + hysteresisDistance)
            {
                return new ObserverRepresentationDecision(
                    distance, currentRule.Horizon, currentRule.Representation);
            }
        }
        else
        {
            // Moving inward: do not enter the preceding horizon until its upper
            // boundary has been crossed inward by the configured margin.
            var inwardBoundary = _horizons[currentIndex - 1].MaximumDistance;
            if (distance >= inwardBoundary - hysteresisDistance)
            {
                return new ObserverRepresentationDecision(
                    distance, currentRule.Horizon, currentRule.Representation);
            }
        }

        return distanceDecision;
    }

    /// <summary>
    /// Selects using distance hysteresis while enforcing a caller-supplied minimum representation.
    /// </summary>
    /// <param name="distance">Distance from the observer in world units.</param>
    /// <param name="currentHorizon">Previously selected horizon, or null when there is no prior selection.</param>
    /// <param name="hysteresisDistance">Non-negative distance margin required before changing the baseline horizon.</param>
    /// <param name="minimumRepresentation">The least detailed representation acceptable to the caller.</param>
    /// <returns>
    /// The hysteresis-retained distance rule when it meets the requirement; otherwise the least-detailed
    /// configured rule that satisfies the requirement. If no rule can satisfy it, the most detailed
    /// available rule is returned and the decision reports the unmet requirement.
    /// </returns>
    /// <remarks>
    /// Hysteresis stabilizes the distance-selected baseline. A minimum representation requirement is
    /// a correctness floor and may promote immediately, even while the baseline remains inside its
    /// hysteresis band. The caller retains ownership of prior horizon state.
    /// </remarks>
    public ObserverRepresentationDecision Select(
        double distance,
        EventHorizon? currentHorizon,
        double hysteresisDistance,
        RepresentationTarget minimumRepresentation)
    {
        if (!Enum.IsDefined(minimumRepresentation))
            throw new ArgumentOutOfRangeException(nameof(minimumRepresentation));

        var hysteresisDecision = Select(distance, currentHorizon, hysteresisDistance);
        if ((int)hysteresisDecision.Representation >= (int)minimumRepresentation)
            return hysteresisDecision;

        return Select(distance, minimumRepresentation);
    }

    /// <summary>
    /// Selects using distance while honoring a caller-supplied minimum representation requirement.
    /// </summary>
    /// <param name="distance">Distance from the observer in world units.</param>
    /// <param name="minimumRepresentation">
    /// The least detailed representation acceptable to the caller. This is an input requirement,
    /// not an inferred property of distance or a guarantee of interaction semantics.
    /// </param>
    /// <returns>
    /// The distance-selected rule when it satisfies the requirement; otherwise the least-detailed
    /// configured rule that satisfies it. If no rule can satisfy the floor, the most detailed
    /// available rule is returned and <see cref="ObserverRepresentationDecision.MinimumRepresentationSatisfied"/>
    /// is false. The selected horizon determines cadence and bucket identity.
    /// </returns>
    public ObserverRepresentationDecision Select(
        double distance,
        RepresentationTarget minimumRepresentation)
    {
        if (!Enum.IsDefined(minimumRepresentation))
            throw new ArgumentOutOfRangeException(nameof(minimumRepresentation));

        var distanceDecision = Select(distance);
        if ((int)distanceDecision.Representation >= (int)minimumRepresentation)
            return distanceDecision;

        // Pick the least-detailed configured target that satisfies the floor. If a target
        // appears at multiple horizons, preserve the first (nearest) rule in policy order.
        RepresentationHorizonRule? satisfyingRule = null;
        for (var i = 0; i < _rules.Length; i++)
        {
            var rule = _rules[i];
            if ((int)rule.Representation < (int)minimumRepresentation)
                continue;

            if (satisfyingRule is null ||
                (int)rule.Representation < (int)satisfyingRule.Representation)
            {
                satisfyingRule = rule;
            }
        }

        if (satisfyingRule is not null)
            return new ObserverRepresentationDecision(
                distance, satisfyingRule.Horizon, satisfyingRule.Representation);

        // This policy cannot satisfy the requested floor. Return its most detailed available
        // rule rather than claiming that an unsupported representation exists.
        var best = _rules[0];
        for (var i = 1; i < _rules.Length; i++)
        {
            if ((int)_rules[i].Representation > (int)best.Representation)
                best = _rules[i];
        }

        return new ObserverRepresentationDecision(distance, best.Horizon, best.Representation)
        {
            MinimumRepresentationSatisfied = false
        };
    }
}
