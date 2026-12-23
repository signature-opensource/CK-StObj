using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Tests;

[TestFixture]
public class JsonWriterVisitorTests
{
    static readonly PocoJsonExportOptions[] _options = [PocoJsonExportOptions.Default, PocoJsonExportOptions.ToStringDefault];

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
    public async Task a_filtered_root_is_not_written_Async()
    {
        await using var auto = await CreateAsync( typeof( CollectionTests.IThing ), typeof( RecordTests.IWithRecord ) );
        var d = auto.Services.GetRequiredService<PocoDirectory>();
        var exchangeable = new PocoJsonExportOptions { TypeFilterName = "AllExchangeable" };
        JsonTestHelper.AssertSameAsGenerated( d, d.Create<CollectionTests.IThing>( t => t.Name = "T" ), exchangeable ).ShouldBeFalse();
        JsonTestHelper.AssertSameAsGenerated( d, d.Create<RecordTests.IWithRecord>(), exchangeable ).ShouldBeTrue();
    }
}
