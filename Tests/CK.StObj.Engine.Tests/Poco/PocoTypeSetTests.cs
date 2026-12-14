using CK.Core;
using CK.Setup;
using CK.Testing;
using Shouldly;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.Poco;


[TestFixture]
public partial class PocoTypeSetTests
{
    public partial interface IEmptyPoco : IPoco
    {
    }

    public record struct NamedRecord( Guid UId, string Name );

    [RegisterPocoType( typeof( List<NamedRecord> ) )]
    public partial interface IPoco1 : IPoco
    {
        string Name { get; set; }
        int Age { get; set; }
        bool IsAdmin { get; set; }
        IList<IEmptyPoco> ListEmptyPoco { get; }

        IList<NamedRecord> ListNamedRecord { get; }
    }

    [Test]
    public void basic_set_tests()
    {
        var ts = TestHelper.GetSuccessfulCollectorResult( [typeof( IEmptyPoco ), typeof( IPoco1 )] ).PocoTypeSystemBuilder.Lock( TestHelper.Monitor );
        var empty = ts.FindByType( typeof( IEmptyPoco ) );
        var poco = ts.FindByType( typeof( IPoco ) );
        var poco1 = ts.FindByType( typeof( IPoco1 ) );
        var guid = ts.FindByType( typeof( Guid ) );
        var @int = ts.FindByType( typeof( int ) );
        var @bool = ts.FindByType( typeof( bool ) );
        var str = ts.FindByType( typeof( string ) );
        var iListEmptyPoco = ts.FindByType( typeof( IList<IEmptyPoco> ) );
        var listEmptyPoco = ts.FindByType( typeof( List<IEmptyPoco> ) );
        var namedRec = ts.FindByType( typeof( NamedRecord ) );
        var iListNamedRec = ts.FindByType( typeof( IList<NamedRecord> ) );
        var listNamedRec = ts.FindByType( typeof( List<NamedRecord> ) );

        Throw.DebugAssert( empty != null && poco != null && poco1 != null && guid != null && @int != null && @bool != null && str != null
                           && iListEmptyPoco != null && listEmptyPoco != null
                           && namedRec != null && iListNamedRec != null && listNamedRec != null
                           && iListNamedRec != listNamedRec );

        ts.SetManager.All.AllowEmptyRecords.ShouldBeTrue();
        ts.SetManager.All.AllowEmptyPocos.ShouldBeTrue();
        new[] { empty, poco1, guid, str, listEmptyPoco, iListEmptyPoco, namedRec, iListNamedRec, listNamedRec }
                .ShouldBeSubsetOf( ts.SetManager.All );
        ts.SetManager.AllSerializable.ShouldBeSameAs( ts.SetManager.All );
        ts.SetManager.AllExchangeable.ShouldBeSameAs( ts.SetManager.All );

        var s1 = ts.SetManager.All.Exclude( [namedRec] );
        s1.ShouldNotContain( namedRec );
        s1.ShouldNotContain( iListNamedRec );
        s1.ShouldNotContain( listNamedRec );
        new[] { empty, poco1, guid, str, listEmptyPoco, iListEmptyPoco }.ShouldBeSubsetOf( s1 );

        var s2 = s1.Include( new[] { namedRec } );
        s2.ShouldBe( ts.SetManager.All );
        s2.NonNullableTypes.ShouldBe( ts.SetManager.All.NonNullableTypes );

        s2.Include( ts.SetManager.All.NonNullableTypes ).ShouldBe( s2 );
        s2.Exclude( Enumerable.Empty<IPocoType>() ).ShouldBeSameAs( s2 );

        var sNoEmptyPoco = ts.SetManager.All.ExcludeEmptyPocos();
        sNoEmptyPoco.ShouldNotContain( empty );
        sNoEmptyPoco.ShouldNotContain( iListEmptyPoco );
        sNoEmptyPoco.ShouldNotContain( listEmptyPoco );
        new[] { poco1, guid, str, namedRec, iListNamedRec, listNamedRec }.ShouldBeSubsetOf( sNoEmptyPoco );

        var tryBack = sNoEmptyPoco.Include( new[] { empty } );
        tryBack.ShouldNotBeSameAs( sNoEmptyPoco );
        tryBack.ShouldBe( sNoEmptyPoco );
        tryBack.SameContentAs( sNoEmptyPoco ).ShouldBeTrue();
    }

    public record struct WithNormalized( int Id, NormalizedCultureInfo Culture );
    public partial interface ITestNormalizedCultureInfo : IPoco
    {
        ref WithNormalized N { get; }
    }

