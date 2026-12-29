using System.Numerics;

namespace TheSingularityWorkshop.Renderer;

/// <summary>Describes one platform-neutral draw operation produced by the Renderer.</summary>
public readonly record struct RenderDrawCommand
{
    /// <summary>Initializes a draw command.</summary>
    public RenderDrawCommand(
        RenderResourceId geometry,
        RenderResourceId material,
        Matrix4x4 worldTransform,
        int indexCount,
        int firstIndex,
        int baseVertex,
        RendererRepresentation representation,
        RenderResourceId instances = default,
        int instanceCount = 1,
        int firstInstance = 0,
        RenderEntityId entity = default,
        RenderEntityPartId partId = default,
        string? semanticRole = null)
    {
        if (!geometry.IsValid)
            throw new ArgumentException("A valid geometry resource is required.", nameof(geometry));
        if (semanticRole is not null && string.IsNullOrWhiteSpace(semanticRole))
            throw new ArgumentException("A semantic role cannot be empty or whitespace.", nameof(semanticRole));
        if (!material.IsValid)
            throw new ArgumentException("A valid material resource is required.", nameof(material));
        if (!RenderMatrixValidation.IsFinite(worldTransform))
            throw new ArgumentOutOfRangeException(nameof(worldTransform), "World transform components must be finite.");
        if (indexCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(indexCount));
        if (firstIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(firstIndex));
        if (!Enum.IsDefined(typeof(RendererRepresentation), representation))
            throw new ArgumentOutOfRangeException(nameof(representation));

        if (instanceCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(instanceCount));
        if (firstInstance < 0)
            throw new ArgumentOutOfRangeException(nameof(firstInstance));
        if (!instances.IsValid && (instanceCount != 1 || firstInstance != 0))
            throw new ArgumentException("An instance-data resource is required for an instanced range.", nameof(instances));

        Geometry = geometry;
        Material = material;
        WorldTransform = worldTransform;
        IndexCount = indexCount;
        FirstIndex = firstIndex;
        BaseVertex = baseVertex;
        Representation = representation;
        Instances = instances;
        InstanceCount = instanceCount;
        FirstInstance = firstInstance;
        Entity = entity;
        PartId = partId;
        SemanticRole = semanticRole;
    }

    /// <summary>Gets whether this value contains a valid resource, transform, range, and representation.</summary>
    /// <remarks>The default value of this struct is invalid because its geometry and material IDs are unassigned.</remarks>
    public bool IsValid =>
        Geometry.IsValid &&
        Material.IsValid &&
        RenderMatrixValidation.IsFinite(WorldTransform) &&
        IndexCount > 0 &&
        FirstIndex >= 0 &&
        Enum.IsDefined(typeof(RendererRepresentation), Representation) &&
        InstanceCount > 0 &&
        FirstInstance >= 0 &&
        (Instances.IsValid || (InstanceCount == 1 && FirstInstance == 0));

    /// <summary>Gets the geometry resource identifier.</summary>
    public RenderResourceId Geometry { get; }
    /// <summary>Gets the material resource identifier.</summary>
    public RenderResourceId Material { get; }
    /// <summary>Gets the world transform.</summary>
    public Matrix4x4 WorldTransform { get; }
    /// <summary>Gets the number of indices to draw.</summary>
    public int IndexCount { get; }
    /// <summary>Gets the first index in the geometry resource.</summary>
    public int FirstIndex { get; }
    /// <summary>Gets the base vertex offset.</summary>
    public int BaseVertex { get; }
    /// <summary>Gets the computational representation that produced this command.</summary>
    public RendererRepresentation Representation { get; }
    /// <summary>Gets the optional instance-data resource identifier; invalid means one non-instanced draw.</summary>
    public RenderResourceId Instances { get; }
    /// <summary>Gets the number of instances to draw.</summary>
    public int InstanceCount { get; }
    /// <summary>Gets the first instance in the instance-data resource.</summary>
    public int FirstInstance { get; }
    /// <summary>
    /// Gets the stable semantic subject represented by this command, or an invalid identifier
    /// when the producer has not assigned one. This is not a geometry/material resource ID.
    /// </summary>
    public RenderEntityId Entity { get; }
    /// <summary>Gets the optional stable draw-part identity within the semantic entity.</summary>
    /// <remarks>Required to distinguish commands when one semantic entity expands to multiple scene-snapshot parts.</remarks>
    public RenderEntityPartId PartId { get; }
    /// <summary>Gets the optional source-defined semantic role carried from a scene snapshot.</summary>
    /// <remarks>Null for legacy commands that were not created from a semantic scene projection.</remarks>
    public string? SemanticRole { get; }
}
