using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.Poco;

// A collection or a record held by an object becomes a read-only value (one read-only type per collection type), and
// ToMutable() rebuilds its exact type.
public partial class PocoImmutableTests
{
    public record struct InObject( List<string> L );

    [RegisterPocoType( typeof( List<IItem> ) )]
    [RegisterPocoType( typeof( IItem[] ) )]
    [RegisterPocoType( typeof( List<IItem?> ) )]
    [RegisterPocoType( typeof( List<string> ) )]
    [RegisterPocoType( typeof( HashSet<string> ) )]
    [RegisterPocoType( typeof( Dictionary<string, IItem> ) )]
    [RegisterPocoType( typeof( Dictionary<string, int> ) )]
    [RegisterPocoType( typeof( (IItem, int) ) )]
    [RegisterPocoType( typeof( InObject ) )]
    public partial interface IBag : IPoco
    {
        object? Any { get; set; }
    }

    [Test]
    public async Task collections_held_by_an_object_are_read_only_and_round_trip_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IBag ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        IItem NewItem() => d.Create<IItem>( x => x.Name = "A" );

        // The read-only value of the bag, and the value of its ToMutable().
        object RoundTrip( object value, out object? mutable )
        {
            var i = d.Create<IBag>( b => b.Any = value ).ToImmutable();
            mutable = i.ToMutable().Any;
            return i.Any.ShouldNotBeNull();
        }

        // A list of Pocos.
        var list = new List<IItem> { NewItem() };
        var ro = RoundTrip( list, out var back );
        ro.ShouldNotBeAssignableTo<List<IItem>>();
        ro.ShouldBeAssignableTo<IReadOnlyList<IImmutableItem>>()!.Single().Name.ShouldBe( "A" );
        Should.Throw<NotSupportedException>( () => ((System.Collections.IList)ro).Add( null ) );
        list.Add( NewItem() );
        ((IReadOnlyList<IImmutableItem>)ro).Count.ShouldBe( 1 );
        var backList = back.ShouldBeOfType<List<IItem>>();
        backList.Single().Name.ShouldBe( "A" );
        backList.Single().ShouldNotBeSameAs( list[0] );

        // An array of Pocos.
        var array = new IItem[] { NewItem() };
        ro = RoundTrip( array, out back );
        ro.ShouldNotBeAssignableTo<IItem[]>();
        ro.ShouldBeAssignableTo<IReadOnlyList<IImmutableItem>>()!.Single().Name.ShouldBe( "A" );
        Should.Throw<NotSupportedException>( () => ((System.Collections.IList)ro).Add( null ) );
        array[0].Name = "Changed";
        ((IReadOnlyList<IImmutableItem>)ro).Single().Name.ShouldBe( "A" );
        back.ShouldBeOfType<IItem[]>().Single().Name.ShouldBe( "A" );

        // A null item.
        ro = RoundTrip( new List<IItem?> { null }, out back );
        ro.ShouldBeAssignableTo<IReadOnlyList<IImmutableItem?>>()!.Single().ShouldBeNull();
        back.ShouldBeOfType<List<IItem>>().Single().ShouldBeNull();

        // An empty list of strings.
        var strings = new List<string>();
        ro = RoundTrip( strings, out back );
        ro.ShouldNotBeAssignableTo<List<string>>();
        ro.ShouldBeAssignableTo<IReadOnlyList<string>>()!.ShouldBeEmpty();
        strings.Add( "later" );
        ((IReadOnlyList<string>)ro).ShouldBeEmpty();
        back.ShouldBeOfType<List<string>>().ShouldBeEmpty();

        // A set.
        var set = new HashSet<string> { "s" };
        ro = RoundTrip( set, out back );
        ro.ShouldNotBeAssignableTo<HashSet<string>>();
        ro.ShouldBeAssignableTo<IReadOnlySet<string>>()!.ShouldBe( ["s"] );
        Should.Throw<NotSupportedException>( () => ((ISet<string>)ro).Add( "x" ) );
        set.Add( "later" );
        ((IReadOnlySet<string>)ro).Count.ShouldBe( 1 );
        back.ShouldBeOfType<HashSet<string>>().ShouldBe( ["s"] );

        // A dictionary of Pocos: every view of the read-only Pocos.
        var map = new Dictionary<string, IItem> { ["k"] = NewItem() };
        ro = RoundTrip( map, out back );
        ro.ShouldNotBeAssignableTo<Dictionary<string, IItem>>();
        ro.ShouldBeAssignableTo<IReadOnlyDictionary<string, IImmutableItem>>()!["k"].Name.ShouldBe( "A" );
        ro.ShouldBeAssignableTo<IReadOnlyDictionary<string, IImmutablePoco>>();
        map["k"].Name = "Changed";
        ((IReadOnlyDictionary<string, IImmutableItem>)ro)["k"].Name.ShouldBe( "A" );
        back.ShouldBeOfType<Dictionary<string, IItem>>()["k"].Name.ShouldBe( "A" );

        // A dictionary of values.
        var ints = new Dictionary<string, int> { ["k"] = 1 };
        ro = RoundTrip( ints, out back );
        ro.ShouldNotBeAssignableTo<Dictionary<string, int>>();
        ro.ShouldBeAssignableTo<IReadOnlyDictionary<string, int>>()!["k"].ShouldBe( 1 );
        Should.Throw<NotSupportedException>( () => ((IDictionary<string, int>)ro).Add( "x", 2 ) );
        ints["k"] = 2;
        ((IReadOnlyDictionary<string, int>)ro)["k"].ShouldBe( 1 );
        back.ShouldBeOfType<Dictionary<string, int>>()["k"].ShouldBe( 1 );

        // An anonymous record that holds a Poco.
        var item = NewItem();
        ro = RoundTrip( (item, 3), out back );
        var roTuple = ro.ShouldBeOfType<(IImmutableItem, int)>();
        roTuple.Item1.Name.ShouldBe( "A" );
        roTuple.Item2.ShouldBe( 3 );
        item.Name = "Changed";
        ((ValueTuple<IImmutableItem, int>)ro).Item1.Name.ShouldBe( "A" );
        back.ShouldBeOfType<(IItem, int)>().Item1.Name.ShouldBe( "A" );

        // A named record that holds a list: its twin.
        var rec = new InObject( ["l"] );
        ro = RoundTrip( rec, out back );
        ro.ShouldBeOfType<ImmutableInObject>().L.ShouldBe( ["l"] );
        rec.L.Add( "later" );
        ((ImmutableInObject)ro).L.ShouldBe( ["l"] );
        back.ShouldBeOfType<InObject>().L.ShouldBeOfType<List<string>>().ShouldBe( ["l"] );
    }

    [Test]
    public async Task a_read_only_value_copied_into_a_mutable_Poco_is_shared_by_Clone_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IBag ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var i = d.Create<IBag>( b => b.Any = new List<string> { "x" } ).ToImmutable();
        var m = d.Create<IBag>( b => b.Any = i.Any );
        m.Clone().Any.ShouldBeSameAs( i.Any );
        m.ToImmutable().Any.ShouldBeSameAs( i.Any );
    }
}
