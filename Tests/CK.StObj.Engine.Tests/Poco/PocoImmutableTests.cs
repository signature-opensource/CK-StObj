using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Linq;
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

    [CKTypeDefiner]
    public partial interface INamed : IPoco
    {
        string Name { get; set; }
    }

    public partial interface IItem : INamed
    {
    }

    public partial interface IHolder : IPoco
    {
        IItem Item { get; }
        IItem? Optional { get; set; }
        INamed? Named { get; set; }
        IItem? Same1 { get; set; }
        IItem? Same2 { get; set; }
    }

    [Test]
    public async Task ToImmutable_converts_the_Poco_properties_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IHolder ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var shared = d.Create<IItem>( x => x.Name = "Shared" );
        var o = d.Create<IHolder>( h =>
        {
            h.Item.Name = "Item";
            h.Named = d.Create<IItem>( x => x.Name = "Named" );
            h.Same1 = shared;
            h.Same2 = shared;
        } );
        IImmutableHolder i = o.ToImmutable();
        i.Item.Name.ShouldBe( "Item" );
        i.Optional.ShouldBeNull();
        i.Named.ShouldBeAssignableTo<IImmutableItem>().Name.ShouldBe( "Named" );
        i.Same1!.Name.ShouldBe( "Shared" );
        i.Same1.ShouldNotBeSameAs( i.Same2 );
        o.Item.Name = "Changed";
        i.Item.Name.ShouldBe( "Item" );
        ((INamed)o.Item).ToImmutable().ShouldBeAssignableTo<IImmutableNamed>();

        IHolder m = i.ToMutable();
        m.Item.Name.ShouldBe( "Item" );
        m.Named.ShouldBeAssignableTo<IItem>().Name.ShouldBe( "Named" );
        m.Optional.ShouldBeNull();
    }

    public partial interface IWithLists : IPoco
    {
        IList<IItem> Items { get; }
        IList<IItem?> NullableItems { get; }
        IItem[] ItemArray { get; set; }
    }

    [Test]
    public async Task lists_and_arrays_of_Pocos_hold_read_only_Pocos_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithLists ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithLists>( w =>
        {
            w.Items.Add( d.Create<IItem>( x => x.Name = "A" ) );
            w.NullableItems.Add( null );
            w.ItemArray = [d.Create<IItem>( x => x.Name = "B" )];
        } );
        IImmutableWithLists i = o.ToImmutable();
        i.Items.Single().ShouldBeAssignableTo<IImmutableItem>().Name.ShouldBe( "A" );
        i.NullableItems.Single().ShouldBeNull();
        i.ItemArray.Single().Name.ShouldBe( "B" );
        o.Items.Clear();
        i.Items.Count.ShouldBe( 1 );

        IWithLists m = i.ToMutable();
        m.Items.Single().Name.ShouldBe( "A" );
        m.NullableItems.Single().ShouldBeNull();
        m.ItemArray.Single().Name.ShouldBe( "B" );
        m.Items.Add( d.Create<IItem>() );
        i.Items.Count.ShouldBe( 1 );
    }

    public partial interface IWithPlainLists : IPoco
    {
        IList<string> Names { get; }
        IList<IItem> Items { get; }
        IList<int> Numbers { get; }
        List<(int Count, List<string> Names)> Records { get; set; }
    }

    [Test]
    public async Task lists_are_held_as_arrays_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithPlainLists ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithPlainLists>( w =>
        {
            w.Names.Add( "n" );
            w.Items.Add( d.Create<IItem>( x => x.Name = "A" ) );
            w.Numbers.Add( 1 );
            w.Records = [(2, ["r"])];
        } );
        IImmutableWithPlainLists i = o.ToImmutable();
        i.Names.ShouldBeOfType<string[]>().ShouldBe( new[] { "n" } );
        i.Items.ShouldBeAssignableTo<IImmutableItem[]>()!.Single().Name.ShouldBe( "A" );
        i.Records.Single().Names.ShouldBeOfType<string[]>().ShouldBe( new[] { "r" } );
        // An array of value types has no IReadOnlyList<object> or IReadOnlyList<int?> view: it stays a covariant list.
        i.Numbers.ShouldBeOfType<CovariantHelpers.CovNotNullValueList<int>>().ShouldBe( new[] { 1 } );

        IWithPlainLists m = i.ToMutable();
        m.Names.ShouldBe( new[] { "n" } );
        m.Items.Single().Name.ShouldBe( "A" );
        m.Records.Single().Names.ShouldBe( new[] { "r" } );
        m.Names.Add( "more" );
        m.Records[0].Names.Add( "more" );
        i.Names.Count.ShouldBe( 1 );
        i.Records.Single().Names.Count.ShouldBe( 1 );
    }

    public partial interface IWithMaps : IPoco
    {
        IDictionary<string, IItem> Items { get; }
        IDictionary<string, IItem?> NullableItems { get; }
    }

    [Test]
    public async Task dictionaries_whose_values_change_are_converted_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithMaps ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithMaps>( w =>
        {
            w.Items.Add( "a", d.Create<IItem>( x => x.Name = "A" ) );
            w.NullableItems.Add( "n", null );
        } );
        IImmutableWithMaps i = o.ToImmutable();
        i.Items["a"].ShouldBeAssignableTo<IImmutableItem>().Name.ShouldBe( "A" );
        i.NullableItems["n"].ShouldBeNull();

        IWithMaps m = i.ToMutable();
        m.Items["a"].Name.ShouldBe( "A" );
        m.NullableItems["n"].ShouldBeNull();
    }

    public partial interface IWithRecords : IPoco
    {
        List<(int Count, List<string> Names)> RecordList { get; set; }
        List<(int Count, IItem? Item)?> PocoRecords { get; set; }
        IDictionary<string, (int Count, List<string> Names)> RecordMap { get; }
    }

    [Test]
    public async Task anonymous_records_holding_collections_are_converted_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithRecords ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithRecords>( w =>
        {
            w.RecordList = [(2, ["y"])];
            w.PocoRecords = [(3, d.Create<IItem>( x => x.Name = "P" )), null];
            w.RecordMap.Add( "k", (4, ["m"]) );
        } );
        IImmutableWithRecords i = o.ToImmutable();
        i.RecordList.Single().Count.ShouldBe( 2 );
        i.RecordList.Single().Names.ShouldBe( ["y"] );
        i.PocoRecords[0]!.Value.Item.ShouldBeAssignableTo<IImmutableItem>()!.Name.ShouldBe( "P" );
        i.PocoRecords[1].ShouldBeNull();
        i.RecordMap["k"].Names.ShouldBe( ["m"] );
        o.RecordList[0].Names.Add( "z" );
        i.RecordList.Single().Names.ShouldBe( ["y"] );

        IWithRecords m = i.ToMutable();
        m.RecordList.Single().Names.ShouldBe( ["y"] );
        m.PocoRecords[0]!.Value.Item!.Name.ShouldBe( "P" );
        m.PocoRecords[1].ShouldBeNull();
        m.RecordMap["k"].Names.ShouldBe( ["m"] );
    }

    public partial interface IWithAny : IPoco
    {
        object? Any { get; set; }
        IList<object> Objects { get; }
    }

    [Test]
    public async Task object_values_holding_a_Poco_become_read_only_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithAny ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithAny>( w =>
        {
            w.Any = d.Create<IItem>( x => x.Name = "Any" );
            w.Objects.Add( d.Create<IItem>( x => x.Name = "InList" ) );
            w.Objects.Add( "Text" );
        } );
        IImmutableWithAny i = o.ToImmutable();
        i.Any.ShouldBeAssignableTo<IImmutableItem>()!.Name.ShouldBe( "Any" );
        i.Objects[0].ShouldBeAssignableTo<IImmutableItem>()!.Name.ShouldBe( "InList" );
        i.Objects[1].ShouldBe( "Text" );

        IWithAny m = i.ToMutable();
        m.Any.ShouldBeAssignableTo<IItem>()!.Name.ShouldBe( "Any" );
        m.Objects[0].ShouldBeAssignableTo<IItem>();

        // A read-only Poco in a mutable object property: kept by ToImmutable(), shared by Clone().
        var ro = d.Create<IItem>( x => x.Name = "RO" ).ToImmutable();
        var o2 = d.Create<IWithAny>( w => w.Any = ro );
        o2.Clone().Any.ShouldBeSameAs( ro );
        o2.ToImmutable().Any.ShouldBeSameAs( ro );
    }

    public partial interface IWithDefault : IPoco
    {
        IList<IItem> Items { get; }
        [AutoImplementationClaim] int Count => Items.Count;
        [AutoImplementationClaim] IItem? First => Items.FirstOrDefault();
        [AutoImplementationClaim] IReadOnlyList<IItem> View => Items.ToArray();
    }

    [Test]
    public async Task twin_properties_with_a_body_run_on_the_read_only_Poco_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithDefault ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithDefault>( w => { w.Items.Add( d.Create<IItem>( x => x.Name = "A" ) ); w.Items.Add( d.Create<IItem>() ); } );
        IImmutableWithDefault i = o.ToImmutable();
        i.Count.ShouldBe( 2 );
        // The twin carries the body: it reads the read-only items, with no copy.
        i.First.ShouldBeSameAs( i.Items[0] );
        i.View.Count.ShouldBe( 2 );
        i.View[0].ShouldBeSameAs( i.Items[0] );
        o.Items.Clear();
        i.Count.ShouldBe( 2 );
    }

    [CKTypeDefiner]
    public partial interface IWithSome : IPoco { IPoco Some { get; } }
    public partial interface IResolveSome : IWithSome { new IItem Some { get; set; } }

    [CKTypeDefiner]
    public partial interface IWithPocoList : IPoco { IReadOnlyList<IPoco> Pocos { get; } }
    public partial interface IResolvePocoList : IWithPocoList { new IList<IItem> Pocos { get; } }

    [CKTypeDefiner]
    public partial interface IWithPocoMap : IPoco { IReadOnlyDictionary<string, IPoco> Map { get; } }
    public partial interface IResolvePocoMap : IWithPocoMap { new IDictionary<string, IItem> Map { get; } }

    [CKTypeDefiner]
    public partial interface IGenericBase<T> : IPoco { }

    public partial interface IWithNamedTupleBase : IGenericBase<(int A, string B)> { }

    [Test]
    public async Task a_generic_base_with_a_named_tuple_argument_compiles_Async()
    {
        // The explicit implementations of IGenericBase<(int A, string B)> and of its twin must repeat the names (CS0540).
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IWithNamedTupleBase ) );
        await using var auto = (await configuration.RunSuccessfullyAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        IImmutableGenericBase<(int A, string B)> i = d.Create<IWithNamedTupleBase>().ToImmutable();
        i.ToMutable().ShouldBeAssignableTo<IWithNamedTupleBase>();
    }

    [Test]
    public async Task twin_views_typed_IPoco_hold_the_read_only_Pocos_Async()
    {
        // The twin generator maps IPoco to IImmutablePoco: the views hand out the read-only Pocos, with no copy.
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithSome ), typeof( IResolveSome ), typeof( IWithPocoList ), typeof( IResolvePocoList ),
                                              typeof( IWithPocoMap ), typeof( IResolvePocoMap ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IResolveSome>( r => r.Some = d.Create<IItem>( x => x.Name = "S" ) );
        IImmutableResolveSome i = o.ToImmutable();
        i.Some.Name.ShouldBe( "S" );
        ((IImmutableWithSome)i).Some.ShouldBeSameAs( i.Some );

        var l = d.Create<IResolvePocoList>( r => r.Pocos.Add( d.Create<IItem>( x => x.Name = "L" ) ) );
        IImmutableResolvePocoList il = l.ToImmutable();
        il.Pocos.Single().Name.ShouldBe( "L" );
        ((IImmutableWithPocoList)il).Pocos.Single().ShouldBeSameAs( il.Pocos.Single() );

        var m = d.Create<IResolvePocoMap>( r => r.Map.Add( "k", d.Create<IItem>( x => x.Name = "M" ) ) );
        IImmutableResolvePocoMap im = m.ToImmutable();
        im.Map["k"].Name.ShouldBe( "M" );
        ((IImmutableWithPocoMap)im).Map["k"].ShouldBeSameAs( im.Map["k"] );
    }

    [Test]
    public async Task the_directory_finds_a_family_from_its_twins_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IBasic ), typeof( IBasicMore ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var f = d.Find( typeof( IBasicMore ) ).ShouldNotBeNull();
        d.Find( typeof( IImmutableBasicMore ) ).ShouldBeSameAs( f );
        d.Find( typeof( IImmutableBasic ) ).ShouldBeSameAs( f );
        d.Find( d.Create<IBasicMore>().ToImmutable().GetType() ).ShouldBeSameAs( f );
    }

    [Test]
    public async Task a_Poco_interface_without_a_twin_is_an_error_Async()
    {
        // An assembly compiled without the CK.Abstractions source generator (an older package): its Poco interfaces
        // declare no ToImmutable().
        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "PocoWithoutTwin",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText( "namespace Old { public interface IOld : CK.Core.IPoco { int Value { get; set; } } }" )],
            new[] { typeof( object ).Assembly.Location,
                    System.IO.Path.Combine( System.IO.Path.GetDirectoryName( typeof( object ).Assembly.Location )!, "System.Runtime.dll" ),
                    typeof( IPoco ).Assembly.Location }
                .Select( p => Microsoft.CodeAnalysis.MetadataReference.CreateFromFile( p ) ),
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions( Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary ) );
        var path = System.IO.Path.Combine( System.IO.Path.GetTempPath(), $"PocoWithoutTwin-{System.Guid.NewGuid():N}.dll" );
        using( var file = System.IO.File.Create( path ) )
        {
            var emit = compilation.Emit( file );
            emit.Success.ShouldBeTrue( string.Join( '\n', emit.Diagnostics ) );
        }
        var old = System.Reflection.Assembly.LoadFrom( path ).GetType( "Old.IOld", throwOnError: true )!;

        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( old );
        await configuration.GetFailedAutomaticServicesAsync( "Poco interface 'Old.IOld' has no immutable twin" );
    }

    [Test]
    public async Task the_BigOne_round_trips_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( PocoCloneAndCreateTests.IItem ), typeof( PocoCloneAndCreateTests.IBigOne ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<PocoCloneAndCreateTests.IBigOne>( b =>
        {
            b.Power = 42;
            b.Text = "Text";
            b.Array = [1, 2, 3];
            b.Items.Add( d.Create<PocoCloneAndCreateTests.IItem>( i => { i.Name = "Item1"; i.Values.Add( 1 ); } ) );
            b.Map.Add( "Key", d.Create<PocoCloneAndCreateTests.IItem>( i => i.Name = "InMap" ) );
            b.Tags.Add( "Tag" );
            b.Item.Name = "Item";
            b.Item.Values.Add( 3712 );
            b.OptionalItem = d.Create<PocoCloneAndCreateTests.IItem>( i => i.Name = "Optional" );
            b.Any = d.Create<PocoCloneAndCreateTests.IItem>( i => i.Name = "Any" );
            b.Record.Count = 1;
            b.Record.Name = "Name";
            b.RecordList = [(1, ["InRecord"])];
            b.NullableItems.Add( null );
            b.NullableItems.Add( d.Create<PocoCloneAndCreateTests.IItem>( i => i.Name = "NotNull" ) );
            b.ItemArray = [d.Create<PocoCloneAndCreateTests.IItem>( i => i.Name = "InArray" )];
        } );

        var back = o.ToImmutable().ToMutable();
        back.ShouldNotBeSameAs( o );

        back.Power.ShouldBe( 42 );
        back.Text.ShouldBe( "Text" );
        back.Array.ShouldBe( [1, 2, 3] );
        back.Array.ShouldNotBeSameAs( o.Array );

        back.Items.Single().Name.ShouldBe( "Item1" );
        back.Items.Single().ShouldNotBeSameAs( o.Items.Single() );
        back.Items.Single().Values.ShouldBe( [1] );
        back.Items.Single().Values.ShouldNotBeSameAs( o.Items.Single().Values );

        back.Map["Key"].Name.ShouldBe( "InMap" );
        back.Map["Key"].ShouldNotBeSameAs( o.Map["Key"] );
        back.Tags.ShouldBe( ["Tag"] );
        back.Tags.ShouldNotBeSameAs( o.Tags );

        back.Item.Name.ShouldBe( "Item" );
        back.Item.ShouldNotBeSameAs( o.Item );
        back.Item.Values.ShouldBe( [3712] );

        back.OptionalItem.ShouldNotBeNull().Name.ShouldBe( "Optional" );
        back.OptionalItem.ShouldNotBeSameAs( o.OptionalItem );

        back.Any.ShouldBeAssignableTo<PocoCloneAndCreateTests.IItem>().ShouldNotBeNull().Name.ShouldBe( "Any" );
        back.Any.ShouldNotBeSameAs( o.Any );

        back.Record.Count.ShouldBe( 1 );
        back.Record.Name.ShouldBe( "Name" );
        back.RecordList.ShouldNotBeSameAs( o.RecordList );
        back.RecordList[0].Names.ShouldBe( ["InRecord"] );
        back.RecordList[0].Names.ShouldNotBeSameAs( o.RecordList[0].Names );

        back.NullableItems.Count.ShouldBe( 2 );
        back.NullableItems[0].ShouldBeNull();
        back.NullableItems[1].ShouldNotBeNull().Name.ShouldBe( "NotNull" );
        back.NullableItems[1].ShouldNotBeSameAs( o.NullableItems[1] );

        back.ItemArray.Single().Name.ShouldBe( "InArray" );
        back.ItemArray.ShouldNotBeSameAs( o.ItemArray );
        back.ItemArray[0].ShouldNotBeSameAs( o.ItemArray[0] );
    }

    public partial interface IWithAbstractReadOnly : IPoco
    {
        int Power { get; set; }
        string Name { get; }
        IReadOnlyDictionary<string, IItem>? Map { get; }
        IReadOnlyList<IPoco>? Pocos { get; }
        IItem[] Fixed { get; }
        IItem[]? MaybeFixed { get; }
    }

    [Test]
    public async Task abstract_read_only_fields_keep_their_default_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithAbstractReadOnly ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithAbstractReadOnly>( w => w.Power = 3 );
        IImmutableWithAbstractReadOnly i = o.ToImmutable();
        i.Power.ShouldBe( 3 );
        i.Name.ShouldBe( o.Name );
        i.Map.ShouldBeNull();
        i.Pocos.ShouldBeNull();
        i.Fixed.ShouldNotBeNull().ShouldBeEmpty();
        i.MaybeFixed.ShouldBeNull();
        i.ToMutable().Name.ShouldBe( o.Name );
        i.ToMutable().Fixed.ShouldBeEmpty();
    }

    [CKTypeDefiner]
    public partial interface IHasObjects : IPoco
    {
        IReadOnlyList<object> Recs { get; }
        IReadOnlyDictionary<int, object?> RecMap { get; }
    }

    public partial interface IRecHolder : IHasObjects
    {
        new IList<(int A, IItem B)> Recs { get; }
        new IDictionary<int, (int A, IItem? B)?> RecMap { get; }
    }

    [Test]
    public async Task object_views_of_changed_records_hold_read_only_records_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IHasObjects ), typeof( IRecHolder ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IRecHolder>( r =>
        {
            r.Recs.Add( (1, d.Create<IItem>( x => x.Name = "L" )) );
            r.RecMap.Add( 2, (2, d.Create<IItem>( x => x.Name = "M" )) );
            r.RecMap.Add( 3, null );
        } );
        IImmutableRecHolder i = o.ToImmutable();
        i.Recs.Single().B.Name.ShouldBe( "L" );
        i.RecMap[2]!.Value.B.ShouldBeAssignableTo<IImmutableItem>()!.Name.ShouldBe( "M" );
        i.RecMap[3].ShouldBeNull();

        var view = (IImmutableHasObjects)i;
        view.Recs.Single().ShouldBeOfType<(int, IImmutableItem)>().Item2.Name.ShouldBe( "L" );
        view.RecMap[2].ShouldBeOfType<(int, IImmutableItem?)>().Item2!.Name.ShouldBe( "M" );

        IRecHolder m = i.ToMutable();
        m.Recs.Single().B.Name.ShouldBe( "L" );
        m.RecMap[2]!.Value.B!.Name.ShouldBe( "M" );
        m.RecMap[3].ShouldBeNull();
    }

    public partial interface IWithJagged : IPoco
    {
        IItem[][] Jagged { get; set; }
        IList<(int A, IItem[][] B)> Recs { get; }
    }

    [Test]
    public async Task arrays_of_arrays_of_Pocos_are_converted_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithJagged ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var item = d.Create<IItem>( x => x.Name = "J" );
        var o = d.Create<IWithJagged>( w =>
        {
            w.Jagged = [[item], []];
            w.Recs.Add( (1, [[d.Create<IItem>( x => x.Name = "R" )]]) );
        } );
        IImmutableWithJagged i = o.ToImmutable();
        i.Jagged[0].Single().ShouldBeAssignableTo<IImmutableItem>()!.Name.ShouldBe( "J" );
        i.Jagged[1].ShouldBeEmpty();
        i.Recs.Single().B[0].Single().Name.ShouldBe( "R" );

        IWithJagged m = i.ToMutable();
        m.Jagged[0].Single().Name.ShouldBe( "J" );
        m.Jagged[0][0].ShouldNotBeSameAs( item );
        m.Jagged[1].ShouldBeEmpty();
        m.Recs.Single().B[0][0].Name.ShouldBe( "R" );
    }

    public partial interface IWithArraysOfMaps : IPoco
    {
        Dictionary<string, int[]>[] MapArray { get; set; }
        (int A, Dictionary<string, int[]> B)[] RecArray { get; set; }
    }

    [Test]
    public async Task dictionaries_of_collections_are_converted_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IWithArraysOfMaps ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithArraysOfMaps>( w =>
        {
            w.MapArray = [new Dictionary<string, int[]> { { "a", [1, 2] } }];
            w.RecArray = [(1, new Dictionary<string, int[]> { { "b", [3] } })];
        } );
        IImmutableWithArraysOfMaps i = o.ToImmutable();
        i.MapArray.Single()["a"].ShouldBe( [1, 2] );
        i.RecArray.Single().B["b"].ShouldBe( [3] );
        o.MapArray[0]["a"][0] = 9;
        i.MapArray.Single()["a"][0].ShouldBe( 1 );

        IWithArraysOfMaps m = i.ToMutable();
        m.MapArray.Single()["a"].ShouldBe( [1, 2] );
        m.RecArray.Single().B["b"].ShouldBe( [3] );
    }

    public interface IHasLabel
    {
        string ToImmutable() => "label";
    }

    public partial interface IWithForeignToImmutable : IPoco, IHasLabel
    {
        int Value { get; set; }
    }

    [Test]
    public async Task only_Poco_interfaces_get_ToImmutable_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IWithForeignToImmutable ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IWithForeignToImmutable>( w => w.Value = 1 );
        ((IHasLabel)o).ToImmutable().ShouldBe( "label" );
        o.ToImmutable().Value.ShouldBe( 1 );
    }

    public partial interface IChain : IPoco
    {
        IMiddle Middle { get; }
        IList<int> Numbers { get; }
    }

    public partial interface IMiddle : IPoco
    {
        ILeaf Leaf { get; }
        IDictionary<string, IItem> Map { get; }
    }

    public partial interface ILeaf : IPoco
    {
        IList<IItem> Items { get; }
    }

    [Test]
    public async Task ToMutable_allocates_no_more_than_Clone_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IChain ), typeof( IMiddle ), typeof( ILeaf ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = d.Create<IChain>( c =>
        {
            c.Numbers.Add( 1 );
            c.Middle.Map.Add( "a", d.Create<IItem>( x => x.Name = "A" ) );
            c.Middle.Leaf.Items.Add( d.Create<IItem>( x => x.Name = "L" ) );
        } );
        var i = o.ToImmutable();
        // The first calls compile the code.
        o.Clone();
        i.ToMutable();

        var start = System.GC.GetAllocatedBytesForCurrentThread();
        o.Clone();
        var clone = System.GC.GetAllocatedBytesForCurrentThread() - start;
        start = System.GC.GetAllocatedBytesForCurrentThread();
        var m = i.ToMutable();
        var toMutable = System.GC.GetAllocatedBytesForCurrentThread() - start;

        // Like Clone(), ToMutable() fills the Pocos and collections of the getter-only properties that the default
        // constructor created: it doesn't build a second subtree.
        toMutable.ShouldBeLessThanOrEqualTo( clone );
        m.Numbers.ShouldBe( new[] { 1 } );
        m.Middle.Map["a"].Name.ShouldBe( "A" );
        m.Middle.Leaf.Items.Single().Name.ShouldBe( "L" );
    }
}
