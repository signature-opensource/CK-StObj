using CK.Setup;
using System;
using System.Collections.Immutable;

namespace CK.Core;

/// <summary>
/// The Poco directory registers the <see cref="IPocoFactory"/> by their
/// <see cref="IPocoFactory.Name"/> and <see cref="IPocoFactory.PreviousNames"/>.
/// </summary>
[ContextBoundDelegation( "CK.Setup.PocoDirectoryImpl, CK.StObj.Engine" )]
public abstract class PocoDirectory : IRealObject
{
    /// <summary>
    /// Gets a factory thanks to one of its names.
    /// </summary>
    /// <param name="name">The Poco name.</param>
    /// <returns>The factory or null if not found.</returns>
    public abstract IPocoFactory? Find( string name );

    /// <summary>
    /// Gets a factory from a IPoco interface.
    /// </summary>
    /// <param name="pocoInterface">The Poco interface.</param>
    /// <returns>The factory or null if not found.</returns>
    public abstract IPocoFactory? Find( Type pocoInterface );

    /// <summary>
    /// Gets a typed factory from a IPoco interface.
    /// </summary>
    /// <typeparam name="T">The IPoco interface type.</typeparam>
    /// <returns>The factory or null if not found.</returns>
    public IPocoFactory<T>? Find<T>() where T : class, IPoco => (IPocoFactory<T>?)Find( typeof( T ) );

    /// <summary>
    /// Gets a unique index of a registered final compliant Poco type. The "Final Types" is a subset of the
    /// non nullable registered Poco compliant types that are implemented by concrete C# types.
    /// <para>
    /// A final type can be based on types that are not final: <c>List&lt;object&gt;</c> or <c>List&lt;int?&gt;</c> are final
    /// types even if <c>object</c> and <c>int?</c> are not.
    /// </para>
    /// </summary>
    /// <param name="t">The type to challenge. A nullable value type (<see cref="Nullable{T}"/>) will not be found.</param>
    /// <returns>A zero or positive index if the type is a registered, -1 otherwise.</returns>
    public abstract int GetNonNullableFinalTypeIndex( Type t );

    /// <summary>
    /// Visits a value that a Poco can hold (a Poco, mutable or immutable, a record, a collection, a basic value or null)
    /// with a struct visitor. The walk is generated: no reflection is used.
    /// <para>
    /// The root is a <see cref="PocoSlotKind.Root"/> slot: when <see cref="IPocoVisitor{TResult}.EnterSlot"/> returns
    /// false for it, nothing is visited and the default result is returned. A node root returns its own result
    /// (<see cref="IPocoVisitor{TResult}.Child"/> is not called); a value root returns the default result.
    /// </para>
    /// </summary>
    /// <typeparam name="TV">The visitor type.</typeparam>
    /// <typeparam name="TR">The result of a node.</typeparam>
    /// <param name="visitor">The visitor.</param>
    /// <param name="root">The value to visit.</param>
    /// <param name="mode">How a Poco or a collection met more than once is handled.</param>
    /// <param name="includedTypes">
    /// The type set: the flags of an <c>ExchangeableRuntimeFilter</c> (see <see cref="PocoNode.InSet"/>). Default means every type.
    /// </param>
    /// <returns>The root's result.</returns>
    public abstract TR Visit<TV, TR>( ref TV visitor,
                                      object? root,
                                      PocoVisitMode mode = PocoVisitMode.None,
                                      ImmutableArray<int> includedTypes = default )
        where TV : struct, IPocoVisitor<TR>
        where TR : allows ref struct;
}
