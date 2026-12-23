using CK.CodeGen;
using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace CK.Setup;

/// <summary>
/// The read-only Pocos: each Poco class (<c>X_CK</c>) has a nested <c>Immutable_CK</c> class that implements the
/// <c>IImmutable*</c> twins of the family (written by the CK.Abstractions source generator), holds a deep snapshot
/// of the mutable Poco, and converts back with <c>ToMutable()</c>.
/// <para>
/// The read-only form of a value is its mutable form when the twin doesn't change its type: it is then copied by
/// <see cref="Clone(IPocoType, string)"/>.
/// </para>
/// <para>
/// A property claimed by another code generator (<c>[AutoImplementationClaim]</c> with no default implementation) is
/// not written on the read-only class: that code generator implements the twin's property in the nested class, that it
/// finds or creates with <c>tB.FindType( "Immutable_CK" ) ?? tB.CreateType( "internal sealed class Immutable_CK" )</c>.
/// </para>
/// <para>
/// A default implemented property is not written either: the source generator copies its body onto the twin, where
/// it reads the read-only properties.
/// </para>
/// </summary>
sealed partial class PocoCopyGenerator
{
    const BindingFlags _declaredInstance = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    /// <summary>
    /// Gets the immutable twin of a Poco interface: the return type of the <c>ToImmutable()</c> it declares.
    /// </summary>
    internal static Type? GetTwin( Type pocoInterface ) => pocoInterface.GetMethod( nameof( IPoco.ToImmutable ), _declaredInstance, Type.EmptyTypes )?.ReturnType;

    /// <summary>
    /// Gets the mutable interface of an immutable twin: the return type of the <c>ToMutable()</c> it declares.
    /// </summary>
    static Type? GetMutable( Type twin ) => twin.GetMethod( nameof( IImmutablePoco.ToMutable ), _declaredInstance, Type.EmptyTypes )?.ReturnType;

    /// <summary>
    /// Gets the read-only twin <c>ImmutableX</c> of a named record <c>X</c>: the CK.Abstractions source generator writes it
    /// in the record's assembly, in its namespace or its containing type.
    /// </summary>
    static Type? GetRecordTwin( Type record )
    {
        var name = "Immutable" + record.Name;
        return record.DeclaringType != null
                ? record.DeclaringType.GetNestedType( name, BindingFlags.Public | BindingFlags.NonPublic )
                : record.Assembly.GetType( record.Namespace == null ? name : record.Namespace + "." + name );
    }

    /// <summary>
    /// Gets whether the CK.Abstractions source generator maps <paramref name="t"/> to another type on a twin: a named
    /// record that holds such a type needs a twin. An object is not mapped, a read-only collection (IReadOnlyList…) is
    /// mapped when its items are. The same rule as the generator's RecordTwins.NeedsTwin, with the same cycle guard: a
    /// named record already being visited doesn't decide.
    /// </summary>
    static bool TwinMaps( IPocoType t ) => TwinMaps( t, null );

    static bool TwinMaps( IPocoType t, HashSet<IPocoType>? visiting ) => Normalize( t ) switch
    {
        IPrimaryPocoType or IAbstractPocoType => true,
        ICollectionPocoType c => !c.IsAbstractReadOnly || c.ItemTypes.Any( i => TwinMaps( i, visiting ) ),
        IRecordPocoType { IsAnonymous: true } r => r.Fields.Any( f => TwinMaps( f.Type, visiting ) ),
        IRecordPocoType r => Visit( r, ref visiting, v => r.Fields.Any( f => TwinMaps( f.Type, v ) ) ),
        _ => false
    };

    // The cycle guard of TwinMaps and Changes: a record reaches itself only through a collection.
    static bool Visit( IRecordPocoType r, ref HashSet<IPocoType>? visiting, Func<HashSet<IPocoType>, bool> fields )
    {
        visiting ??= new HashSet<IPocoType>();
        if( !visiting.Add( r.NonNullable ) ) return false;
        var result = fields( visiting );
        visiting.Remove( r.NonNullable );
        return result;
    }

    /// <summary>
    /// Gets the twin of a named record that needs one, or null.
    /// </summary>
    static Type? GetNeededRecordTwin( IRecordPocoType r ) => !r.IsAnonymous && TwinMaps( r ) ? GetRecordTwin( r.NonNullable.Type ) : null;

    /// <summary>
    /// Gets the C# name of the read-only class of a Poco family: it is nested in the Poco class.
    /// </summary>
    internal static string ImmutableClassName( IPrimaryPocoType p ) => p.ImplTypeName + ".Immutable_CK";

