using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace CK.Setup;

/// <summary>
/// Emits the Reflection.Emit stub types of the Poco families (the Poco class and the Poco factory class)
/// from the primary Poco types of an initialized <see cref="PocoTypeSystemBuilder"/>.
/// </summary>
static class PocoStubEmitter
{
    static readonly MethodInfo _typeFromToken = typeof( Type ).GetMethod( nameof( Type.GetTypeFromHandle ), BindingFlags.Static | BindingFlags.Public )!;

    /// <summary>
    /// Emits the stubs of all the primary Poco types of the builder and registers the Poco class
    /// in the builder (so that <see cref="PocoTypeSystemBuilder.FindByType(Type)"/> finds the primary from its Poco class).
    /// </summary>
    /// <param name="assembly">The dynamic assembly: its <see cref="IDynamicAssembly.StubModuleBuilder"/> hosts the stubs.</param>
    /// <param name="typeSystemBuilder">The successfully initialized type system builder.</param>
    /// <returns>The Poco stubs.</returns>
    public static PocoStubs Emit( IDynamicAssembly assembly, PocoTypeSystemBuilder typeSystemBuilder )
    {
        var iPoco = typeSystemBuilder.FindByType<IAbstractPocoType>( typeof( IPoco ) );
        Throw.DebugAssert( "The type system is initialized.", iPoco != null );
        var stubs = new Dictionary<IPrimaryPocoType, (Type PocoClass, Type PocoFactoryClass)>();
        foreach( var primary in iPoco.NonNullable.PrimaryPocoTypes )
        {
            var s = EmitStubs( assembly, primary );
            Throw.DebugAssert( "The Poco class name is the ImplTypeName.", s.PocoClass.FullName == primary.ImplTypeName );
            typeSystemBuilder.RegisterPocoClass( primary, s.PocoClass );
            stubs.Add( primary, s );
        }
        return new PocoStubs( typeSystemBuilder, stubs );
    }

