using TheSingularityWorkshop.MicroBundleDomain;

namespace TheSingularityWorkshop.Renderer;

/// <summary>
/// Exposes the core Renderer as a MicroBundle capability.
/// </summary>
/// <remarks>
/// The Renderer package contains the rendering model and its MicroBundle adapter in the
/// same package deliberately. FSM_COS composes this capability; it does not need a direct
/// dependency on the Renderer package. Additional rendering capabilities can arrive as
/// separate MicroBundles without making the composition kernel aware of them.
/// </remarks>
#if WORKSHOP_USE_PORTABLE_MICROBUNDLE_DOMAIN
public sealed class RendererMicroBundle : IMicroBundleResolvedConfiguration, IPortableMicroBundle
#elif WORKSHOP_USE_REPOSITORY_SOURCES
public sealed class RendererMicroBundle : IMicroBundle, IMicroBundleResolvedConfiguration
#else
public sealed class RendererMicroBundle : IMicroBundle
#endif
{
    /// <summary>Stable provider ID retained for existing numeric MicroBundle consumers.</summary>
    public const string Ontology = "Renderer";

    /// <summary>Canonical portable ontology identity for repository-backed composition.</summary>
    public const string PortableOntology = "TheSingularityWorkshop.Renderer";

    /// <summary>Exact artifact version represented by this capability.</summary>
    public const string ArtifactVersion = "0.1.0-alpha.2";

    /// <summary>Stable identity of the core Renderer MicroBundle.</summary>
    public const ulong BundleId = 0x52454E4445520001UL;

    /// <summary>Creates the core Renderer MicroBundle.</summary>
    public RendererMicroBundle()
    {
        Descriptor = new MicroBundleDescriptor(
            BundleId,
            ArtifactVersion,
            providers: [new MicroBundleProvider(Ontology)]);

        Dependencies = Array.Empty<MicroBundleDependencyRequest>();
    }

    /// <summary>Describes the identity and provider surface exposed by this MicroBundle.</summary>
    public MicroBundleDescriptor Descriptor { get; }

    /// <summary>Gets the stable identity of this MicroBundle.</summary>
    public ulong Id => Descriptor.Id;

    /// <summary>Gets the MicroBundle dependencies required before loading.</summary>
    public IReadOnlyList<MicroBundleDependencyRequest> Dependencies { get; }

    /// <summary>Gets the runtime assembly identity supplied when the bundle is loaded.</summary>
    public ulong RuntimeId { get; private set; }

    /// <summary>Gets the opaque configuration supplied to this bundle by the composition host.</summary>
    public ReadOnlyMemory<byte> Configuration { get; private set; }

    /// <summary>Gets a value indicating whether the bundle has completed loading.</summary>
    public bool IsLoaded { get; private set; }

#if WORKSHOP_USE_PORTABLE_MICROBUNDLE_DOMAIN
    /// <inheritdoc />
    public PortableMicroBundleReference PortableIdentity { get; } =
        new(PortableOntology, ArtifactVersion);

    /// <inheritdoc />
    public IReadOnlyList<PortableMicroBundleDependency> PortableDependencies { get; } =
        Array.Empty<PortableMicroBundleDependency>();
#endif

    /// <inheritdoc />
    public void Load(IMicroBundleLoadContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        RuntimeId = context.RuntimeId;
        Configuration = context.TryGetConfiguration(BundleId, out var configuration)
            ? configuration
            : ReadOnlyMemory<byte>.Empty;
        IsLoaded = true;
    }

#if WORKSHOP_USE_REPOSITORY_SOURCES
    /// <summary>
    /// Exports the exact configuration bytes restored by Load for publish-resolved execution.
    /// </summary>
    public ReadOnlyMemory<byte> ExportResolvedConfiguration() => Configuration.ToArray();
#endif

    /// <inheritdoc />
    public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegative(roundIndex);
        return false;
    }
}
