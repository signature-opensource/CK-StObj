using CK.Core;
using CK.Setup;
using CK.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests;

/// <summary>
/// The start values of the two kinds of configurable types without activation: the generated code sets the values of a
/// configurable real object on the instance of the map, and creates, configures and provides the instance of a
/// configurable singleton before anyone gets it.
/// </summary>
[TestFixture]
public class ConfigurableTypeStartValuesTests
{
    // A configurable real object: its own model, configured by the root key "TestServer" of the host's configuration.
    [ConfigurableRealObject( "TestServer" )]
    public class StartValuesServer : IConfigurableRealObject
    {
        public string Name { get; init; } = "Default";

        public int Port { get; init; } = 80;

        // A secret: its type says it.
        public ConfigurationSecretValue? Key { get; init; }

        public void Validate( IConfigurationValidationContext context )
        {
            if( Port <= 0 ) context.Error( $"'{context.Path}:Port' must be positive." );
        }
    }

    // A real object whose ConfigureServices relies on the configurable real object: its values are already applied.
    public class StartValuesReader : IRealObject
    {
        public string? NameSeen { get; private set; }

        void ConfigureServices( StObjContextRoot.ServiceRegister r, StartValuesServer server )
        {
            NameSeen = server.Name;
        }
    }

    // A configurable singleton: its own model, configured by the root key "TestSettings" of the host's configuration.
    [ConfigurableSingleton( "TestSettings" )]
    public sealed class Settings : IConfigurableSingletonAutoService
    {
        public string Name { get; init; } = "Default";

        public int Count { get; init; } = 1;

        public void Validate( IConfigurationValidationContext context )
        {
            if( Count <= 0 ) context.Error( $"'{context.Path}:Count' must be positive." );
        }
    }

    // A configurable singleton that keeps a section of its configuration (an opaque value).
    [ConfigurableSingleton( "TestLookup" )]
    public sealed class LookupSettings : IConfigurableSingletonAutoService
    {
        public IConfiguration? Extra { get; init; }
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

    // A configurable singleton that a package specializes: the App holds one instance, of its most specialized type.
    [ConfigurableSingleton( "TestBase" )]
    public class BaseSettings : IConfigurableSingletonAutoService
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
    public async Task a_configurable_real_object_gets_its_start_values_from_the_host_configuration_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( StartValuesServer ), typeof( StartValuesReader ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        var startup = Startup( new Dictionary<string, string?>
        {
            ["TestServer:Name"] = "Configured",
            ["TestServer:Key"] = "the-secret"
        } );
        await using var services = map.CreateAutomaticServices( startupServices: startup );
        var server = services.Services.GetRequiredService<StartValuesServer>();
        server.Name.ShouldBe( "Configured" );
        server.Port.ShouldBe( 80, "Not configured: the initializer." );
        server.Key.ShouldNotBeNull().Value.ShouldBe( "the-secret" );
        services.Services.GetRequiredService<StartValuesReader>().NameSeen.ShouldBe( "Configured", "Applied before any ConfigureServices." );
    }

    // A configurable real object with a required key: the engine creates it before its configuration (the attribute, not
    // the C# required keyword).
    [ConfigurableRealObject( "TestRequired" )]
    public class RequiredServer : IConfigurableRealObject
    {
        [ConfigurationRequired]
        public string Name { get; init; } = "";

        public int Port { get; init; } = 80;
    }

    [Test]
    public async Task a_configurable_real_object_without_its_section_keeps_its_values_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( RequiredServer ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        // A host configuration without its section (a test host that keeps the values of its setup): no required key is missing.
        await using( var services = map.CreateAutomaticServices( startupServices: Startup( new Dictionary<string, string?> { ["Other"] = "x" } ) ) )
        {
            var server = services.Services.GetRequiredService<RequiredServer>();
            server.Name.ShouldBe( "" );
            server.Port.ShouldBe( 80 );
        }
        // A section that lacks a required key.
        await configuration.GetFailedAutomaticServicesAsync( "'TestRequired:Name' is required.",
                                                             startupServices: Startup( new Dictionary<string, string?> { ["TestRequired:Port"] = "8" } ) );
    }

    [Test]
    public async Task an_invalid_start_value_of_a_real_object_fails_the_configuration_of_the_services_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( StartValuesServer ) );
        await configuration.GetFailedAutomaticServicesAsync( "'TestServer:Port' must be positive.",
                                                             startupServices: Startup( new Dictionary<string, string?> { ["TestServer:Port"] = "-1" } ) );
    }

    [Test]
    public async Task a_configurable_singleton_is_configured_before_a_dependent_singleton_gets_it_Async()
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
    public async Task the_section_of_a_configurable_type_is_read_below_the_root_of_the_host_configuration_Async()
    {
        // Its lookups reach the root: the "Defaults" above it, the other root keys.
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( LookupSettings ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices( startupServices: Startup( new Dictionary<string, string?>
        {
            ["TestLookup:Extra:A"] = "a",
            ["Other"] = "at the root"
        } ) );
        var extra = services.Services.GetRequiredService<LookupSettings>().Extra.ShouldBeOfType<ImmutableConfigurationSection>();
        extra.Path.ShouldBe( "TestLookup:Extra" );
        extra.TryLookupValue( "Other" ).ShouldBe( "at the root" );
    }

    [Test]
    public async Task a_configurable_singleton_without_configuration_has_its_defaults_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( Settings ), typeof( Worker ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices();
        services.Services.GetRequiredService<Worker>().NameSeen.ShouldBe( "Default" );
    }

    [Test]
    public async Task a_configurable_singleton_is_the_same_instance_in_an_endpoint_container_Async()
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
    public async Task a_specialized_configurable_singleton_is_one_instance_of_its_most_specialized_type_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        // With another configurable singleton and a configurable real object in the same App: they share no mapping.
        configuration.FirstBinPath.Types.Add( typeof( BaseSettings ), typeof( SpecializedSettings ), typeof( BaseSettingsUser ), typeof( Settings ), typeof( StartValuesServer ) );
        var map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        await using var services = map.CreateAutomaticServices( startupServices: Startup( new Dictionary<string, string?>
        {
            ["TestBase:Name"] = "Configured",
            ["TestBase:Extra"] = "7",
            ["TestServer:Port"] = "443"
        } ) );
        var settings = services.Services.GetRequiredService<SpecializedSettings>();
        settings.Name.ShouldBe( "Configured" );
        settings.Extra.ShouldBe( 7 );
        services.Services.GetRequiredService<BaseSettings>().ShouldBeSameAs( settings );
        services.Services.GetRequiredService<BaseSettingsUser>().Settings.ShouldBeSameAs( settings );
        services.Services.GetRequiredService<Settings>().Name.ShouldBe( "Default" );
        services.Services.GetRequiredService<StartValuesServer>().Port.ShouldBe( 443 );
    }

    [Test]
    public async Task an_invalid_start_value_of_a_configurable_singleton_fails_the_configuration_of_the_services_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( Settings ), typeof( Worker ) );
        await configuration.GetFailedAutomaticServicesAsync( "'TestSettings:Count' must be positive.",
                                                             startupServices: Startup( new Dictionary<string, string?> { ["TestSettings:Count"] = "-1" } ) );
    }
}