    static (Type PocoClass, Type PocoFactoryClass) EmitStubs( IDynamicAssembly assembly, IPrimaryPocoType primary )
    {
        Throw.DebugAssert( !primary.IsNullable );
        // The first interface is the primary interface: we use its name to drive the implementation name.
        var interfaces = primary.SecondaryTypes.Select( s => s.Type ).Prepend( primary.Type ).ToList();
        string pocoTypeName = assembly.GetAutoImplementedTypeName( primary.Type );
        var moduleB = assembly.StubModuleBuilder;
        var tB = moduleB.DefineType( pocoTypeName, TypeAttributes.Sealed );

        // The factory also ends with "_CK": it is a generated type.
        var tBF = moduleB.DefineType( pocoTypeName + "Factory_CK", TypeAttributes.Sealed );

        // The IPocoFactory base implementation.
        tBF.AddInterfaceImplementation( typeof( IPocoFactory ) );
        {
            MethodBuilder m = tBF.DefineMethod( "get_PocoDirectory", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( PocoDirectory ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.PocoDirectory ), PropertyAttributes.None, typeof( PocoDirectory ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_PocoClassType", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( Type ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldtoken, tB );
            g.Emit( OpCodes.Call, _typeFromToken );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.PocoClassType ), PropertyAttributes.None, typeof( Type ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_Name", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( string ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.Name ), PropertyAttributes.None, typeof( string ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_PreviousNames", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( IReadOnlyList<string> ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.PreviousNames ), PropertyAttributes.None, typeof( IReadOnlyList<string> ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_Interfaces", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( IReadOnlyList<Type> ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.Interfaces ), PropertyAttributes.None, typeof( IReadOnlyList<Type> ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_PrimaryInterface", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( Type ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.PrimaryInterface ), PropertyAttributes.None, typeof( Type ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_ClosureInterface", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( Type ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.ClosureInterface ), PropertyAttributes.None, typeof( Type ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "get_IsClosedPoco", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( bool ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldc_I4_0 );
            g.Emit( OpCodes.Ret );
            var p = tBF.DefineProperty( nameof( IPocoFactory.IsClosedPoco ), PropertyAttributes.None, typeof( bool ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "Create", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( IPoco ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
        }
        {
            MethodBuilder m = tBF.DefineMethod( "CreateFrom", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( IPoco ), new[] { typeof( IPoco ) } );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
        }

        // The expanded set contains the closure of all the interfaces: the IPoco interfaces of the family
        // and all their base interfaces (the abstract IPoco, the IPoco itself and any other interface).
        var expanded = new HashSet<Type>( interfaces );
        foreach( var i in interfaces )
        {
            expanded.AddRange( i.GetInterfaces() );
            // Since we are iterating over the IPoco interfaces, we can build
            // the factory class that must support all the IPocoFactory<>.
            Type iCreate = typeof( IPocoFactory<> ).MakeGenericType( i );
            tBF.AddInterfaceImplementation( iCreate );
            {
                MethodBuilder m = tBF.DefineMethod( "C" + expanded.Count.ToString( System.Globalization.NumberFormatInfo.InvariantInfo ), MethodAttributes.Private | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.Final, i, Type.EmptyTypes );
                ILGenerator g = m.GetILGenerator();
                g.Emit( OpCodes.Ldnull );
                g.Emit( OpCodes.Ret );
                tBF.DefineMethodOverride( m, iCreate.GetMethod( nameof( IPocoFactory<IPoco>.Create ) )! );
            }
            {
                MethodBuilder m = tBF.DefineMethod( "CF" + expanded.Count.ToString( System.Globalization.NumberFormatInfo.InvariantInfo ), MethodAttributes.Private | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.Final, i, new[] { typeof( IPoco ) } );
                ILGenerator g = m.GetILGenerator();
                g.Emit( OpCodes.Ldnull );
                g.Emit( OpCodes.Ret );
                tBF.DefineMethodOverride( m, iCreate.GetMethod( nameof( IPocoFactory<IPoco>.CreateFrom ) )! );
            }
        }
        // Supports the IPocoGeneratedClass interface.
        tB.AddInterfaceImplementation( typeof( IPocoGeneratedClass ) );
        {
            MethodBuilder m = tB.DefineMethod( "get_Factory", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.SpecialName | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( IPocoFactory ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            var p = tB.DefineProperty( nameof( IPocoGeneratedClass.Factory ), PropertyAttributes.None, typeof( IPocoFactory ), null );
            p.SetGetMethod( m );
        }
        {
            MethodBuilder m = tB.DefineMethod( "Clone", MethodAttributes.Private | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.Final, typeof( IPoco ), Type.EmptyTypes );
            ILGenerator g = m.GetILGenerator();
            g.Emit( OpCodes.Ldnull );
            g.Emit( OpCodes.Ret );
            tB.DefineMethodOverride( m, typeof( IPocoGeneratedClass ).GetMethod( nameof( IPocoGeneratedClass.Clone ) )! );
        }

        // For each expanded interfaces (all of them: the family's interfaces and the other interfaces):
        // implements the interface on the PocoClass (tB) with stub properties and methods.
        int uniquePropertyIndex = 0;
        foreach( var i in expanded )
        {
            tB.AddInterfaceImplementation( i );
            foreach( var p in i.GetProperties() )
            {
                // The type system builder has checked that all the properties can be read.
                Throw.DebugAssert( p.CanRead );
                ImplementInterfaceProperty( tB, p, uniquePropertyIndex++ );
            }
            // Creates a stub method for all non DIM methods.
            foreach( var method in i.GetMethods() )
            {
                // Filters out methods with special name (this skips get_XXX and set_XXX)
                // We keep static methods (even if we don't currently use them).
                if( (method.Attributes & MethodAttributes.SpecialName) != 0 ) continue;
                // Is this a Default Implementation Method?
                // If yes, we let it as is.
                bool isDIM = (method.Attributes & MethodAttributes.Abstract) == 0;
                if( !isDIM )
                {
                    MethodAttributes mA = method.Attributes & ~(MethodAttributes.Abstract | MethodAttributes.VtableLayoutMask);
                    var mB = tB.DefineMethod( method.Name, mA, method.ReturnType, method.GetParameters().Select( p => p.ParameterType ).ToArray() );
                    ILGenerator g = mB.GetILGenerator();
                    if( method.ReturnType != typeof( void ) )
                    {
                        var local = g.DeclareLocal( method.ReturnType );
                        g.Emit( OpCodes.Ldfld, local );
                        g.Emit( OpCodes.Initobj, method.ReturnType );
                        g.Emit( OpCodes.Ldfld, local );
                    }
                    g.Emit( OpCodes.Ret );
                }
            }
        }
        var tPoCo = tB.CreateType();
        Throw.DebugAssert( tPoCo != null );

        var tPocoFactory = tBF.CreateType();
        Throw.DebugAssert( tPocoFactory != null );

        return (tPoCo, tPocoFactory);
    }

    static PropertyBuilder ImplementInterfaceProperty( TypeBuilder tB, PropertyInfo property, int uid )
    {
        var pType = property.PropertyType.IsByRef
                        ? property.PropertyType.GetElementType()!
                        : property.PropertyType;
        FieldBuilder backField = tB.DefineField( "_" + property.Name + uid, pType, FieldAttributes.Private );

        MethodInfo? getMethod = property.GetMethod;
        MethodBuilder? mGet = null;
        if( getMethod != null )
        {
            MethodAttributes mA = getMethod.Attributes & ~(MethodAttributes.Abstract | MethodAttributes.VtableLayoutMask);
            mGet = tB.DefineMethod( getMethod.Name, mA, property.PropertyType, Type.EmptyTypes );
            ILGenerator g = mGet.GetILGenerator();
            g.LdArg( 0 );
            g.Emit( OpCodes.Ldfld, backField );
            g.Emit( OpCodes.Ret );
        }
        MethodInfo? setMethod = property.SetMethod;
        MethodBuilder? mSet = null;
        if( setMethod != null )
        {
            MethodAttributes mA = setMethod.Attributes & ~(MethodAttributes.Abstract | MethodAttributes.VtableLayoutMask);
            mSet = tB.DefineMethod( setMethod.Name, mA, typeof( void ), new[] { property.PropertyType } );
            ILGenerator g = mSet.GetILGenerator();
            g.LdArg( 0 );
            g.LdArg( 1 );
            g.Emit( OpCodes.Stfld, backField );
            g.Emit( OpCodes.Ret );
        }

        PropertyBuilder p = tB.DefineProperty( property.Name, property.Attributes, property.PropertyType, Type.EmptyTypes );
        if( mGet != null ) p.SetGetMethod( mGet );
        if( mSet != null ) p.SetSetMethod( mSet );
        return p;
    }
}
