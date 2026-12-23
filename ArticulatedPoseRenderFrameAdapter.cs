using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// One engine-neutral articulated part projected by its source into Renderer-owned value types.
/// The source adapter copies the resolved world matrix; it must not reapply local transforms.
/// </summary>
public sealed record ArticulatedPosePartSnapshot
{
    /// <summary>Creates a projected part using its source-owned identity and resolved world transform.</summary>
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
/// Immutable articulated pose projection with independently sourced provenance.
/// The pose producer stamps the source identity/revision it evaluated against; Renderer
/// compares these values with the authoritative scene revision before creating a snapshot.
/// </summary>
public sealed class ArticulatedPoseSnapshot
{
    private readonly IReadOnlyList<ArticulatedPosePartSnapshot> _parts;

    /// <summary>Creates a pose snapshot bound to the source revision against which it was evaluated.</summary>
    public ArticulatedPoseSnapshot(
        string sourceId,
        long sourceRevision,
        IEnumerable<ArticulatedPosePartSnapshot> parts,
        string? sourceRevisionId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        if (sourceRevisionId is not null && string.IsNullOrWhiteSpace(sourceRevisionId))
            throw new ArgumentException("A source revision identifier cannot be empty or whitespace.", nameof(sourceRevisionId));
        ArgumentNullException.ThrowIfNull(parts);

        var snapshot = parts.ToArray();
        if (snapshot.Length == 0)
            throw new ArgumentException("At least one articulated pose part is required.", nameof(parts));
        if (snapshot.Any(part => part is null))
            throw new ArgumentException("Articulated pose parts cannot contain null entries.", nameof(parts));

        SourceId = sourceId;
        SourceRevision = sourceRevision;
        SourceRevisionId = sourceRevisionId;
        _parts = Array.AsReadOnly(snapshot);
    }

    /// <summary>Gets the source identity against which the pose was evaluated.</summary>
    public string SourceId { get; }

    /// <summary>Gets the numeric source revision against which the pose was evaluated.</summary>
    public long SourceRevision { get; }

    /// <summary>Gets the exact opaque source-native revision token, when supplied.</summary>
    public string? SourceRevisionId { get; }

    /// <summary>Gets the immutable ordered articulated part projection.</summary>
    public IReadOnlyList<ArticulatedPosePartSnapshot> Parts => _parts;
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
/// The caller (for example, Gestures) supplies the resolved pose and the revision against
/// which it was evaluated. Renderer remains independent of Gestures.
/// </summary>
public static class ArticulatedPoseRenderFrameAdapter
{
    /// <summary>
    /// Builds a source-revision-bound scene snapshot only when the pose provenance exactly
    /// matches the authoritative scene source identity, numeric revision, and opaque token.
    /// </summary>
    public static RenderSceneSnapshot CreateSnapshot(
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        ArticulatedPoseSnapshot pose,
        IReadOnlyDictionary<string, ArticulatedPoseRenderBinding> bindings,
        IEnumerable<RenderSceneResource> resources,
        string? sourceRevisionId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(resources);

        if (!StringComparer.Ordinal.Equals(pose.SourceId, sourceId))
            throw new ArgumentException("The articulated pose source identity does not match the authoritative scene source.", nameof(pose));
        if (pose.SourceRevision != sourceRevision)
            throw new ArgumentException("The articulated pose was evaluated against a different numeric source revision.", nameof(pose));
        if (!StringComparer.Ordinal.Equals(pose.SourceRevisionId, sourceRevisionId))
            throw new ArgumentException("The articulated pose opaque revision token does not match the authoritative scene revision token.", nameof(pose));

        var partSnapshot = pose.Parts;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var entities = new List<RenderSceneEntity>(partSnapshot.Count);
        foreach (var part in partSnapshot)
        {
            if (!seen.Add(part.PartId))
                throw new ArgumentException($"Duplicate articulated part identity '{part.PartId}'.", nameof(pose));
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

        if (bindings.Count != partSnapshot.Count)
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

    /// <summary>Builds a frame after validating pose/source coherence and preserving host observer provenance.</summary>
    public static RenderFrame CreateFrame(
        RenderView view,
        string observerId,
        long observerRevision,
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        ArticulatedPoseSnapshot pose,
        IReadOnlyDictionary<string, ArticulatedPoseRenderBinding> bindings,
        IEnumerable<RenderSceneResource> resources,
        string? sourceRevisionId = null)
    {
        var snapshot = CreateSnapshot(
            sourceId, sourceRevision, coordinateFrame, spatialUnit,
            pose, bindings, resources, sourceRevisionId);
        return snapshot.CreateFrame(view, observerId, observerRevision);
    }
}
