using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.BinarySerialization.Poco.Tests;

[TestFixture]
public partial class ImmutablePocoTests
{
    public partial interface ISimple : IPoco
    {
        string Thing { get; set; }
    }

    [Test]
    public async Task a_read_only_Poco_round_trips_as_a_read_only_Poco_Async()
    {
        var engineConfiguration = TestHelper.CreateDefaultEngineConfiguration();
        engineConfiguration.FirstBinPath.Types.Add( typeof( ISimple ),
                                                    typeof( CommonPocoJsonSupport ),
                                                    typeof( PocoDirectory ) );
        await using var auto = (await engineConfiguration.RunSuccessfullyAsync()).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var dC = new BinaryDeserializerContext( BinaryDeserializer.DefaultSharedContext, auto.Services );
        var sC = new BinarySerializerContext( BinarySerializer.DefaultSharedContext, auto.Services );

        var i = d.Create<ISimple>( s => s.Thing = "T" ).ToImmutable();
        object? back = TestHelper.SaveAndLoadAny( i, sC, dC );
        back.ShouldNotBeSameAs( i );
        back.ShouldBeAssignableTo<IImmutableSimple>()!.Thing.ShouldBe( "T" );
        BinarySerializer.IdempotenceCheck( i, sC, dC );
    }
}
