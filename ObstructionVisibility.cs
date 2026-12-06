namespace TheSingularityWorkshop.Renderer;

[Flags]
public enum PerceptionChannel
{
    None = 0,
    Visible = 1 << 0,
    Thermal = 1 << 1,
    LowLight = 1 << 2,
    PenetratingSensor = 1 << 3
}

public enum OcclusionOutcome
{
    Unobstructed,
    PartiallyOccluded,
    OcclusionUncertain,
    FullyOccluded,
    InvalidInput
}

public readonly record struct OcclusionAssessment(
    OcclusionOutcome Outcome,
    double SubjectCoverage,
    bool RenderSubject,
    bool CompositeObstructionAfterSubject);

/// <summary>
/// Performs a conservative observer-relative broad-phase test. Depth values use the caller's
/// convention, provided smaller values mean nearer.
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
    /// pixel-perfect visibility or a multi-obstruction union solver.
    /// </summary>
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
}
