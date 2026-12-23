using CK.CodeGen;
using CK.Core;
using System.Collections.Generic;
using System.Linq;

namespace CK.Setup;

/// <summary>
/// Generates the walk that <see cref="PocoDirectory.Visit{TV, TR}"/> runs. Everything is generated: no reflection is used
/// at runtime, and the visitor is a struct (the calls are not virtual).
/// <para>
/// Each Poco class and its nested <c>Immutable_CK</c> have <c>Walk_CK&lt;TV, TR&gt;( ref TV v, PocoVisitDriver d )</c>
/// (the fields are private: the walk is inside the class, as <c>CopyFrom_CK</c> is). The
/// <c>CK.Core.PocoWalker_CK</c> static class contains the helpers for the other types.
/// </para>
/// </summary>
sealed class PocoWalkGenerator
{
    const string _walker = "CK.Core.PocoWalker_CK";
    const string _typeParameters = "<TV, TR>( ref TV v, global::CK.Core.PocoVisitDriver d ) where TV : struct, global::CK.Core.IPocoVisitor<TR> where TR : allows ref struct";

    readonly IActivityMonitor _monitor;
    readonly ICSCodeGenerationContext _context;
    readonly IPocoTypeSystem _typeSystem;
    readonly ITypeScope _walkerType;
    readonly HashSet<string> _requested;
    readonly Queue<(string Kind, IPocoType Type)> _todo;

    public PocoWalkGenerator( IActivityMonitor monitor, ICSCodeGenerationContext context, IPocoTypeSystem typeSystem )
    {
        _monitor = monitor;
        _context = context;
        _typeSystem = typeSystem;
        _requested = new HashSet<string>();
        _todo = new Queue<(string, IPocoType)>();
        _walkerType = context.Assembly.Code.Global.FindOrCreateNamespace( "CK.Core" )
                                                  .CreateType( "static class PocoWalker_CK" );
    }

    public bool Run()
    {
        using var _ = _monitor.OpenInfo( "Generating the Poco walk." );
        _walkerType.GeneratedByComment().NewLine();
        var primaries = _typeSystem.AllTypes.OfType<IPrimaryPocoType>().Where( t => !t.IsNullable ).ToList();
        foreach( var p in primaries )
        {
            var tB = _context.Assembly.Code.Global.FindOrCreateAutoImplementedClass( _monitor, _context.Assembly.GetPocoStubs().GetPocoClass( p ) );
            using( tB.Region() )
            {
                GeneratePocoWalk( tB, p, immutable: false );
            }
            // The copy generator created the read-only class.
            GeneratePocoWalk( tB.FindType( "Immutable_CK" )!, p, immutable: true );
        }
        GenerateImmutableClasses( primaries );
        GenerateVisit( primaries );
        while( _todo.TryDequeue( out var w ) )
        {
            GenerateHelper( w.Kind, w.Type );
        }
        return true;
    }

    /// <summary>
    /// Requests the <c>W_i</c> (or <c>WI_i</c> for the read-only form) walk of a record or a collection.
    /// </summary>
    string Request( string kind, IPocoType n )
    {
        var name = $"{kind}_{n.Index}";
        if( _requested.Add( name ) ) _todo.Enqueue( (kind, n) );
        return name;
    }

    /// <summary>
    /// Gets the expression typed as the read-only form of <paramref name="t"/>: a twin record member, a tuple cell and
    /// a dictionary value are typed as the twin declares them.
    /// </summary>
    static string ImmutableAccess( IPocoType t, string expr ) => $"(({PocoCopyGenerator.ImmutableTypeName( t )}){expr})";

    /// <summary>
    /// The index of a node: its final type's, as <see cref="PocoDirectory.GetNonNullableFinalTypeIndex"/> returns it.
    /// A reference type is final when nullable: its index is odd.
    /// </summary>
    static int FinalIndex( IPocoType t ) => t.FinalType!.Index;

    void GeneratePocoWalk( ITypeScope t, IPrimaryPocoType p, bool immutable )
    {
        int index = FinalIndex( p );
        t.Append( "internal TR Walk_CK" ).Append( _typeParameters )
         .OpenBlock()
         .Append( "var n = new global::CK.Core.PocoNode( global::CK.Core.PocoNodeKind.Poco, " ).Append( index ).Append( ", this, " )
         .Append( immutable ? "true" : "false" ).Append( ", d.InSet( " ).Append( index ).Append( " ) );" ).NewLine()
         .Append( "if( !d.TryEnter( this, out var remembered, out var isCycle ) ) return v.Reference( n, remembered, isCycle );" ).NewLine()
         .Append( "if( !v.Enter( n, out var state ) )" )
         .OpenBlock()
         .Append( "d.Leave();" ).NewLine()
         .Append( "return v.Leave( n, state );" )
         .CloseBlock()
         .Append( "d.Remember( this, state );" ).NewLine();
        foreach( var f in p.Fields )
        {
            if( f.FieldAccess == PocoFieldAccessKind.AbstractReadOnly ) continue;
            GenerateSlot( t, "Field", f.Index.ToString(), index, f.Type, f.PrivateFieldName, immutable );
        }
        t.Append( "d.Leave();" ).NewLine()
         .Append( "return v.Leave( n, state );" )
         .CloseBlock();
    }