    [Test]
    public void NormalizedCultureInfo_implies_ExtendedCultureInfo()
    {
        var ts = TestHelper.GetSuccessfulCollectorResult( [typeof( ITestNormalizedCultureInfo )] ).PocoTypeSystemBuilder.Lock( TestHelper.Monitor );
        var poco = ts.FindByType( typeof( ITestNormalizedCultureInfo ) );
        Throw.DebugAssert( poco != null );

        var setEx = ts.SetManager.AllExchangeable.Include( new[] { poco } );
        CheckSet( setEx );

        var setSe = ts.SetManager.AllSerializable.Include( new[] { poco } );
        CheckSet( setSe );

        var setAll = ts.SetManager.All.Include( new[] { poco } );
        CheckSet( setAll );

        var setEEx = ts.SetManager.EmptyExchangeable.Include( new[] { poco } );
        CheckSet( setEEx );

        var setESer = ts.SetManager.EmptySerializable.Include( new[] { poco } );
        CheckSet( setESer );

        var setE = ts.SetManager.Empty.Include( new[] { poco } );
        CheckSet( setE );

        static void CheckSet( IPocoTypeSet setEx )
        {
            setEx.NonNullableTypes.Count.ShouldBe( 6 );
            setEx.NonNullableTypes.Select( t => t.ToString() ).ShouldBe( [
                    "[PrimaryPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.ITestNormalizedCultureInfo",
                    "[AbstractPoco]CK.Core.IPoco",
                    "[Record]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.WithNormalized",
                    "[Basic]int",
                    "[Basic]ExtendedCultureInfo",
                    "[Basic]NormalizedCultureInfo"
                ], ignoreOrder: true );
        }
    }

    public partial interface ITestNullNormalizedCultureInfo : IPoco
    {
        ref WithNormalized? N { get; }
    }

    [Test]
    public void Nullable_visit_doesnt_hide_type()
    {
        var ts = TestHelper.GetSuccessfulCollectorResult( [typeof( ITestNullNormalizedCultureInfo )] ).PocoTypeSystemBuilder.Lock( TestHelper.Monitor );
        var poco = ts.FindByType( typeof( ITestNullNormalizedCultureInfo ) );
        Throw.DebugAssert( poco != null );

        var setEx = ts.SetManager.AllExchangeable.Include( new[] { poco } );
        CheckSet( setEx );

        var setSe = ts.SetManager.AllSerializable.Include( new[] { poco } );
        CheckSet( setSe );

        var setAll = ts.SetManager.All.Include( new[] { poco } );
        CheckSet( setAll );

        var setEEx = ts.SetManager.EmptyExchangeable.Include( new[] { poco } );
        CheckSet( setEEx );

        var setESer = ts.SetManager.EmptySerializable.Include( new[] { poco } );
        CheckSet( setESer );

        var setE = ts.SetManager.Empty.Include( new[] { poco } );
        CheckSet( setE );

        static void CheckSet( IPocoTypeSet setEx )
        {
            setEx.NonNullableTypes.Count.ShouldBe( 6 );
            setEx.NonNullableTypes.Select( t => t.ToString() ).ShouldBe( [
                "[PrimaryPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.ITestNullNormalizedCultureInfo",
                "[AbstractPoco]CK.Core.IPoco",
                "[Record]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.WithNormalized",
                "[Basic]int",
                "[Basic]ExtendedCultureInfo",
                "[Basic]NormalizedCultureInfo"
                ], ignoreOrder: true );
        }
    }

    [CKTypeSuperDefiner]
    public partial interface IAbstractCommand : IPoco
    {
    }

    public partial interface ICommand<out TResult> : IAbstractCommand
    {
        [AutoImplementationClaim] public static TResult TResultType => default!;
    }

    public partial interface IStupidCommand : ICommand<IStupidCommandResult>
    {
    }

    public partial interface IStupidCommandResult : IPoco
    {
    }

    public partial interface IStupidCommandMore : ICommand<IStupidCommandResultMore>
    {
    }

    public partial interface IStupidCommandResultMore : IStupidCommandResult
    {
    }


    [Test]
    public void registered_generics_SHOULD_include_the_generic_parameters()
    {
        var ts = TestHelper.GetSuccessfulCollectorResult( [typeof( IStupidCommand )] )
                           .PocoTypeSystemBuilder
                           .Lock( TestHelper.Monitor );
        ts.AllNonNullableTypes.Select( t => t.ToString() ).ShouldBe(
            [
                "[PrimaryPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IStupidCommand",
                "[AbstractPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.ICommand<CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IStupidCommandResult>",
                "[AbstractPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IAbstractCommand",
                "[AbstractPoco]CK.Core.IPoco",
                "[AbstractPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IStupidCommandResult"
            ], ignoreOrder: true );

        var root = ts.FindByType<IPrimaryPocoType>( typeof( IStupidCommand ) ).ShouldNotBeNull();
        root.AllAbstractTypes.Select( t => t.ToString() ).ShouldBe(
            [
                "[AbstractPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IAbstractCommand?",
                "[AbstractPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.ICommand<CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IStupidCommandResult>?"
            ], ignoreOrder: true );
        //
        // Unfortunately, the AbstractType ICommand<IStupidCommandResult> is ImplementationLess because
        // IStupidCommandResult was not EXPLICITLY registered.
        // This is BAD and should be refactored (the culprit is the PocoTypeSystemBuilder.Initialize that
        // relies on the (too) old PocoDirectory...
        // The new TypeCache should be able to do a far more better job.
        // 
        root.AbstractTypes.Select( t => t.ToString() ).ShouldBe(
            [
                "[AbstractPoco]CK.StObj.Engine.Tests.Poco.PocoTypeSetTests.IAbstractCommand?"
            ], ignoreOrder: true );
    }


}
