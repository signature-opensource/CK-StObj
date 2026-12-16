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

// A named record that holds a Poco or a collection has a read-only twin ImmutableX (CK.Abstractions source generator).
// A Poco field can only hold a read-only compliant record (by ref): such records are in collections, in records and in objects.
public partial class PocoImmutableTests
{
    public record struct Tagged( string Name, List<string> Tags, IItem? Owner );
    public record struct MaybeTags( List<string>? Tags );
    public record struct Outer( Tagged Inner, int Count );
    // No twin: an object is not mapped. Its value becomes read-only in place.
    public record struct WithAny( object? Any );

    public partial interface IWithNamedRecords : IPoco
    {
        IList<Tagged> Recs { get; }
        IList<Tagged?> Opts { get; }
        IList<MaybeTags?> Maybes { get; }
        IDictionary<string, Tagged> ByName { get; }
        IList<(Tagged T, int N)> Pairs { get; }
        IList<Outer> Outs { get; }
        IList<WithAny> Ws { get; }
    }

    static IWithNamedRecords CreateWithNamedRecords( PocoDirectory d ) => d.Create<IWithNamedRecords>( w =>
    {
        w.Recs.Add( new Tagged( "R", ["t"], d.Create<IItem>( x => x.Name = "A" ) ) );
        w.Opts.Add( new Tagged( "O", ["o"], null ) );
        w.Opts.Add( null );
        w.Maybes.Add( new MaybeTags( null ) );
        w.ByName.Add( "k", new Tagged( "K", ["v"], null ) );
        w.Pairs.Add( (new Tagged( "P", ["p"], null ), 1) );
        w.Outs.Add( new Outer( new Tagged( "I", ["i"], null ), 2 ) );
        w.Ws.Add( new WithAny( d.Create<IItem>( x => x.Name = "B" ) ) );
    } );

    [Test]
    public async Task named_records_holding_a_Poco_or_a_collection_are_read_only_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithNamedRecords ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        IImmutableWithNamedRecords i = CreateWithNamedRecords( d ).ToImmutable();
        i.Recs.ShouldBeOfType<CovariantHelpers.CovNotNullValueList<ImmutableTagged>>();
        var rec = i.Recs.Single();
        rec.Name.ShouldBe( "R" );
        rec.Tags.ShouldBeOfType<string[]>().ShouldBe( ["t"] );
        rec.Owner.ShouldNotBeAssignableTo<IItem>();
        rec.Owner!.Name.ShouldBe( "A" );
        i.Opts[0]!.Value.Tags.ShouldBe( ["o"] );
        i.Opts[1].ShouldBeNull();
        i.Maybes.Single()!.Value.Tags.ShouldBeNull();
        i.ByName["k"].Tags.ShouldBeOfType<string[]>().ShouldBe( ["v"] );
        i.Pairs.Single().T.Tags.ShouldBe( ["p"] );
        i.Pairs.Single().N.ShouldBe( 1 );
        i.Outs.Single().Inner.Tags.ShouldBeOfType<string[]>().ShouldBe( ["i"] );
        i.Outs.Single().Count.ShouldBe( 2 );
        i.Ws.Single().Any.ShouldBeAssignableTo<IImmutableItem>()!.Name.ShouldBe( "B" );
    }

    [Test]
    public async Task named_records_are_isolated_and_round_trip_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IItem ), typeof( IWithNamedRecords ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var d = auto.Services.GetRequiredService<PocoDirectory>();

        var o = CreateWithNamedRecords( d );
        IImmutableWithNamedRecords i = o.ToImmutable();
        o.Recs[0].Tags.Add( "later" );
        o.Recs[0].Owner!.Name = "Changed";
        ((IItem)o.Ws[0].Any!).Name = "Changed";
        i.Recs.Single().Tags.ShouldBe( ["t"] );
        i.Recs.Single().Owner!.Name.ShouldBe( "A" );
        ((IImmutableItem)i.Ws.Single().Any!).Name.ShouldBe( "B" );

        IWithNamedRecords m = i.ToMutable();
        m.Recs.Single().Name.ShouldBe( "R" );
        m.Recs.Single().Tags.ShouldBeOfType<List<string>>().ShouldBe( ["t"] );
        m.Recs.Single().Owner.ShouldNotBeNull().Name.ShouldBe( "A" );
        m.Opts[0]!.Value.Tags.ShouldBeOfType<List<string>>().ShouldBe( ["o"] );
        m.Opts[1].ShouldBeNull();
        m.Maybes.Single()!.Value.Tags.ShouldBeNull();
        m.ByName["k"].Tags.ShouldBeOfType<List<string>>().ShouldBe( ["v"] );
        m.Pairs.Single().T.Tags.ShouldBeOfType<List<string>>().ShouldBe( ["p"] );
        m.Outs.Single().Inner.Tags.ShouldBeOfType<List<string>>().ShouldBe( ["i"] );
        m.Ws.Single().Any.ShouldBeAssignableTo<IItem>()!.Name.ShouldBe( "B" );
    }

    [Test]
    public async Task a_record_that_needs_a_twin_and_has_none_is_an_error_Async()
    {
        // An assembly compiled without the CK.Abstractions source generator: its Poco and its twin are written by hand,
        // its record holds a list and has no twin.
        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "RecordWithoutTwin",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText( """
                namespace OldRec
                {
                    public record struct Rec( System.Collections.Generic.List<string> Tags );
                    [CK.Core.RegisterPocoType( typeof( Rec ) )]
                    public interface IHost : CK.Core.IPoco { new IImmutableHost ToImmutable(); }
                    public interface IImmutableHost : CK.Core.IImmutablePoco { new IHost ToMutable(); }
                }
                """ )],
            new[] { typeof( object ).Assembly.Location,
                    System.IO.Path.Combine( System.IO.Path.GetDirectoryName( typeof( object ).Assembly.Location )!, "System.Runtime.dll" ),
                    System.IO.Path.Combine( System.IO.Path.GetDirectoryName( typeof( object ).Assembly.Location )!, "System.Collections.dll" ),
                    typeof( IPoco ).Assembly.Location }
                .Select( p => Microsoft.CodeAnalysis.MetadataReference.CreateFromFile( p ) ),
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions( Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary ) );
        var path = System.IO.Path.Combine( System.IO.Path.GetTempPath(), $"RecordWithoutTwin-{System.Guid.NewGuid():N}.dll" );
        using( var file = System.IO.File.Create( path ) )
        {
            var emit = compilation.Emit( file );
            emit.Success.ShouldBeTrue( string.Join( '\n', emit.Diagnostics ) );
        }
        var host = System.Reflection.Assembly.LoadFrom( path ).GetType( "OldRec.IHost", throwOnError: true )!;

        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( host );
        await configuration.GetFailedAutomaticServicesAsync( "Record 'OldRec.Rec' needs a read-only twin and has none" );
    }
}
