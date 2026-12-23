namespace CK.Core;

/// <summary>
/// Interface of the generated read-only class of a Poco: it gives access to the <see cref="IPocoFactory"/> of its
/// family (and to its <see cref="IPocoFactory.PocoDirectory"/>), without a mutable copy.
/// The implementation is explicit so that this doesn't appear in the public properties of the final Type.
/// </summary>
public interface IImmutablePocoGeneratedClass
{
    /// <summary>
    /// Gets the factory of the Poco family.
    /// </summary>
    IPocoFactory Factory { get; }
}
