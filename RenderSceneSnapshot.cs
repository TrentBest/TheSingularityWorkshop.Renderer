using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>Classifies a resource referenced by an immutable scene snapshot.</summary>
public enum RenderSceneResourceKind
{
    /// <summary>Geometry data referenced by a scene entity.</summary>
    Geometry,
    /// <summary>Material data referenced by a scene entity.</summary>
    Material,
    /// <summary>Per-instance data referenced by an instanced scene entity.</summary>
    InstanceData
}

/// <summary>A source-owned resource identity and its kind at a specific source revision.</summary>
public readonly record struct RenderSceneResource
{
    /// <summary>Creates a resource catalog entry at the revision that produced the resource.</summary>
    /// <param name="id">Stable resource identifier.</param>
    /// <param name="kind">Resource category.</param>
    /// <param name="sourceRevision">Source revision that owns this resource.</param>
    public RenderSceneResource(RenderResourceId id, RenderSceneResourceKind kind, long sourceRevision)
    {
        if (!id.IsValid)
            throw new ArgumentException("A scene resource requires a valid resource identifier.", nameof(id));
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);

        Id = id;
        Kind = kind;
        SourceRevision = sourceRevision;
    }

    /// <summary>Gets the stable resource identifier.</summary>
    public RenderResourceId Id { get; }
    /// <summary>Gets the resource category.</summary>
    public RenderSceneResourceKind Kind { get; }
    /// <summary>Gets the source revision that owns this resource.</summary>
    public long SourceRevision { get; }
}

/// <summary>
/// One source-owned scene subject with stable identity, semantic role, transform, and
/// representation-specific resource references.
/// </summary>
public sealed record RenderSceneEntity
{
    /// <summary>Creates a scene entity projection with stable source identity and render resources.</summary>
    /// <param name="entity">Stable identity assigned by the authoritative source.</param>
    /// <param name="semanticRole">Source-defined semantic role for the entity.</param>
    /// <param name="worldTransform">World transform at the snapshot revision.</param>
    /// <param name="geometry">Geometry resource identifier.</param>
    /// <param name="material">Material resource identifier.</param>
    /// <param name="indexCount">Number of indices in the geometry range.</param>
    /// <param name="firstIndex">First index in the geometry range.</param>
    /// <param name="baseVertex">Base vertex offset for the geometry range.</param>
    /// <param name="representation">Representation selected for this entity.</param>
    /// <param name="instances">Optional instance-data resource identifier.</param>
    /// <param name="instanceCount">Number of instances represented by the range.</param>
    /// <param name="firstInstance">First instance in the instance-data range.</param>
    /// <param name="partId">Optional stable draw-part identity within the semantic entity.</param>
    public RenderSceneEntity(
        RenderEntityId entity,
        string semanticRole,
        Matrix4x4 worldTransform,
        RenderResourceId geometry,
        RenderResourceId material,
        int indexCount,
        int firstIndex,
        int baseVertex,
        RendererRepresentation representation,
        RenderResourceId instances = default,
        int instanceCount = 1,
        int firstInstance = 0,
        RenderEntityPartId partId = default)
    {
        if (!entity.IsValid)
            throw new ArgumentException("A scene entity requires a stable identity.", nameof(entity));
        ArgumentException.ThrowIfNullOrWhiteSpace(semanticRole);
        if (!RenderMatrixValidation.IsFinite(worldTransform))
            throw new ArgumentOutOfRangeException(nameof(worldTransform), "World transform components must be finite.");
        if (!geometry.IsValid)
            throw new ArgumentException("A valid geometry resource is required.", nameof(geometry));
        if (!material.IsValid)
            throw new ArgumentException("A valid material resource is required.", nameof(material));
        if (indexCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(indexCount));
        if (firstIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(firstIndex));
        if (!Enum.IsDefined(representation))
            throw new ArgumentOutOfRangeException(nameof(representation));
        if (instanceCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(instanceCount));
        if (firstInstance < 0)
            throw new ArgumentOutOfRangeException(nameof(firstInstance));
        if (!instances.IsValid && (instanceCount != 1 || firstInstance != 0))
            throw new ArgumentException("An instance-data resource is required for an instanced range.", nameof(instances));

        Entity = entity;
        SemanticRole = semanticRole;
        WorldTransform = worldTransform;
        Geometry = geometry;
        Material = material;
        IndexCount = indexCount;
        FirstIndex = firstIndex;
        BaseVertex = baseVertex;
        Representation = representation;
        Instances = instances;
        InstanceCount = instanceCount;
        FirstInstance = firstInstance;
        PartId = partId;
    }

