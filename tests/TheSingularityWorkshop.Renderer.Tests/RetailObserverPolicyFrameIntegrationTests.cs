using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.Renderer.Tests;

[Collection(FsmApiSharedRegistryCollection.Name)]
public sealed class RetailObserverPolicyFrameIntegrationTests
{
    private const string SourceId = "singularity-co:retail-store";
    private const long SourceRevision = 17;
    private const string SourceRevisionId = "retail-session:17";
    private const string CoordinateFrame = "retail-floor-local-v1";

    private static readonly RenderEntityId Storefront = new(100);
    private static readonly RenderEntityId Aisle = new(200);
    private static readonly RenderEntityId ShelfBay = new(300);
    private static readonly RenderEntityId FeaturedProduct = new(301);

    [Fact]
    public void RetailObserversSelectRealPolicyTargetsBeforeCreatingProvenancedFrames()
    {
        var aisle = CreateObserverPipeline("retail-aisle-observer", 4, "retail-aisle");
        var inspection = CreateObserverPipeline("retail-product-observer", 11, "retail-inspection");

        using (aisle.Coordinator)
        using (inspection.Coordinator)
        {
            var now = DateTimeOffset.Parse("2026-12-17T12:00:00Z");
            var aisleResult = aisle.Pipeline.Evaluate(
                aisle.Authority,
                aisle.Observation,
                MinimumProfile(),
                Budget(),
                [Candidate("aisle-context", cadenceHz: 5)],
                RepresentationTarget.Semantic,
                distance: 5,
                now);

            var inspectionResult = inspection.Pipeline.Evaluate(
                inspection.Authority,
                inspection.Observation,
                MinimumProfile(),
                Budget(),
                [Candidate("product-inspection", cadenceHz: 10)],
                RepresentationTarget.Semantic,
                distance: 0.5,
                now);

            Assert.True(aisleResult.HasSelection);
            Assert.True(aisleResult.WasEvaluated);
            Assert.Equal(RepresentationTarget.Near, aisleResult.CandidateTarget);
            Assert.Equal(RepresentationTarget.Near, aisleResult.Evaluation!.Decision.Representation);
            Assert.Equal("Near", aisleResult.Evaluation.Decision.HorizonName);
            Assert.True(aisleResult.Evaluation.RefreshRequired);

            Assert.True(inspectionResult.HasSelection);
            Assert.True(inspectionResult.WasEvaluated);
            Assert.Equal(RepresentationTarget.Interactive, inspectionResult.CandidateTarget);
            Assert.Equal(RepresentationTarget.Interactive, inspectionResult.Evaluation!.Decision.Representation);
            Assert.Equal("Interactive", inspectionResult.Evaluation.Decision.HorizonName);
            Assert.True(inspectionResult.Evaluation.RefreshRequired);

            var aisleFrame = CreateProjection(ToRendererRepresentation(
                aisleResult.Evaluation.Decision.Representation))
                .CreateFrame(CreateView(new Vector3(0, 1.7f, 0), new Vector3(0, 1.7f, -12)),
                    aisle.Authority.ObserverId, aisle.Authority.ObserverRevision);
            var inspectionFrame = CreateProjection(ToRendererRepresentation(
                inspectionResult.Evaluation.Decision.Representation))
                .CreateFrame(CreateView(new Vector3(2, 1.6f, -6.5f), new Vector3(2, 1, -8)),
                    inspection.Authority.ObserverId, inspection.Authority.ObserverRevision);

            Assert.Equal(SourceId, aisleFrame.SourceId);
            Assert.Equal(SourceId, inspectionFrame.SourceId);
            Assert.Equal(SourceRevision, aisleFrame.SourceRevision);
            Assert.Equal(SourceRevision, inspectionFrame.SourceRevision);
            Assert.Equal(SourceRevisionId, aisleFrame.SourceRevisionId);
            Assert.Equal(SourceRevisionId, inspectionFrame.SourceRevisionId);
            Assert.Equal("retail-aisle-observer", aisleFrame.ObserverId);
            Assert.Equal("retail-product-observer", inspectionFrame.ObserverId);
            Assert.Equal(4, aisleFrame.ObserverRevision);
            Assert.Equal(11, inspectionFrame.ObserverRevision);
            Assert.Equal(RendererRepresentation.Near, aisleFrame.Commands[2].Representation);
            Assert.Equal(RendererRepresentation.Interactive, inspectionFrame.Commands[2].Representation);
            Assert.Equal(aisleFrame.Commands.Select(command => command.Entity),
                inspectionFrame.Commands.Select(command => command.Entity));
            Assert.Equal(new[] { Storefront, Aisle, ShelfBay, FeaturedProduct },
                aisleFrame.Commands.Select(command => command.Entity).ToArray());
        }
    }

