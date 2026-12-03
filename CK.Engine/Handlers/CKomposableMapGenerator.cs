using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using System;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// A core engine handler: the <see cref="ICKomposableMap"/> members of the generated <c>CK.StObj.GeneratedRootContext</c>
/// (an <see cref="IStObjMap"/>, created by the <see cref="LegacyBridge"/>: <see cref="LegacyAppCode.RootType"/>).
/// </summary>
[ReaDI]
sealed class CKomposableMapGenerator
{
    /// <summary>
    /// The <see cref="ICKomposableMap.CompiledConfiguration"/>: the values burnt by the App builder in the BinPath
    /// (<see cref="BinPathConfiguration.CompiledValues"/> and <see cref="BinPathConfiguration.CompiledLocks"/>) and by
    /// the handlers (see <see cref="CompiledConfigurationBuilder"/>), as literals. It closes the builder: it is called
    /// once every handler that takes it has been called.
    /// </summary>
    [ReaDI]
    public void GenerateCompiledConfiguration( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy, Closed<CompiledConfigurationBuilder> compiled )
    {
        // The purely unified group is not an App: it has no map.
        if( app.IsUnifiedPure ) return;
        var root = legacy.RootType;
        var configuration = compiled.Value;
        root.NewLine()
            .Append( "static readonly global::CK.Core.CompiledConfiguration _compiledConfiguration = " );
        if( configuration.Values.Count == 0 && configuration.Locks.Count == 0 )
        {
            root.Append( "global::CK.Core.CompiledConfiguration.Empty;" ).NewLine();
        }
        else
        {
            root.Append( "new global::CK.Core.CompiledConfiguration( new global::System.Collections.Generic.KeyValuePair<string, string>[] {" ).NewLine();
            foreach( var (path, value) in configuration.Values.OrderBy( kv => kv.Key, StringComparer.OrdinalIgnoreCase ) )
            {
                root.Append( "new( " ).AppendSourceString( path ).Append( ", " ).AppendSourceString( value ).Append( " )," ).NewLine();
            }
            root.Append( "}, new string[] {" );
            foreach( var l in configuration.Locks.Order( StringComparer.OrdinalIgnoreCase ) )
            {
                root.AppendSourceString( l ).Append( ", " );
            }
            root.Append( "} );" ).NewLine();
        }
        root.Append( "public global::CK.Core.CompiledConfiguration CompiledConfiguration => _compiledConfiguration;" ).NewLine();
        if( configuration.Values.Count > 0 )
        {
            monitor.Info( $"{configuration.Values.Count} configuration value(s) burnt: '{configuration.Values.Keys.Order( StringComparer.OrdinalIgnoreCase ).Concatenate( "', '" )}'." );
        }
    }

    /// <summary>
    /// The <see cref="ICKomposableMap.ConfigureHost"/>: the calls that the handlers added (see
    /// <see cref="HostConfigurationBuilder"/>), in their order, and the <see cref="ICKomposableMap.EnvironmentName"/>. It
    /// closes the builder: it is called once every handler that takes it has been called.
    /// </summary>
    [ReaDI]
    public void GenerateHostConfiguration( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy, Closed<HostConfigurationBuilder> host )
    {
        // The purely unified group is not an App: it has no map.
        if( app.IsUnifiedPure ) return;
        var root = legacy.RootType;
        var environmentName = host.Value.EnvironmentName;
        root.NewLine()
            .Append( "public string EnvironmentName => " );
        if( environmentName == null ) root.Append( "null;" );
        else root.AppendSourceString( environmentName ).Append( ";" );
        root.NewLine()
            .Append( "public void ConfigureHost( global::Microsoft.Extensions.Hosting.IHostApplicationBuilder builder )" ).NewLine()
            .Append( "{" ).NewLine();
        foreach( var m in host.Value.Calls )
        {
            root.Append( m.DeclaringType!.ToGlobalTypeName() ).Append( "." ).Append( m.Name ).Append( "( builder );" ).NewLine();
        }
        root.Append( "}" ).NewLine();
        if( host.Value.Calls.Count > 0 )
        {
            monitor.Info( $"Host configuration: '{host.Value.Calls.Select( m => $"{m.DeclaringType!.ToCSharpName()}.{m.Name}" ).Concatenate( "', '" )}'." );
        }
        if( environmentName != null )
        {
            monitor.Info( $"The environment of the host is '{environmentName}'." );
        }
    }
}
