namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Perception channels that an obstruction may block. Flags describe policy, not sensor physics.
/// </summary>
[Flags]
public enum PerceptionChannel
{
    /// <summary>No perception channel.</summary>
    None = 0,
    /// <summary>Ordinary visible-light presentation.</summary>
    Visible = 1 << 0,
    /// <summary>Thermal or infrared presentation.</summary>
    Thermal = 1 << 1,
    /// <summary>Low-light presentation.</summary>
    LowLight = 1 << 2,
    /// <summary>A future radar-like or material-penetrating presentation.</summary>
    PenetratingSensor = 1 << 3
}

/// <summary>Coarse result for one subject tested against one obstruction rectangle.</summary>
public enum OcclusionOutcome
{
    /// <summary>The obstruction does not overlap, is behind the subject, or does not block this channel.</summary>
    Unobstructed,
    /// <summary>The subject is partially covered by a nearer obstruction.</summary>
    PartiallyOccluded,
    /// <summary>The rectangles overlap, but full coverage by the obstruction shape is not proven.</summary>
    OcclusionUncertain,
    /// <summary>An opaque, nearer obstruction is proven to fully cover the subject rectangle.</summary>
    FullyOccluded,
    /// <summary>Required bounds, depth values, or perception channels are invalid.</summary>
    InvalidInput
}

/// <summary>Result of a conservative, rectangle-based obstruction test.</summary>
/// <param name="Outcome">The pairwise occlusion outcome.</param>
/// <param name="SubjectCoverage">Fraction of the subject rectangle overlapped by the obstruction, from 0 to 1.</param>
/// <param name="RenderSubject">Whether this pairwise result permits the subject to be submitted for this channel.</param>
/// <param name="CompositeObstructionAfterSubject">Whether partial coverage should be composited after the subject.</param>
public readonly record struct OcclusionAssessment(
    OcclusionOutcome Outcome,
    double SubjectCoverage,
    bool RenderSubject,
    bool CompositeObstructionAfterSubject);


/// <summary>One projected obstruction candidate for a multi-obstruction visibility assessment.</summary>
/// <param name="Bounds">Projected rectangle in the caller's coordinate system.</param>
/// <param name="Depth">Depth value; smaller values mean nearer.</param>
/// <param name="BlockedChannels">Defined perception channels blocked by this obstruction.</param>
/// <param name="Opacity">Opacity from zero (clear) to one (opaque).</param>
/// <param name="FullCoverageGuaranteed">Whether the bounds describe a known filled surface.</param>
public readonly record struct ObstructionProjection(
    ProjectedRect Bounds,
    double Depth,
    PerceptionChannel BlockedChannels,
    double Opacity = 1,
    bool FullCoverageGuaranteed = false);

/// <summary>Conservative union assessment across multiple projected obstruction rectangles.</summary>
/// <param name="Outcome">Combined occlusion outcome.</param>
/// <param name="SubjectCoverage">Union coverage fraction from zero to one.</param>
/// <param name="RenderSubject">Whether the subject remains eligible for this channel.</param>
/// <param name="CompositeObstructionAfterSubject">Whether partial or uncertain obstruction compositing is required.</param>
/// <param name="ContributingObstructions">Number of nearer overlapping obstructions that block the active channel.</param>
public readonly record struct MultiOcclusionAssessment(
    OcclusionOutcome Outcome,
    double SubjectCoverage,
    bool RenderSubject,
    bool CompositeObstructionAfterSubject,
    int ContributingObstructions);

/// <summary>
/// Performs a cheap observer-relative broad-phase test before detailed visibility work.
/// Depth values use the caller's convention, provided smaller values mean nearer.
/// </summary>
public static class ObstructionVisibility
{
    private const PerceptionChannel AllChannels =
        PerceptionChannel.Visible |
        PerceptionChannel.Thermal |
        PerceptionChannel.LowLight |
        PerceptionChannel.PenetratingSensor;

