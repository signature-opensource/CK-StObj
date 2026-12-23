namespace CK.Core;

/// <summary>
/// A node of a Poco visit: a Poco (mutable or immutable), a record, an anonymous record, a collection, a dictionary
/// or a dictionary entry.
/// </summary>
public readonly struct PocoNode
{
    /// <summary>
    /// Initializes a new node.
    /// </summary>
    /// <param name="kind">The node kind.</param>
    /// <param name="typeIndex">The non-nullable type index.</param>
    /// <param name="instance">The instance, null for records, anonymous records and entries.</param>
    /// <param name="isImmutable">Whether this is an immutable Poco or collection.</param>
    /// <param name="inSet">Whether the type is in the visit's type set.</param>
    /// <param name="hasStringKeys">Whether this dictionary, or this entry's dictionary, has string keys.</param>
    public PocoNode( PocoNodeKind kind, int typeIndex, object? instance, bool isImmutable, bool inSet, bool hasStringKeys = false )
    {
        Kind = kind;
        TypeIndex = typeIndex;
        Instance = instance;
        IsImmutable = isImmutable;
        InSet = inSet;
        HasStringKeys = hasStringKeys;
    }

    /// <summary>
    /// Gets the node kind.
    /// </summary>
    public PocoNodeKind Kind { get; }

    /// <summary>
    /// Gets the non-nullable type index. An immutable Poco has the index of its Poco family, as the exchange filters
    /// do; an <see cref="PocoNodeKind.Entry"/> has its dictionary's.
    /// </summary>
    public int TypeIndex { get; }

    /// <summary>
    /// Gets the instance. Null for records, anonymous records and entries: values are never boxed.
    /// </summary>
    public object? Instance { get; }

    /// <summary>
    /// Gets whether this is an immutable Poco or one of its collections.
    /// </summary>
    public bool IsImmutable { get; }

    /// <summary>
    /// Gets whether the type is in the visit's type set.
    /// </summary>
    public bool InSet { get; }

    /// <summary>
    /// Gets whether this <see cref="PocoNodeKind.Dictionary"/>, or this <see cref="PocoNodeKind.Entry"/>'s dictionary,
    /// has string keys.
    /// </summary>
    public bool HasStringKeys { get; }
}
