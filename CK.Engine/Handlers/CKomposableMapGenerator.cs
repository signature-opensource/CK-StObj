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
    /// (<see cref="BinPathConfiguration.CompiledValues"/> and <see cref="BinPathConfiguration.CompiledLocks"/>), as
    /// literals.
    /// </summary>
    [ReaDI]
    public void GenerateCompiledConfiguration( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy )
    {
        // The purely unified group is not an App: it has no map.
        if( app.IsUnifiedPure ) return;
        var root = legacy.RootType;
        // The values burnt in the code are part of the key of a group: its BinPaths have the same ones.
        var configuration = app.Group.Configurations[0];
        root.NewLine()
            .Append( "static readonly global::CK.Core.CompiledConfiguration _compiledConfiguration = " );
        if( configuration.CompiledValues.Count == 0 && configuration.CompiledLocks.Count == 0 )
        {
            root.Append( "global::CK.Core.CompiledConfiguration.Empty;" ).NewLine();
        }
        else
        {
            root.Append( "new global::CK.Core.CompiledConfiguration( new global::System.Collections.Generic.KeyValuePair<string, string>[] {" ).NewLine();
            foreach( var (path, value) in configuration.CompiledValues.OrderBy( kv => kv.Key, StringComparer.OrdinalIgnoreCase ) )
            {
                root.Append( "new( " ).AppendSourceString( path ).Append( ", " ).AppendSourceString( value ).Append( " )," ).NewLine();
            }
            root.Append( "}, new string[] {" );
            foreach( var l in configuration.CompiledLocks.Order( StringComparer.OrdinalIgnoreCase ) )
            {
                root.AppendSourceString( l ).Append( ", " );
            }
            root.Append( "} );" ).NewLine();
        }
        root.Append( "public global::CK.Core.CompiledConfiguration CompiledConfiguration => _compiledConfiguration;" ).NewLine();
        if( configuration.CompiledValues.Count > 0 )
        {
            monitor.Info( $"{configuration.CompiledValues.Count} configuration value(s) burnt: '{configuration.CompiledValues.Keys.Order( StringComparer.OrdinalIgnoreCase ).Concatenate( "', '" )}'." );
        }
    }
}