    /// <summary>
    /// A basic value, an enum or a byte array (written as one value, like the JSON exporter does).
    /// </summary>
    static bool IsValue( IPocoType t ) => t.Kind is PocoTypeKind.Basic or PocoTypeKind.Enum
                                          || (t is ICollectionPocoType { Kind: PocoTypeKind.Array } a && a.ItemTypes[0].Type == typeof( byte ));

    /// <summary>
    /// Writes a slot: <c>s</c>, then the value when <c>v.EnterSlot( state, s )</c> is true. The code reads
    /// <paramref name="access"/> (once per test) and needs <c>v</c>, <c>d</c> and the <paramref name="state"/> variable
    /// in scope. <paramref name="index"/> is a C# expression.
    /// </summary>
    void GenerateSlot( ITypeScope code, string kind, string index, int ownerIndex, IPocoType t, string access, bool immutable, string state = "state" )
    {
        // shortcut: Task 6 of the part 0 plan walks the polymorphic values; until then their slots are not visited.
        if( t.IsPolymorphic ) return;
        // The static type's index: the exchange filters test it (its nullability doesn't matter, they use index >> 1).
        int typeIndex = t.Index;
        code.OpenBlock()
            .Append( "var s = new global::CK.Core.PocoSlot( global::CK.Core.PocoSlotKind." ).Append( kind ).Append( ", " ).Append( index )
            .Append( ", " ).Append( ownerIndex ).Append( ", " ).Append( typeIndex ).Append( ", false, d.InSet( " ).Append( typeIndex ).Append( " ) );" ).NewLine()
            .Append( "if( v.EnterSlot( " ).Append( state ).Append( ", s ) )" )
            .OpenBlock();
        GenerateValue( code, t, access, immutable, state );
        code.CloseBlock()
            .CloseBlock();
    }

    void GenerateValue( ITypeScope code, IPocoType t, string access, bool immutable, string state )
    {
        var nullValue = $"if( TV.VisitsValues ) v.Value<object?>( {state}, s, null );";
        var n = PocoCopyGenerator.Normalize( t );
        if( n is IPrimaryPocoType p )
        {
            var cls = immutable ? PocoCopyGenerator.ImmutableClassName( p ) : p.ImplTypeName;
            if( t.IsNullable ) code.Append( "if( " ).Append( access ).Append( " == null ) { " ).Append( nullValue ).Append( " } else " );
            code.Append( "v.Child( " ).Append( state ).Append( ", s, ((" ).Append( cls ).Append( ")" ).Append( access ).Append( ").Walk_CK<TV, TR>( ref v, d ) );" ).NewLine();
            return;
        }
        if( !IsValue( t ) )
        {
            var helper = $"{_walker}.{Request( immutable ? "WI" : "W", n )}<TV, TR>";
            if( n is IRecordPocoType )
            {
                if( t.IsNullable )
                {
                    code.Append( "if( " ).Append( access ).Append( ".HasValue ) v.Child( " ).Append( state ).Append( ", s, " ).Append( helper )
                        .Append( "( ref v, d, " ).Append( access ).Append( ".Value ) ); else { " ).Append( nullValue ).Append( " }" ).NewLine();
                }
                else
                {
                    code.Append( "v.Child( " ).Append( state ).Append( ", s, " ).Append( helper ).Append( "( ref v, d, " ).Append( access ).Append( " ) );" ).NewLine();
                }
                return;
            }
            Throw.DebugAssert( n is ICollectionPocoType );
            if( t.IsNullable ) code.Append( "if( " ).Append( access ).Append( " == null ) { " ).Append( nullValue ).Append( " } else " );
            code.Append( "v.Child( " ).Append( state ).Append( ", s, " ).Append( helper ).Append( "( ref v, d, " ).Append( access ).Append( " ) );" ).NewLine();
            return;
        }
        // An enum is visited as its underlying type.
        var cast = t.NonNullable is IEnumPocoType e ? $"({e.UnderlyingType.ImplTypeName})" : "";
        code.Append( "if( TV.VisitsValues )" ).OpenBlock();
        if( t.IsNullable && t.Type.IsValueType )
        {
            code.Append( "if( " ).Append( access ).Append( ".HasValue ) v.Value( " ).Append( state ).Append( ", s, " ).Append( cast ).Append( access ).Append( ".Value );" ).NewLine()
                .Append( "else v.Value<object?>( " ).Append( state ).Append( ", s, null );" ).NewLine();
        }
        else if( t.IsNullable )
        {
            code.Append( "if( " ).Append( access ).Append( " == null ) v.Value<object?>( " ).Append( state ).Append( ", s, null );" ).NewLine()
                .Append( "else v.Value( " ).Append( state ).Append( ", s, " ).Append( access ).Append( " );" ).NewLine();
        }
        else
        {
            code.Append( "v.Value( " ).Append( state ).Append( ", s, " ).Append( cast ).Append( access ).Append( " );" ).NewLine();
        }
        code.CloseBlock();
    }