    /// <summary>Gets the stable identity assigned by the authoritative source.</summary>
    public RenderEntityId Entity { get; }
    /// <summary>Gets the source-defined semantic role.</summary>
    public string SemanticRole { get; }
    /// <summary>Gets the world transform at the snapshot revision.</summary>
    public Matrix4x4 WorldTransform { get; }
    /// <summary>Gets the geometry resource identifier.</summary>
    public RenderResourceId Geometry { get; }
    /// <summary>Gets the material resource identifier.</summary>
    public RenderResourceId Material { get; }
    /// <summary>Gets the number of indices in the geometry range.</summary>
    public int IndexCount { get; }
    /// <summary>Gets the first index in the geometry range.</summary>
    public int FirstIndex { get; }
    /// <summary>Gets the base vertex offset for the geometry range.</summary>
    public int BaseVertex { get; }
    /// <summary>Gets the selected rendering representation.</summary>
    public RendererRepresentation Representation { get; }
    /// <summary>Gets the optional instance-data resource identifier.</summary>
    public RenderResourceId Instances { get; }
    /// <summary>Gets the number of instances represented by the range.</summary>
    public int InstanceCount { get; }
    /// <summary>Gets the first instance in the instance-data range.</summary>
    public int FirstInstance { get; }
    /// <summary>Gets the optional stable draw-part identity within the semantic entity.</summary>
    public RenderEntityPartId PartId { get; }
}

/// <summary>
/// Immutable source-owned scene projection. Renderer consumes this snapshot; it does not
/// own the authoritative world, mutate source entities, or assign their identities.
/// </summary>
public sealed class RenderSceneSnapshot
{
    private readonly IReadOnlyList<RenderSceneEntity> _entities;
    private readonly IReadOnlyList<RenderSceneResource> _resources;
    private readonly IReadOnlyList<RenderImageComposition> _imageCompositions;

    /// <summary>Creates an immutable scene projection from source-owned entities and resources.</summary>
    /// <param name="sourceId">Stable identifier for the authoritative source.</param>
    /// <param name="sourceRevision">Revision of the source represented by this snapshot.</param>
    /// <param name="coordinateFrame">Coordinate frame used by the world transforms.</param>
    /// <param name="spatialUnit">Spatial unit used by the world transforms.</param>
    /// <param name="entities">Scene entities included in the snapshot.</param>
    /// <param name="resources">Resource catalog entries referenced by the entities.</param>
    /// <param name="sourceRevisionId">Optional opaque source-native revision identity.</param>
    public RenderSceneSnapshot(
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        IEnumerable<RenderSceneEntity> entities,
        IEnumerable<RenderSceneResource> resources,
        string? sourceRevisionId = null)
        : this(sourceId, sourceRevision, coordinateFrame, spatialUnit, entities, resources,
            Array.Empty<RenderImageComposition>(), sourceRevisionId)
    {
    }

    /// <summary>Creates an immutable scene projection with geometry resources and retained-image references.</summary>
    /// <param name="sourceId">Stable identifier for the authoritative source.</param>
    /// <param name="sourceRevision">Revision of the scene source represented by this snapshot.</param>
    /// <param name="coordinateFrame">Coordinate frame used by the world transforms.</param>
    /// <param name="spatialUnit">Spatial unit used by the world transforms.</param>
    /// <param name="entities">Scene entities included in the snapshot.</param>
    /// <param name="resources">Geometry, material, and instance-data catalog entries.</param>
    /// <param name="imageCompositions">Retained-image references in back-to-front order; pixel payloads remain external.</param>
    /// <param name="sourceRevisionId">Optional opaque source-native revision identity.</param>
    public RenderSceneSnapshot(
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        IEnumerable<RenderSceneEntity> entities,
        IEnumerable<RenderSceneResource> resources,
        IEnumerable<RenderImageComposition> imageCompositions,
        string? sourceRevisionId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
        if (sourceRevisionId is not null && string.IsNullOrWhiteSpace(sourceRevisionId))
            throw new ArgumentException("A source revision identifier cannot be empty or whitespace.", nameof(sourceRevisionId));
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(imageCompositions);

        var entityValues = entities.ToArray();
        var resourceValues = resources.ToArray();
        if (entityValues.Any(entity => entity is null))
            throw new ArgumentException("A scene snapshot cannot contain a null entity.", nameof(entities));
        foreach (var entityGroup in entityValues.GroupBy(entity => entity.Entity))
        {
            var parts = entityGroup.ToArray();
            if (parts.Length <= 1)
                continue;

            if (parts.Any(part => !part.PartId.IsValid))
                throw new ArgumentException(
                    "A semantic entity with multiple draw parts requires an explicit part identity for every part.",
                    nameof(entities));
            if (parts.Select(part => part.PartId).Distinct().Count() != parts.Length)
                throw new ArgumentException(
                    "Draw-part identities must be unique within their semantic entity.",
                    nameof(entities));
        }
        if (resourceValues.Any(resource => !resource.Id.IsValid || !Enum.IsDefined(resource.Kind) ||
            resource.SourceRevision < 0 || resource.SourceRevision > sourceRevision))
            throw new ArgumentException("Every resource must be valid and cannot originate from a future source revision.", nameof(resources));

        var resourceKinds = new Dictionary<RenderResourceId, RenderSceneResourceKind>();
        foreach (var resource in resourceValues)
        {
            if (!resourceKinds.TryAdd(resource.Id, resource.Kind))
                throw new ArgumentException("Scene resource identifiers must be unique within a snapshot.", nameof(resources));
        }

        foreach (var entity in entityValues)
        {
            RequireResource(resourceKinds, entity.Geometry, RenderSceneResourceKind.Geometry, nameof(entities));
            RequireResource(resourceKinds, entity.Material, RenderSceneResourceKind.Material, nameof(entities));
            if (entity.Instances.IsValid)
                RequireResource(resourceKinds, entity.Instances, RenderSceneResourceKind.InstanceData, nameof(entities));
        }

        SourceId = sourceId;
        SourceRevision = sourceRevision;
        SourceRevisionId = sourceRevisionId;
        CoordinateFrame = coordinateFrame;
        SpatialUnit = spatialUnit;
        _entities = Array.AsReadOnly(entityValues);
        _resources = Array.AsReadOnly(resourceValues);
        _imageCompositions = RenderImageCompositionValidation.Snapshot(imageCompositions, nameof(imageCompositions));
    }

