using CK.CodeGen;
using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.Testing;
using CK.TypeCache;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests;

[AttributeUsage( AttributeTargets.Class )]
public sealed class TraceHandlerAttribute : EngineAttribute
{
    public TraceHandlerAttribute( string name )
        : base( "CK.StObj.Engine.Tests.TraceHandlerAttributeImpl, CK.StObj.Engine.Tests" )
    {
        Name = name;
    }

    public string Name { get; }
}

/// <summary>
/// Records its calls. When its name is "Fail", its App action logs an error.
/// </summary>
[ReaDI]
public sealed class TraceHandlerAttributeImpl : EngineAttributeImpl<ICachedType, TraceHandlerAttribute>
{
    public static readonly List<string> Calls = new();

    void Trace( string step, AppGenContext? app = null )
    {
        lock( Calls ) Calls.Add( app == null ? $"{Attribute.Name} {step}" : $"{Attribute.Name} {step} {app.Group.GroupName}" );
    }

    [ReaDI]
    public void OnStarting( Starting<GenContext> gen ) => Trace( "Starting<Gen>" );

    [ReaDI]
    public void OnGen( IActivityMonitor monitor, GenContext gen ) => Trace( "Gen" );

    [ReaDI]
    public void OnStartingApp( Starting<AppGenContext> app ) => Trace( "Starting<App>", app.Value );

    [ReaDI]
    public void OnApp( IActivityMonitor monitor, GenContext gen, AppGenContext app )
    {
        gen.Apps.ShouldContain( app );
        Trace( "App", app );
        if( Attribute.Name == "Fail" ) monitor.Error( "Failing handler." );
    }

    [ReaDI]
    public void OnEndingApp( Ending<AppGenContext> app ) => Trace( "Ending<App>", app.Value );

    [ReaDI]
    public void OnErrorApp( OnError<AppGenContext> app ) => Trace( "OnError<App>", app.Value );

    [ReaDI]
    public void OnEnding( Ending<GenContext> gen ) => Trace( "Ending<Gen>" );

