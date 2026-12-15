using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class RepresentationCandidateTargetMapTests
{
    [Fact]
    public void Constructor_RejectsDuplicateCandidateMappings()
    {
        Assert.Throws<ArgumentException>(() => new RepresentationCandidateTargetMap(
        [
            new RepresentationCandidateTargetRule("near", RepresentationTarget.Near),
            new RepresentationCandidateTargetRule("near", RepresentationTarget.Interactive)
        ]));
    }

    [Fact]
    public void ValidateCoverage_RejectsCandidateWithoutExplicitMapping()
    {
        var map = new RepresentationCandidateTargetMap(
        [
            new RepresentationCandidateTargetRule("known", RepresentationTarget.Near)
        ]);
        var missing = Candidate("unmapped");

        var error = Assert.Throws<InvalidOperationException>(() =>
            map.ValidateCoverage([Candidate("known"), missing]));

        Assert.Contains("unmapped", error.Message);
    }

    [Fact]
    public void Resolve_UsesExplicitCandidateIdentityRatherThanEnumerationOrder()
    {
        var map = new RepresentationCandidateTargetMap(
        [
            new RepresentationCandidateTargetRule("distant-skin", RepresentationTarget.Distant),
            new RepresentationCandidateTargetRule("interactive-skin", RepresentationTarget.Interactive)
        ]);

        Assert.Equal(RepresentationTarget.Interactive, map.Resolve(Candidate("interactive-skin")));
        Assert.Equal(RepresentationTarget.Distant, map.Resolve(Candidate("distant-skin")));
    }

    [Theory]
    [InlineData(RepresentationTarget.Semantic, RepresentationTarget.Near, RepresentationTarget.Aggregate, RepresentationTarget.Near)]
    [InlineData(RepresentationTarget.Distant, RepresentationTarget.Aggregate, RepresentationTarget.Near, RepresentationTarget.Distant)]
    [InlineData(RepresentationTarget.Aggregate, RepresentationTarget.Near, RepresentationTarget.Interactive, RepresentationTarget.Interactive)]
    [InlineData(RepresentationTarget.Interactive, RepresentationTarget.Semantic, RepresentationTarget.Near, RepresentationTarget.Interactive)]
    public void Promote_NeverDemotesAnyInput(
        RepresentationTarget baseline,
        RepresentationTarget candidate,
        RepresentationTarget floor,
        RepresentationTarget expected)
    {
        Assert.Equal(expected, RepresentationCandidateTargetMap.Promote(baseline, candidate, floor));
    }

    [Fact]
    public void Promote_RejectsUndefinedTargets()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RepresentationCandidateTargetMap.Promote(
                (RepresentationTarget)99, RepresentationTarget.Near, RepresentationTarget.Semantic));
    }

    private static RepresentationCandidate Candidate(string id) =>
        new(id,
            new RepresentationDimensionProfile(
                RepresentationDetailLevel.Reduced, RepresentationDetailLevel.Reduced,
                RepresentationDetailLevel.Reduced, RepresentationDetailLevel.Reduced,
                30, RepresentationResidency.Resident, RepresentationDetailLevel.Reduced,
                RepresentationDetailLevel.Reduced, RepresentationDetailLevel.Reduced),
            new RepresentationResourceCost(1, 1, 128, 64, 10, 0.1));
}