    /// <summary>
    /// Gets the C# type of the read-only form of a value of type <paramref name="t"/>.
    /// </summary>
    internal static string ImmutableTypeName( IPocoType t ) => Normalize( t ) switch
    {
        IPrimaryPocoType p => ImmutableClassName( p ),
        IAbstractPocoType a => GetTwin( a.Type )!.ToCSharpName(),
        ICollectionPocoType c when HeldAsArray( c ) && Changes( c ) => $"{ImmutableTypeName( c.ItemTypes[0] )}[]",
        // Value-type items have no covariance: like the mutable side, the covariant helpers expose the object views.
        ICollectionPocoType { Kind: PocoTypeKind.List } c when Changes( c ) => ValueItemsTypeName( "List<", c.ItemTypes[0] ),
        // IReadOnlyDictionary is not covariant: a dictionary of Pocos is a support class that exposes every view the
        // twins can declare; other values are typed as the twin declares them.
        ICollectionPocoType { Kind: PocoTypeKind.Dictionary } c when Changes( c ) => HasViews( c )
                                                                                        ? $"{_copier}.D_{c.Index}"
                                                                                        : c.ItemTypes[1].Type.IsValueType
                                                                                            ? ValueItemsTypeName( $"Dictionary<{c.ItemTypes[0].ImplTypeName},", c.ItemTypes[1] )
                                                                                            : $"System.Collections.Generic.Dictionary<{c.ItemTypes[0].ImplTypeName},{TwinTypeName( c.ItemTypes[1] )}>",
        // A value tuple is not covariant: the elements are typed as the twin declares them.
        IRecordPocoType r when Changes( r ) => TwinTypeName( t ),
        _ => t.ImplTypeName
    };

    /// <summary>
    /// Gets CovNotNullValueList/Dictionary or CovNullableValueList/Dictionary (CK.StObj.Model) of the twin's item type.
    /// </summary>
    static string ValueItemsTypeName( string kindAndKey, IPocoType item )
        => item.IsNullable
            ? $"CK.Core.CovariantHelpers.CovNullableValue{kindAndKey}{TwinTypeName( item.NonNullable )}>"
            : $"CK.Core.CovariantHelpers.CovNotNullValue{kindAndKey}{TwinTypeName( item )}>";

    /// <summary>
    /// Gets whether the read-only form of a collection is an array: an array, or a list of reference types. An array
    /// of value types has no IReadOnlyList&lt;object&gt; or IReadOnlyList&lt;T?&gt; view: a list of value types is a
    /// covariant helper, like on the mutable side.
    /// </summary>
    static bool HeldAsArray( ICollectionPocoType c ) => c.Kind == PocoTypeKind.Array
                                                       || (c.Kind == PocoTypeKind.List && !c.ItemTypes[0].Type.IsValueType);

    static bool HasViews( ICollectionPocoType dictionary ) => Normalize( dictionary.ItemTypes[1] ) is IPrimaryPocoType or IAbstractPocoType;

    /// <summary>
    /// Writes the <c>D_i</c> read-only dictionary of Pocos: a Dictionary of the read-only class (or of the twin of an
    /// abstract Poco) that is also the IReadOnlyDictionary of every twin of the family, of its abstractions, of
    /// IImmutablePoco and of object.
    /// The views are written by the same code as the mutable PocoDictionary_N_CK.
    /// </summary>
    void GenerateImmutableDictionary( ICollectionPocoType d )
    {
        var k = d.ItemTypes[0].ImplTypeName;
        var value = Normalize( d.ItemTypes[1] );
        string actual;
        IEnumerable<IPocoType> sources;
        if( value is IPrimaryPocoType p )
        {
            actual = ImmutableClassName( p );
            sources = p.SecondaryTypes.Prepend<IPocoType>( p ).Concat( p.AbstractTypes );
        }
        else
        {
            actual = GetTwin( value.Type )!.ToCSharpName();
            sources = ((IAbstractPocoType)value).AllGeneralizations;
        }
        var t = _copierType.CreateType( $"internal sealed class D_{d.Index} : System.Collections.Generic.Dictionary<{k},{actual}>" );
        PocoDirectoryImpl.AppendTGV( t, k );
        // Like the mutable dictionary's IPoco view: the twin generator maps IPoco to IImmutablePoco.
        foreach( var view in sources.Select( s => GetTwin( s.Type )?.ToCSharpName() )
                                    .Append( typeof( IImmutablePoco ).ToCSharpName() )
                                    .Where( n => n != null && n != actual )
                                    .Distinct()
                                    .Append( "object" ) )
        {
            PocoDirectoryImpl.AppendIReadOnlyDictionary( t, k, view!, actual );
        }
    }

    /// <summary>
    /// Gets the C# type that the twin declares for a value of type <paramref name="t"/> (the mapping of the
    /// CK.Abstractions source generator).
    /// </summary>
    internal static string TwinTypeName( IPocoType t )
    {
        switch( Normalize( t ) )
        {
            case IPrimaryPocoType: return GetTwin( t.NonNullable.Type )!.ToCSharpName();
            case IAbstractPocoType a: return GetTwin( a.Type )!.ToCSharpName();
            case ICollectionPocoType { Kind: PocoTypeKind.List or PocoTypeKind.Array } c:
                return $"System.Collections.Generic.IReadOnlyList<{TwinTypeName( c.ItemTypes[0] )}>";
            case ICollectionPocoType { Kind: PocoTypeKind.HashSet } c:
                return $"System.Collections.Generic.IReadOnlySet<{TwinTypeName( c.ItemTypes[0] )}>";
            case ICollectionPocoType { Kind: PocoTypeKind.Dictionary } c:
                return $"System.Collections.Generic.IReadOnlyDictionary<{c.ItemTypes[0].ImplTypeName},{TwinTypeName( c.ItemTypes[1] )}>";
            case IRecordPocoType { IsAnonymous: true } r:
                var tuple = $"({string.Join( ",", r.Fields.Select( f => TwinTypeName( f.Type ) ) )})";
                return t.IsNullable ? tuple + "?" : tuple;
            case IRecordPocoType r when GetNeededRecordTwin( r ) is Type twin:
                return t.IsNullable ? twin.ToCSharpName() + "?" : twin.ToCSharpName();
            default:
                return t.ImplTypeName;
        }
    }

