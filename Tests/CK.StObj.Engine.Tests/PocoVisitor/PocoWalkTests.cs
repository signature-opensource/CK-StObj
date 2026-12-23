using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Linq;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.PocoVisitor;

[TestFixture]
public partial class PocoWalkTests
{
    public enum WalkKind : long { A = 1, B = 1L << 40 }

    public partial interface IWalkNote : IPoco
    {
        string Title { get; set; }
        int Priority { get; set; }
        IWalkAttachment? Main { get; set; }
        IWalkAttachment? Other { get; set; }
    }

    public partial interface IWalkAttachment : IPoco
    {
        string FileName { get; set; }
        IWalkNote? Back { get; set; }
        byte[]? Data { get; set; }
        WalkKind Kind { get; set; }
    }

    static async Task<(AutomaticServices Auto, PocoDirectory D)> CreateAsync()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IWalkNote ), typeof( IWalkAttachment ) );
        var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        return (auto, auto.Services.GetRequiredService<PocoDirectory>());
    }

    static (IWalkNote Note, IWalkAttachment Att) CreateNote( PocoDirectory d )
    {
        var att = d.Create<IWalkAttachment>( a => { a.FileName = "a"; a.Kind = WalkKind.A; } );
        var note = d.Create<IWalkNote>( n => { n.Title = "T"; n.Priority = 3; n.Main = att; } );
        return (note, att);
    }

    static string[] Record( PocoDirectory d, object root, PocoVisitMode mode = PocoVisitMode.None, int? refused = null )
    {
        var v = new RecordingVisitor();
        if( refused.HasValue ) v.RefusedTypes.Add( refused.Value );
        d.Visit<RecordingVisitor, int>( ref v, root, mode );
        return v.Trace.ToArray();
    }

    [Test]
    public async Task a_Poco_is_walked_field_by_field_in_declaration_order_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (note, att) = CreateNote( d );
        int n = d.GetNonNullableFinalTypeIndex( note.GetType() );
        int a = d.GetNonNullableFinalTypeIndex( att.GetType() );
        Record( d, note ).ShouldBe( [
            "Slot Root 0", $"Enter Poco {n}",
                "Slot Field 0", "Value String T",
                "Slot Field 1", "Value Int32 3",
                "Slot Field 2", $"Enter Poco {a}",
                    "Slot Field 0", "Value String a",
                    "Slot Field 1", "Value null",
                    "Slot Field 2", "Value null",
                    "Slot Field 3", "Value Int64 1",
                "Leave",
                "Slot Field 3", "Value null",
            "Leave" ] );
    }

    [Test]
    public async Task VisitsValues_false_never_calls_Value_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (note, _) = CreateNote( d );
        var v = new CountingVisitor();
        d.Visit<CountingVisitor, int>( ref v, note );
        v.EnterCount.ShouldBe( 2 );
    }

    [TestCase( PocoVisitMode.None )]
    [TestCase( PocoVisitMode.AllowRefs )]
    [TestCase( PocoVisitMode.AllowCycle )]
    public async Task the_three_modes_on_a_shared_Poco_Async( PocoVisitMode mode )
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (note, att) = CreateNote( d );
        note.Other = att;
        var enterAtt = $"Enter Poco {d.GetNonNullableFinalTypeIndex( att.GetType() )}";
        var trace = Record( d, note, mode );
        if( mode == PocoVisitMode.None )
        {
            trace.Count( l => l == enterAtt ).ShouldBe( 2 );
            trace.ShouldNotContain( l => l.StartsWith( "Reference" ) );
        }
        else
        {
            trace.Count( l => l == enterAtt ).ShouldBe( 1 );
            trace.Count( l => l == "Reference False True" ).ShouldBe( 1 );
        }
    }

    [TestCase( PocoVisitMode.None )]
    [TestCase( PocoVisitMode.AllowRefs )]
    [TestCase( PocoVisitMode.AllowCycle )]
    public async Task a_cycle_reaches_Reference_without_entering_again_Async( PocoVisitMode mode )
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (note, att) = CreateNote( d );
        att.Back = note;
        var enterNote = $"Enter Poco {d.GetNonNullableFinalTypeIndex( note.GetType() )}";
        var trace = Record( d, note, mode );
        trace.Count( l => l == enterNote ).ShouldBe( 1 );
        trace.Count( l => l.StartsWith( "Reference" ) ).ShouldBe( 1 );
        trace.ShouldContain( $"Reference True {mode == PocoVisitMode.AllowCycle}" );
    }

    [Test]
    public async Task an_immutable_root_walks_like_its_mutable_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (note, _) = CreateNote( d );
        var mutable = Record( d, note );
        var immutable = Record( d, note.ToImmutable() );
        immutable.ShouldBe( mutable.Select( l => l.StartsWith( "Enter" ) ? l + " imm" : l ).ToArray() );
    }

    [Test]
    public async Task byte_arrays_and_enums_are_single_values_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var att = d.Create<IWalkAttachment>( a => { a.FileName = "a"; a.Data = [1, 2, 3]; a.Kind = WalkKind.B; } );
        var trace = Record( d, att );
        trace.Count( l => l == "Value Byte[] System.Byte[]" ).ShouldBe( 1 );
        trace.ShouldContain( "Value Int64 1099511627776" );
    }

    [Test]
    public async Task Enter_returning_false_skips_the_content_and_still_leaves_Async()
    {
        var (auto, d) = await CreateAsync();
        await using var _ = auto;
        var (note, att) = CreateNote( d );
        int a = d.GetNonNullableFinalTypeIndex( att.GetType() );
        var trace = Record( d, note, refused: a );
        int i = System.Array.IndexOf( trace, $"Enter Poco {a}" );
        i.ShouldBeGreaterThan( 0 );
        trace[i + 1].ShouldBe( "Leave" );
        trace[i + 2].ShouldBe( "Slot Field 3" );
    }
}
