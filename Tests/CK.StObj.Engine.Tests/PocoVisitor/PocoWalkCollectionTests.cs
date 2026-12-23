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
public partial class PocoWalkCollectionTests
{
    public record struct WalkRecord( int X, string Label );

    public partial interface IWalkBag : IPoco
    {
        ref WalkRecord Rec { get; }
        ref WalkRecord? NRec { get; }
        ref (int A, string B) Pair { get; }
        int[] Arr { get; set; }
        IList<int> Ints { get; }
        ISet<string> Tags { get; }
        IDictionary<string, int> ByName { get; }
        IDictionary<int, PocoWalkTests.IWalkAttachment> ById { get; }
    }

    static async Task<(AutomaticServices Auto, PocoDirectory D)> CreateAsync()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IWalkBag ), typeof( PocoWalkTests.IWalkNote ), typeof( PocoWalkTests.IWalkAttachment ) );
        var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        return (auto, auto.Services.GetRequiredService<PocoDirectory>());
    }

    static (IWalkBag Bag, PocoWalkTests.IWalkAttachment Att) CreateBag( PocoDirectory d )
    {
        var att = d.Create<PocoWalkTests.IWalkAttachment>( a => a.FileName = "f" );
        var bag = d.Create<IWalkBag>( b =>
        {
            b.Rec = new WalkRecord( 1, "L" );
            b.Pair = (2, "P");
            b.Arr = [10, 11];
            b.Ints.Add( 20 );
            b.Tags.Add( "t" );
            b.ByName.Add( "k", 30 );
            b.ById.Add( 40, att );
        } );
        return (bag, att);
    }

    static string[] Record( PocoDirectory d, object root, PocoVisitMode mode = PocoVisitMode.None )
    {
        var v = new RecordingVisitor();
        d.Visit<RecordingVisitor, int>( ref v, root, mode );
        return v.Trace.ToArray();
    }

    // The lines of the field 'index' of the bag: from its "Slot Field index" (excluded) to the next one at the same depth.
    static string[] FieldLines( string[] trace, int index )
    {
        // The bag's own fields are the only "Slot Field" lines at depth 1: count the Enter/Leave depth.
        int depth = 0, start = -1;
        for( int i = 0; i < trace.Length; ++i )
        {
            var l = trace[i];
            if( depth == 1 && l.StartsWith( "Slot Field " ) )
            {
                if( start >= 0 ) return trace[start..i];
                if( l == $"Slot Field {index}" ) start = i + 1;
            }
            if( l.StartsWith( "Enter " ) ) ++depth;
            else if( l == "Leave" || l.StartsWith( "Reference" ) ) { if( l == "Leave" ) --depth; }
            if( depth == 0 && start >= 0 ) return trace[start..i];
        }
        return start >= 0 ? trace[start..] : [];
    }

    [Test]
    public async Task records_and_anonymous_records_are_value_nodes_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (bag, _) = CreateBag( d );
        int rec = d.GetNonNullableFinalTypeIndex( typeof( WalkRecord ) );
        int pair = d.GetNonNullableFinalTypeIndex( typeof( (int, string) ) );
        var trace = Record( d, bag, PocoVisitMode.AllowRefs );
        FieldLines( trace, 0 ).ShouldBe( [$"Enter Record {rec}", "Slot Field 0", "Value Int32 1", "Slot Field 1", "Value String L", "Leave"] );
        FieldLines( trace, 1 ).ShouldBe( ["Value null"] );
        FieldLines( trace, 2 ).ShouldBe( [$"Enter AnonymousRecord {pair}", "Slot Cell 0", "Value Int32 2", "Slot Cell 1", "Value String P", "Leave"] );
        trace.ShouldNotContain( l => l.StartsWith( "Reference" ) );
    }

    [Test]
    public async Task collections_and_dictionaries_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (bag, att) = CreateBag( d );
        int Index( object o ) => d.GetNonNullableFinalTypeIndex( o.GetType() );
        var trace = Record( d, bag );
        FieldLines( trace, 3 ).ShouldBe( [$"Enter Collection {Index( bag.Arr )}", "Slot Item 0", "Value Int32 10", "Slot Item 1", "Value Int32 11", "Leave"] );
        FieldLines( trace, 4 ).ShouldBe( [$"Enter Collection {Index( bag.Ints )}", "Slot Item 0", "Value Int32 20", "Leave"] );
        FieldLines( trace, 5 ).ShouldBe( [$"Enter Collection {Index( bag.Tags )}", "Slot Item 0", "Value String t", "Leave"] );
        int byName = Index( bag.ByName );
        FieldLines( trace, 6 ).ShouldBe( [$"Enter Dictionary {byName}", "Slot Item 0", $"Enter Entry {byName}", "Slot Key 0", "Value String k", "Slot Value 1", "Value Int32 30", "Leave", "Leave"] );
        int byId = Index( bag.ById );
        var byIdLines = FieldLines( trace, 7 );
        byIdLines.Take( 7 ).ShouldBe( [$"Enter Dictionary {byId}", "Slot Item 0", $"Enter Entry {byId}", "Slot Key 0", "Value Int32 40", "Slot Value 1", $"Enter Poco {Index( att )}"] );
        byIdLines.TakeLast( 2 ).ShouldBe( ["Leave", "Leave"] );
    }

    [Test]
    public async Task HasStringKeys_is_set_on_string_keyed_dictionaries_and_their_entries_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (bag, _) = CreateBag( d );
        var v = new StringKeysVisitor();
        d.Visit<StringKeysVisitor, int>( ref v, bag );
        v.Lines.ShouldBe( ["Dictionary True", "Entry True", "Dictionary False", "Entry False"] );
    }

    [Test]
    public async Task immutable_collections_walk_like_their_mutable_forms_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (bag, _) = CreateBag( d );
        var mutable = Record( d, bag );
        var immutable = Record( d, bag.ToImmutable() );
        immutable.ShouldBe( mutable.Select( l => l.StartsWith( "Enter" ) ? l + " imm" : l ).ToArray() );
    }

    struct StringKeysVisitor : IPocoVisitor<int>
    {
        public StringKeysVisitor() => Lines = new List<string>();
        public List<string> Lines { get; }
        public static bool VisitsValues => false;
        public bool Enter( in PocoNode n, out object? state )
        {
            if( n.Kind is PocoNodeKind.Dictionary or PocoNodeKind.Entry ) Lines.Add( $"{n.Kind} {n.HasStringKeys}" );
            state = null;
            return true;
        }
        public bool EnterSlot( object? state, in PocoSlot s ) => true;
        public void Value<T>( object? state, in PocoSlot s, in T value ) { }
        public void Child( object? state, in PocoSlot s, int child ) { }
        public int Leave( scoped in PocoNode n, object? state ) => 0;
        public int Reference( scoped in PocoNode n, object? remembered, bool isCycle ) => 0;
    }
}
