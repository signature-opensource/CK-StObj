using CK.Core;
using CK.Setup;
using CK.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests;

[TestFixture]
public class RealObjectStartValuesTests
{
    // A configurable real object: its own model, configured by "RealObjects:TestServer" in the host's configuration.
    [ConfigurableRealObject( "TestServer" )]
    public class StartValuesServer : IRealObject, IConfigurationModel
    {
        public string Name { get; init; } = "Default";

        public int Port { get; init; } = 80;

        [ConfigurationSecret]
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
            ["RealObjects:TestServer:Name"] = "Configured",
            ["RealObjects:TestServer:Key"] = "the-secret"
        } );
        await using var services = map.CreateAutomaticServices( startupServices: startup );
        var server = services.Services.GetRequiredService<StartValuesServer>();
        server.Name.ShouldBe( "Configured" );
        server.Port.ShouldBe( 80, "Not configured: the initializer." );
        server.Key.ShouldNotBeNull().Value.ShouldBe( "the-secret" );
        services.Services.GetRequiredService<StartValuesReader>().NameSeen.ShouldBe( "Configured", "Applied before any ConfigureServices." );
    }

    [Test]
    public async Task an_invalid_start_value_fails_the_configuration_of_the_services_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( StartValuesServer ) );
        await configuration.GetFailedAutomaticServicesAsync( "'RealObjects:TestServer:Port' must be positive.",
                                                             startupServices: Startup( new Dictionary<string, string?> { ["RealObjects:TestServer:Port"] = "-1" } ) );
    }
}
