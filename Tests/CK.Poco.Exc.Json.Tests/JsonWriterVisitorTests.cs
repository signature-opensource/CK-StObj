using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Tests;

[TestFixture]
public partial class JsonWriterVisitorTests
{
    static readonly PocoJsonExportOptions[] _options = [PocoJsonExportOptions.Default, PocoJsonExportOptions.ToStringDefault];
    static readonly PocoJsonExportOptions _exchangeable = new PocoJsonExportOptions { TypeFilterName = "AllExchangeable" };

    public partial interface IHolder : IPoco
    {
        object? Any { get; set; }
        IList<object> List { get; }
        IDictionary<string, object> Map { get; }
        IDictionary<int, object?> ByInt { get; }
        // A record cell must be read-only compliant: a culture is the polymorphic type it can hold.
        ref (int Count, ExtendedCultureInfo? Culture) Cell { get; }
        CollectionTests.IThing? Thing { get; set; }
    }

    public partial interface ITwoObjects : IPoco
    {
        object? A { get; set; }
        object? B { get; set; }
        // Registers byte[] (an object can hold it).
        byte[]? Bytes { get; set; }
    }

    public partial interface IChain : IPoco
    {
        IChain? Next { get; set; }
    }

    public partial interface ICycleNote : IPoco
    {
        ICycleAttachment? Main { get; set; }
    }

    public partial interface ICycleAttachment : IPoco
    {
        ICycleNote? Back { get; set; }
    }

