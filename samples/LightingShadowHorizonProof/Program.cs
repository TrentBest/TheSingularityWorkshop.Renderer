using System.Text.Json;
using TheSingularityWorkshop.Renderer;

var epoch = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
var nearHorizon = new EventHorizon("Near", 100, 30);
var farHorizon = new EventHorizon("Far", 10_000, 1);

var nearLighting = new EventHorizonBucket("Lighting", nearHorizon, 30);
var nearShadows = new EventHorizonBucket("Shadows", nearHorizon, 15);
var farLighting = new EventHorizonBucket("Lighting", farHorizon, 2);
var farShadows = new EventHorizonBucket("Shadows", farHorizon, 0.5);

var lightingSources = new EventHorizonBucketMembershipIndex();
var shadowCasters = new EventHorizonBucketMembershipIndex();

lightingSources.Add("base-light/perimeter/near", nearLighting);
lightingSources.Add("base-light/perimeter/far", farLighting);
shadowCasters.Add("base-light/perimeter/near", nearShadows);
shadowCasters.Add("base-light/perimeter/far", farShadows);

foreach (var soldier in new[] { "soldier:17", "soldier:18" })
{
    foreach (var headlamp in new[] { "left", "right" })
    {
        var sourceId = $"{soldier}/headlamp/{headlamp}";
        lightingSources.Add(sourceId, nearLighting);
        shadowCasters.Add(sourceId, nearShadows);
    }
}

using var dependencies = new EventHorizonBucketDependencyGraph();
dependencies.AddDependency(nearLighting, nearShadows);
dependencies.AddDependency(farLighting, farShadows);

nearLighting.SetSourceRevision(1);
nearShadows.SetSourceRevision(1);
farLighting.SetSourceRevision(1);
farShadows.SetSourceRevision(1);
Complete(nearLighting, epoch);
Complete(nearShadows, epoch);
Complete(farLighting, epoch);
Complete(farShadows, epoch);

var cadenceTime = epoch.AddMilliseconds(100);
Require(nearLighting.IsRefreshDue(cadenceTime), "Near lighting should be due at its configured 30 Hz cadence.");
Require(nearShadows.IsRefreshDue(cadenceTime), "Near shadows should be due at their configured 15 Hz cadence.");
Require(!farLighting.IsRefreshDue(cadenceTime), "Far lighting should retain its cached result at 2 Hz.");
Require(!farShadows.IsRefreshDue(cadenceTime), "Far shadows should retain their cached result at 0.5 Hz.");

nearLighting.SetSourceRevision(2);
Require(!nearLighting.HasValidRepresentation, "A changed near light source must invalidate near lighting.");
Require(!nearShadows.HasValidRepresentation, "Near shadow output depends on near lighting and must be invalidated.");
Require(farLighting.HasValidRepresentation, "A near-only light change must not invalidate far lighting.");
Require(farShadows.HasValidRepresentation, "A near-only light change must not invalidate far shadows.");
Require(farLighting.TryRecordReuse(), "The valid far lighting cache should be reusable.");
Require(farShadows.TryRecordReuse(), "The valid far shadow cache should be reusable.");

var movingHeadlamp = "soldier:17/headlamp/left";
Require(lightingSources.Move(movingHeadlamp, farLighting), "The moving headlamp must transfer to the far lighting cohort.");
Require(shadowCasters.Move(movingHeadlamp, farShadows), "The moving headlamp must transfer to the far shadow cohort.");
Require(!nearLighting.HasValidRepresentation && !farLighting.HasValidRepresentation,
    "A horizon crossing must invalidate both affected lighting cohorts.");
Require(!nearShadows.HasValidRepresentation && !farShadows.HasValidRepresentation,
    "A horizon crossing must invalidate both affected shadow cohorts through declared dependencies.");

var trace = new
{
    fixture = "fixed perimeter light plus two soldiers with two headlamps each",
    horizons = new[]
    {
        new { name = nearHorizon.Name, maximumDistance = nearHorizon.MaximumDistance,
            lightingHz = nearLighting.UpdatesPerSecond, shadowHz = nearShadows.UpdatesPerSecond },
        new { name = farHorizon.Name, maximumDistance = farHorizon.MaximumDistance,
            lightingHz = farLighting.UpdatesPerSecond, shadowHz = farShadows.UpdatesPerSecond }
    },
    cadence = new
    {
        elapsedMilliseconds = 100,
        nearLightingDue = true,
        nearShadowsDue = true,
        farLightingReused = true,
        farShadowsReused = true
    },
    selectiveInvalidation = new
    {
        changedSource = "near light source revision 1 → 2",
        nearLightingInvalid = !nearLighting.HasValidRepresentation,
        nearShadowsInvalid = !nearShadows.HasValidRepresentation,
        farLightingReusableBeforeHorizonCrossing = true,
        farShadowsReusableBeforeHorizonCrossing = true
    },
    horizonCrossing = new
    {
        sourceId = movingHeadlamp,
        destination = farHorizon.Name,
        nearLightingInvalid = !nearLighting.HasValidRepresentation,
        farLightingInvalid = !farLighting.HasValidRepresentation,
        nearShadowsInvalid = !nearShadows.HasValidRepresentation,
        farShadowsInvalid = !farShadows.HasValidRepresentation
    },
    metrics = new
    {
        farLightingReuseCount = farLighting.Metrics.ReuseCount,
        farShadowReuseCount = farShadows.Metrics.ReuseCount,
        nearLightingInvalidations = nearLighting.Metrics.Invalidations,
        farLightingInvalidations = farLighting.Metrics.Invalidations
    },
    invariant = "Renderer cadence and cache policy affect presentation work only; Physics keeps its authoritative timestep."
};

var outputDirectory = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.GetFullPath("artifacts/lighting-shadow-horizon-proof");
Directory.CreateDirectory(outputDirectory);
var outputPath = Path.Combine(outputDirectory, "lighting-shadow-horizon-trace.json");
File.WriteAllText(outputPath, JsonSerializer.Serialize(trace, new JsonSerializerOptions { WriteIndented = true }));

Console.WriteLine("PASS: lighting and shadows use independent per-horizon cadence.");
Console.WriteLine("PASS: distant lighting and shadow caches survive unrelated near-field source changes.");
Console.WriteLine("PASS: headlamp horizon transfer invalidates only the affected lighting/shadow cohorts.");
Console.WriteLine($"Wrote {outputPath}");

static void Complete(EventHorizonBucket bucket, DateTimeOffset now)
{
    if (!bucket.TryBeginRefresh(now, out var ticket) ||
        !bucket.TryCompleteRefresh(ticket, now.AddMilliseconds(1)))
    {
        throw new InvalidOperationException($"Could not establish initial output for {bucket.Name} in {bucket.Horizon.Name}.");
    }
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