    /// <summary>
    /// Gets whether the read-only form of <paramref name="t"/> needs another conversion than <see cref="Clone"/>.
    /// </summary>
    static bool Changes( IPocoType t ) => Changes( t, null );

    static bool Changes( IPocoType t, HashSet<IPocoType>? visiting ) => Normalize( t ) switch
    {
        IPrimaryPocoType or IAbstractPocoType => true,
        // An object can hold a Poco: it becomes read-only.
        { Kind: PocoTypeKind.Any } => true,
        // A list of reference types becomes an array.
        ICollectionPocoType { Kind: PocoTypeKind.List } c => HeldAsArray( c ) || Changes( c.ItemTypes[0], visiting ),
        ICollectionPocoType { Kind: PocoTypeKind.Array } c => Changes( c.ItemTypes[0], visiting ),
        // IReadOnlyDictionary is not covariant: a dictionary changes with its values, and when its values are collections
        // (the twin maps them to their read-only interface). Arrays of arrays and an array root allow nested collections.
        ICollectionPocoType { Kind: PocoTypeKind.Dictionary } c => Changes( c.ItemTypes[1], visiting ) || Normalize( c.ItemTypes[1] ) is ICollectionPocoType,
        // The twin maps the collections of an anonymous record to their read-only interface.
        IRecordPocoType { IsAnonymous: true } r => r.Fields.Any( f => Changes( f.Type, visiting ) || Normalize( f.Type ) is ICollectionPocoType ),
        // A named record changes to its twin, or in place when it has no twin but holds a value that changes (an object,
        // a read-only list of strings).
        IRecordPocoType r => GetNeededRecordTwin( r ) != null || Visit( r, ref visiting, v => r.Fields.Any( f => Changes( f.Type, v ) ) ),
        _ => false
    };

    /// <summary>
    /// Gets the expression that converts <paramref name="expr"/> of type <paramref name="t"/> to its read-only form.
    /// The expression is evaluated once.
    /// </summary>
    string ToImmutable( IPocoType t, string expr ) => Normalize( t ) switch
    {
        IPrimaryPocoType p => $"(({p.ImplTypeName}){expr})?.ToImmutable_CK()",
        // Virtual: the family of the value knows its read-only class.
        IAbstractPocoType => $"{expr}?.ToImmutable()",
        { Kind: PocoTypeKind.Any } => $"{_copier}.ToImmutableAny( {expr} )",
        var n when Changes( n ) => $"{_copier}.{Request( t.IsNullable && t.Type.IsValueType ? "IN" : "I", n )}( {expr} )",
        _ => Clone( t, expr )
    };

    /// <summary>
    /// Gets the expression that converts <paramref name="expr"/>, the read-only form of a value of type
    /// <paramref name="t"/>, to a new mutable value. The expression is evaluated once.
    /// </summary>
    string ToMutable( IPocoType t, string expr ) => Normalize( t ) switch
    {
        IPrimaryPocoType => $"{expr}?.ToMutable_CK()",
        IAbstractPocoType => $"{expr}?.ToMutable()",
        { Kind: PocoTypeKind.Any } => $"{_copier}.ToMutableAny( {expr} )",
        var n when Changes( n ) => $"{_copier}.{Request( t.IsNullable && t.Type.IsValueType ? "MN" : "M", n )}( {expr} )",
        _ => Clone( t, expr )
    };

