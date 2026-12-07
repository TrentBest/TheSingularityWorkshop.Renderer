using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class ObstructionVisibilityTests
{
    private static readonly ProjectedRect Subject = new(0.4, 0.4, 0.2, 0.2);
    private static readonly ProjectedRect Wall = new(0.3, 0.3, 0.4, 0.4);

    [Fact]
    public void OpaqueNearWallFullyContainingSubjectSuppressesSubject()
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.8, Wall, 0.2,
            PerceptionChannel.Visible, PerceptionChannel.Visible, fullCoverageGuaranteed: true);

        Assert.Equal(OcclusionOutcome.FullyOccluded, result.Outcome);
        Assert.False(result.RenderSubject);
        Assert.False(result.CompositeObstructionAfterSubject);
        Assert.Equal(1, result.SubjectCoverage);
    }

    [Fact]
    public void BoundingRectangleAloneDoesNotProveFullOcclusion()
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.8, Wall, 0.2,
            PerceptionChannel.Visible, PerceptionChannel.Visible);

        Assert.Equal(OcclusionOutcome.OcclusionUncertain, result.Outcome);
        Assert.True(result.RenderSubject);
    }

    [Fact]
    public void PartialOverlapKeepsSubjectAndCompositesObstructionAfterIt()
    {
        var partialWall = new ProjectedRect(0.5, 0.3, 0.2, 0.4);

        var result = ObstructionVisibility.Assess(
            Subject, 0.8, partialWall, 0.2,
            PerceptionChannel.Visible, PerceptionChannel.Visible);

        Assert.Equal(OcclusionOutcome.PartiallyOccluded, result.Outcome);
        Assert.True(result.RenderSubject);
        Assert.True(result.CompositeObstructionAfterSubject);
        Assert.InRange(result.SubjectCoverage, 0, 1);
    }

    [Fact]
    public void ThermalChannelCanPassWhenWallOnlyBlocksVisibleLight()
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.8, Wall, 0.2,
            PerceptionChannel.Thermal, PerceptionChannel.Visible);

        Assert.Equal(OcclusionOutcome.Unobstructed, result.Outcome);
        Assert.True(result.RenderSubject);
        Assert.False(result.CompositeObstructionAfterSubject);
    }

    [Fact]
    public void ObstructionBehindSubjectDoesNotOccludeIt()
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.2, Wall, 0.8,
            PerceptionChannel.Visible, PerceptionChannel.Visible);

        Assert.Equal(OcclusionOutcome.Unobstructed, result.Outcome);
        Assert.True(result.RenderSubject);
    }

    [Fact]
    public void InvalidBoundsReturnExplicitInvalidResultWithoutCullingSubject()
    {
        var invalid = new ProjectedRect(0, 0, -1, 1);

        var result = ObstructionVisibility.Assess(
            Subject, 0.8, invalid, 0.2,
            PerceptionChannel.Visible, PerceptionChannel.Visible);

        Assert.Equal(OcclusionOutcome.InvalidInput, result.Outcome);
        Assert.True(result.RenderSubject);
    }

    [Theory]
    [InlineData((PerceptionChannel)16)]
    [InlineData(PerceptionChannel.Visible | PerceptionChannel.Thermal)]
    public void InvalidActiveChannelReturnsInvalidResultWithoutCullingSubject(PerceptionChannel channel)
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.8, Wall, 0.2, channel, PerceptionChannel.Visible);

        Assert.Equal(OcclusionOutcome.InvalidInput, result.Outcome);
        Assert.True(result.RenderSubject);
        Assert.False(result.CompositeObstructionAfterSubject);
    }

    [Fact]
    public void UndefinedBlockedChannelBitsReturnInvalidResultWithoutCullingSubject()
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.8, Wall, 0.2,
            PerceptionChannel.Visible, PerceptionChannel.Visible | (PerceptionChannel)16);

        Assert.Equal(OcclusionOutcome.InvalidInput, result.Outcome);
        Assert.True(result.RenderSubject);
        Assert.False(result.CompositeObstructionAfterSubject);
    }

    [Fact]
    public void MultipleDefinedBlockedChannelsAreAccepted()
    {
        var result = ObstructionVisibility.Assess(
            Subject, 0.8, Wall, 0.2,
            PerceptionChannel.Thermal,
            PerceptionChannel.Visible | PerceptionChannel.Thermal,
            fullCoverageGuaranteed: true);

        Assert.Equal(OcclusionOutcome.FullyOccluded, result.Outcome);
        Assert.False(result.RenderSubject);
    }
    [Fact]
    public void OverlappingObstructionsUseGeometricUnionInsteadOfSummedCoverage()
    {
        var subject = new ProjectedRect(0.4, 0.4, 0.2, 0.2);
        var obstructions = new[]
        {
            new ObstructionProjection(new ProjectedRect(0.35, 0.35, 0.17, 0.3), 0.2, PerceptionChannel.Visible, FullCoverageGuaranteed: true),
            new ObstructionProjection(new ProjectedRect(0.48, 0.35, 0.17, 0.3), 0.3, PerceptionChannel.Visible, FullCoverageGuaranteed: true)
        };
        var result = ObstructionVisibility.AssessAgainstMany(subject, 0.8, obstructions, PerceptionChannel.Visible);
        Assert.Equal(OcclusionOutcome.FullyOccluded, result.Outcome);
        Assert.False(result.RenderSubject);
        Assert.Equal(1, result.SubjectCoverage, 10);
        Assert.Equal(2, result.ContributingObstructions);
        Assert.True(obstructions.Sum(item => item.Bounds.IntersectionArea(subject) / subject.Area) > 1);
    }

    [Fact]
    public void DisjointObstructionsLeaveAnUncoveredGap()
    {
        var subject = new ProjectedRect(0.4, 0.4, 0.2, 0.2);
        var obstructions = new[]
        {
            new ObstructionProjection(new ProjectedRect(0.4, 0.4, 0.09, 0.2), 0.2, PerceptionChannel.Visible, FullCoverageGuaranteed: true),
            new ObstructionProjection(new ProjectedRect(0.51, 0.4, 0.09, 0.2), 0.3, PerceptionChannel.Visible, FullCoverageGuaranteed: true)
        };
        var result = ObstructionVisibility.AssessAgainstMany(subject, 0.8, obstructions, PerceptionChannel.Visible);
        Assert.Equal(OcclusionOutcome.PartiallyOccluded, result.Outcome);
        Assert.True(result.RenderSubject);
        Assert.Equal(0.9, result.SubjectCoverage, 10);
    }

    [Fact]
    public void CompleteCoverageCanBeFormedByMultipleRectangles()
    {
        var subject = new ProjectedRect(0, 0, 1, 1);
        var obstructions = new[]
        {
            new ObstructionProjection(new ProjectedRect(0, 0, 0.5, 1), 0.1, PerceptionChannel.Visible, FullCoverageGuaranteed: true),
            new ObstructionProjection(new ProjectedRect(0.5, 0, 0.5, 1), 0.2, PerceptionChannel.Visible, FullCoverageGuaranteed: true)
        };
        var result = ObstructionVisibility.AssessAgainstMany(subject, 1, obstructions, PerceptionChannel.Visible);
        Assert.Equal(OcclusionOutcome.FullyOccluded, result.Outcome);
        Assert.False(result.RenderSubject);
        Assert.Equal(1, result.SubjectCoverage, 10);
    }

    [Fact]
    public void ThermalChannelRemainsAvailableWhenWallsOnlyBlockVisibleLight()
    {
        var subject = new ProjectedRect(0.4, 0.4, 0.2, 0.2);
        var walls = new[]
        {
            new ObstructionProjection(new ProjectedRect(0.35, 0.35, 0.17, 0.3), 0.2, PerceptionChannel.Visible, FullCoverageGuaranteed: true),
            new ObstructionProjection(new ProjectedRect(0.48, 0.35, 0.17, 0.3), 0.3, PerceptionChannel.Visible, FullCoverageGuaranteed: true)
        };
        var visible = ObstructionVisibility.AssessAgainstMany(subject, 0.8, walls, PerceptionChannel.Visible);
        var thermal = ObstructionVisibility.AssessAgainstMany(subject, 0.8, walls, PerceptionChannel.Thermal);
        Assert.Equal(OcclusionOutcome.FullyOccluded, visible.Outcome);
        Assert.False(visible.RenderSubject);
        Assert.Equal(OcclusionOutcome.Unobstructed, thermal.Outcome);
        Assert.True(thermal.RenderSubject);
    }

    [Fact]
    public void BehindOrTranslucentObstructionsCannotSuppressSubject()
    {
        var subject = new ProjectedRect(0, 0, 1, 1);
        var obstructions = new[]
        {
            new ObstructionProjection(new ProjectedRect(0, 0, 1, 1), 2, PerceptionChannel.Visible, FullCoverageGuaranteed: true),
            new ObstructionProjection(new ProjectedRect(0, 0, 1, 1), 0.1, PerceptionChannel.Visible, Opacity: 0.4, FullCoverageGuaranteed: true)
        };
        var result = ObstructionVisibility.AssessAgainstMany(subject, 1, obstructions, PerceptionChannel.Visible);
        Assert.Equal(OcclusionOutcome.OcclusionUncertain, result.Outcome);
        Assert.True(result.RenderSubject);
    }

    [Fact]
    public void InvalidObstructionNeverAllowsCulling()
    {
        var result = ObstructionVisibility.AssessAgainstMany(
            new ProjectedRect(0, 0, 1, 1), 1,
            [new ObstructionProjection(new ProjectedRect(0, 0, -1, 1), 0, PerceptionChannel.Visible)],
            PerceptionChannel.Visible);
        Assert.Equal(OcclusionOutcome.InvalidInput, result.Outcome);
        Assert.True(result.RenderSubject);
    }

}