    /// <summary>
    /// Writes <c>W_i</c> (mutable) or <c>WI_i</c> (the read-only form that the copy generator writes: an array, a
    /// covariant list, a <c>D_i</c>, a twin record...): records are not tracked, collections are.
    /// </summary>
    void GenerateHelper( string kind, IPocoType n )
    {
        bool immutable = kind == "WI";
        var imm = immutable ? "true" : "false";
        string tN = immutable ? PocoCopyGenerator.ImmutableTypeName( n ) : n.ImplTypeName;
        int index = FinalIndex( n );
        var c = _walkerType;
        c.Append( "internal static TR " ).Append( kind ).Append( "_" ).Append( n.Index ).Append( "<TV, TR>( ref TV v, global::CK.Core.PocoVisitDriver d, " )
         .Append( n is IRecordPocoType ? "in " : "" ).Append( tN ).Append( " o ) where TV : struct, global::CK.Core.IPocoVisitor<TR> where TR : allows ref struct" )
         .OpenBlock();
        if( n is IRecordPocoType r )
        {
            c.Append( "var n = new global::CK.Core.PocoNode( global::CK.Core.PocoNodeKind." ).Append( r.IsAnonymous ? "AnonymousRecord" : "Record" )
             .Append( ", " ).Append( index ).Append( ", null, " ).Append( imm ).Append( ", d.InSet( " ).Append( index ).Append( " ) );" ).NewLine()
             .Append( "if( !v.Enter( n, out var state ) ) return v.Leave( n, state );" ).NewLine();
            foreach( var f in r.Fields )
            {
                var access = r.IsAnonymous ? $"o.Item{f.Index + 1}" : $"o.{f.Name}";
                GenerateSlot( c, r.IsAnonymous ? "Cell" : "Field", f.Index.ToString(), index, f.Type, immutable ? ImmutableAccess( f.Type, access ) : access, immutable );
            }
            c.Append( "return v.Leave( n, state );" )
             .CloseBlock();
            return;
        }
        var coll = (ICollectionPocoType)n;
        bool isDictionary = coll.Kind == PocoTypeKind.Dictionary;
        var stringKeys = isDictionary && coll.ItemTypes[0].Type == typeof( string ) ? "true" : "false";
        c.Append( "var n = new global::CK.Core.PocoNode( global::CK.Core.PocoNodeKind." ).Append( isDictionary ? "Dictionary" : "Collection" )
         .Append( ", " ).Append( index ).Append( ", o, " ).Append( imm ).Append( ", d.InSet( " ).Append( index ).Append( " )" )
         .Append( isDictionary ? $", {stringKeys}" : "" ).Append( " );" ).NewLine()
         .Append( "if( !d.TryEnter( o, out var remembered, out var isCycle ) ) return v.Reference( n, remembered, isCycle );" ).NewLine()
         .Append( "if( !v.Enter( n, out var state ) )" )
         .OpenBlock()
         .Append( "d.Leave();" ).NewLine()
         .Append( "return v.Leave( n, state );" )
         .CloseBlock()
         .Append( "d.Remember( o, state );" ).NewLine()
         .Append( "int i = 0;" ).NewLine();
        if( isDictionary )
        {
            // The Item slot describes the entry's value; the Entry node holds the Key and Value slots.
            var value = coll.ItemTypes[1];
            c.Append( "foreach( var kv in o )" )
             .OpenBlock()
             .Append( "var si = new global::CK.Core.PocoSlot( global::CK.Core.PocoSlotKind.Item, i++, " ).Append( index ).Append( ", " ).Append( value.Index )
             .Append( ", " ).Append( value.IsPolymorphic ? "true" : "false" ).Append( ", d.InSet( " ).Append( value.Index ).Append( " ) );" ).NewLine()
             .Append( "if( v.EnterSlot( state, si ) )" )
             .OpenBlock()
             .Append( "var en = new global::CK.Core.PocoNode( global::CK.Core.PocoNodeKind.Entry, " ).Append( index ).Append( ", null, " ).Append( imm )
             .Append( ", d.InSet( " ).Append( index ).Append( " ), " ).Append( stringKeys ).Append( " );" ).NewLine()
             .Append( "if( v.Enter( en, out var es ) )" )
             .OpenBlock();
            GenerateSlot( c, "Key", "0", index, coll.ItemTypes[0], "kv.Key", immutable, "es" );
            GenerateSlot( c, "Value", "1", index, value, immutable ? ImmutableAccess( value, "kv.Value" ) : "kv.Value", immutable, "es" );
            c.CloseBlock()
             .Append( "v.Child( state, si, v.Leave( en, es ) );" )
             .CloseBlock()
             .CloseBlock();
        }
        else
        {
            c.Append( "foreach( var e in o )" )
             .OpenBlock();
            GenerateSlot( c, "Item", "i", index, coll.ItemTypes[0], "e", immutable );
            c.Append( "++i;" )
             .CloseBlock();
        }
        c.Append( "d.Leave();" ).NewLine()
         .Append( "return v.Leave( n, state );" )
         .CloseBlock();
    }

