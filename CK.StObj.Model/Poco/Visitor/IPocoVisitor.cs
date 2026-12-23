namespace CK.Core;

/// <summary>
/// A Poco visitor, implemented by a struct and run by <see cref="PocoDirectory.Visit{TV, TR}"/>.
/// The callbacks are listed in the order the walk calls them.
/// </summary>
/// <typeparam name="TResult">The result of a node.</typeparam>
public interface IPocoVisitor<TResult> where TResult : allows ref struct
{
    /// <summary>
    /// Gets whether <see cref="Value{T}"/> is called. When false, it never is: the JIT folds the test away.
    /// </summary>
    static abstract bool VisitsValues { get; }

    /// <summary>
    /// Enters a node. Returning false skips its content; <see cref="Leave"/> is still called.
    /// The walk has no abort: a visitor that stops returns false from <see cref="Enter"/> and <see cref="EnterSlot"/>.
    /// </summary>
    /// <param name="n">The node.</param>
    /// <param name="state">The visitor's object for this node. For a Poco, this is what the visit remembers.</param>
    /// <returns>True to visit the node's slots.</returns>
    bool Enter( in PocoNode n, out object? state );

    /// <summary>
    /// Called before each field, cell, item, key or value.
    /// </summary>
    /// <param name="state">The node's state.</param>
    /// <param name="s">The slot.</param>
    /// <returns>True to visit the slot, false to skip it.</returns>
    bool EnterSlot( object? state, in PocoSlot s );

    /// <summary>
    /// A basic value, an enum (as its underlying type), or a null.
    /// </summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="state">The node's state.</param>
    /// <param name="s">The slot.</param>
    /// <param name="value">The value.</param>
    void Value<T>( object? state, in PocoSlot s, in T value );

    /// <summary>
    /// Called after a child node, with its result.
    /// </summary>
    /// <param name="state">The node's state.</param>
    /// <param name="s">The slot that holds the child.</param>
    /// <param name="child">The child's result.</param>
    void Child( object? state, in PocoSlot s, TResult child );

    /// <summary>
    /// Leaves a node.
    /// </summary>
    /// <param name="n">The node.</param>
    /// <param name="state">The node's state.</param>
    /// <returns>The node's result.</returns>
    TResult Leave( scoped in PocoNode n, object? state );

    /// <summary>
    /// A Poco or collection met again (<see cref="PocoVisitMode.AllowRefs"/>, <see cref="PocoVisitMode.AllowCycle"/>),
    /// or a cycle (any mode). Its content is not visited.
    /// </summary>
    /// <param name="n">The node met again.</param>
    /// <param name="remembered">
    /// The state its <see cref="Enter"/> gave; null for a cycle, except in <see cref="PocoVisitMode.AllowCycle"/>.
    /// </param>
    /// <param name="isCycle">True when the node is being visited: it contains itself.</param>
    /// <returns>The node's result.</returns>
    TResult Reference( scoped in PocoNode n, object? remembered, bool isCycle );
}
