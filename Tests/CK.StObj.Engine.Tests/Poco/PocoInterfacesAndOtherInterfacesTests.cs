using CK.Core;
using CK.Setup;
using CK.Testing;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using static CK.Testing.MonitorTestHelper;

namespace CK.StObj.Engine.Tests.Poco;

[TestFixture]
public partial class PocoInterfacesAndOtherInterfacesTests
{
    [CKTypeDefiner]
    public partial interface ICommand : IPoco
    {
    }

    [CKTypeSuperDefiner]
    public partial interface ICommandPart : ICommand
    {
    }

    public partial interface ICommandAuthUnsafe : ICommandPart
    {
    }

    [CKTypeDefiner]
    public partial interface ICommandAuthDeviceId : ICommandAuthUnsafe
    {
    }

    [CKTypeDefiner]
    public partial interface ICommandAuthNormal : ICommandAuthUnsafe
    {
    }

    [CKTypeDefiner]
    public partial interface ICommandAuthCritical : ICommandAuthNormal
    {
    }

    public partial interface IFinal1 : ICommandAuthCritical
    {
    }
    public partial interface IFinal2 : ICommandAuthDeviceId
    {
    }

    public partial interface IIndependent : IPoco
    {
    }

    public static readonly IEnumerable<Type> TheseValidNestedTypes = typeof( PocoInterfacesAndOtherInterfacesTests ).GetNestedTypes();

    // The primary and secondary IPoco interfaces.
    static IEnumerable<Type> GetConcreteInterfaces( IPocoTypeSystemBuilder typeSystem )
    {
        return typeSystem.FindByType<IAbstractPocoType>( typeof( IPoco ) )!.NonNullable.PrimaryPocoTypes
                         .SelectMany( p => p.SecondaryTypes.Select( s => s.Type ).Prepend( p.Type ) );
    }

    // The abstract IPoco interfaces (except the IPoco itself).
    static IEnumerable<Type> GetAbstractInterfaces( IPocoTypeSystemBuilder typeSystem )
    {
        return typeSystem.FindByType<IAbstractPocoType>( typeof( IPoco ) )!.NonNullable.AllSpecializations.Select( a => a.Type );
    }

    [Test]
    public void Poco_OtherInterfaces_contains_the_definers_that_are_used()
    {
        var poco = TestHelper.GetSuccessfulCollectorResult( TheseValidNestedTypes ).PocoTypeSystemBuilder;

        GetConcreteInterfaces( poco ).ShouldBe( [typeof( IFinal1 ), typeof( IFinal2 ), typeof( IIndependent )], ignoreOrder: true );
        GetAbstractInterfaces( poco ).ShouldBe( [ typeof( ICommand ),
                                              typeof( ICommandPart ),
                                              typeof( ICommandAuthUnsafe ),
                                              typeof( ICommandAuthNormal ),
                                              typeof( ICommandAuthCritical ),
                                              typeof( ICommandAuthDeviceId ) ], ignoreOrder: true );
    }

    [Test]
    public void Poco_OtherInterfaces_contains_the_definers_that_are_not_used()
    {
        // With IFinal1 only: ICommandAuthDeviceId is not here.
        {
            var types = TheseValidNestedTypes.Where( t => t != typeof( IFinal2 ) );
            var poco = TestHelper.GetSuccessfulCollectorResult( types ).PocoTypeSystemBuilder;

            GetConcreteInterfaces( poco ).ShouldBe( [typeof( IFinal1 ), typeof( IIndependent )], ignoreOrder: true );
            GetAbstractInterfaces( poco ).ShouldBe( [ typeof( ICommand ),
                                                  typeof( ICommandPart ),
                                                  typeof( ICommandAuthUnsafe ),
                                                  typeof( ICommandAuthNormal ),
                                                  typeof( ICommandAuthCritical ),
                                                  typeof( ICommandAuthDeviceId ) ], ignoreOrder: true );
        }
        // Without IPoco at all: no definers are referenced.
        {
            var types = TheseValidNestedTypes.Where( t => !t.Name.StartsWith( "IFinal", StringComparison.Ordinal ) );
            var poco = TestHelper.GetSuccessfulCollectorResult( types ).PocoTypeSystemBuilder;

            GetConcreteInterfaces( poco ).ShouldBe( [typeof( IIndependent )] );
            GetAbstractInterfaces( poco ).ShouldBe( [ typeof( ICommand ),
                                                  typeof( ICommandPart ),
                                                  typeof( ICommandAuthUnsafe ),
                                                  typeof( ICommandAuthNormal ),
                                                  typeof( ICommandAuthCritical ),
                                                  typeof( ICommandAuthDeviceId ) ], ignoreOrder: true );
        }
    }

}
