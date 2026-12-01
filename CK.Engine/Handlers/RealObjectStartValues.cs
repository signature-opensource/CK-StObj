using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// Gives the configurable real objects of an App (see <see cref="ConfigurableRealObjectAttribute"/>) their start values:
/// the generated code reads <c>"RealObjects:X"</c> in the configuration of the host and sets the properties of the
/// instance (the values that are not configured keep their initializer). The real objects are created before the host's
/// configuration exists: the values are applied when the services are configured, before any real object configures its
/// services (the first thing that the generated <c>RealObjectConfigureServices</c> does), when the host gives an
/// <c>IConfiguration</c> to its startup services. The reading is generated (<see cref="ConfigurationModelCodeWriter"/>):
/// no reflection at run time. The model is validated: an invalid configuration fails the configuration of the services.
/// </summary>
[ReaDI]
sealed class RealObjectStartValues
{
    const string _configureServices = "void RealObjectConfigureServices( in StObjContextRoot.ServiceRegister register )";

    /// <summary>
    /// Emits the reading of the start values of the configurable real objects of the App (the legacy engine generates the
    /// root type and the call of the real objects' <c>ConfigureServices</c>).
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="app">The App.</param>
    /// <param name="legacy">The code that the legacy engine generated for the App.</param>
    [ReaDI]
    public void Emit( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy )
    {
        if( app.IsUnifiedPure ) return;
        if( !ConfigurableRealObjects.TryCollect( monitor, app.Group.ConfiguredTypes.AllTypes.Select( t => t.Type ), out var realObjects )
            || realObjects.Count == 0 )
        {
            return;
        }
        var map = legacy.Group.EngineMap;
        var configure = legacy.RootType.FindFunction( _configureServices, analyzeHeader: true );
        if( map == null || configure == null )
        {
            monitor.Error( $"The legacy engine generated no '{_configureServices}' for the {app}: the start values of its configurable real objects can't be applied." );
            return;
        }
        app.Code.EnsureAssemblyReference( typeof( ConfigurationModelReader ),
                                          typeof( ImmutableConfigurationSection ),
                                          typeof( Microsoft.Extensions.Configuration.IConfiguration ),
                                          typeof( UserMessageCollector ),
                                          typeof( System.Collections.Immutable.ImmutableArray ) );
        var models = new ConfigurationModelCodeWriter( legacy.RootType );
        var apply = legacy.RootType.CreateFunction( "void ApplyRealObjectStartValues( in StObjContextRoot.ServiceRegister register )" );
        apply.Append( "if( register.StartupServices.GetService( typeof( global::Microsoft.Extensions.Configuration.IConfiguration ) ) is not global::Microsoft.Extensions.Configuration.IConfiguration configuration ) return;" ).NewLine()
             .Append( "var collector = new global::CK.Core.UserMessageCollector( new global::CK.Core.CurrentCultureInfo( new global::CK.Core.TranslationService(), global::CK.Core.NormalizedCultureInfo.CodeDefault ) );" ).NewLine();
        foreach( var r in realObjects )
        {
            var leaf = map.StObjs.ToLeaf( r.Type );
            if( leaf == null )
            {
                monitor.Error( $"The configurable {r} is not a real object of the {app}." );
                return;
            }
            var instance = $"(({r.Type.ToGlobalTypeName()})_stObjs[{leaf.IndexOrdered}].FinalImplementation.Implementation)";
            if( !models.TryGetDescriptionFor( monitor, r.Type, instance, out var description ) ) return;
            apply.Append( "global::CK.Core.ConfigurationModelReader.TryRead( " ).Append( description ).Append( "," ).NewLine()
                 .Append( "    new global::CK.Core.ImmutableConfigurationSection?[] { new global::CK.Core.ImmutableConfigurationSection( configuration.GetSection( " ).AppendSourceString( r.SectionPath ).Append( " ) ) }," ).NewLine()
                 .Append( "    " ).AppendSourceString( r.SectionPath ).Append( "," ).NewLine()
                 .Append( "    collector );" ).NewLine();
        }
        // An error of a reading is an error of the configuration of the services (AddStObjMap fails).
        apply.Append( "collector.DumpLogs( register.Monitor );" ).NewLine();
        configure.CreatePart( top: true ).Append( "ApplyRealObjectStartValues( in register );" ).NewLine();
        monitor.Info( $"The start values of {realObjects.Count} configurable real object(s) are read from the host's configuration: '{realObjects.Select( r => r.SectionPath ).Concatenate( "', '" )}'." );
    }
}