    /// <summary>Gets the stable identifier for the authoritative source.</summary>
    public string SourceId { get; }
    /// <summary>Gets the source revision represented by this snapshot.</summary>
    public long SourceRevision { get; }
    /// <summary>Gets the optional opaque source-owned revision token alongside the monotonic revision number.</summary>
    public string? SourceRevisionId { get; }
    /// <summary>Gets the coordinate frame used by entity transforms.</summary>
    public string CoordinateFrame { get; }
    /// <summary>Gets the spatial unit used by entity transforms.</summary>
    public string SpatialUnit { get; }
    /// <summary>Gets the immutable scene entities.</summary>
    public IReadOnlyList<RenderSceneEntity> Entities => _entities;
    /// <summary>Gets the immutable resource catalog.</summary>
    public IReadOnlyList<RenderSceneResource> Resources => _resources;
    /// <summary>Gets retained-image references in back-to-front order, separate from geometry resources.</summary>
    public IReadOnlyList<RenderImageComposition> ImageCompositions => _imageCompositions;

    /// <summary>Creates an immutable command frame carrying this snapshot's source provenance and image references.</summary>
    public RenderFrame CreateFrame(RenderView view) =>
        CreateFrameCore(view, observerId: null, observerRevision: 0);

    /// <summary>
    /// Creates a frame stamped with the source snapshot provenance and the host's authoritative observer revision.
    /// </summary>
    /// <remarks>Observer identity and revision are supplied by the host; this snapshot remains source-owned.</remarks>
    public RenderFrame CreateFrame(RenderView view, string observerId, long observerRevision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentOutOfRangeException.ThrowIfNegative(observerRevision);
        return CreateFrameCore(view, observerId, observerRevision);
    }

    private RenderFrame CreateFrameCore(RenderView view, string? observerId, long observerRevision)
    {
        var commands = new RenderDrawCommand[_entities.Count];
        for (var i = 0; i < _entities.Count; i++)
        {
            var entity = _entities[i];
            commands[i] = new RenderDrawCommand(
                entity.Geometry, entity.Material, entity.WorldTransform,
                entity.IndexCount, entity.FirstIndex, entity.BaseVertex,
                entity.Representation, entity.Instances, entity.InstanceCount,
                entity.FirstInstance, entity.Entity, entity.PartId);
        }

        return observerId is null
            ? new RenderFrame(view, commands, SourceId, SourceRevision, _imageCompositions, SourceRevisionId)
            : new RenderFrame(view, commands, SourceId, SourceRevision, _imageCompositions,
                observerId, observerRevision, SourceRevisionId);
    }

    /// <summary>
    /// Creates a frame stamped with the source snapshot provenance and the host's authoritative observer revision.
    /// </summary>
    /// <remarks>Observer identity and revision are supplied by the host; this snapshot remains source-owned.</remarks>
    public RenderFrame CreateFrame(RenderView view, string observerId, long observerRevision)
    {
        var frame = CreateFrame(view);
        return new RenderFrame(
            frame.View,
            frame.Commands,
            SourceId,
            SourceRevision,
            frame.ImageCompositions,
            observerId,
            observerRevision,
            SourceRevisionId);
    }

    private static void RequireResource(
        IReadOnlyDictionary<RenderResourceId, RenderSceneResourceKind> resources,
        RenderResourceId id,
        RenderSceneResourceKind expectedKind,
        string parameterName)
    {
        if (!resources.TryGetValue(id, out var actualKind) || actualKind != expectedKind)
            throw new ArgumentException(
                $"Resource '{id.Value}' must exist in the snapshot catalog as {expectedKind}.",
                parameterName);
    }
}
