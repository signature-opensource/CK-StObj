using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// Gives the configurable real objects and the configurable singletons of an App (see
/// <see cref="ConfigurableRealObjectAttribute"/> and <see cref="ConfigurableSingletonAttribute"/>) their start values:
/// the generated code reads the section of each one (the root key <c>"X"</c> of the configuration of the host: its
/// name) and sets its properties (the values that are not configured keep their initializer). A configurable real object
/// without its section keeps its values: it exists before its configuration, its required keys are required in a
/// section only.
/// <list type="bullet">
///   <item>
///   A configurable real object is created by the map before the host's configuration exists: its values are set on
///   its instance.
///   </item>
///   <item>
///   A configurable singleton is created here, by the generated code, and provided to the registration of the auto
///   services (the generated <c>EndpointHelper.ProvideInstance</c>): the containers never create it, whoever depends on
///   it receives it configured. The instance is the one of its most specialized type in the App.
///   </item>
/// </list>
/// The values are applied when the services are configured, before any real object configures its services and before
/// the auto services are registered (the first thing that the generated <c>RealObjectConfigureServices</c> does), from
/// the <c>IConfiguration</c> that the host gives to its startup services. The reading is generated
/// (<see cref="ConfigurationModelCodeWriter"/>): no reflection at run time. The models are validated: an invalid
/// configuration fails the configuration of the services.
/// </summary>
[ReaDI]
sealed class ConfigurableTypeStartValues
{
    const string _configureServices = "void RealObjectConfigureServices( in StObjContextRoot.ServiceRegister register )";

    /// <summary>
    /// Creates the writer of the configuration models of an App: one per App, shared by the handlers (two writers on the
    /// same host would give the same names to their classes). Its host is the generated root type of the App: the
    /// expressions that it returns are valid in the code of this type.
    /// </summary>
    /// <param name="app">The App.</param>
    /// <param name="legacy">The code that the legacy engine generated for the App.</param>
    /// <returns>The writer of the configuration models of the App.</returns>
    [ReaDI]
    public ConfigurationModelCodeWriter CreateConfigurationModels( AppGenContext app, LegacyAppCode legacy )
    {
        app.Code.EnsureAssemblyReference( typeof( ConfigurationModelReader ),
                                          typeof( ImmutableConfigurationSection ),
                                          typeof( Microsoft.Extensions.Configuration.IConfiguration ),
                                          typeof( UserMessageCollector ),
                                          typeof( System.Collections.Immutable.ImmutableArray ) );
        return new ConfigurationModelCodeWriter( legacy.RootType );
    }

