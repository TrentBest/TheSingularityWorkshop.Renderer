namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Supplies immutable, source-authored scene snapshots to a rendering host.
/// </summary>
/// <remarks>
/// Implementations retain ownership of their world, entity identities, resource identities,
/// and revision sequence. A returned snapshot is a detached immutable projection for one
/// source revision; the provider must not expose a mutable live-world view through it.
/// The host may discover this capability on a composed MicroBundle without requiring the
/// composition domain itself to depend on Renderer.
/// </remarks>
public interface IRenderSceneSnapshotSource
{
    /// <summary>
    /// Captures one immutable scene projection from the provider's current authoritative revision.
    /// </summary>
    /// <returns>A complete snapshot whose source identity and revision are assigned by the provider.</returns>
    RenderSceneSnapshot CaptureSnapshot();
}
