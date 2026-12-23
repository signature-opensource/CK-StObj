using System.Collections.Generic;
using System.Collections.Immutable;

namespace CK.Core;

/// <summary>
/// Tracks one Poco visit: its mode, the Pocos and collections being visited, the states it remembers, and the type
/// set. It never throws on a cycle: the walk answers with <see cref="IPocoVisitor{TResult}.Reference"/>.
/// Records are values: they are never tracked.
/// </summary>
public sealed class PocoVisitDriver
{
    readonly ImmutableArray<int> _includedTypes;
    readonly List<object> _visiting;
    Dictionary<object, object?>? _remembered;

    /// <summary>
    /// Initializes a new driver.
    /// </summary>
    /// <param name="mode">The visit mode.</param>
    /// <param name="includedTypes">
    /// The type set: the flags of an <c>ExchangeableRuntimeFilter</c> (one bit per non-nullable type index without
    /// its nullability bit). Default means every type.
    /// </param>
    public PocoVisitDriver( PocoVisitMode mode, ImmutableArray<int> includedTypes = default )
    {
        Mode = mode;
        _includedTypes = includedTypes;
        _visiting = new List<object>();
    }

    /// <summary>
    /// Gets the visit mode.
    /// </summary>
    public PocoVisitMode Mode { get; }

    /// <summary>
    /// Gets whether a type is in the type set: bit <c>typeIndex &gt;&gt; 1</c>, as <c>ExchangeableRuntimeFilter.Contains</c>
    /// reads it. Always true with the default flags; false beyond them.
    /// </summary>
    /// <param name="typeIndex">The type index (nullable or not).</param>
    /// <returns>True if the type is in the set.</returns>
    public bool InSet( int typeIndex )
    {
        if( _includedTypes.IsDefault ) return true;
        int bit = typeIndex >> 1;
        int segment = bit >> 5;
        return (uint)segment < (uint)_includedTypes.Length && (_includedTypes[segment] & (1 << bit)) != 0;
    }

    /// <summary>
    /// Enters a Poco or a collection. Returns false, without entering it, when it is being visited (a cycle) or,
    /// except in <see cref="PocoVisitMode.None"/>, when it has been visited: the walk then calls
    /// <see cref="IPocoVisitor{TResult}.Reference"/> with <paramref name="remembered"/> and <paramref name="isCycle"/>.
    /// When true is returned, <see cref="Leave"/> must be called.
    /// </summary>
    /// <param name="o">The Poco or collection.</param>
    /// <param name="remembered">The remembered state; null for a cycle, except in <see cref="PocoVisitMode.AllowCycle"/>.</param>
    /// <param name="isCycle">True when the object is being visited.</param>
    /// <returns>True to visit the object.</returns>
    public bool TryEnter( object o, out object? remembered, out bool isCycle )
    {
        remembered = null;
        // shortcut: a linear search of the objects being visited, which is the depth of the graph.
        foreach( var v in _visiting )
        {
            if( ReferenceEquals( v, o ) )
            {
                isCycle = true;
                if( Mode == PocoVisitMode.AllowCycle ) _remembered?.TryGetValue( o, out remembered );
                return false;
            }
        }
        isCycle = false;
        if( _remembered != null && _remembered.TryGetValue( o, out remembered ) ) return false;
        _visiting.Add( o );
        return true;
    }

    /// <summary>
    /// Remembers the state of the object just entered. Does nothing in <see cref="PocoVisitMode.None"/>.
    /// </summary>
    /// <param name="o">The object.</param>
    /// <param name="state">The state given by <see cref="IPocoVisitor{TResult}.Enter"/>.</param>
    public void Remember( object o, object? state )
    {
        if( Mode == PocoVisitMode.None ) return;
        (_remembered ??= new Dictionary<object, object?>( ReferenceEqualityComparer.Instance ))[o] = state;
    }

    /// <summary>
    /// Leaves the last object entered.
    /// </summary>
    public void Leave() => _visiting.RemoveAt( _visiting.Count - 1 );
}
