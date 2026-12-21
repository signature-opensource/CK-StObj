using CK.Core;
using CK.Engine.ReaDI;
using CK.Setup;
using CK.Testing;
using CK.TypeCache;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Tests;

public partial interface IFilteredThing : IPoco
{
    string Name { get; set; }
}

public partial interface IOtherThing : IPoco
{
    int Power { get; set; }
}

[AttributeUsage( AttributeTargets.Class )]
public sealed class RegisterTestFilterAttribute : EngineAttribute
{
    public RegisterTestFilterAttribute()
        : base( "CK.Poco.Exc.Json.Tests.RegisterTestFilterAttributeImpl, CK.Poco.Exc.Json.Tests" )
    {
    }
}

/// <summary>
/// Registers the "Test:Things" run time filter (the closure of <see cref="IFilteredThing"/>) in the serialization layer of
/// the App, and reads the serializable indexes of <see cref="IFilteredThing"/>.
/// </summary>
[ReaDI]
public sealed class RegisterTestFilterAttributeImpl : EngineAttributeImpl<ICachedType, RegisterTestFilterAttribute>
{
    public static int NonNullableIndex;
    public static int NullableIndex;

    [ReaDI]
    public void Register( IActivityMonitor monitor, AppGenContext app, PocoSerializationLayer layer )
    {
        var thing = layer.TypeSystem.FindByType( typeof( IFilteredThing ) ).ShouldNotBeNull();
        var set = layer.TypeSystem.SetManager.EmptyExchangeable.Include( [thing] );
        layer.RegisterExchangeableRuntimeFilter( monitor, "Test:Things", set ).ShouldBeTrue();
        layer.FindRuntimeFilter( "test:things" ).ShouldBeSameAs( set );
        NonNullableIndex = layer.GetSerializableIndex( thing.NonNullable );
        NullableIndex = layer.GetSerializableIndex( thing.Nullable );
    }
}

[RegisterTestFilter]
public sealed class WithTestFilter : IRealObject { }

[TestFixture]
public class RuntimeFilterTests
{
    [Test]
    public async Task an_engine_registers_a_run_time_filter_in_the_serialization_layer_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IFilteredThing ), typeof( IOtherThing ), typeof( WithTestFilter ) );
        await using var auto = (await configuration.RunSuccessfullyAsync()).CreateAutomaticServices();

        // A non nullable type has a positive index, its nullable counterpart the opposite one.
        RegisterTestFilterAttributeImpl.NonNullableIndex.ShouldBePositive();
        RegisterTestFilterAttributeImpl.NullableIndex.ShouldBe( -RegisterTestFilterAttributeImpl.NonNullableIndex );

        var directory = auto.Services.GetRequiredService<PocoDirectory>();
        var filters = ((IPocoDirectoryExchangeGenerated)directory).RuntimeFilters;
        filters.Select( f => f.Name ).ShouldBe( ["AllSerializable", "AllExchangeable", "Test:Things"] );
        var things = filters.Single( f => f.Name == "Test:Things" );
        things.Contains( directory.Create<IFilteredThing>().GetType() ).ShouldBeTrue();
        things.Contains( directory.Create<IOtherThing>().GetType() ).ShouldBeFalse();
        filters.Single( f => f.Name == "AllExchangeable" ).Contains( directory.Create<IOtherThing>().GetType() ).ShouldBeTrue();
    }
}