    private static (ObserverRepresentationPipeline Pipeline,
        ObserverRepresentationCoordinator Coordinator,
        RepresentationEvaluationAuthority Authority,
        RepresentationObservation Observation) CreateObserverPipeline(
            string observerId, long observerRevision, string contextName)
    {
        var interactive = new EventHorizon("Interactive", 1, 20);
        var near = new EventHorizon("Near", 10, 10);
        var policy = new ObserverRepresentationPolicy(
        [
            new RepresentationHorizonRule(interactive, RepresentationTarget.Interactive),
            new RepresentationHorizonRule(near, RepresentationTarget.Near)
        ]);
        var buckets = new[]
        {
            new EventHorizonBucket("product-detail", interactive, 20),
            new EventHorizonBucket("aisle-geometry", near, 10)
        };
        var coordinator = new ObserverRepresentationCoordinator(policy, buckets, contextName);
        var targetMap = new RepresentationCandidateTargetMap(
        [
            new RepresentationCandidateTargetRule("aisle-context", RepresentationTarget.Near),
            new RepresentationCandidateTargetRule("product-inspection", RepresentationTarget.Interactive)
        ]);
        var pipeline = new ObserverRepresentationPipeline(
            new DeterministicRepresentationPolicy(), targetMap, coordinator);
        var authority = new RepresentationEvaluationAuthority(
            observerId, RepresentationObserverKind.FirstPerson, observerRevision, SourceId, SourceRevision);
        var observation = new RepresentationObservation(
            observerId, RepresentationObserverKind.FirstPerson, SourceId, SourceRevision,
            projectedSize: 0.8, visibility: 1, semanticSalience: 0.9,
            intent: RepresentationIntent.Inspect, observerRevision: observerRevision);

        return (pipeline, coordinator, authority, observation);
    }

    private static RepresentationCandidate Candidate(string id, double cadenceHz) =>
        new(id,
            new RepresentationDimensionProfile(
                RepresentationDetailLevel.Reduced, RepresentationDetailLevel.Reduced,
                RepresentationDetailLevel.Reduced, RepresentationDetailLevel.Reduced,
                cadenceHz, RepresentationResidency.Resident,
                RepresentationDetailLevel.Reduced, RepresentationDetailLevel.Reduced,
                RepresentationDetailLevel.Reduced),
            new RepresentationResourceCost(1, 1, 128, 64, 10, 0.1));

    private static RepresentationDimensionProfile MinimumProfile() =>
        new(
            RepresentationDetailLevel.Omitted, RepresentationDetailLevel.Omitted,
            RepresentationDetailLevel.Omitted, RepresentationDetailLevel.Omitted,
            0, RepresentationResidency.ReconstructOnDemand,
            RepresentationDetailLevel.Omitted, RepresentationDetailLevel.Omitted,
            RepresentationDetailLevel.Omitted);

    private static RepresentationResourceBudget Budget() =>
        new(1_000, 1_000, long.MaxValue, long.MaxValue, 1_000, 1);

    private static RendererRepresentation ToRendererRepresentation(RepresentationTarget target) =>
        target switch
        {
            RepresentationTarget.Interactive => RendererRepresentation.Interactive,
            RepresentationTarget.Near => RendererRepresentation.Near,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target,
                "The retail proof only maps its explicitly configured Interactive and Near targets.")
        };

    private static RenderView CreateView(Vector3 position, Vector3 target) =>
        new(position,
            Matrix4x4.CreateLookAt(position, target, Vector3.UnitY),
            Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, 16f / 9f, 0.1f, 500f));

    private static RenderSceneSnapshot CreateProjection(RendererRepresentation representation)
    {
        var entities = new[]
        {
            new RenderSceneEntity(Storefront, "store.structure", Matrix4x4.Identity,
                new RenderResourceId(1), new RenderResourceId(10), 900, 0, 0,
                RendererRepresentation.Distant),
            new RenderSceneEntity(Aisle, "store.aisle", Matrix4x4.CreateTranslation(0, 0, -12),
                new RenderResourceId(2), new RenderResourceId(10), 240, 0, 0,
                RendererRepresentation.Near),
            new RenderSceneEntity(ShelfBay, "store.shelf-bay", Matrix4x4.CreateTranslation(2, 0, -8),
                new RenderResourceId(3), new RenderResourceId(10), 480, 0, 0,
                representation),
            new RenderSceneEntity(FeaturedProduct, "catalog.product-display", Matrix4x4.CreateTranslation(2, 1, -8),
                new RenderResourceId(4), new RenderResourceId(11), 120, 0, 0,
                representation)
        };
        var resources = new[]
        {
            new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(3), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(4), RenderSceneResourceKind.Geometry, SourceRevision),
            new RenderSceneResource(new RenderResourceId(10), RenderSceneResourceKind.Material, SourceRevision),
            new RenderSceneResource(new RenderResourceId(11), RenderSceneResourceKind.Material, SourceRevision)
        };

        return new RenderSceneSnapshot(SourceId, SourceRevision, CoordinateFrame, "meters",
            entities, resources, sourceRevisionId: SourceRevisionId);
    }
}
