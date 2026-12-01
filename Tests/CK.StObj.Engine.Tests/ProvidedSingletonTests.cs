using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.Testing;
using CK.TypeCache;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests;

/// <summary>
/// Stands for the engine side of a configurable singleton (a singleton auto service that is its own configuration
/// model): the generated code creates the instance of the decorated type, sets its start values from the section of the
/// host's configuration and provides it to the registration of the auto services.
/// </summary>
[AttributeUsage( AttributeTargets.Class, Inherited = false )]
public sealed class ProvidedSingletonAttribute : EngineAttribute
{
    public ProvidedSingletonAttribute( string section )
        : base( "CK.StObj.Engine.Tests.ProvidedSingletonAttributeImpl, CK.StObj.Engine.Tests" )
    {
        Section = section;
    }

    public string Section { get; }
}

/// <summary>
/// Emits, at the top of the generated <c>RealObjectConfigureServices</c> (before any real object configures its services
/// and before the automatic DI registers its services), the creation of the instance by the generated description of its
/// model, the reading of its start values and the call to the generated <c>EndpointHelper.ProvideInstance</c>: the
/// automatic DI registers this instance for the class instead of letting the container create one. The instance is the
/// one of the most specialized type of the App (the only leaf class derived from the decorated one): the automatic DI
/// maps its base classes and its interfaces to it.
/// </summary>
[ReaDI]
public sealed class ProvidedSingletonAttributeImpl : EngineAttributeImpl<ICachedType, ProvidedSingletonAttribute>
{
    const string _configureServices = "void RealObjectConfigureServices( in StObjContextRoot.ServiceRegister register )";

    [ReaDI]
    public void Emit( IActivityMonitor monitor, AppGenContext app, LegacyAppCode legacy )
    {
        if( app.IsUnifiedPure ) return;
        var configure = legacy.RootType.FindFunction( _configureServices, analyzeHeader: true );
        if( configure == null )
        {
            monitor.Error( $"The legacy engine generated no '{_configureServices}' for the {app}." );
            return;
        }
        // One host type and one writer per App: the classes of the models are nested in the host (the ones of the
        // configurable real objects are in the root type) and named after their index in the writer.
        if( !app.Memory.TryGetValue( typeof( ProvidedSingletonAttributeImpl ), out var o ) )
        {
            var hostType = legacy.RootType.CreateType( "static class ProvidedSingletons" );
            app.Memory.Add( typeof( ProvidedSingletonAttributeImpl ), o = (hostType, new ConfigurationModelCodeWriter( hostType )) );
            app.Code.EnsureAssemblyReference( typeof( ConfigurationModelReader ),
                                              typeof( ImmutableConfigurationSection ),
                                              typeof( IConfiguration ),
                                              typeof( UserMessageCollector ),
                                              typeof( System.Collections.Immutable.ImmutableArray ) );
        }
        var (host, writer) = ((ITypeScope, ConfigurationModelCodeWriter))o;
        // The most specialized type of the App: the only leaf class derived from the decorated one.
        var decorated = DecoratedItem.Type;
        var derived = app.Group.ConfiguredTypes.AllTypes.Select( t => t.Type ).Where( t => t.IsClass && decorated.IsAssignableFrom( t ) ).ToList();
        var leaves = derived.Where( t => !derived.Any( other => other != t && t.IsAssignableFrom( other ) ) ).ToList();
        if( leaves.Count != 1 )
        {
            monitor.Error( $"The provided singleton '{Attribute.Section}' has {leaves.Count} most specialized types in the {app}." );
            return;
        }
        var type = leaves[0];
        if( !writer.TryGetDescription( monitor, type, out var description ) ) return;
        var provide = host.CreateFunction( $"internal static void Provide{Attribute.Section}( in StObjContextRoot.ServiceRegister register )" );
        provide.Append( "var configuration = register.StartupServices.GetService( typeof( global::Microsoft.Extensions.Configuration.IConfiguration ) ) as global::Microsoft.Extensions.Configuration.IConfiguration;" ).NewLine()
               .Append( "var collector = new global::CK.Core.UserMessageCollector( new global::CK.Core.CurrentCultureInfo( new global::CK.Core.TranslationService(), global::CK.Core.NormalizedCultureInfo.CodeDefault ) );" ).NewLine()
               .Append( "var o = global::CK.Core.ConfigurationModelReader.TryRead( " ).Append( description ).Append( "," ).NewLine()
               .Append( "    new global::CK.Core.ImmutableConfigurationSection?[] { configuration != null ? new global::CK.Core.ImmutableConfigurationSection( configuration.GetSection( " ).AppendSourceString( Attribute.Section ).Append( " ) ) : null }," ).NewLine()
               .Append( "    " ).AppendSourceString( Attribute.Section ).Append( "," ).NewLine()
               .Append( "    collector );" ).NewLine()
               // An error of the reading is an error of the configuration of the services (AddStObjMap fails).
               .Append( "collector.DumpLogs( register.Monitor );" ).NewLine()
               .Append( "if( o == null ) return;" ).NewLine()
               .Append( "EndpointHelper.ProvideInstance( in register, typeof( " ).Append( type.ToGlobalTypeName() ).Append( " ), o );" ).NewLine();
        configure.CreatePart( top: true ).Append( "ProvidedSingletons.Provide" ).Append( Attribute.Section ).Append( "( in register );" ).NewLine();
    }
}

