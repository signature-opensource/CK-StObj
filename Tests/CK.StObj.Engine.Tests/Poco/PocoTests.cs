using CK.Core;
using CK.Setup;
using CK.StObj.Engine.Tests.Poco.Sample;
using CK.Testing;
using Shouldly;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using static CK.Testing.MonitorTestHelper;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
#pragma warning disable IDE0051 // Remove unused private members

namespace CK.StObj.Engine.Tests.Poco;

[TestFixture]
public partial class PocoTests
{
    [RealObject( ItemKind = DependentItemKindSpec.Container )]
    public class PackageWithBasicPoco : IRealObject
    {
        void StObjConstruct( IPocoFactory<IBasicPoco> f )
        {
            Factory = f;
        }

        public IPocoFactory<IBasicPoco> Factory { get; private set; }

    }

    [Test]
    public void simple_poco_resolution_and_injection()
    {
        StObjCollectorResult result = BuildPocoSample( typeof( PackageWithBasicPoco ) );
        Debug.Assert( result.EngineMap != null );

        IStObjResult p = result.EngineMap.StObjs.ToHead( typeof( PackageWithBasicPoco ) )!;
        var package = (PackageWithBasicPoco)p.FinalImplementation.Implementation;
        package.Factory.ShouldNotBeNull();
    }

    static StObjCollectorResult BuildPocoSample( params Type[] extra )
    {
        var types = typeof( PocoTests ).Assembly.GetTypes()
                        .Where( t => t.Namespace == "CK.StObj.Engine.Tests.Poco.Sample" )
                        .Concat( extra );

        return TestHelper.GetSuccessfulCollectorResult( types );
    }

    [CKTypeDefiner]
    public partial interface IThingBase : IPoco
    {
        int BaseId { get; set; }
    }

    public partial interface IThing : IThingBase
    {
        int SpecId { get; set; }
    }

    [Test]
    public void poco_marked_with_CKTypeDefiner_are_not_registered()
    {
        var r = TestHelper.GetSuccessfulCollectorResult( [typeof( IThing )] );
        var primaries = r.PocoTypeSystemBuilder.FindByType<IAbstractPocoType>( typeof( IPoco ) )!.NonNullable.PrimaryPocoTypes;
        primaries.Count.ShouldBe( 1 );

        var stubs = r.DynamicAssembly.GetPocoStubs();
        var TF = stubs.GetPocoFactoryClass( primaries[0] );
        var F = Activator.CreateInstance( TF );
        Debug.Assert( F != null );
        var FP = (IPocoFactory)F;
        var PT = FP.PocoClassType;
        PT.ShouldNotBeNull();

        primaries[0].SecondaryTypes.ShouldBeEmpty();
        stubs.TryFind( typeof( IThingBase ), out _, out _ ).ShouldBeFalse();
        stubs.TryFind( typeof( IThing ), out var primary, out var pocoClass ).ShouldBeTrue();
        primary.ShouldBeSameAs( primaries[0] );
        pocoClass.ShouldBeSameAs( PT );
    }

    [Test]
    public void Engine_poco_factory_exposes_the_final_type_but_not_other_properties()
    {
        StObjCollectorResult result = BuildPocoSample();
        Debug.Assert( result.EngineMap != null, "No error." );

        var p = result.EngineMap.StObjs.Obtain<IPocoFactory<IBasicPoco>>()!;

        Type pocoType = p.PocoClassType;
        Assert.That( typeof( IBasicPoco ).IsAssignableFrom( pocoType ) );
        Assert.That( typeof( IEAlternateBasicPoco ).IsAssignableFrom( pocoType ) );
        Assert.That( typeof( IEBasicPoco ).IsAssignableFrom( pocoType ) );
        Assert.That( typeof( IECombineBasicPoco ).IsAssignableFrom( pocoType ) );
        Assert.That( typeof( IEIndependentBasicPoco ).IsAssignableFrom( pocoType ) );
        // These are dumb emit implementations.
        p.PrimaryInterface.ShouldBeNull();
        p.Interfaces.ShouldBeNull();
        p.Name.ShouldBeNull();
        p.PreviousNames.ShouldBeNull();
        p.ClosureInterface.ShouldBeNull();
    }

