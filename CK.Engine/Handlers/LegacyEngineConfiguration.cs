namespace CK.Setup;

/// <summary>
/// The builder of the configuration of the legacy engine, a product of <see cref="LegacyBridge.StartConfiguration"/> in the
/// <see cref="GenContext"/>. An action of the <see cref="GenContext"/> that takes it can add a legacy aspect configuration
/// (<see cref="EngineConfiguration.AddAspect(EngineAspectConfiguration)"/>): the legacy aspects are created and configured
/// when it is closed (see <see cref="LegacyAspects"/>), before the legacy engine collects the types.
/// </summary>
public sealed class LegacyEngineConfiguration
{
    internal LegacyEngineConfiguration( EngineConfiguration configuration )
    {
        Configuration = configuration;
    }

    /// <summary>
    /// Gets the configuration of the legacy engine: the configuration of the run.
    /// </summary>
    public EngineConfiguration Configuration { get; }
}
