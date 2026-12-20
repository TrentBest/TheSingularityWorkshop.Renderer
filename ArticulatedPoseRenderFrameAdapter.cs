using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// One engine-neutral articulated part projected by its source into Renderer-owned value types.
/// The source adapter copies the resolved world matrix; it must not reapply local transforms.
/// </summary>
public sealed record ArticulatedPosePartSnapshot
{
    /// <summary>Creates a projected part using its source-owned identity and resolved world transform.</summary>
    /// <param name="partId">Stable identity of the articulated part in the source rig.</param>
    /// <param name="worldTransform">Already-resolved world transform; Renderer does not compose it again.</param>
    public ArticulatedPosePartSnapshot(string partId, Matrix4x4 worldTransform)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        if (!RenderMatrixValidation.IsFinite(worldTransform))
            throw new ArgumentOutOfRangeException(nameof(worldTransform), "World transform components must be finite.");
        PartId = partId;
        WorldTransform = worldTransform;
    }

    /// <summary>Gets the source-owned articulated part identity.</summary>
    public string PartId { get; }

    /// <summary>Gets the already-resolved world transform for this part.</summary>
    public Matrix4x4 WorldTransform { get; }
}

/// <summary>
/// Caller-owned semantic identity and resource mapping for one articulated part.
/// Renderer does not manufacture entity, part, geometry, or material identities.
/// </summary>
public sealed record ArticulatedPoseRenderBinding(
    RenderEntityId Entity,
    string SemanticRole,
    RenderResourceId Geometry,
    RenderResourceId Material,
    int IndexCount,
    int FirstIndex,
    int BaseVertex,
    RendererRepresentation Representation,
    RenderEntityPartId PartId = default,
    RenderResourceId Instances = default,
    int InstanceCount = 1,
    int FirstInstance = 0);

/// <summary>
/// Projects an engine-neutral articulated pose into Renderer scene/frame contracts.
/// The caller (for example, Gestures) supplies the resolved pose as part IDs and world matrices,
/// plus source-owned semantic/resource mappings. This keeps Renderer independent of Gestures.
/// </summary>
public static class ArticulatedPoseRenderFrameAdapter
{
    /// <summary>Builds a source-revision-bound scene snapshot from already-resolved world transforms.</summary>
    public static RenderSceneSnapshot CreateSnapshot(
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        IEnumerable<ArticulatedPosePartSnapshot> parts,
        IReadOnlyDictionary<string, ArticulatedPoseRenderBinding> bindings,
        IEnumerable<RenderSceneResource> resources,
        string? sourceRevisionId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(resources);

        var partSnapshot = parts.ToArray();
        if (partSnapshot.Any(part => part is null))
            throw new ArgumentException("Articulated pose parts cannot contain null entries.", nameof(parts));
        if (partSnapshot.Length == 0)
            throw new ArgumentException("At least one articulated pose part is required.", nameof(parts));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var entities = new List<RenderSceneEntity>(partSnapshot.Length);
        foreach (var part in partSnapshot)
        {
            if (!seen.Add(part.PartId))
                throw new ArgumentException($"Duplicate articulated part identity '{part.PartId}'.", nameof(parts));
            if (!bindings.TryGetValue(part.PartId, out var binding))
                throw new ArgumentException($"No render binding was supplied for articulated part '{part.PartId}'.", nameof(bindings));

            // RenderSceneEntity validates resource/range/representation fields. The world matrix is
            // copied verbatim: applying LocalTransform here would double-compose the hierarchy.
            entities.Add(new RenderSceneEntity(
                binding.Entity,
                binding.SemanticRole,
                part.WorldTransform,
                binding.Geometry,
                binding.Material,
                binding.IndexCount,
                binding.FirstIndex,
                binding.BaseVertex,
                binding.Representation,
                binding.Instances,
                binding.InstanceCount,
                binding.FirstInstance,
                binding.PartId));
        }

        if (bindings.Count != partSnapshot.Length)
            throw new ArgumentException("Render bindings must match the articulated pose parts exactly; unused mappings are not accepted.", nameof(bindings));

        return new RenderSceneSnapshot(
            sourceId,
            sourceRevision,
            coordinateFrame,
            spatialUnit,
            entities,
            resources,
            sourceRevisionId);
    }

    /// <summary>Builds a frame while preserving source revision and host-supplied observer provenance.</summary>
    public static RenderFrame CreateFrame(
        RenderView view,
        string observerId,
        long observerRevision,
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        IEnumerable<ArticulatedPosePartSnapshot> parts,
        IReadOnlyDictionary<string, ArticulatedPoseRenderBinding> bindings,
        IEnumerable<RenderSceneResource> resources,
        string? sourceRevisionId = null)
    {
        var snapshot = CreateSnapshot(
            sourceId, sourceRevision, coordinateFrame, spatialUnit,
            parts, bindings, resources, sourceRevisionId);
        return snapshot.CreateFrame(view, observerId, observerRevision);
    }
}
