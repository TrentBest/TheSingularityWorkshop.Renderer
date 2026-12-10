namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Identifies one draw part belonging to a stable semantic render entity.
/// </summary>
/// <remarks>
/// A single semantic entity may require multiple ordered draw commands, for example when a
/// source mesh contains several material regions. Part identity distinguishes those commands
/// without manufacturing new semantic entity identities. Part IDs are scoped to their entity.
/// </remarks>
public readonly record struct RenderEntityPartId(ulong Value)
{
    /// <summary>Gets whether this part identifier is assigned; zero is reserved as invalid.</summary>
    public bool IsValid => Value != 0;

    /// <summary>Gets the invalid/unassigned part identifier.</summary>
    public static RenderEntityPartId Invalid => default;
}
