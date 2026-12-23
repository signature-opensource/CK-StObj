using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.PocoVisitor;

[TestFixture]
public partial class PocoWalkPolymorphicTests
{
    [CKTypeDefiner]
    public partial interface IWalkAbstract : IPoco { }

    public partial interface IWalkConcrete : IWalkAbstract
    {
        int V { get; set; }
    }

    [CKTypeDefiner]
    public partial interface IWalkResult<T> : IPoco { }

    public partial interface IWalkIntResult : IWalkResult<int>, IWalkAbstract
    {
        int R { get; set; }
    }

    public partial interface IWalkNoteMore : PocoWalkTests.IWalkNote { }

    public partial interface IWalkBox : IPoco
    {
        object? A { get; set; }
        object? B { get; set; }
        ExtendedCultureInfo? Culture { get; set; }
        IWalkAbstract? Abs { get; set; }
        // Registers List<object> and List<int>.
        IList<object> Items { get; }
        IList<int> Ints { get; }
        IDictionary<string, object> Map { get; }
        // Registers the record and the tuple.
        IList<PocoWalkCollectionTests.WalkRecord> Records { get; }
        IList<(int, string)> Tuples { get; }
    }

    static async Task<(AutomaticServices Auto, PocoDirectory D)> CreateAsync()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IWalkBox ), typeof( IWalkConcrete ), typeof( IWalkIntResult ), typeof( IWalkNoteMore ),
                                              typeof( PocoWalkTests.IWalkNote ), typeof( PocoWalkTests.IWalkAttachment ) );
        var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        return (auto, auto.Services.GetRequiredService<PocoDirectory>());
    }

    static string[] Record( PocoDirectory d, object root, PocoVisitMode mode = PocoVisitMode.None )
    {
        var v = new RecordingVisitor() { Details = true };
        d.Visit<RecordingVisitor, int>( ref v, root, mode );
        return v.Trace.ToArray();
    }

    static string After( string[] trace, string line ) => trace[System.Array.IndexOf( trace, line ) + 1];

    [Test]
    public async Task a_mutable_holds_an_immutable_in_an_object_field_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var note = d.Create<PocoWalkTests.IWalkNote>( n => n.Title = "T" );
        int family = d.GetNonNullableFinalTypeIndex( note.GetType() );
        var box = d.Create<IWalkBox>( b => b.A = note.ToImmutable() );
        var trace = Record( d, box );
        After( trace, $"Slot Field 0 {family} poly" ).ShouldBe( $"Enter Poco {family} imm" );
    }

    [Test]
    public async Task a_Poco_with_two_object_fields_walks_both_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var att = d.Create<PocoWalkTests.IWalkAttachment>( a => a.FileName = "f" );
        int attIndex = d.GetNonNullableFinalTypeIndex( att.GetType() );
        int intIndex = d.GetNonNullableFinalTypeIndex( typeof( int ) );
        var box = d.Create<IWalkBox>( b => { b.A = att; b.B = 42; } );
        var trace = Record( d, box );
        After( trace, $"Slot Field 0 {attIndex} poly" ).ShouldBe( $"Enter Poco {attIndex}" );
        After( trace, $"Slot Field 1 {intIndex} poly" ).ShouldBe( "Value Int32 42" );
    }

    [TestCase( PocoVisitMode.None )]
    [TestCase( PocoVisitMode.AllowRefs )]
    [TestCase( PocoVisitMode.AllowCycle )]
    public async Task a_cycle_through_collections_only_reaches_Reference_Async( PocoVisitMode mode )
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var l = new List<object>();
        l.Add( l );
        var box = d.Create<IWalkBox>( b => b.A = l );
        int listIndex = d.GetNonNullableFinalTypeIndex( l.GetType() );
        var trace = Record( d, box, mode );
        // The box's Items is the other List<object>.
        trace.Count( x => x == $"Enter Collection {listIndex}" ).ShouldBe( 2 );
        trace.Count( x => x.StartsWith( "Reference" ) ).ShouldBe( 1 );
        After( trace, $"Slot Item 0 {listIndex} poly" ).ShouldBe( $"Reference True {mode == PocoVisitMode.AllowCycle}" );
    }

    [Test]
    public async Task read_only_collections_and_cultures_dispatch_on_the_runtime_type_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        // An abstract read-only collection is only a runtime type: the read-only form of a collection held by an object.
        var box = d.Create<IWalkBox>( b => { b.A = new List<int> { 1 }; b.Culture = NormalizedCultureInfo.CodeDefault; } );
        int listIndex = d.GetNonNullableFinalTypeIndex( typeof( List<int> ) );
        int cultureIndex = d.GetNonNullableFinalTypeIndex( typeof( NormalizedCultureInfo ) );
        var trace = Record( d, box );
        After( trace, $"Slot Field 0 {listIndex} poly" ).ShouldBe( $"Enter Collection {listIndex}" );
        After( trace, $"Slot Field 2 {cultureIndex} poly" ).ShouldStartWith( "Value NormalizedCultureInfo " );
        var roTrace = Record( d, box.ToImmutable() );
        roTrace.ShouldContain( l => l.StartsWith( "Value NormalizedCultureInfo " ) );
        After( roTrace, $"Slot Field 0 {listIndex} poly" ).ShouldBe( $"Enter Collection {listIndex} imm" );
    }

    [Test]
    public async Task secondary_and_generic_Pocos_walk_as_their_primary_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var more = d.Create<IWalkNoteMore>( n => n.Title = "M" );
        int noteIndex = d.GetNonNullableFinalTypeIndex( d.Create<PocoWalkTests.IWalkNote>().GetType() );
        Record( d, more )[1].ShouldBe( $"Enter Poco {noteIndex}" );

        var result = d.Create<IWalkIntResult>( r => r.R = 3 );
        int resultIndex = d.GetNonNullableFinalTypeIndex( result.GetType() );
        var box = d.Create<IWalkBox>( b => b.Abs = result );
        var trace = Record( d, box );
        After( trace, $"Slot Field 3 {resultIndex} poly" ).ShouldBe( $"Enter Poco {resultIndex}" );
        trace.ShouldContain( "Value Int32 3" );
    }

    [Test]
    public async Task an_unknown_runtime_type_reaches_Value_with_index_minus_one_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var box = d.Create<IWalkBox>( b => b.A = new System.Text.StringBuilder( "sb" ) );
        var trace = Record( d, box );
        After( trace, "Slot Field 0 -1 poly out" ).ShouldBe( "Value Object sb" );
    }

    [Test]
    public async Task polymorphic_items_and_dictionary_values_carry_their_runtime_type_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var box = d.Create<IWalkBox>( b => { b.Items.Add( "x" ); b.Map.Add( "k", 42 ); } );
        int stringIndex = d.GetNonNullableFinalTypeIndex( typeof( string ) );
        int intIndex = d.GetNonNullableFinalTypeIndex( typeof( int ) );
        int mapIndex = d.GetNonNullableFinalTypeIndex( box.Map.GetType() );
        var trace = Record( d, box );
        After( trace, $"Slot Item 0 {stringIndex} poly" ).ShouldBe( "Value String x" );
        After( trace, $"Slot Item 0 {intIndex} poly" ).ShouldBe( $"Enter Entry {mapIndex}" );
        After( trace, $"Slot Value 1 {intIndex} poly" ).ShouldBe( "Value Int32 42" );
    }

    [Test]
    public async Task records_held_by_an_object_are_record_nodes_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var box = d.Create<IWalkBox>( b => { b.A = new PocoWalkCollectionTests.WalkRecord( 1, "L" ); b.B = (2, "P"); } );
        int rec = d.GetNonNullableFinalTypeIndex( typeof( PocoWalkCollectionTests.WalkRecord ) );
        int pair = d.GetNonNullableFinalTypeIndex( typeof( (int, string) ) );
        var trace = Record( d, box );
        After( trace, $"Slot Field 0 {rec} poly" ).ShouldBe( $"Enter Record {rec}" );
        After( trace, $"Slot Field 1 {pair} poly" ).ShouldBe( $"Enter AnonymousRecord {pair}" );
        Record( d, box.ToImmutable() ).ShouldContain( $"Enter Record {rec}" );
    }

    [Test]
    public async Task a_value_root_and_a_collection_root_are_dispatched_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        int intIndex = d.GetNonNullableFinalTypeIndex( typeof( int ) );
        Record( d, 42 ).ShouldBe( [$"Slot Root 0 {intIndex} poly", "Value Int32 42"] );
        var l = new List<object> { 1 };
        int listIndex = d.GetNonNullableFinalTypeIndex( l.GetType() );
        Record( d, l ).ShouldBe( [$"Slot Root 0 {listIndex} poly", $"Enter Collection {listIndex}", $"Slot Item 0 {intIndex} poly", "Value Int32 1", "Leave"] );
    }
}
