using CK.CodeGen;
using CK.Core;
using CK.Setup;
using CK.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.Poco;

[TestFixture]
public partial class PocoExternalPropertyImplementationTests
{

    public partial interface IPocoWithSpecialProperty : IPoco
    {
        [AutoImplementationClaim]
        int GlobalSequence { get; }

        int NormalOne { get; set; }
    }

    public class GlobalSequenceGeneratorImpl : ICSCodeGenerator
    {
        public CSCodeGenerationResult Implement( IActivityMonitor monitor, ICSCodeGenerationContext c )
        {
            var primaries = c.Assembly.GetPocoTypeSystemBuilder().FindByType<IAbstractPocoType>( typeof( IPoco ) )!.NonNullable.PrimaryPocoTypes;
            foreach( var poco in primaries )
            {
                foreach( var p in poco.ExternallyImplementedProperties )
                {
                    if( p.Name == "GlobalSequence" )
                    {
                        ITypeScope? tB = c.Assembly.Code.Global.FindOrCreateAutoImplementedClass( monitor, c.Assembly.GetPocoStubs().GetPocoClass( poco ) );
                        tB.Append( "public int GlobalSequence => 45343;" );
                        // A claimed property is also implemented on the read-only class, nested in the Poco class.
                        var ro = tB.FindType( "Immutable_CK" ) ?? tB.CreateType( "internal sealed class Immutable_CK" );
                        ro.Append( "int " ).Append( typeof( IImmutablePocoWithSpecialProperty ).ToCSharpName() ).Append( ".GlobalSequence => 45343;" ).NewLine();
                    }
                }
            }
            return CSCodeGenerationResult.Success;
        }
    }

    [ContextBoundDelegation( "CK.StObj.Engine.Tests.Poco.PocoExternalPropertyImplementationTests+GlobalSequenceGeneratorImpl, CK.StObj.Engine.Tests" )]
    public class GlobalSequenceGenerator : IRealObject
    {
    }

    [Test]
    public async Task some_poco_properties_can_be_handled_by_independent_CodeGenerator_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( GlobalSequenceGenerator ), typeof( IPocoWithSpecialProperty ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var f = auto.Services.GetRequiredService<IPocoFactory<IPocoWithSpecialProperty>>();
        var o = f.Create();
        o.GlobalSequence.ShouldBe( 45343 );
        IImmutablePocoWithSpecialProperty i = o.ToImmutable();
        i.GlobalSequence.ShouldBe( 45343 );
    }

}