    /// <summary>
    /// Writes the <c>I_i</c> (to read-only) and <c>M_i</c> (to mutable) helpers of a type that changes,
    /// <c>IN_i</c> and <c>MN_i</c> for a nullable value type, and <c>MF_i( c, v )</c> that fills the mutable
    /// collection c with the converted items of v.
    /// </summary>
    void GenerateImmutableHelper( string kind, IPocoType n )
    {
        var c = _copierType;
        bool toImmutable = kind[0] == 'I';
        // I_i is always requested with M_i or MF_i (the read-only constructor converts every field): the support class comes with I_i.
        if( kind == "I" && n is ICollectionPocoType { Kind: PocoTypeKind.Dictionary } dv && HasViews( dv ) )
        {
            GenerateImmutableDictionary( dv );
        }
        string tMutable = n.ImplTypeName;
        string tImmutable = ImmutableTypeName( n );
        string source = toImmutable ? tMutable : tImmutable;
        string target = toImmutable ? tImmutable : tMutable;
        if( kind == "MF" )
        {
            // Fills the mutable collection c with the converted items of v.
            c.Append( "internal static void MF_" ).Append( n.Index ).Append( "( " ).Append( tMutable ).Append( " c, " ).Append( tImmutable ).Append( " v )" )
             .OpenBlock();
            AppendAdds( (ICollectionPocoType)n );
            c.CloseBlock();
            return;
        }
        if( kind is "IN" or "MN" )
        {
            c.Append( "internal static " ).Append( target ).Append( "? " ).Append( kind ).Append( "_" ).Append( n.Index )
             .Append( "( " ).Append( source ).Append( "? v ) => v.HasValue ? " ).Append( Request( kind.Substring( 0, 1 ), n ) )
             .Append( "( v.Value ) : null;" ).NewLine();
            return;
        }
        c.Append( "internal static " ).Append( target ).Append( " " ).Append( kind ).Append( "_" ).Append( n.Index )
         .Append( "( " ).Append( source ).Append( " v )" )
         .OpenBlock();
        if( n is IRecordPocoType { IsAnonymous: false } named )
        {
            AppendNamedRecord( named );
            c.CloseBlock();
            return;
        }
        if( n is IRecordPocoType r )
        {
            c.Append( "return (" );
            foreach( var f in r.Fields )
            {
                if( f.Index > 0 ) c.Append( ", " );
                var access = $"v.Item{f.Index + 1}";
                // The element of the read-only tuple is typed as the twin declares it.
                c.Append( toImmutable ? ToImmutable( f.Type, access ) : ToMutable( f.Type, $"(({ImmutableTypeName( f.Type )}){access})" ) );
            }
            c.Append( ");" )
             .CloseBlock();
            return;
        }
        c.Append( "if( v == null ) return null;" ).NewLine();
        switch( n )
        {
            // To read-only, a list of reference types becomes an array too.
            case ICollectionPocoType a when toImmutable ? HeldAsArray( a ) : a.Kind == PocoTypeKind.Array:
                {
                    var item = a.ItemTypes[0];
                    var length = a.Kind == PocoTypeKind.Array ? "Length" : "Count";
                    // The array type name ends with "[]": the item type name is before it.
                    c.Append( "var c = new " ).Append( NewArray( target.Substring( 0, target.Length - 2 ), $"v.{length}" ) ).Append( ";" ).NewLine()
                     .Append( "for( int i = 0; i < v." ).Append( length ).Append( "; ++i ) c[i] = " )
                     .Append( toImmutable ? ToImmutable( item, "v[i]" ) : ToMutable( item, "v[i]" ) ).Append( ";" ).NewLine();
                    break;
                }
            // Back from read-only, a read-only collection (a record's IReadOnlyList…) becomes a List or a Dictionary.
            case ICollectionPocoType { Kind: PocoTypeKind.List or PocoTypeKind.Dictionary, IsAbstractReadOnly: true } ro when !toImmutable:
                c.Append( "var c = new " )
                 .Append( ro.Kind == PocoTypeKind.List
                            ? $"System.Collections.Generic.List<{ro.ItemTypes[0].CSharpName}>"
                            : $"System.Collections.Generic.Dictionary<{ro.ItemTypes[0].CSharpName},{ro.ItemTypes[1].CSharpName}>" )
                 .Append( "();" ).NewLine();
                AppendAdds( ro );
                break;
            case ICollectionPocoType { Kind: PocoTypeKind.List or PocoTypeKind.Dictionary } coll:
                c.Append( "var c = new " ).Append( target ).Append( "();" ).NewLine();
                if( toImmutable ) AppendAdds( coll );
                else c.Append( Request( "MF", n ) ).Append( "( c, v );" ).NewLine();
                break;
            default:
                Throw.NotSupportedException( $"Immutable conversion of '{n}'." );
                break;
        }
        c.Append( "return c;" )
         .CloseBlock();

        // To its twin: new ImmutableX { F = … }; back: a new X, then each field. A record without twin is converted in
        // place: only the fields that change are assigned (the other ones are immutable values).
        void AppendNamedRecord( IRecordPocoType r )
        {
            bool hasTwin = GetNeededRecordTwin( r ) != null;
            if( hasTwin && toImmutable )
            {
                c.Append( "return new " ).Append( target ).Append( " {" );
                foreach( var f in r.Fields )
                {
                    if( f.Index > 0 ) c.Append( "," );
                    c.Append( " " ).Append( f.Name ).Append( " = " ).Append( ToImmutable( f.Type, $"v.{f.Name}" ) );
                }
                c.Append( " };" ).NewLine();
                return;
            }
            // default: a record may have required members, that are all assigned below.
            c.Append( hasTwin ? $"var c = default({target});" : "var c = v;" ).NewLine();
            foreach( var f in r.Fields )
            {
                if( !hasTwin && !Changes( f.Type ) ) continue;
                c.Append( "c." ).Append( f.Name ).Append( " = " )
                 .Append( toImmutable
                            ? ToImmutable( f.Type, $"v.{f.Name}" )
                            // The member of the twin is typed as the twin declares it; without twin, the field holds
                            // the read-only form that I_i wrote.
                            : ToMutable( f.Type, $"(({ImmutableTypeName( f.Type )})v.{f.Name})" ) )
                 .Append( ";" ).NewLine();
            }
            c.Append( "return c;" ).NewLine();
        }

        void AppendAdds( ICollectionPocoType coll )
        {
            if( coll.Kind == PocoTypeKind.Dictionary )
            {
                var value = coll.ItemTypes[1];
                c.Append( "foreach( var kv in v ) c.Add( kv.Key, " )
                 .Append( toImmutable
                            ? ToImmutable( value, "kv.Value" )
                            : ToMutable( value, $"(({ImmutableTypeName( value )})kv.Value)" ) )
                 .Append( " );" ).NewLine();
            }
            else
            {
                var item = coll.ItemTypes[0];
                c.Append( "foreach( var e in v ) c.Add( " )
                 .Append( toImmutable ? ToImmutable( item, "e" ) : ToMutable( item, "e" ) ).Append( " );" ).NewLine();
            }
        }
    }