    public partial interface IDefTest : IPoco
    {
        [DefaultValue( 3712 )]
        int PDef { get; set; }

        [DefaultValue( "Hello \"World\"!" )]
        string Message { get; set; }
    }

    [Test]
    public async Task poco_property_supports_DefaultValueAttribute_from_System_ComponentModel_Async()
    {
        var configuration = TestHelper.CreateDefaultEngineConfiguration();
        configuration.FirstBinPath.Types.Add( typeof( IDefTest ) );
        await using var auto = (await configuration.RunAsync().ConfigureAwait( false )).CreateAutomaticServices();

        var f = auto.Services.GetRequiredService<IPocoFactory<IDefTest>>();
        var o = f.Create();
        o.PDef.ShouldBe( 3712 );
        o.Message.ShouldBe( @"Hello ""World""!" );
    }

    public partial interface IDefPropInt : IDefBase
    {
        int PDef { get; set; }
    }

    public partial interface IDefPropFloat : IDefBase
    {
        float PDef { get; set; }
    }

    public partial interface IDefPropNullableFloat : IDefBase
    {
        float? PDef { get; set; }
    }

    [TestCase( typeof( IDefPropInt ), typeof( IDefPropFloat ) )]
    [TestCase( typeof( IDefPropNullableFloat ), typeof( IDefPropFloat ) )]
    public void same_Poco_properties_when_not_Poco_family_must_be_exactly_the_same( Type t1, Type t2 )
    {
        TestHelper.GetFailedCollectorResult( [t1, t2], "Property type conflict between:", "And:" );
    }

    public partial interface IDefTestMaskedBaseProperties : IDefTest
    {
        [DefaultValue( 3713 )]
        new int PDef { get; }

        [DefaultValue( "Hello World!" )]
        new string Message { get; }
    }

    [Test]
    public void DefaultValueAttribute_must_be_the_same_when_base_properties_are_masked()
    {
        TestHelper.GetFailedCollectorResult( [typeof( IDefTestMaskedBaseProperties )],
            "Default values difference between 'CK.StObj.Engine.Tests.Poco.PocoTests+IDefTest.PDef' = '3712' and 'CK.StObj.Engine.Tests.Poco.PocoTests+IDefTestMaskedBaseProperties.PDef' = '3713'." );
    }

    public partial interface IDefBase : IPoco
    {
    }

    public partial interface IDef1 : IDefBase
    {
        [DefaultValue( 3712 )]
        int PDef { get; }

        [DefaultValue( "Hello \"World\"!" )]
        string Message { get; }
    }

    public partial interface IDef2 : IDefBase
    {
        [DefaultValue( 3713 )]
        int PDef { get; }

        [DefaultValue( "Hello World!" )]
        string Message { get; }
    }

    [Test]
    public void DefaultValueAttribute_must_be_the_same_accross_the_different_interfaces()
    {
        TestHelper.GetFailedCollectorResult( [typeof( IDef1 ), typeof( IDef2 )], "Default values difference between 'CK.StObj.Engine.Tests.Poco.PocoTests+IDef1.PDef' = '3712' and 'CK.StObj.Engine.Tests.Poco.PocoTests+IDef2.PDef' = '3713'." );
    }

    public partial interface IInvalidDefaultValue1 : IPoco
    {
        [DefaultValue( "bug" )]
        IDef1 Auto { get; }
    }

    public partial interface IInvalidDefaultValue2 : IPoco
    {
        [DefaultValue( 3712 )]
        string Auto { get; }
    }

    public partial interface IInvalidDefaultValue3 : IPoco
    {
        [DefaultValue( "" )]
        int Auto { get; }
    }

    public partial interface IInvalidDefaultValue4 : IPoco
    {
        [DefaultValue( typeof( DateTime ), "2021-01-31" )]
        int Auto { get; }
    }

    [TestCase( typeof( IInvalidDefaultValue1 ) )]
    [TestCase( typeof( IInvalidDefaultValue2 ) )]
    [TestCase( typeof( IInvalidDefaultValue3 ) )]
    [TestCase( typeof( IInvalidDefaultValue4 ) )]
    public void DefaultValueAttribute_and_property_type_must_match( Type t )
    {
        TestHelper.GetFailedCollectorResult( [t, typeof( IDef1 )], "Invalid DefaultValue attribute" );
    }

