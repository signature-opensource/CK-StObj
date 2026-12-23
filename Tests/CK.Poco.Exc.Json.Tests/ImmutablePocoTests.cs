using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Tests;

[TestFixture]
public partial class ImmutablePocoTests
{
    public partial interface IThing : IPoco
    {
        string Name { get; set; }
        IList<int> Values { get; }
    }

    public partial interface IBox : IPoco
    {
        object? Content { get; set; }
    }

    [Test]
    public async Task a_read_only_Poco_writes_the_JSON_of_its_mutable_twin_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IThing ), typeof( IBox ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IThing>( t => { t.Name = "N"; t.Values.Add( 1 ); } );
        IImmutableThing i = o.ToImmutable();
        i.ToString().ShouldBe( o.ToString() );
        i.ToString( PocoJsonExportOptions.Default, withType: true ).ShouldBe( o.ToString( PocoJsonExportOptions.Default, withType: true ) );

        var withRo = d.Create<IBox>( b => b.Content = i );
        var withMutable = d.Create<IBox>( b => b.Content = o );
        withRo.ToString().ShouldBe( withMutable.ToString() );

        // Readers are unchanged: they give back a mutable Poco, that the caller turns read-only.
        var back = d.Find<IThing>()!.ReadJson( i.ToString()! )!.ToImmutable();
        back.Name.ShouldBe( "N" );
        back.Values.ShouldBe( [1] );
    }

    [Test]
    public async Task an_immutable_is_written_like_its_mutable_in_every_option_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IThing ), typeof( IBox ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IThing>( t => { t.Name = "N"; t.Values.Add( 1 ); t.Values.Add( 2 ); } );
        IImmutableThing i = o.ToImmutable();
        var withRo = d.Create<IBox>( b => b.Content = i );
        var withMutable = d.Create<IBox>( b => b.Content = o );
        IImmutableBox boxRo = withMutable.ToImmutable();
        foreach( var options in new[] { PocoJsonExportOptions.Default, PocoJsonExportOptions.ToStringDefault } )
        {
            foreach( var withType in new[] { true, false } )
            {
                i.ToString( options, withType ).ShouldBe( o.ToString( options, withType ) );
                withRo.ToString( options, withType ).ShouldBe( withMutable.ToString( options, withType ) );
                boxRo.ToString( options, withType ).ShouldBe( withMutable.ToString( options, withType ) );
            }
        }
        i.ToString().ShouldBe( o.ToString() );
        boxRo.ToString().ShouldBe( withMutable.ToString() );
    }

    [Test]
    public async Task runtime_filters_know_read_only_Pocos_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IThing ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var exchange = auto.Services.GetRequiredService<PocoExchangeService>();

        var ro = d.Create<IThing>().ToImmutable();
        exchange.RuntimeFilters.ShouldContain( f => f.Contains( ro.GetType() ) );
        foreach( var f in exchange.RuntimeFilters )
        {
            f.Contains( ro.GetType() ).ShouldBe( f.Contains( typeof( IThing ) ) );
        }
    }
}
