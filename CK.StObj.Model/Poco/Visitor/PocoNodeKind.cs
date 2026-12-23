namespace CK.Core;

/// <summary>
/// The kind of a <see cref="PocoNode"/>.
/// </summary>
public enum PocoNodeKind
{
    /// <summary>
    /// A Poco, mutable or immutable.
    /// </summary>
    Poco,

    /// <summary>
    /// A named record (a record struct): a value, never tracked.
    /// </summary>
    Record,

    /// <summary>
    /// An anonymous record (a value tuple): a value, never tracked.
    /// </summary>
    AnonymousRecord,

    /// <summary>
    /// A list, a set or an array.
    /// </summary>
    Collection,

    /// <summary>
    /// A dictionary: its slots are <see cref="Entry"/> nodes.
    /// </summary>
    Dictionary,

    /// <summary>
    /// One key and value pair of a dictionary, with a <see cref="PocoSlotKind.Key"/> and a <see cref="PocoSlotKind.Value"/> slot.
    /// </summary>
    Entry
}