    /// <summary>
    /// Emits the reading of the start values of the configurable real objects and singletons of the App (the legacy engine
    /// generates the root type, the call of the real objects' <c>ConfigureServices</c> and the registration of the auto
    /// services).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="app">The App.</param>
    /// <param name="legacy">The code that the legacy engine generated for the App.</param>
    /// <param name="models">The writer of the configuration models of the App.</param>
    [ReaDI]
    public void Emit( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy, ConfigurationModelCodeWriter models )
    {
        if( app.IsUnifiedPure ) return;
        if( !app.TryGetConfigurableTypes( monitor, out var all ) || all.Count == 0 ) return;
        var map = legacy.Group.EngineMap;
        var configure = legacy.RootType.FindFunction( _configureServices, analyzeHeader: true );
        if( map == null || configure == null )
        {
            monitor.Error( $"The legacy engine generated no '{_configureServices}' for the {app}: the start values of its configurable real objects and singletons can't be applied." );
            return;
        }
        // The root of the host's configuration seen as a section (an empty path): the section of each configurable type is
        // read below it, so that its lookups reach the root (the "Defaults" above it, the other root keys).
        legacy.RootType.CreateType( "sealed class ConfigurationRootSection_CK : global::Microsoft.Extensions.Configuration.IConfigurationSection" )
              .Append( "readonly global::Microsoft.Extensions.Configuration.IConfiguration _root;" ).NewLine()
              .Append( "public ConfigurationRootSection_CK( global::Microsoft.Extensions.Configuration.IConfiguration root ) => _root = root;" ).NewLine()
              .Append( "public string Key => string.Empty;" ).NewLine()
              .Append( "public string Path => string.Empty;" ).NewLine()
              .Append( "public string? Value { get => null; set => throw new global::System.NotSupportedException(); }" ).NewLine()
              .Append( "public string? this[string key] { get => _root[key]; set => throw new global::System.NotSupportedException(); }" ).NewLine()
              .Append( "public global::System.Collections.Generic.IEnumerable<global::Microsoft.Extensions.Configuration.IConfigurationSection> GetChildren() => _root.GetChildren();" ).NewLine()
              .Append( "public global::Microsoft.Extensions.Configuration.IConfigurationSection GetSection( string key ) => _root.GetSection( key );" ).NewLine()
              .Append( "public global::Microsoft.Extensions.Primitives.IChangeToken GetReloadToken() => _root.GetReloadToken();" ).NewLine();
        var apply = legacy.RootType.CreateFunction( "void ApplyConfigurableTypeStartValues( in StObjContextRoot.ServiceRegister register )" );
        apply.Append( "var configuration = register.StartupServices.GetService( typeof( global::Microsoft.Extensions.Configuration.IConfiguration ) ) as global::Microsoft.Extensions.Configuration.IConfiguration;" ).NewLine()
             .Append( "var root = configuration != null ? new global::CK.Core.ImmutableConfigurationSection( new ConfigurationRootSection_CK( configuration ) ) : null;" ).NewLine()
             .Append( "var collector = new global::CK.Core.UserMessageCollector( new global::CK.Core.CurrentCultureInfo( new global::CK.Core.TranslationService(), global::CK.Core.NormalizedCultureInfo.CodeDefault ) );" ).NewLine();
        foreach( var c in all )
        {
            if( c.Kind == ConfigurableTypeKind.RealObject )
            {
                var leaf = map.StObjs.ToLeaf( c.Type );
                if( leaf == null )
                {
                    monitor.Error( $"The configurable {c} is not a real object of the {app}." );
                    return;
                }
                var instance = $"(({c.Type.ToGlobalTypeName()})_stObjs[{leaf.IndexOrdered}].FinalImplementation.Implementation)";
                if( !models.TryGetDescriptionFor( monitor, c.Type, instance, out var description ) ) return;
                // The instance exists before its configuration: without its section (a host that doesn't configure it, a
                // test host that keeps the values of its setup) it keeps its values, and its required keys are not missing.
                apply.Append( "if( root?.TryGetSection( " ).AppendSourceString( c.Name ).Append( " ) is { } s" ).Append( leaf.IndexOrdered ).Append( " ) global::CK.Core.ConfigurationModelReader.TryRead( " ).Append( description ).Append( "," ).NewLine()
                     .Append( "    new global::CK.Core.ImmutableConfigurationSection?[] { s" ).Append( leaf.IndexOrdered ).Append( " }," ).NewLine()
                     .Append( "    " ).AppendSourceString( c.Name ).Append( "," ).NewLine()
                     .Append( "    collector );" ).NewLine();
            }
            else
            {
                if( !models.TryGetDescription( monitor, c.Type, out var description ) ) return;
                // The instance is created by the reading (with its defaults without configuration) and provided: the
                // automatic DI registers it for its class, its base classes and its interfaces resolve to it.
                apply.Append( "{" ).NewLine()
                     .Append( "    var o = global::CK.Core.ConfigurationModelReader.TryRead( " ).Append( description ).Append( "," ).NewLine()
                     .Append( "        new global::CK.Core.ImmutableConfigurationSection?[] { root?.GetSection( " ).AppendSourceString( c.Name ).Append( " ) }," ).NewLine()
                     .Append( "        " ).AppendSourceString( c.Name ).Append( "," ).NewLine()
                     .Append( "        collector );" ).NewLine()
                     .Append( "    if( o != null ) EndpointHelper.ProvideInstance( in register, typeof( " ).Append( c.Type.ToGlobalTypeName() ).Append( " ), o );" ).NewLine()
                     .Append( "}" ).NewLine();
            }
        }
        // An error of a reading is an error of the configuration of the services (AddStObjMap fails).
        apply.Append( "collector.DumpLogs( register.Monitor );" ).NewLine();
        configure.CreatePart( top: true ).Append( "ApplyConfigurableTypeStartValues( in register );" ).NewLine();
        monitor.Info( $"The start values of {all.Count} configurable real object(s) and singleton(s) are read from the host's configuration: '{all.Select( c => c.Name ).Concatenate( "', '" )}'." );
    }
}
