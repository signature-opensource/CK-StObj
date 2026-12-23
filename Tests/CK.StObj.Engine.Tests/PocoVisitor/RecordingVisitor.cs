using CK.Core;
using System.Collections.Generic;

namespace CK.StObj.Engine.Tests.PocoVisitor;

/// <summary>
/// Writes one line per callback. The state of a node is its boxed type index, so that a remembered state is never null.
/// </summary>
public struct RecordingVisitor : IPocoVisitor<int>
{
    public RecordingVisitor()
    {
        Trace = new List<string>();
        RefusedTypes = new HashSet<int>();
    }

    public List<string> Trace { get; }

    /// <summary>
    /// The type indexes whose <see cref="Enter"/> returns false.
    /// </summary>
    public HashSet<int> RefusedTypes { get; }

    /// <summary>
    /// When true, a slot line also shows its type index, " poly" when polymorphic and " out" when not in the set.
    /// </summary>
    public bool Details { get; set; }

    public static bool VisitsValues => true;

    public bool Enter( in PocoNode n, out object? state )
    {
        Trace.Add( $"Enter {n.Kind} {n.TypeIndex}" + (n.IsImmutable ? " imm" : "") );
        state = n.TypeIndex;
        return !RefusedTypes.Contains( n.TypeIndex );
    }

    public bool EnterSlot( object? state, in PocoSlot s )
    {
        Trace.Add( $"Slot {s.Kind} {s.Index}" + (Details ? $" {s.TypeIndex}{(s.IsPolymorphic ? " poly" : "")}{(s.InSet ? "" : " out")}" : "") );
        return true;
    }

    public void Value<T>( object? state, in PocoSlot s, in T value ) => Trace.Add( value is null ? "Value null" : $"Value {typeof( T ).Name} {value}" );

    public void Child( object? state, in PocoSlot s, int child ) { }

    public int Leave( scoped in PocoNode n, object? state )
    {
        Trace.Add( "Leave" );
        return 0;
    }

    public int Reference( scoped in PocoNode n, object? remembered, bool isCycle )
    {
        Trace.Add( $"Reference {isCycle} {remembered is not null}" );
        return 0;
    }
}

/// <summary>
/// Counts the entered nodes and must never see a value.
/// </summary>
public struct CountingVisitor : IPocoVisitor<int>
{
    public int EnterCount;

    public static bool VisitsValues => false;

    public bool Enter( in PocoNode n, out object? state )
    {
        ++EnterCount;
        state = null;
        return true;
    }

    public bool EnterSlot( object? state, in PocoSlot s ) => true;

    public void Value<T>( object? state, in PocoSlot s, in T value ) => throw new System.InvalidOperationException( "VisitsValues is false." );

    public void Child( object? state, in PocoSlot s, int child ) { }

    public int Leave( scoped in PocoNode n, object? state ) => 0;

    public int Reference( scoped in PocoNode n, object? remembered, bool isCycle ) => 0;
}