    /// <summary>
    /// Writes <c>ToImmutableAny</c> and <c>ToMutableAny</c>: a Poco held by an object becomes its read-only class, a
    /// collection becomes a read-only collection of its final type (an <c>O_i</c> class, or the <c>D_i</c> of a dictionary
    /// of Pocos), a record that changes becomes its twin form (boxed). <c>ReadOnlyTypes</c> maps the read-only types back
    /// to their final type: <c>ToMutableAny</c> rebuilds the exact type, and <c>CloneAny</c> shares them.
    /// </summary>
    void GenerateImmutableAny()
    {
        var c = _copierType;
        // The read-only form of each final type that has one: the first (lowest index) of the final types that share a
        // form is rebuilt by ToMutableAny (only anonymous records can share one: (List<string>,int) and (string[],int)).
        var forms = _readOnlyForms;
        c.Append( "internal static object? ToImmutableAny( object? v )" )
         .OpenBlock()
         .Append( "switch( v )" )
         .OpenBlock()
         .Append( "case null: return null;" ).NewLine()
         .Append( "case IPoco p: return p.ToImmutable();" ).NewLine()
         .Append( "case IImmutablePoco: return v;" )
         .CloseBlock()
         .Append( "switch( CK.Core.PocoDirectory_CK.NonNullableFinalTypes.GetValueOrDefault( v.GetType(), -1 ) )" )
         .OpenBlock();
        foreach( var t in _typeSystem.NonNullableFinalTypes )
        {
            var form = t switch
            {
                ICollectionPocoType coll => GenerateReadOnlyCollection( coll ),
                IRecordPocoType r when Changes( r ) => ImmutableTypeName( r ),
                _ => null
            };
            if( form == null ) continue;
            var mutable = $"(({t.ImplTypeName})v)";
            c.Append( "case " ).Append( t.Index ).Append( ": return " )
             .Append( form.StartsWith( "O_" ) ? $"new {form}( {mutable} )" : ToImmutable( t, mutable ) ).Append( ";" ).NewLine();
            if( !forms.TryAdd( form, t ) )
            {
                _monitor.Warn( $"Final types '{forms[form].CSharpName}' and '{t.CSharpName}' have the same read-only form '{form}': in an object, ToMutable() rebuilds a '{forms[form].CSharpName}'." );
            }
        }
        c.Append( "default: return CloneAny( v );" )
         .CloseBlock()
         .CloseBlock();

        c.Append( "internal static object? ToMutableAny( object? v )" )
         .OpenBlock()
         .Append( "if( v == null ) return null;" ).NewLine()
         .Append( "if( v is IImmutablePoco poco ) return poco.ToMutable();" ).NewLine()
         .Append( "switch( ReadOnlyTypes.GetValueOrDefault( v.GetType(), -1 ) )" )
         .OpenBlock();
        foreach( var (form, t) in forms )
        {
            c.Append( "case " ).Append( t.Index ).Append( ":" ).OpenBlock();
            switch( t )
            {
                case ICollectionPocoType { Kind: PocoTypeKind.List or PocoTypeKind.Array } coll:
                    {
                        var item = coll.ItemTypes[0];
                        c.Append( "var o = (" ).Append( form ).Append( ")v;" ).NewLine();
                        // The final type may be a generated class (a list of Pocos): like M_i, new() then Add.
                        if( coll.Kind == PocoTypeKind.List )
                        {
                            c.Append( "var c = new " ).Append( t.ImplTypeName ).Append( "();" ).NewLine()
                             .Append( "foreach( var e in o ) c.Add( " ).Append( ToMutable( item, "e" ) ).Append( " );" ).NewLine();
                        }
                        else
                        {
                            // The array type name ends with "[]": the item type name is before it.
                            c.Append( "var c = new " ).Append( NewArray( t.ImplTypeName.Substring( 0, t.ImplTypeName.Length - 2 ), "o.Count" ) ).Append( ";" ).NewLine()
                             .Append( "for( int i = 0; i < o.Count; ++i ) c[i] = " ).Append( ToMutable( item, "o[i]" ) ).Append( ";" ).NewLine();
                        }
                        c.Append( "return c;" ).NewLine();
                        break;
                    }
                case ICollectionPocoType { Kind: PocoTypeKind.HashSet }:
                    c.Append( "var c = new " ).Append( t.ImplTypeName ).Append( "();" ).NewLine()
                     .Append( "foreach( var e in (" ).Append( form ).Append( ")v ) c.Add( e );" ).NewLine()
                     .Append( "return c;" ).NewLine();
                    break;
                case ICollectionPocoType { Kind: PocoTypeKind.Dictionary } dict when !HasViews( dict ):
                    {
                        var value = dict.ItemTypes[1];
                        c.Append( "var o = (" ).Append( form ).Append( ")v;" ).NewLine()
                         .Append( "var c = new " ).Append( t.ImplTypeName ).Append( "();" ).NewLine()
                         .Append( "foreach( var kv in o ) c.Add( kv.Key, " ).Append( ToMutable( value, $"(({ImmutableTypeName( value )})kv.Value)" ) ).Append( " );" ).NewLine()
                         .Append( "return c;" ).NewLine();
                        break;
                    }
                default:
                    // A dictionary of Pocos (its D_i) or a record.
                    c.Append( "return " ).Append( ToMutable( t, $"(({form})v)" ) ).Append( ";" ).NewLine();
                    break;
            }
            c.CloseBlock();
        }
        c.Append( "default: return CloneAny( v );" )
         .CloseBlock()
         .CloseBlock();

        c.Append( "internal static readonly Dictionary<Type,int> ReadOnlyTypes = new Dictionary<Type,int>( " ).Append( forms.Count ).Append( " ) {" ).NewLine();
        foreach( var (form, t) in forms )
        {
            c.Append( "{typeof(" ).Append( form ).Append( ")," ).Append( t.Index ).Append( "}," ).NewLine();
        }
        c.Append( "};" ).NewLine();
    }