    static async Task<AutomaticServices> CreateAsync( params Type[] types )
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ) );
        configuration.FirstBinPath.Types.Add( types );
        return (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
    }

    [Test]
    public async Task the_visitor_writes_Pocos_records_and_basic_values_as_today_Async()
    {
        await using var auto = await CreateAsync( typeof( BasicTypeTests.IAllBasicTypes ), typeof( BasicTypeTests.IAllNullableBasicTypes ),
                                                  typeof( BasicTypeTests.IWithIntegers ), typeof( RecordTests.IWithRecord ),
                                                  typeof( RecordTests.IWithNullableRecord ), typeof( EnumSupportTest.ITest ),
                                                  typeof( EnumSupportTest.IWithULong ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var big = BigInteger.Parse( "-12345678901234567890123456789012345678901234567890" );
        IPoco[] samples =
        [
            d.Create<BasicTypeTests.IAllBasicTypes>(),
            d.Create<BasicTypeTests.IAllBasicTypes>( o =>
            {
                o.PBool = true; o.PByte = byte.MaxValue; o.PSByte = sbyte.MinValue; o.PShort = short.MinValue; o.PUShort = ushort.MaxValue;
                o.PInteger = int.MinValue; o.PUInteger = uint.MaxValue; o.PLong = long.MinValue; o.PULong = ulong.MaxValue;
                o.PFloat = float.MaxValue; o.PDouble = double.MinValue; o.PDecimal = decimal.MaxValue; o.PBigInteger = big;
                o.PDateTime = Util.UtcMaxValue; o.PDateTimeOffset = DateTimeOffset.MaxValue; o.PTimeSpan = TimeSpan.MinValue;
                o.PGuid = Guid.Parse( "ffffffff-ffff-ffff-ffff-ffffffffffff" ); o.PChar = '"';
            } ),
            d.Create<BasicTypeTests.IAllNullableBasicTypes>(),
            d.Create<BasicTypeTests.IAllNullableBasicTypes>( o =>
            {
                o.PByte = 1; o.PSByte = -1; o.PShort = -2; o.PUShort = 2; o.PInteger = -3; o.PUInteger = 3; o.PLong = -4; o.PULong = 4;
                o.PFloat = 0.5f; o.PDouble = -0.25; o.PDecimal = 1.5m; o.PBigInteger = big; o.PDateTime = Util.UtcMinValue;
                o.PDateTimeOffset = DateTimeOffset.MinValue; o.PTimeSpan = TimeSpan.FromDays( 1 ); o.PGuid = Guid.Empty; o.PChar = 'é';
            } ),
            d.Create<BasicTypeTests.IWithIntegers>( o => { o.Count = -3; o.Small = 7; o.Big = ulong.MaxValue; o.Delay = TimeSpan.FromHours( 1 ); o.Code = BasicTypeTests.ByteCode.Two; } ),
            d.Create<RecordTests.IWithRecord>( o => { o.Hop.Name = "Albert"; o.Hop.Count = 3712; } ),
            d.Create<RecordTests.IWithNullableRecord>(),
            d.Create<RecordTests.IWithNullableRecord>( o => o.Hop = new RecordTests.Thing( "Hip", 42 ) ),
            d.Create<EnumSupportTest.ITest>(),
            d.Create<EnumSupportTest.ITest>( o => { o.Working = EnumSupportTest.Code.Pending; o.NullableWorking = EnumSupportTest.Code.Working; } ),
            d.Create<EnumSupportTest.IWithULong>( o => o.Code = EnumSupportTest.CodeOnULong.Pending ),
        ];
        foreach( var o in samples )
        {
            foreach( var options in _options )
            {
                JsonTestHelper.AssertSameAsGenerated( d, o, options ).ShouldBeTrue();
            }
        }
    }

    [Test]
    public async Task names_fall_back_to_strings_when_they_must_Async()
    {
        await using var auto = await CreateAsync( typeof( NameEncodingTests.INameSample ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var latin = new PocoJsonExportOptions { WriterOptions = new JsonWriterOptions { Encoder = JavaScriptEncoder.Create( UnicodeRanges.BasicLatin ) } };
        var empty = d.Create<NameEncodingTests.INameSample>();
        var full = d.Create<NameEncodingTests.INameSample>( o => { o.ÉtéCount = 3; o.HtmlTitle = "<b>Été</b>"; o.Pair = (42, "x"); } );
        foreach( var options in new[] { PocoJsonExportOptions.Default, PocoJsonExportOptions.ToStringDefault, latin } )
        {
            JsonTestHelper.AssertSameAsGenerated( d, empty, options ).ShouldBeTrue();
            JsonTestHelper.AssertSameAsGenerated( d, full, options ).ShouldBeTrue();
        }
    }

    [Test]
    public async Task filtered_runtime_types_write_the_same_bytes_Async()
    {
        await using var auto = await CreateAsync( typeof( IHolder ), typeof( CollectionTests.IThing ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var thing = d.Create<CollectionTests.IThing>( t => { t.Name = "T"; t.Power = 3; } );
        var h = d.Create<IHolder>( h =>
        {
            h.Any = thing;
            h.List.Add( "before" );
            h.List.Add( thing );
            h.List.Add( 3712 );
            h.Map.Add( "a", 1 );
            h.Map.Add( "thing", thing );
            h.Map.Add( "z", "Z" );
            h.ByInt.Add( 1, thing );
            h.ByInt.Add( 2, null );
            h.ByInt.Add( 3, "three" );
            h.Cell = (42, NormalizedCultureInfo.CodeDefault);
            h.Thing = thing;
        } );
        foreach( var options in new[] { _exchangeable, PocoJsonExportOptions.Default, PocoJsonExportOptions.ToStringDefault } )
        {
            JsonTestHelper.AssertSameAsGenerated( d, h, options ).ShouldBeTrue();
            JsonTestHelper.AssertSameAsGenerated( d, d.Create<IHolder>(), options ).ShouldBeTrue();
        }
    }

    [Test]
    public async Task a_Poco_with_two_object_fields_writes_the_same_bytes_Async()
    {
        await using var auto = await CreateAsync( typeof( ITwoObjects ), typeof( RecordTests.IWithRecord ), typeof( IHolder ), typeof( CollectionTests.IThing ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var shared = d.Create<RecordTests.IWithRecord>( r => { r.Hop.Name = "S"; r.Hop.Count = 1; } );
        IPoco[] samples =
        [
            d.Create<ITwoObjects>(),
            d.Create<ITwoObjects>( o => { o.A = shared; o.B = 42; } ),
            d.Create<ITwoObjects>( o => { o.A = shared; o.B = shared; } ),
            d.Create<ITwoObjects>( o => { o.A = new List<object> { 1, "s", shared }; o.B = new RecordTests.Thing( "T", 2 ); } ),
            d.Create<ITwoObjects>( o => { o.A = shared.ToImmutable(); o.B = new byte[] { 1, 2, 3 }; } ),
            // An immutable holder: its object field holds the read-only form of the bytes.
            d.Create<ITwoObjects>( o => o.A = d.Create<ITwoObjects>( i => i.B = new byte[] { 4, 5 } ).ToImmutable() ),
        ];
        foreach( var o in samples )
        {
            foreach( var options in new[] { PocoJsonExportOptions.Default, PocoJsonExportOptions.ToStringDefault, new PocoJsonExportOptions { TypeLess = true } } )
            {
                JsonTestHelper.AssertSameAsGenerated( d, o, options ).ShouldBeTrue();
            }
        }
    }

    [Test]
    public async Task a_visit_with_a_named_set_marks_the_types_out_of_it_Async()
    {
        await using var auto = await CreateAsync( typeof( IHolder ), typeof( CollectionTests.IThing ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var exchange = (IPocoDirectoryExchangeGenerated)d;
        var thing = d.Create<CollectionTests.IThing>();
        var h = d.Create<IHolder>( h => h.Thing = thing );
        int thingIndex = d.GetNonNullableFinalTypeIndex( thing.GetType() );

        var v = new RecordingVisitor { Details = true };
        d.Visit<RecordingVisitor, int>( ref v, h, PocoVisitMode.None, exchange.RuntimeFilters.Single( f => f.Name == "AllExchangeable" ).Flags );
        v.Trace.ShouldContain( $"Slot Field 5 {thingIndex} out" );

        var all = new RecordingVisitor { Details = true };
        d.Visit<RecordingVisitor, int>( ref all, h, PocoVisitMode.None, default );
        all.Trace.ShouldContain( $"Slot Field 5 {thingIndex}" );
    }

    [Test]
    public async Task a_null_in_a_non_nullable_object_slot_is_written_or_throws_as_today_Async()
    {
        await using var auto = await CreateAsync( typeof( IHolder ), typeof( CollectionTests.IThing ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        // A null item is written as null.
        JsonTestHelper.AssertSameAsGenerated( d, d.Create<IHolder>( h => { h.List.Add( null! ); h.List.Add( 1 ); } ), PocoJsonExportOptions.Default ).ShouldBeTrue();
        // A null dictionary value throws (the generated writer throws a NullReferenceException).
        var o = d.Create<IHolder>( h => h.Map.Add( "n", null! ) );
        var ctx = new PocoJsonWriteContext( d );
        Should.Throw<NullReferenceException>( () =>
        {
            using var w = new Utf8JsonWriter( new ArrayBufferWriter<byte>() );
            ((PocoJsonExportSupport.IWriter)o).WriteJson( w, ctx, true );
        } );
        Should.Throw<JsonException>( () =>
        {
            using var w = new Utf8JsonWriter( new ArrayBufferWriter<byte>() );
            var v = new PocoJsonWriter( w, ctx, ((IPocoDirectoryJsonExportGenerated)d).ExportNames, true );
            d.Visit<PocoJsonWriter, bool>( ref v, o, PocoVisitMode.None, ctx.RuntimeFilter.Flags );
        } ).Message.ShouldStartWith( "A non nullable value is null." );
    }

    [Test]
    public async Task an_unknown_runtime_type_throws_as_today_Async()
    {
        await using var auto = await CreateAsync( typeof( IHolder ), typeof( CollectionTests.IThing ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var unknown = new System.Text.StringBuilder( "?" );
        AssertSameException( d, d.Create<IHolder>( h => h.Any = unknown ) );
        AssertSameException( d, d.Create<IHolder>( h => { h.List.Add( 1 ); h.Map.Add( "a", 1 ); h.Map.Add( "u", unknown ); } ) );
        AssertSameException( d, d.Create<IHolder>( h => { h.ByInt.Add( 1, "one" ); h.ByInt.Add( 2, unknown ); } ) );
        // An item of an unknown type is skipped, as a filtered one.
        JsonTestHelper.AssertSameAsGenerated( d, d.Create<IHolder>( h => { h.List.Add( unknown ); h.List.Add( 1 ); } ), PocoJsonExportOptions.Default ).ShouldBeTrue();
        // An unknown root is not written by WriteAnyJson.
        var b = new ArrayBufferWriter<byte>();
        d.WriteAnyJson( b, unknown ).ShouldBeFalse();
        b.WrittenCount.ShouldBe( 0 );

        static void AssertSameException( PocoDirectory d, IPoco o )
        {
            var ctx = new PocoJsonWriteContext( d );
            var generated = Should.Throw<Exception>( () =>
            {
                using var w = new Utf8JsonWriter( new ArrayBufferWriter<byte>() );
                ((PocoJsonExportSupport.IWriter)o).WriteJson( w, ctx, true );
            } );
            var visited = Should.Throw<Exception>( () =>
            {
                using var w = new Utf8JsonWriter( new ArrayBufferWriter<byte>() );
                var v = new PocoJsonWriter( w, ctx, ((IPocoDirectoryJsonExportGenerated)d).ExportNames, true );
                d.Visit<PocoJsonWriter, bool>( ref v, o, PocoVisitMode.None, ctx.RuntimeFilter.Flags );
            } );
            visited.GetType().ShouldBe( generated.GetType() );
            visited.Message.ShouldBe( generated.Message );
        }
    }

    [Test]
    public async Task a_cycle_written_to_JSON_gives_a_named_error_Async()
    {
        await using var auto = await CreateAsync( typeof( ICycleNote ), typeof( ICycleAttachment ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var note = d.Create<ICycleNote>();
        var att = d.Create<ICycleAttachment>( a => a.Back = note );
        note.Main = att;
        var ctx = new PocoJsonWriteContext( d );
        var e = Should.Throw<InvalidOperationException>( () =>
        {
            using var w = new Utf8JsonWriter( new ArrayBufferWriter<byte>() );
            var v = new PocoJsonWriter( w, ctx, ((IPocoDirectoryJsonExportGenerated)d).ExportNames, true );
            d.Visit<PocoJsonWriter, bool>( ref v, note, PocoVisitMode.None, ctx.RuntimeFilter.Flags );
        } );
        e.Message.ShouldContain( "CK.Poco.Exc.Json.Tests.JsonWriterVisitorTests.ICycleNote" );
    }

    [Test]
    public async Task TypeLess_and_UserMessage_formats_write_the_same_bytes_Async()
    {
        await using var auto = await CreateAsync( typeof( GlobalizationTypeTests.IAllTypes ), typeof( GlobalizationTypeTests.IWithUserMessage ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var current = new CurrentCultureInfo( new TranslationService(), NormalizedCultureInfo.CodeDefault );
        var all = d.Create<GlobalizationTypeTests.IAllTypes>( n =>
        {
            n.PFormattedString = FormattedString.Create( $"Hello {nameof( current )}!", NormalizedCultureInfo.CodeDefault );
            n.PCodeString = CodeString.Create( $"Hello {nameof( current )}!", NormalizedCultureInfo.CodeDefault, "Res.Hello", "file", 3712 );
            n.PMCString = MCString.Create( current, $"Hello {nameof( current )}!", "Res.Hello" );
            n.PUserMessage = UserMessage.Info( current, "Hop!", "Res.Hop" );
            n.PSimpleUserMessage = new SimpleUserMessage( UserMessageLevel.Error, "Error", 5 );
            n.PNormalizedCultureInfo = NormalizedCultureInfo.CodeDefault;
            n.PExtendedCultureInfo = ExtendedCultureInfo.EnsureExtendedCultureInfo( "fr, es" );
        } );
        var messages = d.Create<GlobalizationTypeTests.IWithUserMessage>( n =>
        {
            n.UserMessage = UserMessage.Info( current, "Hop!", "Res.Hop" ).With( 2 );
            n.SimpleUserMessage = new SimpleUserMessage( UserMessageLevel.Error, "Hop!", 5 );
            n.OUserMessage = n.UserMessage;
            n.OSimpleUserMessage = n.SimpleUserMessage;
        } );
        PocoJsonExportOptions[] options =
        [
            PocoJsonExportOptions.Default,
            new PocoJsonExportOptions { TypeLess = true },
            new PocoJsonExportOptions { UserMessageFormat = UserMessageSimplifiedFormat.Simple },
            new PocoJsonExportOptions { UserMessageFormat = UserMessageSimplifiedFormat.String, UseCamelCase = false },
        ];
        foreach( var o in options )
        {
            JsonTestHelper.AssertSameAsGenerated( d, all, o ).ShouldBeTrue();
            JsonTestHelper.AssertSameAsGenerated( d, messages, o ).ShouldBeTrue();
        }
    }

    [Test]
    public async Task a_deep_chain_ends_as_today_Async()
    {
        await using var auto = await CreateAsync( typeof( IChain ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var root = d.Create<IChain>();
        var c = root;
        // More than the default MaxDepth (1000) of the Utf8JsonWriter.
        for( int i = 0; i < 1100; ++i )
        {
            var n = d.Create<IChain>();
            c.Next = n;
            c = n;
        }
        var ctx = new PocoJsonWriteContext( d );
        var generated = Write( w => ((PocoJsonExportSupport.IWriter)root).WriteJson( w, ctx, true ) );
        var visited = Write( w =>
        {
            var v = new PocoJsonWriter( w, ctx, ((IPocoDirectoryJsonExportGenerated)d).ExportNames, true );
            d.Visit<PocoJsonWriter, bool>( ref v, root, PocoVisitMode.None, ctx.RuntimeFilter.Flags );
        } );
        visited.Error?.GetType().ShouldBe( generated.Error?.GetType() );
        (visited.Error == null).ShouldBe( generated.Error == null );
        visited.Text.ShouldBe( generated.Text );

        static (string? Text, Exception? Error) Write( Action<Utf8JsonWriter> write )
        {
            var b = new ArrayBufferWriter<byte>();
            try
            {
                using( var w = new Utf8JsonWriter( b ) ) write( w );
                return (System.Text.Encoding.UTF8.GetString( b.WrittenSpan ), null);
            }
            catch( Exception e )
            {
                return (null, e);
            }
        }
    }

    [Test]
    public async Task a_filtered_root_is_not_written_Async()
    {
        await using var auto = await CreateAsync( typeof( CollectionTests.IThing ), typeof( RecordTests.IWithRecord ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var exchangeable = new PocoJsonExportOptions { TypeFilterName = "AllExchangeable" };
        JsonTestHelper.AssertSameAsGenerated( d, d.Create<CollectionTests.IThing>( t => t.Name = "T" ), exchangeable ).ShouldBeFalse();
        JsonTestHelper.AssertSameAsGenerated( d, d.Create<RecordTests.IWithRecord>(), exchangeable ).ShouldBeTrue();
    }
}