    /// <summary>
    /// Assesses one subject against one obstruction. The active channel must be exactly one
    /// defined channel; blocked channels may combine any defined channels. A rectangle is not
    /// a pixel-perfect visibility or multi-obstruction union solver.
    /// </summary>
    /// <param name="subjectBounds">Projected rectangle for the subject.</param>
    /// <param name="subjectDepth">Subject depth; smaller means nearer.</param>
    /// <param name="obstructionBounds">Projected rectangle for the obstruction.</param>
    /// <param name="obstructionDepth">Obstruction depth; smaller means nearer.</param>
    /// <param name="channel">Exactly one active perception channel.</param>
    /// <param name="blockedChannels">Zero or more channels blocked by this obstruction.</param>
    /// <param name="opacity">Obstruction opacity from 0 (clear) to 1 (opaque).</param>
    /// <param name="fullCoverageGuaranteed">
    /// True only when the rectangle represents a known filled occluding surface, not merely
    /// the bounding rectangle of an irregular mesh. Defaults to false to avoid unsafe culling.
    /// </param>
    public static OcclusionAssessment Assess(
        ProjectedRect subjectBounds,
        double subjectDepth,
        ProjectedRect obstructionBounds,
        double obstructionDepth,
        PerceptionChannel channel,
        PerceptionChannel blockedChannels,
        double opacity = 1,
        bool fullCoverageGuaranteed = false)
    {
        var channelValue = (int)channel;
        var blockedChannelValue = (int)blockedChannels;
        var invalidChannel =
            channelValue == 0 ||
            (channelValue & (channelValue - 1)) != 0 ||
            (channel & ~AllChannels) != 0;
        var invalidBlockedChannels = (blockedChannels & ~AllChannels) != 0;

        if (!subjectBounds.IsValid ||
            !obstructionBounds.IsValid ||
            !double.IsFinite(subjectDepth) ||
            !double.IsFinite(obstructionDepth) ||
            !double.IsFinite(opacity) ||
            opacity < 0 ||
            opacity > 1 ||
            invalidChannel ||
            invalidBlockedChannels)
        {
            // Invalid visibility data must never cull an entity.
            return new OcclusionAssessment(OcclusionOutcome.InvalidInput, 0, true, false);
        }

        if (obstructionDepth >= subjectDepth ||
            !obstructionBounds.Overlaps(subjectBounds) ||
            (blockedChannelValue & channelValue) == 0 ||
            opacity <= 0)
        {
            return new OcclusionAssessment(OcclusionOutcome.Unobstructed, 0, true, false);
        }

        var coverage = Math.Clamp(
            obstructionBounds.IntersectionArea(subjectBounds) / subjectBounds.Area,
            0,
            1);

        if (opacity >= 1 && obstructionBounds.Contains(subjectBounds))
        {
            if (fullCoverageGuaranteed)
                return new OcclusionAssessment(OcclusionOutcome.FullyOccluded, 1, false, false);

            return new OcclusionAssessment(OcclusionOutcome.OcclusionUncertain, coverage, true, true);
        }

        return new OcclusionAssessment(OcclusionOutcome.PartiallyOccluded, coverage, true, true);
    }
    /// <summary>
    /// Assesses the geometric union of multiple nearer, channel-blocking obstruction rectangles.
    /// Only opaque obstructions whose bounds are explicitly guaranteed to be filled contribute
    /// to suppressing coverage. Uncertain or translucent overlaps keep the subject eligible.
    /// </summary>
    /// <param name="subjectBounds">Projected subject rectangle.</param>
    /// <param name="subjectDepth">Subject depth; smaller values mean nearer.</param>
    /// <param name="obstructions">Obstruction candidates, or null when input is invalid.</param>
    /// <param name="channel">Exactly one active perception channel.</param>
    /// <returns>A conservative union-coverage assessment.</returns>
    /// <remarks>
    /// Coverage is an exact rectangle-union calculation in the caller's projection space, not
    /// a pixel mask, mesh silhouette, depth-buffer query, or general transparency compositor.
    /// Invalid input conservatively retains the subject.
    /// </remarks>
    public static MultiOcclusionAssessment AssessAgainstMany(
        ProjectedRect subjectBounds,
        double subjectDepth,
        IReadOnlyList<ObstructionProjection>? obstructions,
        PerceptionChannel channel)
    {
        var channelValue = (int)channel;
        var invalidChannel = channelValue == 0 ||
            (channelValue & (channelValue - 1)) != 0 ||
            (channel & ~AllChannels) != 0;

        if (!subjectBounds.IsValid || !double.IsFinite(subjectDepth) ||
            !double.IsFinite(subjectBounds.X + subjectBounds.Width) ||
            !double.IsFinite(subjectBounds.Y + subjectBounds.Height) ||
            !double.IsFinite(subjectBounds.Area) || subjectBounds.Area <= 0 ||
            obstructions is null || invalidChannel)
            return new MultiOcclusionAssessment(OcclusionOutcome.InvalidInput, 0, true, false, 0);

        var subjectRight = subjectBounds.X + subjectBounds.Width;
        var subjectBottom = subjectBounds.Y + subjectBounds.Height;
        var knownCoverage = new List<ClippedObstruction>();
        var hasUncertainOverlap = false;
        var contributors = 0;

        foreach (var obstruction in obstructions)
        {
            var blockedValue = (int)obstruction.BlockedChannels;
            if (!obstruction.Bounds.IsValid ||
                !double.IsFinite(obstruction.Bounds.X + obstruction.Bounds.Width) ||
                !double.IsFinite(obstruction.Bounds.Y + obstruction.Bounds.Height) ||
                !double.IsFinite(obstruction.Depth) || !double.IsFinite(obstruction.Opacity) ||
                obstruction.Opacity < 0 || obstruction.Opacity > 1 ||
                (obstruction.BlockedChannels & ~AllChannels) != 0)
                return new MultiOcclusionAssessment(OcclusionOutcome.InvalidInput, 0, true, false, contributors);

            if (obstruction.Depth >= subjectDepth || (blockedValue & channelValue) == 0 ||
                obstruction.Opacity <= 0 || !obstruction.Bounds.Overlaps(subjectBounds))
                continue;

            contributors++;
            var left = Math.Max(subjectBounds.X, obstruction.Bounds.X);
            var top = Math.Max(subjectBounds.Y, obstruction.Bounds.Y);
            var right = Math.Min(subjectRight, obstruction.Bounds.X + obstruction.Bounds.Width);
            var bottom = Math.Min(subjectBottom, obstruction.Bounds.Y + obstruction.Bounds.Height);
            if (obstruction.Opacity >= 1 && obstruction.FullCoverageGuaranteed)
                knownCoverage.Add(new ClippedObstruction(left, top, right, bottom));
            else
                hasUncertainOverlap = true;
        }

        if (knownCoverage.Count == 0)
            return hasUncertainOverlap
                ? new MultiOcclusionAssessment(OcclusionOutcome.OcclusionUncertain, 0, true, true, contributors)
                : new MultiOcclusionAssessment(OcclusionOutcome.Unobstructed, 0, true, false, 0);

        var xEdges = new List<double> { subjectBounds.X, subjectRight };
        foreach (var rectangle in knownCoverage)
        {
            xEdges.Add(rectangle.Left);
            xEdges.Add(rectangle.Right);
        }
        xEdges.Sort();

        var unionArea = 0d;
        var fullyCovered = true;
        for (var index = 0; index < xEdges.Count - 1; index++)
        {
            var left = xEdges[index];
            var right = xEdges[index + 1];
            if (right <= left)
                continue;

            var intervals = knownCoverage
                .Where(rectangle => rectangle.Left <= left && rectangle.Right >= right)
                .Select(rectangle => (rectangle.Top, rectangle.Bottom))
                .OrderBy(interval => interval.Top)
                .ThenBy(interval => interval.Bottom)
                .ToArray();

            var coveredTo = subjectBounds.Y;
            var coveredHeight = 0d;
            foreach (var interval in intervals)
            {
                if (interval.Top > coveredTo)
                    fullyCovered = false;
                if (interval.Bottom > coveredTo)
                {
                    coveredHeight += interval.Bottom - Math.Max(interval.Top, coveredTo);
                    coveredTo = interval.Bottom;
                }
            }
            if (coveredTo < subjectBottom)
                fullyCovered = false;
            unionArea += (right - left) * coveredHeight;
        }

        var coverage = Math.Clamp(unionArea / subjectBounds.Area, 0, 1);
        if (fullyCovered)
            return new MultiOcclusionAssessment(OcclusionOutcome.FullyOccluded, coverage, false, false, contributors);
        if (unionArea > 0)
            return new MultiOcclusionAssessment(OcclusionOutcome.PartiallyOccluded, coverage, true, true, contributors);
        return hasUncertainOverlap
            ? new MultiOcclusionAssessment(OcclusionOutcome.OcclusionUncertain, 0, true, true, contributors)
            : new MultiOcclusionAssessment(OcclusionOutcome.Unobstructed, 0, true, false, contributors);
    }

    private readonly record struct ClippedObstruction(double Left, double Top, double Right, double Bottom);

}