    [ReaDI]
    public void OnError( OnError<GenContext> gen ) => Trace( "OnError<Gen>" );
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class BadHandlerAttribute : EngineAttribute
{
    public BadHandlerAttribute()
        : base( "CK.StObj.Engine.Tests.BadHandlerAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

[ReaDI]
public sealed class BadHandlerAttributeImpl : EngineAttributeImpl<ICachedType, BadHandlerAttribute>
{
    [ReaDI]
    public bool Bad( GenContext gen ) => true;
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class LegacyCodeReaderAttribute : EngineAttribute
{
    public LegacyCodeReaderAttribute()
        : base( "CK.StObj.Engine.Tests.LegacyCodeReaderAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Takes the product of the legacy engine for an App: called once its code is generated.
/// </summary>
[ReaDI]
public sealed class LegacyCodeReaderAttributeImpl : EngineAttributeImpl<ICachedType, LegacyCodeReaderAttribute>
{
    [ReaDI]
    public void Read( AppGenContext app, LegacyAppCode legacy )
    {
        // The generated root context is in the code of the App.
        app.Code.Global.FindOrCreateNamespace( "CK.StObj" ).FindType( "GeneratedRootContext" ).ShouldBeSameAs( legacy.RootType );
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( $"Read {legacy.RootType.FullName} {app.Group.GroupName}" );
    }
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class BurnValueAttribute : EngineAttribute
{
    public BurnValueAttribute()
        : base( "CK.StObj.Engine.Tests.BurnValueAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Burns a value in the generated code of the App, then reads the generated code once the App ends.
/// </summary>
[ReaDI]
public sealed class BurnValueAttributeImpl : EngineAttributeImpl<ICachedType, BurnValueAttribute>
{
    public static string? GeneratedCode;

    [ReaDI]
    public void Burn( IActivityMonitor monitor, AppGenContext app, CompiledConfigurationBuilder compiled )
    {
        compiled.Add( monitor, "Test:Burnt", "42" ).ShouldBeTrue();
        // The same value twice is fine, another value is an error.
        compiled.Add( monitor, "Test:Burnt", "42" ).ShouldBeTrue();
    }

    [ReaDI]
    public void ReadCode( Ending<AppGenContext> app ) => GeneratedCode = app.Value.Code.GetGlobalSource();
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class ConfigureHostAttribute : EngineAttribute
{
    public ConfigureHostAttribute()
        : base( "CK.StObj.Engine.Tests.ConfigureHostAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Adds two calls to the generated host configuration (the first one twice: it is called once) and sets the environment
/// of the host (twice: the same environment can be set again; another one would be an error that fails the run).
/// </summary>
[ReaDI]
public sealed class ConfigureHostAttributeImpl : EngineAttributeImpl<ICachedType, ConfigureHostAttribute>
{
    [ReaDI]
    public void Configure( IActivityMonitor monitor, AppGenContext app, HostConfigurationBuilder host )
    {
        host.AddCall( monitor, typeof( HostCalls ), nameof( HostCalls.First ) ).ShouldBeTrue();
        host.AddCall( monitor, typeof( HostCalls ), nameof( HostCalls.Second ) ).ShouldBeTrue();
        host.AddCall( monitor, typeof( HostCalls ), nameof( HostCalls.First ) ).ShouldBeTrue();
        host.SetEnvironmentName( monitor, "Staging" ).ShouldBeTrue();
        host.SetEnvironmentName( monitor, "Staging" ).ShouldBeTrue();
    }
}

public static class HostCalls
{
    public static readonly List<string> Calls = new();

    public static void First( Microsoft.Extensions.Hosting.IHostApplicationBuilder builder ) => Calls.Add( $"First {builder.Environment.ApplicationName}" );

    public static void Second( Microsoft.Extensions.Hosting.IHostApplicationBuilder builder ) => Calls.Add( "Second" );
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class PocoRegistrarAttribute : EngineAttribute
{
    public PocoRegistrarAttribute()
        : base( "CK.StObj.Engine.Tests.PocoRegistrarAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Contributes to the Poco type system builder of the App: called before the lock.
/// </summary>
[ReaDI]
public sealed class PocoRegistrarAttributeImpl : EngineAttributeImpl<ICachedType, PocoRegistrarAttribute>
{
    [ReaDI]
    public void Register( IActivityMonitor monitor, AppGenContext app, PocoTypeSystemBuilder builder )
    {
        builder.IsLocked.ShouldBeFalse();
        builder.RegisterOblivious( monitor, typeof( List<Guid> ) ).ShouldNotBeNull();
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( $"Register {app.Group.GroupName}" );
    }
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class PocoReaderAttribute : EngineAttribute
{
    public PocoReaderAttribute()
        : base( "CK.StObj.Engine.Tests.PocoReaderAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Takes the locked Poco type system of the App: the legacy code generation saw the same one.
/// </summary>
[ReaDI]
public sealed class PocoReaderAttributeImpl : EngineAttributeImpl<ICachedType, PocoReaderAttribute>
{
    [ReaDI]
    public void Read( AppGenContext app, IPocoTypeSystem typeSystem, LegacyAppCode legacy )
    {
        typeSystem.FindByType( typeof( List<Guid> ) ).ShouldNotBeNull();
        legacy.Services.GetService( typeof( IPocoTypeSystem ) ).ShouldBeSameAs( typeSystem );
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( $"Read {app.Group.GroupName}" );
    }
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class LegacyServiceContributorAttribute : EngineAttribute
{
    public LegacyServiceContributorAttribute()
        : base( "CK.StObj.Engine.Tests.LegacyServiceContributorAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

public sealed class DescriptionContributorAttribute : EngineAttribute
{
    public DescriptionContributorAttribute()
        : base( "CK.StObj.Engine.Tests.DescriptionContributorAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Adds a section to the description of the App.
/// </summary>
[ReaDI]
public sealed class DescriptionContributorAttributeImpl : EngineAttributeImpl<ICachedType, DescriptionContributorAttribute>
{
    [ReaDI]
    public void Describe( IActivityMonitor monitor, AppGenContext app, AppDescription description )
    {
        description.Add( monitor, "Test", new System.Text.Json.Nodes.JsonObject { ["Type"] = DecoratedItem.Type.Name }, "The test", "Described." );
    }
}

public sealed class ContributedLegacyService
{
    public ContributedLegacyService( string finalClassName ) => FinalClassName = finalClassName;

    public string FinalClassName { get; }
}

/// <summary>
/// Reads the legacy map of the App and gives a service to the legacy code generation; reads it back once the code is
/// generated.
/// </summary>
[ReaDI]
public sealed class LegacyServiceContributorAttributeImpl : EngineAttributeImpl<ICachedType, LegacyServiceContributorAttribute>
{
    [ReaDI]
    public void Contribute( AppGenContext app, LegacyEngineMap map, LegacyServices services )
    {
        var final = map.EngineMap.ToLeaf( typeof( EngineHandlersTests.WithLegacyServiceContributor ) ).ShouldNotBeNull();
        final.ClassType.ShouldBe( typeof( EngineHandlersTests.WithLegacyServiceContributor ) );
        services.Add( new ContributedLegacyService( final.ClassType.Name ) );
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( $"Contribute {app.Group.GroupName}" );
    }

    [ReaDI]
    public void Read( AppGenContext app, LegacyAppCode legacy )
    {
        var s = legacy.Services.GetService( typeof( ContributedLegacyService ) ).ShouldBeOfType<ContributedLegacyService>();
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( $"Read {s.FinalClassName} {app.Group.GroupName}" );
    }
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class ConfigurationReaderAttribute : EngineAttribute
{
    public ConfigurationReaderAttribute()
        : base( "CK.StObj.Engine.Tests.ConfigurationReaderAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Reads the Compile view of the configuration of the configurable singleton that it decorates.
/// </summary>
[ReaDI]
public sealed class ConfigurationReaderAttributeImpl : EngineAttributeImpl<ICachedType, ConfigurationReaderAttribute>
{
    [ReaDI]
    public void Read( IActivityMonitor monitor, AppGenContext app )
    {
        if( app.TryReadConfiguration<EngineHandlersTests.ConfiguredSingleton>( monitor, out var model ) )
        {
            lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( $"Read {model?.Name} {app.Group.GroupName}" );
        }
    }
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class LegacyAspectContributorAttribute : EngineAttribute
{
    public LegacyAspectContributorAttribute()
        : base( "CK.StObj.Engine.Tests.LegacyAspectContributorAttributeImpl, CK.StObj.Engine.Tests" )
    {
    }
}

/// <summary>
/// Adds a legacy aspect configuration to the configuration of the legacy engine: the aspect is created with the others.
/// </summary>
[ReaDI]
public sealed class LegacyAspectContributorAttributeImpl : EngineAttributeImpl<ICachedType, LegacyAspectContributorAttribute>
{
    [ReaDI]
    public void AddAspect( GenContext gen, LegacyEngineConfiguration configuration )
    {
        configuration.Configuration.AddAspect( new ContributedAspectConfiguration() );
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( "AddAspect" );
    }
}

public sealed class ContributedAspectConfiguration : EngineAspectConfiguration
{
    public override string AspectType => "CK.StObj.Engine.Tests.ContributedAspect, CK.StObj.Engine.Tests";

    public ContributedAspectConfiguration()
    {
    }

    public ContributedAspectConfiguration( XElement e )
    {
    }

    public override XElement SerializeXml( XElement e ) => e;
}

/// <summary>
/// The legacy aspect of <see cref="ContributedAspectConfiguration"/>: records its calls.
/// </summary>
public sealed class ContributedAspect : IStObjEngineAspect
{
    public ContributedAspect( ContributedAspectConfiguration configuration )
    {
    }

    static bool Trace( string call )
    {
        lock( TraceHandlerAttributeImpl.Calls ) TraceHandlerAttributeImpl.Calls.Add( call );
        return true;
    }

    public bool Configure( IActivityMonitor monitor, IStObjEngineConfigureContext context ) => Trace( "Configure" );

    public bool RunPreCode( IActivityMonitor monitor, IStObjEngineRunContext context ) => Trace( "RunPreCode" );

    public bool RunPostCode( IActivityMonitor monitor, IStObjEnginePostCodeRunContext context ) => Trace( "RunPostCode" );

    public bool Terminate( IActivityMonitor monitor, IStObjEngineTerminateContext context ) => Trace( "Terminate" );
}

[TestFixture]
public class EngineHandlersTests
{
    [ConfigurableSingleton( "Configured" )]
    [ConfigurationReader]
    public sealed class ConfiguredSingleton : IConfigurableSingletonAutoService
    {
        [Compile]
        public string Name { get; init; } = "Default";
    }

    [Test]
    public async Task a_handler_reads_the_configuration_that_the_run_receives_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( ConfiguredSingleton ) );
        var appContext = ImmutableConfigurationSection.CreateFromJson( "ckonf", """{ "App": { "Configured": { "Name": "From ckonf" } } }""" );
        (await CKEngine.RunAsync( configuration, TestHelper.Monitor, appContextConfiguration: appContext )).ShouldNotBeNull().Status.ShouldBe( RunStatus.Succeed );
        TraceHandlerAttributeImpl.Calls.ShouldBe( ["Read From ckonf First"] );

        // Without configuration: the defaults.
        TraceHandlerAttributeImpl.Calls.Clear();
        (await CKEngine.RunAsync( configuration, TestHelper.Monitor )).ShouldNotBeNull().Status.ShouldBe( RunStatus.Succeed );
        TraceHandlerAttributeImpl.Calls.ShouldBe( ["Read Default First"] );
    }

    [TraceHandler( "A" )]
    public sealed class A : IRealObject { }

    [TraceHandler( "B" )]
    public sealed class B : IRealObject { }

    [TraceHandler( "Fail" )]
    public sealed class Failing : IRealObject { }

    [BadHandler]
    public sealed class WithBadHandler : IRealObject { }

    [LegacyCodeReader]
    public sealed class WithLegacyCodeReader : IRealObject { }

    [BurnValue]
    public sealed class WithBurnValue : IRealObject { }

    [PocoReader]
    public sealed class WithPocoReader : IRealObject { }

    [PocoRegistrar]
    public sealed class WithPocoRegistrar : IRealObject { }

    [Test]
    public async Task a_handler_registers_a_Poco_type_that_a_later_handler_sees_in_the_locked_type_system_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        // The reader is before the registrar in the default order (the names of their types).
        configuration.FirstBinPath.Types.Add( typeof( WithPocoReader ), typeof( WithPocoRegistrar ) );
        await configuration.RunSuccessfullyAsync();
        TraceHandlerAttributeImpl.Calls.ShouldBe( ["Register First", "Read First"] );
    }

    [Test]
    public async Task a_handler_burns_a_value_before_the_map_is_generated_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( WithBurnValue ) );
        BurnValueAttributeImpl.GeneratedCode = null;
        await configuration.RunSuccessfullyAsync();
        BurnValueAttributeImpl.GeneratedCode.ShouldNotBeNull().ShouldContain( "new( @\"Test:Burnt\", @\"42\" )," );
    }

    [ConfigureHost]
    public sealed class WithConfigureHost : IRealObject { }

    [Test]
    public async Task a_handler_adds_calls_and_the_environment_to_the_generated_host_configuration_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( WithConfigureHost ) );
        ICKomposableMap map = (await configuration.RunSuccessfullyAsync()).LoadMap();
        HostCalls.Calls.Clear();
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder( new() { ApplicationName = "Test" } );
        map.ConfigureHost( builder );
        HostCalls.Calls.ShouldBe( ["First Test", "Second"] );
        map.EnvironmentName.ShouldBe( "Staging" );
    }

    [SetUp]
    public void ClearCalls() => TraceHandlerAttributeImpl.Calls.Clear();

    [Test]
    public async Task the_steps_are_called_in_order_and_the_handlers_in_the_order_of_their_types_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( B ), typeof( A ) );
        await configuration.RunSuccessfullyAsync();
        TraceHandlerAttributeImpl.Calls.ShouldBe( [
            "A Starting<Gen>", "B Starting<Gen>",
            "A Gen", "B Gen",
            "A Starting<App> First", "B Starting<App> First",
            "A App First", "B App First",
            "A Ending<App> First", "B Ending<App> First",
            "A Ending<Gen>", "B Ending<Gen>" ] );
    }

    [Test]
    public async Task on_error_the_OnError_actions_are_called_in_the_reverse_order_instead_of_the_Ending_ones_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( A ), typeof( Failing ) );
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            (await configuration.RunAsync()).Status.ShouldBe( RunStatus.Failed );
            logs.ShouldContain( "Failing handler." );
        }
        TraceHandlerAttributeImpl.Calls.ShouldBe( [
            "A Starting<Gen>", "Fail Starting<Gen>",
            "A Gen", "Fail Gen",
            "A Starting<App> First", "Fail Starting<App> First",
            "A App First", "Fail App First",
            "Fail OnError<App> First", "A OnError<App> First",
            "Fail OnError<Gen>", "A OnError<Gen>" ] );
    }

    [Test]
    public async Task an_invalid_action_is_an_error_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( WithBadHandler ) );
        using( TestHelper.Monitor.CollectTexts( out var logs ) )
        {
            (await configuration.RunAsync()).Status.ShouldBe( RunStatus.Failed );
            logs.ShouldContain( "Invalid [ReaDI] action 'CK.StObj.Engine.Tests.BadHandlerAttributeImpl.Bad':" );
            logs.ShouldContain( l => l.Contains( "is a value type" ) );
        }
    }

    [Test]
    public async Task the_App_actions_of_a_handler_are_called_only_for_the_Apps_that_contain_its_type_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( A ) );
        var second = new BinPathConfiguration
        {
            Name = "Second",
            Path = configuration.FirstBinPath.Path,
            ProjectPath = configuration.FirstBinPath.ProjectPath,
            CompileOption = CompileOption.None,
            GenerateSourceFiles = false
        };
        second.Types.Add( typeof( B ) );
        configuration.AddBinPath( second );
        await configuration.RunSuccessfullyAsync();
        var appCalls = TraceHandlerAttributeImpl.Calls.Where( c => c.Contains( " App " ) ).ToList();
        appCalls.ShouldContain( "A App First" );
        appCalls.ShouldContain( "B App Second" );
        appCalls.ShouldNotContain( "A App Second" );
        appCalls.ShouldNotContain( "B App First" );
        // The Gen actions are called once.
        TraceHandlerAttributeImpl.Calls.Count( c => c == "A Gen" ).ShouldBe( 1 );
    }

    [LegacyAspectContributor]
    public sealed class WithLegacyAspectContributor : IRealObject { }

    [Test]
    public async Task a_handler_adds_a_legacy_aspect_configuration_before_the_legacy_aspects_are_created_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( WithLegacyAspectContributor ) );
        configuration.Aspects.ShouldBeEmpty();
        await configuration.RunSuccessfullyAsync();
        TraceHandlerAttributeImpl.Calls.ShouldBe( ["AddAspect", "Configure", "RunPreCode", "RunPostCode", "Terminate"] );
    }

    [LegacyServiceContributor]
    public sealed class WithLegacyServiceContributor : IRealObject { }

    [Test]
    public async Task a_handler_reads_the_legacy_map_and_gives_a_service_to_the_legacy_code_generation_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( WithLegacyServiceContributor ) );
        await configuration.RunSuccessfullyAsync();
        TraceHandlerAttributeImpl.Calls.ShouldBe( ["Contribute First", "Read WithLegacyServiceContributor First"] );
    }

    [DescriptionContributor]
    public sealed class Described : IRealObject { }

    [Test]
    public async Task the_description_of_an_App_is_kept_in_the_engine_result_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( Described ) );
        var result = await configuration.RunSuccessfullyAsync();
        var section = result.FirstBinPath.Description.Sections.ShouldHaveSingleItem();
        section.Name.ShouldBe( "Test" );
        section.Content["Type"]!.GetValue<string>().ShouldBe( "Described" );
        section.Markdown.ShouldBe( "Described." );
    }

    [Test]
    public async Task an_action_that_takes_the_LegacyAppCode_is_called_after_the_legacy_code_generation_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration( generateSourceFiles: false, CompileOption.None );
        configuration.FirstBinPath.Types.Add( typeof( WithLegacyCodeReader ) );
        await configuration.RunSuccessfullyAsync();
        TraceHandlerAttributeImpl.Calls.ShouldBe( ["Read CK.StObj.GeneratedRootContext First"] );
    }
}
