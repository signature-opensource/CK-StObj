using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using System;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// The handler that runs the phases of the legacy <see cref="StObjEngine"/>.
/// </summary>
[ReaDI]
sealed class LegacyBridge : IDisposable
{
    readonly StObjEngine _engine;
    readonly EngineConfiguration _configuration;
    bool _collected;

    internal LegacyBridge( IActivityMonitor monitor, EngineConfiguration configuration, GenContext gen )
    {
        _configuration = configuration;
        _engine = new StObjEngine( monitor,
                                   configuration,
                                   gen.Apps.Select( a => a.Group ).ToArray(),
                                   gen.Apps.Select( a => a.Code ).ToArray() );
    }

    internal StObjEngine Engine => _engine;

    /// <summary>
    /// Opens the configuration of the legacy engine: the actions of the <see cref="GenContext"/> that take it can add
    /// their legacy aspect configurations.
    /// </summary>
    [ReaDI]
    public LegacyEngineConfiguration StartConfiguration( GenContext gen ) => new LegacyEngineConfiguration( _configuration );

    /// <summary>
    /// Creates and configures the legacy aspects once every action that takes the <see cref="LegacyEngineConfiguration"/>
    /// has been called.
    /// </summary>
    [ReaDI]
    public LegacyAspects CreateAspects( IActivityMonitor monitor, GenContext gen, Closed<LegacyEngineConfiguration> configuration )
    {
        if( !_engine.Initialize() )
        {
            monitor.Error( "The legacy engine failed to create and configure its aspects." );
        }
        // On error, the action has failed and this product doesn't exist.
        return new LegacyAspects();
    }

    /// <summary>
    /// Collects the types of all the Apps and runs the aspects (the database setup).
    /// </summary>
    [ReaDI]
    public LegacyCollect Collect( IActivityMonitor monitor, GenContext gen, LegacyAspects aspects )
    {
        // Set before the collect: a failed collect is still terminated (see the OnError<GenContext> action).
        _collected = true;
        if( !_engine.Collect() || !_engine.RunAspects() )
        {
            monitor.Error( "The legacy engine failed to collect the types or to run its aspects." );
        }
        // On error, the action has failed and this product doesn't exist.
        return new LegacyCollect();
    }

    /// <summary>
    /// Returns the Poco type system builder of the App: the legacy collect has initialized it (the Poco families) and
    /// emitted the Poco stubs. The actions that take it register their types, then the <see cref="PocoTypeSystemHandler"/>
    /// locks it.
    /// </summary>
    [ReaDI]
    public PocoTypeSystemBuilder? GetPocoTypeSystemBuilder( IActivityMonitor monitor, AppGenContext app, GenContext gen, LegacyCollect collected )
    {
        int groupIndex = gen.Apps.IndexOf( app );
        if( _engine.Groups[groupIndex].PocoTypeSystemBuilder is not PocoTypeSystemBuilder builder )
        {
            monitor.Error( $"The legacy engine has no Poco type system builder for the {app}." );
            return null;
        }
        return builder;
    }

    /// <summary>
    /// Returns the legacy map of the App and the stubs of its Poco families (temporary, see <see cref="LegacyEngineMap"/>).
    /// </summary>
    [ReaDI]
    public LegacyEngineMap? GetEngineMap( IActivityMonitor monitor, AppGenContext app, GenContext gen, LegacyCollect collected )
    {
        int groupIndex = gen.Apps.IndexOf( app );
        if( _engine.Groups[groupIndex].EngineMap is not IStObjEngineMap map
            || _engine.GetServices( groupIndex ).GetService( typeof( PocoStubs ) ) is not PocoStubs stubs )
        {
            monitor.Error( $"The legacy engine has no map for the {app}." );
            return null;
        }
        return new LegacyEngineMap( map, stubs );
    }

    /// <summary>
    /// Creates the services of the legacy code generation of the App: the actions that take it add theirs, then
    /// <see cref="GenerateCode"/> closes it.
    /// </summary>
    [ReaDI]
    public LegacyServices CreateServices( AppGenContext app ) => new LegacyServices();

    /// <summary>
    /// The locked Poco type system is available to the legacy code generators of the App.
    /// </summary>
    [ReaDI]
    public void AddPocoTypeSystem( AppGenContext app, IPocoTypeSystem pocoTypeSystem, LegacyServices services ) => services.Add( pocoTypeSystem );

    /// <summary>
    /// Generates the code of the legacy engine in the App's workspace (the <c>CK.StObj.GeneratedRootContext</c> among others).
    /// The <see cref="LegacyServices"/> of the App (the locked Poco type system among others) are available to the legacy
    /// code generators in the service container of the App.
    /// </summary>
    [ReaDI]
    public LegacyAppCode? GenerateCode( IActivityMonitor monitor, AppGenContext app, GenContext gen, LegacyCollect collected, Closed<LegacyServices> services )
    {
        int groupIndex = gen.Apps.IndexOf( app );
        services.Value.AddTo( _engine.GetServices( groupIndex ) );
        if( !_engine.GenerateCode( groupIndex ) )
        {
            monitor.Error( $"The legacy engine failed to generate the code of the {app}." );
            return null;
        }
        var root = app.Code.Global.FindOrCreateNamespace( "CK.StObj" ).FindRequiredType( monitor, StObjContextRoot.RootContextTypeName );
        return root != null ? new LegacyAppCode( _engine, groupIndex, root ) : null;
    }

    /// <summary>
    /// Updates the artifacts of the similar BinPaths, runs the post code aspects and terminates the legacy engine.
    /// </summary>
    [ReaDI]
    public void Terminate( IActivityMonitor monitor, Ending<GenContext> gen )
    {
        bool success = _engine.UpdateGeneratedArtifacts();
        if( success ) success = _engine.RunPostCodeAspects();
        if( !_engine.Terminate( success ) )
        {
            monitor.Error( "The legacy engine failed to terminate." );
        }
    }

    /// <summary>
    /// Updates the artifacts of the similar BinPaths (as the legacy engine always did) and terminates the legacy engine.
    /// Nothing is done if the collect has not started.
    /// </summary>
    [ReaDI]
    public void Terminate( IActivityMonitor monitor, OnError<GenContext> gen )
    {
        if( _collected )
        {
            _engine.UpdateGeneratedArtifacts();
            _engine.Terminate( false );
        }
    }

    /// <summary>
    /// Disposes the legacy engine (its disposable aspects).
    /// </summary>
    public void Dispose() => _engine.Dispose();
}