    /// <summary>
    /// The read-only classes are not final types: <c>ImmutableClasses</c> maps them to the index of their family.
    /// </summary>
    void GenerateImmutableClasses( List<IPrimaryPocoType> primaries )
    {
        _walkerType.Append( "internal static readonly Dictionary<Type,int> ImmutableClasses = new Dictionary<Type,int>( " ).Append( primaries.Count ).Append( " ) {" ).NewLine();
        foreach( var p in primaries )
        {
            _walkerType.Append( "{typeof(" ).Append( PocoCopyGenerator.ImmutableClassName( p ) ).Append( ")," ).Append( FinalIndex( p ) ).Append( "}," ).NewLine();
        }
        _walkerType.Append( "};" ).NewLine();
    }

    void GenerateVisit( List<IPrimaryPocoType> primaries )
    {
        var pd = _context.Assembly.Code.Global.FindOrCreateAutoImplementedClass( _monitor, typeof( PocoDirectory ) );
        pd.GeneratedByComment()
          .Append( "public override TR Visit<TV, TR>( ref TV visitor, object? root, global::CK.Core.PocoVisitMode mode, global::System.Collections.Immutable.ImmutableArray<int> includedTypes )" )
          .OpenBlock()
          .Append( "var d = new global::CK.Core.PocoVisitDriver( mode, includedTypes );" ).NewLine()
          .Append( "if( root == null )" )
          .OpenBlock()
          .Append( "var sn = new global::CK.Core.PocoSlot( global::CK.Core.PocoSlotKind.Root, 0, -1, -1, true, true );" ).NewLine()
          .Append( "if( visitor.EnterSlot( null, sn ) && TV.VisitsValues ) visitor.Value<object?>( null, sn, null );" ).NewLine()
          .Append( "return default;" )
          .CloseBlock()
          .Append( "var t = root.GetType();" ).NewLine()
          .Append( "int i = NonNullableFinalTypes.GetValueOrDefault( t, -1 );" ).NewLine()
          .Append( "bool immutable = i < 0;" ).NewLine()
          .Append( "if( immutable ) i = " ).Append( _walker ).Append( ".ImmutableClasses.GetValueOrDefault( t, -1 );" ).NewLine()
          .Append( "if( i >= 0 )" )
          .OpenBlock()
          .Append( "var s = new global::CK.Core.PocoSlot( global::CK.Core.PocoSlotKind.Root, 0, -1, i, true, d.InSet( i ) );" ).NewLine()
          .Append( "if( !visitor.EnterSlot( null, s ) ) return default;" ).NewLine()
          .Append( "if( immutable )" )
          .OpenBlock()
          .Append( "switch( i )" )
          .OpenBlock();
        foreach( var p in primaries )
        {
            pd.Append( "case " ).Append( FinalIndex( p ) ).Append( ": return ((" ).Append( PocoCopyGenerator.ImmutableClassName( p ) ).Append( ")root).Walk_CK<TV, TR>( ref visitor, d );" ).NewLine();
        }
        pd.CloseBlock()
          .CloseBlock()
          .Append( "else" )
          .OpenBlock()
          .Append( "switch( i )" )
          .OpenBlock();
        foreach( var p in primaries )
        {
            pd.Append( "case " ).Append( FinalIndex( p ) ).Append( ": return ((" ).Append( p.ImplTypeName ).Append( ")root).Walk_CK<TV, TR>( ref visitor, d );" ).NewLine();
        }
        pd.CloseBlock()
          .CloseBlock()
          .CloseBlock()
          // shortcut: Task 6 of the part 0 plan dispatches every final type; until then only the Pocos are roots.
          .Append( "throw new global::System.ArgumentException( $\"Unable to visit a '{t}': it is not a Poco.\", nameof( root ) );" )
          .CloseBlock();
    }
}
