using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.Poco;

[TestFixture]
public partial class PocoImmutableTests
{
    public partial interface IBasic : IPoco
    {
        int Power { get; set; }
        string Text { get; set; }
        IList<int> Values { get; }
        ISet<string> Tags { get; }
        IDictionary<string, int> Map { get; }
        ref (int Count, string Name) Record { get; }
        IList<string> Empty { get; }
    }

    public partial interface IBasicMore : IBasic
    {
        string More { get; set; }
    }

    [Test]
    public async Task ToImmutable_and_ToMutable_copy_the_values_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IBasic ), typeof( IBasicMore ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IBasicMore>( b =>
        {
            b.Power = 42;
            b.Text = "Text";
            b.Values.Add( 1 );
            b.Values.Add( 2 );
            b.Tags.Add( "T" );
            b.Map.Add( "a", 1 );
            b.Record.Count = 3;
            b.Record.Name = "R";
            b.More = "More";
        } );
        IImmutableBasicMore i = o.ToImmutable();
        i.Power.ShouldBe( 42 );
        i.Text.ShouldBe( "Text" );
        i.Values.ShouldBe( [1, 2] );
        i.Tags.ShouldBe( ["T"] );
        i.Map["a"].ShouldBe( 1 );
        i.Record.Count.ShouldBe( 3 );
        i.Record.Name.ShouldBe( "R" );
        i.More.ShouldBe( "More" );
        i.Empty.ShouldBeEmpty();
        ((IImmutableBasic)i).Power.ShouldBe( 42 );
        ((IBasic)o).ToImmutable().ShouldBeAssignableTo<IImmutableBasic>();
        ((IPoco)o).ToImmutable().ShouldBeAssignableTo<IImmutableBasicMore>();

        // The snapshot doesn't follow the source.
        o.Values.Add( 3 );
        o.Power = 0;
        i.Values.ShouldBe( [1, 2] );
        i.Power.ShouldBe( 42 );

        IBasicMore m = i.ToMutable();
        m.ShouldNotBeSameAs( o );
        m.Power.ShouldBe( 42 );
        m.Values.ShouldBe( [1, 2] );
        m.Record.Name.ShouldBe( "R" );
        m.More.ShouldBe( "More" );
        m.Values.Add( 9 );
        i.Values.ShouldBe( [1, 2] );
        ((IImmutablePoco)i).ToMutable().ShouldBeAssignableTo<IBasicMore>();
    }
}