    /// <summary>
    /// Writes the <c>O_i</c> read-only form of a final collection type held by an object, and returns its name (relative
    /// to the copier class). A dictionary of Pocos uses the <c>D_i</c> of the properties, that gives every view of its values.
    /// </summary>
    string? GenerateReadOnlyCollection( ICollectionPocoType t )
    {
        string name = $"O_{t.Index}";
        string mutable = t.ImplTypeName;
        ITypeScope o;
        switch( t.Kind )
        {
            case PocoTypeKind.List or PocoTypeKind.Array:
                {
                    var item = t.ItemTypes[0];
                    var tro = ImmutableTypeName( item );
                    var length = t.Kind == PocoTypeKind.Array ? "Length" : "Count";
                    o = _copierType.CreateType( $"internal sealed class {name} : System.Collections.ObjectModel.ReadOnlyCollection<{tro}>" );
                    o.Append( "internal " ).Append( name ).Append( "( " ).Append( mutable ).Append( " v ) : base( Convert( v ) ) {}" ).NewLine()
                     .Append( "static " ).Append( tro ).Append( "[] Convert( " ).Append( mutable ).Append( " v )" )
                     .OpenBlock()
                     .Append( "var c = new " ).Append( NewArray( tro, $"v.{length}" ) ).Append( ";" ).NewLine()
                     .Append( "for( int i = 0; i < v." ).Append( length ).Append( "; ++i ) c[i] = " ).Append( ToImmutable( item, "v[i]" ) ).Append( ";" ).NewLine()
                     .Append( "return c;" )
                     .CloseBlock();
                    return name;
                }
            case PocoTypeKind.HashSet:
                {
                    // The items of a set are read-only compliant: a copy of the set is enough.
                    var item = t.ItemTypes[0].ImplTypeName;
                    o = _copierType.CreateType( $"internal sealed class {name} : System.Collections.ObjectModel.ReadOnlySet<{item}>" );
                    o.Append( "internal " ).Append( name ).Append( "( " ).Append( mutable ).Append( " v ) : base( new System.Collections.Generic.HashSet<" ).Append( item ).Append( ">( v ) ) {}" ).NewLine();
                    return name;
                }
            case PocoTypeKind.Dictionary when HasViews( t ):
                return ImmutableTypeName( t );
            case PocoTypeKind.Dictionary:
                {
                    var value = t.ItemTypes[1];
                    var inner = $"System.Collections.Generic.Dictionary<{t.ItemTypes[0].ImplTypeName},{TwinTypeName( value )}>";
                    o = _copierType.CreateType( $"internal sealed class {name} : System.Collections.ObjectModel.ReadOnlyDictionary<{t.ItemTypes[0].ImplTypeName},{TwinTypeName( value )}>" );
                    o.Append( "internal " ).Append( name ).Append( "( " ).Append( mutable ).Append( " v ) : base( Convert( v ) ) {}" ).NewLine()
                     .Append( "static " ).Append( inner ).Append( " Convert( " ).Append( mutable ).Append( " v )" )
                     .OpenBlock()
                     .Append( "var c = new " ).Append( inner ).Append( "( v.Count );" ).NewLine()
                     .Append( "foreach( var kv in v ) c.Add( kv.Key, " ).Append( ToImmutable( value, "kv.Value" ) ).Append( " );" ).NewLine()
                     .Append( "return c;" )
                     .CloseBlock();
                    return name;
                }
            default:
                return null;
        }
    }

    /// <summary>
    /// Gets the "new" expression of an array of <paramref name="size"/> items: when the item is itself an array (arrays
    /// of arrays are allowed), the size goes before its ranks: <c>new X[size][]</c>.
    /// </summary>
    static string NewArray( string itemName, string size )
    {
        var itemBase = itemName;
        while( itemBase.EndsWith( "[]" ) ) itemBase = itemBase.Substring( 0, itemBase.Length - 2 );
        return $"{itemBase}[{size}]{itemName.Substring( itemBase.Length )}";
    }