    public partial interface IRootTest : IPoco
    {
        ISubTest Sub { get; set; }
    }

    public partial interface ISubTest : IPoco
    {
        string SubMessage { get; set; }
    }

    public partial interface IRootBetterTest : IRootTest
    {
        new ISubBestTest Sub { get; set; }
    }

    public partial interface IRootBestTest : IRootBetterTest
    {
        new ISubBestTest Sub { get; set; }
    }

    public partial interface ISubBetterTest : ISubTest
    {
        string SubBetterMessage { get; set; }
    }

    public partial interface ISubBestTest : ISubBetterTest
    {
        string SubBestMessage { get; set; }
    }

    public partial interface IRootAbsoluteBestTest : IRootBestTest
    {
        new ISubBetterTest Sub { get; set; }
    }

    public partial interface IRootBuggyOtherFamily : IRootTest
    {
        new IDefBase Sub { get; set; }
    }

    [Test]
    public void same_Poco_properties_can_be_of_any_type_as_long_as_they_belong_to_the_same_Poco_family()
    {
        {
            TestHelper.GetSuccessfulCollectorResult( [typeof( IRootTest ),
                typeof( ISubTest ),
                typeof( IRootBestTest ),
                typeof( ISubBestTest )] );
        }

        {
            TestHelper.GetSuccessfulCollectorResult( [typeof( IRootTest ),
                typeof( ISubTest ),
                typeof( IRootBestTest ),
                typeof( ISubBestTest ),
                typeof( IRootAbsoluteBestTest )] );
        }

        // Without registering the IDefBase Poco:
        {
            TestHelper.GetFailedCollectorResult( [typeof( IRootTest ),
                typeof( ISubTest ),
                typeof( IRootBestTest ),
                typeof( ISubBestTest ),
                typeof( IRootAbsoluteBestTest ),
                typeof( IRootBuggyOtherFamily )],
                $"Property type conflict between:{Environment.NewLine}" +
                $"PocoTests.IDefBase CK.StObj.Engine.Tests.Poco.PocoTests.IRootBuggyOtherFamily.Sub{Environment.NewLine}" +
                $"And:{Environment.NewLine}" +
                $"PocoTests.ISubTest CK.StObj.Engine.Tests.Poco.PocoTests.IRootTest.Sub" );
        }

        // With IDefBase Poco registration:
        {
            TestHelper.GetFailedCollectorResult( [typeof( IRootTest ),
                typeof( ISubTest ),
                typeof( IRootBestTest ),
                typeof( ISubBestTest ),
                typeof( IRootAbsoluteBestTest ),
                typeof( IRootBuggyOtherFamily ),
                typeof( IDefBase )],
                $"Property type conflict between:{Environment.NewLine}" +
                $"PocoTests.IDefBase CK.StObj.Engine.Tests.Poco.PocoTests.IRootBuggyOtherFamily.Sub{Environment.NewLine}" +
                $"And:{Environment.NewLine}" +
                $"PocoTests.ISubTest CK.StObj.Engine.Tests.Poco.PocoTests.IRootTest.Sub" );
        }
    }

    sealed class SpecialAttributeImpl
    {
        public static Type GotType;
        public static PropertyInfo GotProperty;

        public SpecialAttributeImpl( SpecialAttribute attr, Type t, PropertyInfo p )
        {
            GotType = t;
            GotProperty = p;
        }
    }

    public sealed class SpecialAttribute : ContextBoundDelegationAttribute
    {
        public SpecialAttribute()
            : base( "CK.StObj.Engine.Tests.Poco.PocoTests+SpecialAttributeImpl, CK.StObj.Engine.Tests" )
        {
        }
    }

    public partial interface ISome : IPoco
    {
        [Special]
        int Prop { get; set; }
    }

    [Test]
    public void Poco_properties_can_carry_context_bound_attributes()
    {
        TestHelper.GetSuccessfulCollectorResult( [typeof( ISome )] );
        SpecialAttributeImpl.GotType.ShouldBe( typeof( ISome ) );
        SpecialAttributeImpl.GotProperty.Name.ShouldBe( "Prop" );
    }

}
