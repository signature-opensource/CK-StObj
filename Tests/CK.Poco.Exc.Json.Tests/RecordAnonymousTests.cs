using CK.Core;
using CK.Testing;
using Shouldly;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Tests;

[TestFixture]
public partial class RecordAnonymousTests
{
    public partial interface IWithTuple : IPoco
    {
        ref (string, int) Hop { get; }
    }

    [Test]
    public async Task simple_tuple_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithTuple ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var f = auto.Services.GetRequiredService<IPocoFactory<IWithTuple>>();
        var o = f.Create( o => { o.Hop = ("CodeGen!", 3712); } );
        o.ToString().ShouldBe( @"{""Hop"":[""CodeGen!"",3712]}" );

        var o2 = JsonTestHelper.Roundtrip( directory, o );
        o2.Hop.ShouldBe( ("CodeGen!", 3712) );
    }

    public partial interface IWithNullableTuple : IPoco
    {
        ref (string, int)? Hop { get; }
    }

    [Test]
    public async Task simple_nullable_tuple_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithNullableTuple ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var f = auto.Services.GetRequiredService<IPocoFactory<IWithNullableTuple>>();
        var o = f.Create( o => { o.Hop = ("CodeGen!", 3712); } );
        o.ToString().ShouldBe( @"{""Hop"":[""CodeGen!"",3712]}" );

        var o2 = JsonTestHelper.Roundtrip( directory, o );
        o2.Hop.ShouldBe( ("CodeGen!", 3712) );

        o.Hop = null;
        o.ToString().ShouldBe( @"{""Hop"":null}" );

        var o3 = JsonTestHelper.Roundtrip( directory, o );
        o3.Hop.ShouldBeNull();
    }

    public partial interface IWithCollections : IPoco
    {
        IList<(string Name, int Power)> List { get; }
        IList<(string, int)?> ListN { get; }
        ISet<(string, int)> Set { get; }
        ISet<(string, int)?> SetN { get; }
        IDictionary<string, (string, int)> Dic { get; }
        IDictionary<string, (string Code, int id)?> DicN { get; }
    }

    [Test]
    public async Task IPoco_collections_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithCollections ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var f = auto.Services.GetRequiredService<IPocoFactory<IWithCollections>>();
        var o = f.Create( o =>
        {
            o.List.Add( ("C1", 3712) );
            o.ListN.AddRangeArray( ("N1", 42), null );
            o.Set.Add( ("C2", 42) );
            o.SetN.AddRangeArray( ("N2", -2), null );
            o.Dic.Add( "one", ("CodeGen!", 1789) );
            o.DicN.Add( "two", ("CodeGen!", 12) );
            o.DicN.Add( "three", null );
        } );
        o.ToString().ShouldBe( """
            {
                "List": [["C1",3712]],
                "ListN": [["N1", 42], null],
                "Set": [["C2",42]],
                "SetN": [["N2",-2], null],
                "Dic":
                    {
                        "one": ["CodeGen!",1789]
                    },
                "DicN":
                    {
                        "two": ["CodeGen!",12],
                        "three": null
                    }
            }
            """.Replace( " ", "" ).ReplaceLineEndings( "" ) );

        JsonTestHelper.Roundtrip( directory, o );
    }

    public record struct Rec( List<(int A, Guid)> List, HashSet<(int, Guid B)> Set, Dictionary<string, (int, Guid)> Dic );

    public partial interface IWithRecord : IPoco
    {
        IList<Rec> Records { get; }
    }

    [Test]
    public async Task collections_of_records_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithRecord ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var f = auto.Services.GetRequiredService<IPocoFactory<IWithRecord>>();

        var g1 = Guid.NewGuid();
        var g2 = Guid.NewGuid();
        var g3 = Guid.NewGuid();
        var o = f.Create( o =>
        {
            o.Records.Add( new Rec( new List<(int, Guid)> { (1, g1) },
                           new HashSet<(int, Guid)> { (2, g2) },
                           new Dictionary<string, (int, Guid)>() { { "1", (3, g3) } } ) );
        } );
        o.ToString().ShouldBe( $$$"""{"Records":[{"List":[[1,"{{{g1}}}"]],"Set":[[2,"{{{g2}}}"]],"Dic":{"1":[3,"{{{g3}}}"]}}]}""" );

        JsonTestHelper.Roundtrip( directory, o );
    }
    public record struct RecNullable( List<(int A, Guid)?> List, HashSet<(int, Guid B)?> Set, Dictionary<string, (int C, Guid D)?> Dic );

    public partial interface IWithRecordNullable : IPoco
    {
        IList<RecNullable> Records { get; }
    }

    [Test]
    public async Task collections_of_nullable_records_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithRecordNullable ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var f = auto.Services.GetRequiredService<IPocoFactory<IWithRecordNullable>>();

        var g1 = Guid.NewGuid();
        var g2 = Guid.NewGuid();
        var g3 = Guid.NewGuid();
        var o = f.Create( o =>
        {
            o.Records.Add( new RecNullable( new List<(int, Guid)?> { (1, g1), null },
                           new HashSet<(int, Guid)?> { (2, g2), null },
                           new Dictionary<string, (int, Guid)?>() { { "1", (3, g3) }, { "2", null } } ) );
        } );
        o.ToString().ShouldBe( $$$"""{"Records":[{"List":[[1,"{{{g1}}}"],null],"Set":[[2,"{{{g2}}}"],null],"Dic":{"1":[3,"{{{g3}}}"],"2":null}}]}""" );

        JsonTestHelper.Roundtrip( directory, o );
    }

    public partial interface IWithRecordWithPoco : IPoco
    {
        IList<(int, IWithRecord)> Recs { get; }
    }

    [Test]
    public async Task collections_of_records_with_Poco_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithRecordWithPoco ), typeof( IWithRecord ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var o = directory.Create<IWithRecordWithPoco>();
        o.Recs.Add( (1, directory.Create<IWithRecord>()) );

        o.ToString().ShouldBe( $$$"""{"Recs":[[1,{"Records":[]}]]}""" );

        JsonTestHelper.Roundtrip( directory, o );
    }

    public partial interface IWithRecordWithNullablePoco : IPoco
    {
        IList<(int, IWithRecord?)> Recs { get; }
    }


    [Test]
    public async Task collections_of_records_with_nullable_Poco_serialization_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( IWithRecordWithNullablePoco ), typeof( IWithRecord ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var directory = auto.Services.GetRequiredService<PocoDirectory>();

        var o = directory.Create<IWithRecordWithNullablePoco>();
        o.Recs.Add( (1, directory.Create<IWithRecord>()) );
        o.Recs.Add( (2, null) );

        o.ToString().ShouldBe( $$$"""{"Recs":[[1,{"Records":[]}],[2,null]]}""" );

        JsonTestHelper.Roundtrip( directory, o );
    }

}