    /// <summary>
    /// An abstract read-only field keeps its default value forever: an immutable basic value or null, shared by the
    /// read-only class. An array's default is an empty array: it is converted like any array.
    /// </summary>
    static bool KeepsDefault( IPrimaryPocoField f ) => f.FieldAccess == PocoFieldAccessKind.AbstractReadOnly
                                                       && f.Type.Kind != PocoTypeKind.Array;

    void GenerateImmutableClass( IPrimaryPocoType p )
    {
        var family = p.SecondaryTypes.Select( s => s.Type ).Prepend( p.Type ).ToArray();
        // Run() checked that every Poco interface has its twin.
        var twins = family.Select( i => GetTwin( i )! ).ToArray();

        var tB = _context.Assembly.Code.Global.FindOrCreateAutoImplementedClass( _monitor, _context.Assembly.GetPocoStubs().GetPocoClass( p ) );
        using var region = tB.Region();

        // The mutable side: the ToImmutable() of every Poco interface it implements and the constructor from the snapshot.
        // Only Poco interfaces: another interface may declare a ToImmutable() of its own.
        var interfaces = family.Concat( family.SelectMany( i => i.GetInterfaces() ) ).Distinct().Where( i => typeof( IPoco ).IsAssignableFrom( i ) ).ToArray();
        // The tuple element names of the generic bases, that Type doesn't carry: the immutable generator writes them in a
        // [PocoGenericBase] of the interface that lists the base. The twin of a base has the same arguments.
        var baseNames = interfaces.SelectMany( i => i.GetCustomAttributes<PocoGenericBaseAttribute>( false ) )
                                  .GroupBy( a => a.GenericBase )
                                  .ToDictionary( g => g.Key, g => (IList<string?>)g.MaxBy( a => a.TupleNames.Length )!.TupleNames );
        foreach( var i in interfaces )
        {
            var twin = GetTwin( i );
            if( twin != null )
            {
                baseNames.TryGetValue( i, out var names );
                tB.Append( GetTypeName( twin, names ) ).Space().Append( GetTypeName( i, names ) ).Append( ".ToImmutable() => ToImmutable_CK();" ).NewLine();
            }
        }
        tB.Append( "internal Immutable_CK ToImmutable_CK() => new Immutable_CK( this );" ).NewLine();
        tB.Append( "internal " ).Append( tB.Name ).Append( "( Immutable_CK o ) : this() => CopyFrom_CK( o );" ).NewLine();
        // Like CopyFrom_CK( X_CK o ): the Pocos and collections of the getter-only properties, created by the default
        // constructor, are filled in place.
        tB.Append( "internal void CopyFrom_CK( Immutable_CK o )" )
          .OpenBlock();
        foreach( var f in p.Fields )
        {
            switch( f.FieldAccess )
            {
                case PocoFieldAccessKind.AbstractReadOnly:
                    break;
                case PocoFieldAccessKind.MutableReference:
                    var n = Normalize( f.Type );
                    if( n is IPrimaryPocoType )
                    {
                        tB.Append( "((" ).Append( n.ImplTypeName ).Append( ")" ).Append( f.PrivateFieldName ).Append( ").CopyFrom_CK( o." )
                          .Append( f.PrivateFieldName ).Append( " );" ).NewLine();
                    }
                    else
                    {
                        tB.Append( _copier ).Append( "." ).Append( Request( Changes( n ) ? "MF" : "F", n ) ).Append( "( " )
                          .Append( f.PrivateFieldName ).Append( ", o." ).Append( f.PrivateFieldName ).Append( " );" ).NewLine();
                    }
                    break;
                default:
                    tB.Append( f.PrivateFieldName ).Append( " = " ).Append( ToMutable( f.Type, "o." + f.PrivateFieldName ) ).Append( ";" ).NewLine();
                    break;
            }
        }
        tB.CloseBlock();

        // The read-only class is nested: it reads the private fields of the Poco class. A code generator that claims a
        // property may have created it already, to implement the property there.
        var tRO = tB.FindType( "Immutable_CK" ) ?? tB.CreateType( "internal sealed class Immutable_CK" );
        tRO.Definition.BaseTypes.AddRange( twins.Select( t => new ExtendedTypeName( t.ToCSharpName() ) ) );
        tRO.Definition.BaseTypes.Add( new ExtendedTypeName( "CK.Core.IImmutablePocoGeneratedClass" ) );
        foreach( var f in p.Fields )
        {
            var tF = KeepsDefault( f ) ? f.Type.ImplTypeName : ImmutableTypeName( f.Type );
            tRO.Append( "internal readonly " ).Append( tF ).Space().Append( f.PrivateFieldName ).Append( ";" ).NewLine();
        }
        tRO.Append( "internal Immutable_CK( " ).Append( p.ImplTypeName ).Append( " o )" )
           .OpenBlock();
        foreach( var f in p.Fields )
        {
            tRO.Append( f.PrivateFieldName ).Append( " = " )
               .Append( KeepsDefault( f )
                            ? "o." + f.PrivateFieldName
                            : ToImmutable( f.Type, "o." + f.PrivateFieldName ) )
               .Append( ";" ).NewLine();
        }
        tRO.CloseBlock();

        // The ToString() override is written by the Json export (as the mutable one): it writes the read-only Poco itself.
        tRO.Append( "internal " ).Append( p.ImplTypeName ).Append( " ToMutable_CK() => new " ).Append( p.ImplTypeName ).Append( "( this );" ).NewLine()
           .Append( "IPocoFactory CK.Core.IImmutablePocoGeneratedClass.Factory => _factory;" ).NewLine();

        // The twins they extend bring their own properties and ToMutable().
        var allTwins = twins.Concat( twins.SelectMany( t => t.GetInterfaces() ) )
                            .Where( t => typeof( IImmutablePoco ).IsAssignableFrom( t ) )
                            .Distinct();
        foreach( var twin in allTwins )
        {
            var mutable = GetMutable( twin );
            IList<string?>? names = null;
            if( mutable != null ) baseNames.TryGetValue( mutable, out names );
            var twinName = GetTypeName( twin, names );
            if( mutable != null )
            {
                tRO.Append( GetTypeName( mutable, names ) ).Space().Append( twinName ).Append( ".ToMutable() => ToMutable_CK();" ).NewLine();
            }
            foreach( var prop in twin.GetProperties( _declaredInstance ) )
            {
                var f = p.Fields.FirstOrDefault( f => f.Name == prop.Name );
                // No field: a property claimed by another code generator, that implements it on the read-only class
                // too, or a default implemented property, whose body the twin carries.
                if( f == null ) continue;
                tRO.Append( GetTypeName( prop ) ).Space().Append( twinName ).Append( "." ).Append( prop.Name ).Append( " => " );
                // Its default value is null when the twin's type differs (an abstract type of Pocos).
                tRO.Append( !KeepsDefault( f ) || prop.PropertyType.IsAssignableFrom( f.Type.Type ) ? f.PrivateFieldName : "default" )
                   .Append( ";" ).NewLine();
            }
        }
    }