/// <summary>
/// The feasibility check of the configurable singletons: a singleton auto service that is its own configuration model
/// (a dependency-free configuration object) is created and configured by the generated code of an engine handler, that
/// provides its instance to the automatic DI before anyone gets it: a singleton that depends on it receives it
/// configured in its constructor, in the global container and in an endpoint container.
/// </summary>
[TestFixture]
public class ProvidedSingletonTests
{
    // Stands for the contract of a configurable singleton: a singleton auto service that is its own configuration
    // model. A definer: the interface itself is not a service (two configurable singletons don't share a mapping).
    [CKTypeDefiner]
    public interface ITestConfigurableSingleton : ISingletonAutoService, IConfigurationModel
    {
    }

    [ProvidedSingleton( "TestSettings" )]
    public sealed class Settings : ITestConfigurableSingleton
    {
        public string Name { get; init; } = "Default";

        public int Count { get; init; } = 1;

        public void Validate( IConfigurationValidationContext context )
        {
            if( Count <= 0 ) context.Error( $"'{context.Path}:Count' must be positive." );
        }
    }

    // The behavior is in what depends on the configuration object: a true initialization in its constructor.
    public sealed class Worker : ISingletonAutoService
    {
        public Worker( Settings settings )
        {
            Settings = settings;
            NameSeen = settings.Name;
        }

        public Settings Settings { get; }

        public string NameSeen { get; }
    }

    // A provided singleton that a package specializes: the App holds one instance, of its most specialized type.
    [ProvidedSingleton( "TestBase" )]
    public class BaseSettings : ITestConfigurableSingleton
    {
        public string Name { get; init; } = "Base";
    }

    public sealed class SpecializedSettings : BaseSettings
    {
        public int Extra { get; init; } = 42;
    }

    public sealed class BaseSettingsUser : ISingletonAutoService
    {
        public BaseSettingsUser( BaseSettings settings )
        {
            Settings = settings;
        }

        public BaseSettings Settings { get; }
    }

    [DIContainerDefinition( DIContainerKind.Endpoint )]
    public abstract class SideDIContainerDefinition : DIContainerDefinition<SideDIContainerDefinition.Data>
    {
        public sealed class Data : IScopedData
        {
        }

        public override void ConfigureContainerServices( IServiceCollection services,
                                                        Func<IServiceProvider, Data> scopeData,
                                                        IServiceProviderIsService globalServiceExists )
        {
            services.AddScoped<IActivityMonitor, ActivityMonitor>();
            services.AddScoped( sp => sp.GetRequiredService<IActivityMonitor>().ParallelLogger );
        }
    }

    static SimpleServiceContainer Startup( Dictionary<string, string?> values )
    {
        var startup = new SimpleServiceContainer();
        startup.Add( typeof( IConfiguration ), new ConfigurationBuilder().AddInMemoryCollection( values ).Build() );
        return startup;
    }

    [Test]
    public async Task a_provided_singleton_is_configured_before_a_dependent_singleton_gets_it_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( Settings ), typeof( Worker ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices( startupServices: Startup( new Dictionary<string, string?> { ["TestSettings:Name"] = "Configured" } ) );
        var settings = services.Services.GetRequiredService<Settings>();
        settings.Name.ShouldBe( "Configured" );
        settings.Count.ShouldBe( 1, "Not configured: the initializer." );
        var worker = services.Services.GetRequiredService<Worker>();
        worker.Settings.ShouldBeSameAs( settings );
        worker.NameSeen.ShouldBe( "Configured", "Configured before the constructor of what depends on it." );
    }

    [Test]
    public async Task a_provided_singleton_without_configuration_has_its_defaults_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( Settings ), typeof( Worker ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices();
        services.Services.GetRequiredService<Worker>().NameSeen.ShouldBe( "Default" );
    }

    [Test]
    public async Task a_provided_singleton_is_the_same_instance_in_an_endpoint_container_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( Settings ), typeof( Worker ), typeof( SideDIContainerDefinition ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices( startupServices: Startup( new Dictionary<string, string?> { ["TestSettings:Name"] = "Configured" } ) );
        var settings = services.Services.GetRequiredService<Settings>();
        var worker = services.Services.GetRequiredService<Worker>();
        var side = services.Services.GetRequiredService<IDIContainer<SideDIContainerDefinition.Data>>().GetContainer();
        side.GetRequiredService<Settings>().ShouldBeSameAs( settings );
        side.GetRequiredService<Worker>().ShouldBeSameAs( worker );
        using var scope = side.CreateScope();
        scope.ServiceProvider.GetRequiredService<Settings>().ShouldBeSameAs( settings );
    }

    [Test]
    public async Task a_specialized_provided_singleton_is_one_instance_of_its_most_specialized_type_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        // With another configurable singleton in the same App: they share no mapping.
        configuration.FirstBinPath.Types.Add( typeof( BaseSettings ), typeof( SpecializedSettings ), typeof( BaseSettingsUser ), typeof( Settings ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices( startupServices: Startup( new Dictionary<string, string?>
        {
            ["TestBase:Name"] = "Configured",
            ["TestBase:Extra"] = "7"
        } ) );
        var settings = services.Services.GetRequiredService<SpecializedSettings>();
        settings.Name.ShouldBe( "Configured" );
        settings.Extra.ShouldBe( 7 );
        services.Services.GetRequiredService<BaseSettings>().ShouldBeSameAs( settings );
        services.Services.GetRequiredService<BaseSettingsUser>().Settings.ShouldBeSameAs( settings );
        services.Services.GetRequiredService<Settings>().Name.ShouldBe( "Default" );
    }

    [Test]
    public async Task an_invalid_start_value_of_a_provided_singleton_fails_the_configuration_of_the_services_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( Settings ), typeof( Worker ) );
        await configuration.GetFailedAutomaticServicesAsync( "'TestSettings:Count' must be positive.",
                                                             startupServices: Startup( new Dictionary<string, string?> { ["TestSettings:Count"] = "-1" } ) );
    }
}
