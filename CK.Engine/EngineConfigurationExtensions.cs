
using CK.Core;
using CK.Engine.ReaDI;
using CK.TypeCache;
using CK.TypeSet;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;

namespace CK.Setup;

/// <summary>
/// The CKomposable engine entry point.
/// </summary>
public static partial class CKEngine
{
    /// <summary>
    /// Runs this <see cref="EngineConfiguration"/>.
    /// This configuration is first normalized and should have no error: if <see cref="EngineConfiguration.NormalizeConfiguration(IActivityMonitor)"/>
    /// fails, a null result is returned, otherwise a non null result is always returned (<see cref="EngineResult.Status"/> may be <see cref="RunStatus.Failed"/>).
    /// </summary>
    /// <param name="configuration">This configuration.</param>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="assemblies">
    /// The result of a previous analysis of the assemblies of this configuration (the App builder computes the type sets
    /// of its Apps before running the engine): reused when the BinPaths didn't change.
    /// </param>
    /// <param name="appContextConfiguration">
    /// The configuration of the AppContext: the "ckonf.jsonc" of its Builder as the Builder read it
    /// (<see cref="AppContextConfiguration.Configuration"/>). The handlers read the configuration of the configurable
    /// real objects and singletons from it (see <see cref="GenContext.TryReadConfiguration{T}"/>,
    /// <see cref="AppGenContext.TryReadConfiguration{T}"/>).
    /// Null when there is none (a "CKSetup.xml", a test): the configurable types have their defaults.
    /// </param>
    /// <param name="developmentSecrets">
    /// The secrets of the development ("#Dev/Secrets.json", see <see cref="AppContextConfiguration.TryLoadDevSecrets"/>):
    /// the build-time reading of a configurable real object resolves the secrets that are not burnt with them (see
    /// <see cref="GenContext.TryReadBuildConfiguration{T}"/>). None by default.
    /// </param>
    /// <param name="isDeploymentBuild">
    /// Whether the run is the build of a deployment (see <see cref="GenContext.IsDeploymentBuild"/>): it never reads a
    /// secret that is not burnt.
    /// </param>
    /// <returns>A <see cref="EngineResult"/> or null if this configuration is invalid.</returns>
    public static async Task<EngineResult?> RunAsync( this EngineConfiguration configuration,
                                                      IActivityMonitor monitor,
                                                      AssemblyCache.Result? assemblies = null,
                                                      IConfiguration? appContextConfiguration = null,
                                                      IReadOnlyDictionary<string, string>? developmentSecrets = null,
                                                      bool isDeploymentBuild = false )
    {
        var typeGroups = BinPathTypeGroup.Run( monitor, configuration, assemblies );
        if( typeGroups == null )
        {
            return null;
        }
        var groups = typeGroups.Groups.Select( tG => new BinPathGroup( tG ) ).ToImmutableArray();
        bool success = typeGroups.Success
                       && CheckRequiredEngines( monitor, typeGroups.AssemblyCache )
                       && await RunAsync( monitor, configuration, typeGroups.Groups, groups, appContextConfiguration, developmentSecrets, isDeploymentBuild ).ConfigureAwait( false );
        return new EngineResult( success ? RunStatus.Succeed : RunStatus.Failed, configuration, groups );
    }

    static async Task<bool> RunAsync( IActivityMonitor monitor,
                                      EngineConfiguration configuration,
                                      IReadOnlyList<BinPathTypeGroup> typeGroups,
                                      ImmutableArray<BinPathGroup> groups,
                                      IConfiguration? appContextConfiguration,
                                      IReadOnlyDictionary<string, string>? developmentSecrets,
                                      bool isDeploymentBuild )
    {
        // One App context per group: the first group is the unified one. Each App finds its section in the configuration
        // of the AppContext.
        var gen = new GenContext( typeGroups, appContextConfiguration, developmentSecrets, isDeploymentBuild );
        // Temporary use of the good old StObjEngine.
        using var bridge = new LegacyBridge( monitor, configuration, gen );
        for( int i = 0; i < groups.Length; i++ )
        {
            groups[i]._runningGroup = bridge.Engine.Groups[i];
        }
        using( monitor.OpenInfo( "Running Engine." ) )
        {
            // The implementations of the engine attributes of the types of the Apps are handlers too.
            var readi = new ReaDIEngine( typeGroups[0].TypeCache,
                                         gen,
                                         new object[] { bridge, new EngineCoreHandler(), new CoreHandler( groups ), new PocoTypeSystemHandler(), new CKomposableMapGenerator(), new ConfigurableTypeStartValues() },
                                         gen.Apps.SelectMany( a => a.Group.ConfiguredTypes.AllTypes ) )
            {
                // Its checks scan the handler classes only: always on for now.
                DebugMode = true
            };
            return await readi.RunAsync( monitor ).ConfigureAwait( false );
        }
    }

    /// <summary>
    /// Checks that the engines that the models require (their <see cref="RequiredEngineAttribute"/>, and the ones that
    /// these engines require) can be loaded: the missing ones are reported together, before the run.
    /// </summary>
    /// <param name="monitor">The monitor to use.</param>
    /// <param name="assemblies">The analyzed assemblies.</param>
    /// <returns>True when every required engine can be loaded.</returns>
    public static bool CheckRequiredEngines( IActivityMonitor monitor, AssemblyCache assemblies )
    {
        // The required engine name -> the assemblies that require it.
        var required = new Dictionary<string, List<string>>( StringComparer.OrdinalIgnoreCase );
        foreach( var a in assemblies.Assemblies.Values.Distinct() )
        {
            if( !a.Kind.IsModelOrDefiner() ) continue;
            foreach( var (name, _) in a.RequiredEngines ) Add( required, name, a.Name );
        }
        var missing = new List<string>();
        var done = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        var todo = new Queue<string>( required.Keys );
        while( todo.TryDequeue( out var name ) )
        {
            if( !done.Add( name ) ) continue;
            Assembly engine;
            try
            {
                engine = AssemblyLoadContext.Default.LoadFromAssemblyName( new AssemblyName( name ) );
            }
            catch( FileNotFoundException )
            {
                missing.Add( name );
                continue;
            }
            // An engine can require other engines.
            foreach( var d in engine.GetCustomAttributesData() )
            {
                if( d.AttributeType.Name == nameof( RequiredEngineAttribute )
                    && d.ConstructorArguments.Count >= 1
                    && d.ConstructorArguments[0].Value is string sub )
                {
                    Add( required, sub, name );
                    todo.Enqueue( sub );
                }
            }
        }
        if( missing.Count == 0 ) return true;
        monitor.Error( $"The models require {missing.Count} engine(s) that can't be loaded: the builder (or the test project) must reference them:{Environment.NewLine}"
                       + missing.Order( StringComparer.OrdinalIgnoreCase )
                                .Select( m => $"- '{m}', required by '{required[m].Concatenate( "', '" )}'." )
                                .Concatenate( Environment.NewLine ) );
        return false;

        static void Add( Dictionary<string, List<string>> required, string name, string by )
        {
            if( !required.TryGetValue( name, out var l ) ) required.Add( name, l = new List<string>() );
            if( !l.Contains( by, StringComparer.OrdinalIgnoreCase ) ) l.Add( by );
        }
    }
}
