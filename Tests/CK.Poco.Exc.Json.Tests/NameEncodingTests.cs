using CK.Core;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.Poco.Exc.Json.Tests;

/// <summary>
/// Pins the property and type names as they are written, whatever writes them: a non ASCII name, an HTML-like value,
/// a type name that needs escaping and an anonymous record in an object field.
/// </summary>
[TestFixture]
public partial class NameEncodingTests
{
    public partial interface INameSample : IPoco
    {
        int ÉtéCount { get; set; }
        string? HtmlTitle { get; set; }
        object? Any { get; set; }
        // Registers the anonymous record that Any holds.
        ref (int, string) Pair { get; }
    }

    [Test]
    public async Task property_and_type_names_are_written_as_today_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( CommonPocoJsonSupport ), typeof( INameSample ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();
        var f = auto.Services.GetRequiredService<IPocoFactory<INameSample>>();

        var withRecord = f.Create( o => { o.ÉtéCount = 3; o.HtmlTitle = "<b>Été</b>"; o.Any = (42, "x"); } );
        Check( withRecord,
               """{"\u00E9t\u00E9Count":3,"htmlTitle":"\u003Cb\u003E\u00C9t\u00E9\u003C/b\u003E","any":["(int,string?)",[42,"x"]],"pair":[0,""]}""",
               """["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"\u00E9t\u00E9Count":3,"htmlTitle":"\u003Cb\u003E\u00C9t\u00E9\u003C/b\u003E","any":["(int,string?)",[42,"x"]],"pair":[0,""]}]""",
               """{"ÉtéCount":3,"HtmlTitle":"<b>Été</b>","Any":["(int,string?)",[42,"x"]],"Pair":[0,""]}""",
               """["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"ÉtéCount":3,"HtmlTitle":"<b>Été</b>","Any":["(int,string?)",[42,"x"]],"Pair":[0,""]}]""" );

        var withPoco = f.Create( o => { o.ÉtéCount = 1; o.Any = f.Create( i => i.HtmlTitle = "inner" ); } );
        Check( withPoco,
               """{"\u00E9t\u00E9Count":1,"htmlTitle":null,"any":["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"\u00E9t\u00E9Count":0,"htmlTitle":"inner","any":null,"pair":[0,""]}],"pair":[0,""]}""",
               """["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"\u00E9t\u00E9Count":1,"htmlTitle":null,"any":["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"\u00E9t\u00E9Count":0,"htmlTitle":"inner","any":null,"pair":[0,""]}],"pair":[0,""]}]""",
               """{"ÉtéCount":1,"HtmlTitle":null,"Any":["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"ÉtéCount":0,"HtmlTitle":"inner","Any":null,"Pair":[0,""]}],"Pair":[0,""]}""",
               """["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"ÉtéCount":1,"HtmlTitle":null,"Any":["CK.Poco.Exc.Json.Tests.NameEncodingTests.INameSample",{"ÉtéCount":0,"HtmlTitle":"inner","Any":null,"Pair":[0,""]}],"Pair":[0,""]}]""" );
    }

    static void Check( INameSample o, string defaultNoType, string defaultWithType, string toStringNoType, string toStringWithType )
    {
        o.ToString( PocoJsonExportOptions.Default, withType: false ).ShouldBe( defaultNoType );
        o.ToString( PocoJsonExportOptions.Default, withType: true ).ShouldBe( defaultWithType );
        o.ToString( PocoJsonExportOptions.ToStringDefault, withType: false ).ShouldBe( toStringNoType );
        o.ToString( PocoJsonExportOptions.ToStringDefault, withType: true ).ShouldBe( toStringWithType );
    }
}
