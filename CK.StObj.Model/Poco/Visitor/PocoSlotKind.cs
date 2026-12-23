namespace CK.Core;

/// <summary>
/// The kind of a <see cref="PocoSlot"/>.
/// </summary>
public enum PocoSlotKind
{
    /// <summary>
    /// The root of the visit.
    /// </summary>
    Root,

    /// <summary>
    /// A field of a Poco or of a named record.
    /// </summary>
    Field,

    /// <summary>
    /// A cell of an anonymous record.
    /// </summary>
    Cell,

    /// <summary>
    /// An item of a collection, or an entry of a dictionary.
    /// </summary>
    Item,

    /// <summary>
    /// The key of a dictionary entry.
    /// </summary>
    Key,

    /// <summary>
    /// The value of a dictionary entry.
    /// </summary>
    Value
}
