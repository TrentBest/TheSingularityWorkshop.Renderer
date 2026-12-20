using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

public sealed class LightingShadowHorizonProofTests
{
    private static readonly DateTimeOffset Epoch =
        new(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void LightingAndShadowsHaveIndependentCadenceWithinEachHorizon()
    {
        var horizon = new EventHorizon("Near", 100, 30);
        var lighting = new EventHorizonBucket("Lighting", horizon, 30);
        var shadows = new EventHorizonBucket("Shadows", horizon, 15);
        Complete(lighting);
        Complete(shadows);

        Assert.True(lighting.IsRefreshDue(Epoch.AddMilliseconds(34)));
        Assert.False(shadows.IsRefreshDue(Epoch.AddMilliseconds(34)));
        Assert.True(shadows.IsRefreshDue(Epoch.AddMilliseconds(67)));
    }

    [Fact]
    public void NearLightingChangeDoesNotInvalidateFarLightingOrShadows()
    {
        var near = new EventHorizon("Near", 100, 30);
        var far = new EventHorizon("Far", 10_000, 1);
        var nearLighting = new EventHorizonBucket("Lighting", near, 30);
        var nearShadows = new EventHorizonBucket("Shadows", near, 15);
        var farLighting = new EventHorizonBucket("Lighting", far, 2);
        var farShadows = new EventHorizonBucket("Shadows", far, 0.5);
        using var dependencies = new EventHorizonBucketDependencyGraph();
        dependencies.AddDependency(nearLighting, nearShadows);
        dependencies.AddDependency(farLighting, farShadows);
        foreach (var bucket in new[] { nearLighting, nearShadows, farLighting, farShadows })
            Complete(bucket);

        nearLighting.SetSourceRevision(2);

        Assert.False(nearLighting.HasValidRepresentation);
        Assert.False(nearShadows.HasValidRepresentation);
        Assert.True(farLighting.HasValidRepresentation);
        Assert.True(farShadows.HasValidRepresentation);
    }

    [Fact]
    public void HeadlampHorizonTransferInvalidatesOnlyAffectedLightingAndShadowCohorts()
    {
        var near = new EventHorizon("Near", 100, 30);
        var far = new EventHorizon("Far", 10_000, 1);
        var nearLighting = new EventHorizonBucket("Lighting", near, 30);
        var nearShadows = new EventHorizonBucket("Shadows", near, 15);
        var farLighting = new EventHorizonBucket("Lighting", far, 2);
        var farShadows = new EventHorizonBucket("Shadows", far, 0.5);
        using var dependencies = new EventHorizonBucketDependencyGraph();
        dependencies.AddDependency(nearLighting, nearShadows);
        dependencies.AddDependency(farLighting, farShadows);

        var lightingSources = new EventHorizonBucketMembershipIndex();
        var shadowCasters = new EventHorizonBucketMembershipIndex();
        lightingSources.Add("soldier:17/headlamp:left", nearLighting);
        shadowCasters.Add("soldier:17/headlamp:left", nearShadows);
        foreach (var bucket in new[] { nearLighting, nearShadows, farLighting, farShadows })
            Complete(bucket);

        Assert.True(lightingSources.Move("soldier:17/headlamp:left", farLighting));
        Assert.True(shadowCasters.Move("soldier:17/headlamp:left", farShadows));

        Assert.False(nearLighting.HasValidRepresentation);
        Assert.False(nearShadows.HasValidRepresentation);
        Assert.False(farLighting.HasValidRepresentation);
        Assert.False(farShadows.HasValidRepresentation);
    }

    private static void Complete(EventHorizonBucket bucket)
    {
        Assert.True(bucket.TryBeginRefresh(Epoch, out var ticket));
        Assert.True(bucket.TryCompleteRefresh(ticket, Epoch.AddMilliseconds(1)));
    }
}
