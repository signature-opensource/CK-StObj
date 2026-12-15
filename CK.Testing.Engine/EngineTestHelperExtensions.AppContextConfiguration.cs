using CK.Core;
using CK.Setup;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace CK.Testing;

public static partial class EngineTestHelperExtensions
{
    static readonly ConditionalWeakTable<EngineConfiguration, JsonObject> _appContextConfigurations = new();

    /// <summary>
    /// Gets the configuration of the AppContext of a test run of this engine configuration: what the "ckonf.jsonc" of the
    /// Builder of a solution gives to the engine. Its root keys are the sections of the configurable real objects
    /// (<c>"SqlServer"</c>...) and the <c>"App"</c>. It is created empty on the first call; a test configures it before the
    /// run, <see cref="RunAsync(EngineConfiguration)"/> gives it to the engine and <see cref="SharedEngine.ResetAsync(EngineConfiguration?)"/>
    /// keeps it with the configuration that it copies.
    /// <para>
    /// The engine configuration (the BinPaths, the aspects) and the configuration of the AppContext are distinct: the second
    /// one is the Unified Configuration, the first one will retire with the legacy engine.
    /// </para>
    /// </summary>
    /// <param name="configuration">This engine configuration.</param>
    /// <returns>The configuration of the AppContext, that the test can change until the run.</returns>
    public static JsonObject EnsureAppContextConfiguration( this EngineConfiguration configuration )
    {
        return _appContextConfigurations.GetValue( configuration, _ => new JsonObject() );
    }

    /// <summary>
    /// Gets the configuration of the AppContext of the run, null when the test configured none.
    /// </summary>
    static ImmutableConfigurationSection? GetAppContextConfiguration( EngineConfiguration configuration )
    {
        return _appContextConfigurations.TryGetValue( configuration, out var o )
                ? ImmutableConfigurationSection.CreateFromJson( "ckonf", o.ToJsonString() )
                : null;
    }

    /// <summary>
    /// Copies the configuration of the AppContext of a configuration (if any) to its clone.
    /// </summary>
    internal static void CopyAppContextConfiguration( EngineConfiguration source, EngineConfiguration clone )
    {
        if( _appContextConfigurations.TryGetValue( source, out var o ) )
        {
            _appContextConfigurations.AddOrUpdate( clone, (JsonObject)o.DeepClone() );
        }
    }
}
