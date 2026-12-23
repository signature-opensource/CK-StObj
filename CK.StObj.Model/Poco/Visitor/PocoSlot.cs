namespace CK.Core;

/// <summary>
/// A slot of a <see cref="PocoNode"/>: a field, a cell, an item, or the key or value of an entry.
/// </summary>
public readonly struct PocoSlot
{
    /// <summary>
    /// Initializes a new slot.
    /// </summary>
    /// <param name="kind">The slot kind.</param>
    /// <param name="index">The field index (declaration order), the cell or item index; 0 for a key, 1 for a value.</param>
    /// <param name="ownerTypeIndex">The type index of the node holding the slot, -1 for the root.</param>
    /// <param name="typeIndex">The value's type index: the runtime type's in a polymorphic slot, -1 if unknown.</param>
    /// <param name="isPolymorphic">Whether the slot's static type isn't final.</param>
    /// <param name="inSet">Whether the value's type is in the visit's type set.</param>
    public PocoSlot( PocoSlotKind kind, int index, int ownerTypeIndex, int typeIndex, bool isPolymorphic, bool inSet )
    {
        Kind = kind;
        Index = index;
        OwnerTypeIndex = ownerTypeIndex;
        TypeIndex = typeIndex;
        IsPolymorphic = isPolymorphic;
        InSet = inSet;
    }

    /// <summary>
    /// Gets the slot kind.
    /// </summary>
    public PocoSlotKind Kind { get; }

    /// <summary>
    /// Gets the field index (declaration order), the cell or the item index. A key is 0, a value is 1.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Gets the type index of the node holding this slot. -1 for the <see cref="PocoSlotKind.Root"/>.
    /// </summary>
    public int OwnerTypeIndex { get; }

    /// <summary>
    /// Gets the value's type index: the slot's static type, whose index the exchange filters test; in a polymorphic
    /// slot, the runtime type's final index (see <see cref="PocoNode.TypeIndex"/>). -1 if unknown.
    /// <c>TypeIndex &gt;&gt; 1</c> identifies the type whatever its nullability.
    /// </summary>
    public int TypeIndex { get; }

    /// <summary>
    /// Gets whether the slot's static type isn't final (an object, an abstract Poco...).
    /// </summary>
    public bool IsPolymorphic { get; }

    /// <summary>
    /// Gets whether the value's type is in the visit's type set. For a polymorphic slot, this is its runtime value's type.
    /// </summary>
    public bool InSet { get; }
}
