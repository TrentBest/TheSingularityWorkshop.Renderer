using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>Classifies a resource referenced by an immutable scene snapshot.</summary>
public enum RenderSceneResourceKind
{
    Geometry,
    Material,
    InstanceData
}

/// <summary>A source-owned resource identity and its kind at a specific source revision.</summary>
public readonly record struct RenderSceneResource
{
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

    public RenderResourceId Id { get; }
    public RenderSceneResourceKind Kind { get; }
    public long SourceRevision { get; }
}

/// <summary>
/// One source-owned scene subject with stable identity, semantic role, transform, and
/// representation-specific resource references.
/// </summary>
public sealed record RenderSceneEntity
{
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
        int firstInstance = 0)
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
    }

    public RenderEntityId Entity { get; }
    public string SemanticRole { get; }
    public Matrix4x4 WorldTransform { get; }
    public RenderResourceId Geometry { get; }
    public RenderResourceId Material { get; }
    public int IndexCount { get; }
    public int FirstIndex { get; }
    public int BaseVertex { get; }
    public RendererRepresentation Representation { get; }
    public RenderResourceId Instances { get; }
    public int InstanceCount { get; }
    public int FirstInstance { get; }
}

/// <summary>
/// Immutable source-owned scene projection. Renderer consumes this snapshot; it does not
/// own the authoritative world, mutate source entities, or assign their identities.
/// </summary>
public sealed class RenderSceneSnapshot
{
    private readonly IReadOnlyList<RenderSceneEntity> _entities;
    private readonly IReadOnlyList<RenderSceneResource> _resources;
    private readonly Dictionary<RenderResourceId, RenderSceneResourceKind> _resourceKinds;

    public RenderSceneSnapshot(
        string sourceId,
        long sourceRevision,
        string coordinateFrame,
        string spatialUnit,
        IEnumerable<RenderSceneEntity> entities,
        IEnumerable<RenderSceneResource> resources)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(resources);

        var entityValues = entities.ToArray();
        var resourceValues = resources.ToArray();
        if (entityValues.Any(entity => entity is null))
            throw new ArgumentException("A scene snapshot cannot contain a null entity.", nameof(entities));
        if (entityValues.Select(entity => entity.Entity).Distinct().Count() != entityValues.Length)
            throw new ArgumentException("Scene entity identities must be unique within a snapshot.", nameof(entities));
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
        CoordinateFrame = coordinateFrame;
        SpatialUnit = spatialUnit;
        _entities = Array.AsReadOnly(entityValues);
        _resources = Array.AsReadOnly(resourceValues);
        _resourceKinds = resourceKinds;
    }

    public string SourceId { get; }
    public long SourceRevision { get; }
    public string CoordinateFrame { get; }
    public string SpatialUnit { get; }
    public IReadOnlyList<RenderSceneEntity> Entities => _entities;
    public IReadOnlyList<RenderSceneResource> Resources => _resources;

    /// <summary>Creates an immutable command frame carrying this snapshot's source provenance.</summary>
    public RenderFrame CreateFrame(RenderView view)
    {
        var commands = new RenderDrawCommand[_entities.Count];
        for (var i = 0; i < _entities.Count; i++)
        {
            var entity = _entities[i];
            commands[i] = new RenderDrawCommand(
                entity.Geometry, entity.Material, entity.WorldTransform,
                entity.IndexCount, entity.FirstIndex, entity.BaseVertex,
                entity.Representation, entity.Instances, entity.InstanceCount,
                entity.FirstInstance, entity.Entity);
        }

        return new RenderFrame(view, commands, SourceId, SourceRevision);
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
