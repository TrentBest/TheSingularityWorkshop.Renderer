using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class ObserverRepresentationPolicyTests
{
    [Theory]
    [InlineData(0, "Interactive")]
    [InlineData(1, "Interactive")]
    [InlineData(1.01, "Near")]
    [InlineData(25, "Near")]
    [InlineData(225, "Distant")]
    [InlineData(10_000, "Semantic")]
    public void SelectHorizonSquaredDistance_UsesPrecomputedSquaredBoundaries(double distanceSquared, string expectedHorizon)
    {
        var selected = CreatePolicy().SelectHorizonSquaredDistance(distanceSquared);

        Assert.Equal(expectedHorizon, selected.Name);
    }

    [Fact]
    public void SelectHorizonSquaredDistance_PreservesFirstMatchForDuplicateBoundaries()
    {
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(new EventHorizon("First", 10, 8), RepresentationTarget.Near),
            new RepresentationHorizonRule(new EventHorizon("Second", 10, 4), RepresentationTarget.Distant),
            new RepresentationHorizonRule(new EventHorizon("Last", 20, 1), RepresentationTarget.Semantic)
        ]);

        Assert.Equal("First", policy.SelectHorizonSquaredDistance(100).Name);
        Assert.Equal("Last", policy.SelectHorizonSquaredDistance(100.01).Name);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void SelectHorizonSquaredDistance_RejectsInvalidInput(double distanceSquared)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreatePolicy().SelectHorizonSquaredDistance(distanceSquared));
    }

    [Theory]
    [InlineData(0.5, "Interactive", RepresentationTarget.Interactive, 10)]
    [InlineData(1.0, "Interactive", RepresentationTarget.Interactive, 10)]
    [InlineData(2.5, "Near", RepresentationTarget.Near, 8)]
    [InlineData(8.0, "Distant", RepresentationTarget.Distant, 4)]
    [InlineData(20.0, "Aggregate", RepresentationTarget.Aggregate, 2)]
    [InlineData(45.0, "Semantic", RepresentationTarget.Semantic, 1)]
    [InlineData(500.0, "Semantic", RepresentationTarget.Semantic, 1)]
    public void Select_UsesTheSelectedHorizonRule(
        double distance,
        string expectedHorizon,
        RepresentationTarget expectedRepresentation,
        double expectedCadence)
    {
        var decision = CreatePolicy().Select(distance);

        Assert.Equal(distance, decision.Distance);
        Assert.Equal(expectedHorizon, decision.HorizonName);
        Assert.Equal(expectedRepresentation, decision.Representation);
        Assert.Equal(expectedCadence, decision.UpdatesPerSecond);
    }

    [Theory]
    [InlineData(500.0, RepresentationTarget.Interactive, "Interactive", RepresentationTarget.Interactive, 10)]
    [InlineData(500.0, RepresentationTarget.Near, "Near", RepresentationTarget.Near, 8)]
    [InlineData(8.0, RepresentationTarget.Semantic, "Distant", RepresentationTarget.Distant, 4)]
    public void Select_WithMinimumRepresentationCombinesDistanceAndCallerRequirement(
        double distance,
        RepresentationTarget minimumRepresentation,
        string expectedHorizon,
        RepresentationTarget expectedRepresentation,
        double expectedCadence)
    {
        var decision = CreatePolicy().Select(distance, minimumRepresentation);

        Assert.Equal(distance, decision.Distance);
        Assert.Equal(expectedHorizon, decision.HorizonName);
        Assert.Equal(expectedRepresentation, decision.Representation);
        Assert.Equal(expectedCadence, decision.UpdatesPerSecond);
    }

    [Fact]
    public void Select_WhenMultipleRulesMeetMinimum_PrefersNearestRuleForEqualRepresentation()
    {
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(new EventHorizon("NearA", 10, 8), RepresentationTarget.Near),
            new RepresentationHorizonRule(new EventHorizon("NearB", 50, 6), RepresentationTarget.Near),
            new RepresentationHorizonRule(new EventHorizon("Semantic", 100, 1), RepresentationTarget.Semantic)
        ]);

        var decision = policy.Select(100, RepresentationTarget.Near);

        Assert.Equal("NearA", decision.HorizonName);
        Assert.Equal(RepresentationTarget.Near, decision.Representation);
        Assert.Equal(8, decision.UpdatesPerSecond);
    }

    [Fact]
    public void Select_WithHysteresisEnforcesMinimumRepresentationImmediately()
    {
        var policy = CreatePolicyWithHysteresisHorizons(out _, out var distant);

        var decision = policy.Select(
            distance: 4.5,
            currentHorizon: distant,
            hysteresisDistance: 1,
            minimumRepresentation: RepresentationTarget.Interactive);

        Assert.Equal(RepresentationTarget.Interactive, decision.Representation);
        Assert.Equal("Interactive", decision.HorizonName);
        Assert.True(decision.MinimumRepresentationSatisfied);
    }

    [Fact]
    public void Select_WithHysteresisRetainsCurrentHorizonWhenItAlreadyMeetsMinimum()
    {
        var policy = CreatePolicyWithHysteresisHorizons(out _, out var distant);

        var decision = policy.Select(
            distance: 4.5,
            currentHorizon: distant,
            hysteresisDistance: 1,
            minimumRepresentation: RepresentationTarget.Distant);

        Assert.Same(distant, decision.Horizon);
        Assert.Equal(RepresentationTarget.Distant, decision.Representation);
        Assert.True(decision.MinimumRepresentationSatisfied);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    public void Select_WithHysteresisRejectsUndefinedMinimumRepresentation(int minimum)
    {
        var policy = CreatePolicyWithHysteresisHorizons(out _, out var distant);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            policy.Select(4.5, distant, 1, (RepresentationTarget)minimum));
    }

    [Fact]
    public void Select_WithMinimumRepresentationRejectsUndefinedTarget()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreatePolicy().Select(500, (RepresentationTarget)99));
    }

    [Fact]
    public void Select_WithUnsupportedMinimumUsesMostDetailedAvailableRule()
    {
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(new EventHorizon("Distant", 100, 1), RepresentationTarget.Distant),
            new RepresentationHorizonRule(new EventHorizon("Semantic", 500, 0.5), RepresentationTarget.Semantic)
        ]);

        var decision = policy.Select(500, RepresentationTarget.Interactive);

        Assert.Equal("Distant", decision.HorizonName);
        Assert.Equal(RepresentationTarget.Distant, decision.Representation);
        Assert.False(decision.MinimumRepresentationSatisfied);
    }

    [Fact]
    public void Select_WhenDistanceSelectionAlreadyMeetsMinimumReportsRequirementSatisfied()
    {
        var decision = CreatePolicy().Select(2.5, RepresentationTarget.Near);

        Assert.Equal(RepresentationTarget.Near, decision.Representation);
        Assert.True(decision.MinimumRepresentationSatisfied);
    }

    [Fact]
    public void Decision_PreservesOriginalThreeValueDeconstruction()
    {
        var decision = CreatePolicy().Select(2.5);

        var (distance, horizon, representation) = decision;

        Assert.Equal(2.5, distance);
        Assert.Equal("Near", horizon.Name);
        Assert.Equal(RepresentationTarget.Near, representation);
    }

    [Fact]
    public void Constructor_RejectsEmptyRules()
    {
        Assert.Throws<ArgumentException>(() =>
            new ObserverRepresentationPolicy(Array.Empty<RepresentationHorizonRule>()));
    }

    [Fact]
    public void Constructor_RejectsRulesOutOfDistanceOrder()
    {
        var rules = new[]
        {
            new RepresentationHorizonRule(
                new EventHorizon("Near", 10, 5),
                RepresentationTarget.Near),
            new RepresentationHorizonRule(
                new EventHorizon("Close", 2, 10),
                RepresentationTarget.Interactive)
        };

        Assert.Throws<ArgumentException>(() => new ObserverRepresentationPolicy(rules));
    }

    [Fact]
    public void Constructor_RejectsTheSameHorizonBeingMappedTwice()
    {
        var horizon = new EventHorizon("Near", 10, 5);
        var rules = new[]
        {
            new RepresentationHorizonRule(horizon, RepresentationTarget.Near),
            new RepresentationHorizonRule(horizon, RepresentationTarget.Interactive)
        };

        Assert.Throws<ArgumentException>(() => new ObserverRepresentationPolicy(rules));
    }

    [Fact]
    public void Constructor_RejectsUndefinedRepresentation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RepresentationHorizonRule(
                new EventHorizon("Unknown", 10, 5),
                (RepresentationTarget)99));
    }

    [Fact]
    public void Select_UsesBinarySearchAcrossLargeHorizonPolicies()
    {
        var rules = Enumerable.Range(1, 256)
            .Select(index => new RepresentationHorizonRule(
                new EventHorizon($"H{index}", index, 1),
                RepresentationTarget.Distant))
            .ToArray();
        var policy = new ObserverRepresentationPolicy(rules);

        var selected = policy.Select(127);
        var beyondLast = policy.Select(1000);

        Assert.Equal("H127", selected.HorizonName);
        Assert.Equal("H256", beyondLast.HorizonName);
    }

    [Fact]
    public void Select_PreservesFirstMatchForDuplicateDistanceBoundaries()
    {
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(new EventHorizon("First", 10, 8), RepresentationTarget.Near),
            new RepresentationHorizonRule(new EventHorizon("Second", 10, 4), RepresentationTarget.Distant),
            new RepresentationHorizonRule(new EventHorizon("Last", 20, 1), RepresentationTarget.Semantic)
        ]);

        Assert.Equal("First", policy.Select(10).HorizonName);
        Assert.Equal("Last", policy.Select(10.01).HorizonName);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Select_RejectsInvalidDistance(double distance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreatePolicy().Select(distance));
    }

    [Fact]
    public void Select_WithHysteresisRetainsCurrentHorizonUntilCrossingOutwardMargin()
    {
        var policy = CreatePolicyWithHysteresisHorizons(out var near, out _);

        var insideBand = policy.Select(distance: 5.9, currentHorizon: near, hysteresisDistance: 1);
        var beyondBand = policy.Select(distance: 6.01, currentHorizon: near, hysteresisDistance: 1);

        Assert.Same(near, insideBand.Horizon);
        Assert.Equal(RepresentationTarget.Near, insideBand.Representation);
        Assert.Equal(RepresentationTarget.Distant, beyondBand.Representation);
    }

    [Fact]
    public void Select_WithHysteresisRetainsCurrentHorizonUntilCrossingInwardMargin()
    {
        var policy = CreatePolicyWithHysteresisHorizons(out _, out var distant);

        var insideBand = policy.Select(distance: 4.1, currentHorizon: distant, hysteresisDistance: 1);
        var beyondBand = policy.Select(distance: 3.99, currentHorizon: distant, hysteresisDistance: 1);

        Assert.Same(distant, insideBand.Horizon);
        Assert.Equal(RepresentationTarget.Distant, insideBand.Representation);
        Assert.Equal(RepresentationTarget.Near, beyondBand.Representation);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Select_WithHysteresisRejectsInvalidMargin(double hysteresisDistance)
    {
        var policy = CreatePolicyWithHysteresisHorizons(out var near, out _);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            policy.Select(5, near, hysteresisDistance));
    }

    [Fact]
    public void Select_WithHysteresisRejectsHorizonFromAnotherPolicy()
    {
        var policy = CreatePolicyWithHysteresisHorizons(out _, out _);
        var foreignHorizon = new EventHorizon("Foreign", 5, 1);

        Assert.Throws<ArgumentException>(() => policy.Select(5, foreignHorizon, 1));
    }

    private static ObserverRepresentationPolicy CreatePolicyWithHysteresisHorizons(
        out EventHorizon near,
        out EventHorizon distant)
    {
        var interactive = new EventHorizon("Interactive", 1, 10);
        near = new EventHorizon("Near", 5, 8);
        distant = new EventHorizon("Distant", 15, 4);
        var aggregate = new EventHorizon("Aggregate", 30, 2);
        var semantic = new EventHorizon("Semantic", 100, 1);

        return new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(interactive, RepresentationTarget.Interactive),
            new RepresentationHorizonRule(near, RepresentationTarget.Near),
            new RepresentationHorizonRule(distant, RepresentationTarget.Distant),
            new RepresentationHorizonRule(aggregate, RepresentationTarget.Aggregate),
            new RepresentationHorizonRule(semantic, RepresentationTarget.Semantic)
        ]);
    }

    private static ObserverRepresentationPolicy CreatePolicy() => new(
    [
        new RepresentationHorizonRule(
            new EventHorizon(nameof(RepresentationTarget.Interactive), 1, 10),
            RepresentationTarget.Interactive),
        new RepresentationHorizonRule(
            new EventHorizon(nameof(RepresentationTarget.Near), 5, 8),
            RepresentationTarget.Near),
        new RepresentationHorizonRule(
            new EventHorizon(nameof(RepresentationTarget.Distant), 15, 4),
            RepresentationTarget.Distant),
        new RepresentationHorizonRule(
            new EventHorizon(nameof(RepresentationTarget.Aggregate), 30, 2),
            RepresentationTarget.Aggregate),
        new RepresentationHorizonRule(
            new EventHorizon(nameof(RepresentationTarget.Semantic), 100, 1),
            RepresentationTarget.Semantic)
    ]);
}