    /// <summary>
    /// Gets the C# name of the type of a property with its tuple element names: an explicit implementation must
    /// repeat them (CS8141) and <see cref="Type"/> doesn't carry them.
    /// </summary>
    static string GetTypeName( PropertyInfo prop ) => GetTypeName( prop.PropertyType, prop.GetCustomAttribute<TupleElementNamesAttribute>()?.TransformNames );

    /// <summary>
    /// Gets the C# name of a type with the tuple element names that the compiler lists in pre-order (in a
    /// <see cref="TupleElementNamesAttribute"/> or a <see cref="PocoGenericBaseAttribute"/>): an explicit implementation
    /// must repeat them (CS8141, CS0540).
    /// </summary>
    static string GetTypeName( Type type, IList<string?>? names )
    {
        if( names == null || names.Count == 0 ) return type.ToCSharpName();
        var b = new StringBuilder();
        int idx = 0;
        AppendTypeName( b, type, names, ref idx );
        return b.ToString();

        // The names are in pre-order: a value tuple's own element names come before the ones of its elements.
        static void AppendTypeName( StringBuilder b, Type t, IList<string?> names, ref int idx )
        {
            if( t.IsArray )
            {
                AppendTypeName( b, t.GetElementType()!, names, ref idx );
                b.Append( "[]" );
                return;
            }
            var underlying = Nullable.GetUnderlyingType( t );
            if( underlying != null )
            {
                AppendTypeName( b, underlying, names, ref idx );
                b.Append( '?' );
                return;
            }
            if( !t.IsGenericType )
            {
                b.Append( t.ToCSharpName() );
                return;
            }
            if( IsValueTuple( t ) )
            {
                // A long tuple nests its elements after the 7th in TRest: the names are the ones of the flattened tuple.
                var args = TupleElements( t );
                int first = idx;
                idx += args.Length;
                b.Append( '(' );
                for( int i = 0; i < args.Length; ++i )
                {
                    if( i > 0 ) b.Append( ", " );
                    AppendTypeName( b, args[i], names, ref idx );
                    if( names[first + i] is string n ) b.Append( ' ' ).Append( n );
                }
                b.Append( ')' );
                return;
            }
            var def = t.GetGenericTypeDefinition().ToCSharpName( withNamespace: true, typeDeclaration: false );
            var gArgs = t.GetGenericArguments();
            b.Append( def, 0, def.IndexOf( '<' ) ).Append( '<' );
            for( int i = 0; i < gArgs.Length; ++i )
            {
                if( i > 0 ) b.Append( ", " );
                AppendTypeName( b, gArgs[i], names, ref idx );
            }
            b.Append( '>' );
        }

        static bool IsValueTuple( Type t ) => t.IsGenericType && t.FullName?.StartsWith( "System.ValueTuple`", StringComparison.Ordinal ) is true;

        static Type[] TupleElements( Type t )
        {
            var a = t.GetGenericArguments();
            return a.Length == 8 ? a.Take( 7 ).Concat( TupleElements( a[7] ) ).ToArray() : a;
        }
    }
}
