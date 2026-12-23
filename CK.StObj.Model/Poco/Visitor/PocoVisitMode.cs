namespace CK.Core;

/// <summary>
/// How a Poco visit handles a Poco (or a collection) that it meets more than once.
/// </summary>
public enum PocoVisitMode
{
    /// <summary>
    /// A Poco met again is visited again. A cycle is not visited: the visitor gets a
    /// <see cref="IPocoVisitor{TResult}.Reference"/> with a null remembered state and decides.
    /// </summary>
    None,

    /// <summary>
    /// A Poco met again after its visit is a <see cref="IPocoVisitor{TResult}.Reference"/> to the state its
    /// <see cref="IPocoVisitor{TResult}.Enter"/> gave. A cycle is a reference with a null remembered state.
    /// </summary>
    AllowRefs,

    /// <summary>
    /// As <see cref="AllowRefs"/>, and a cycle is a <see cref="IPocoVisitor{TResult}.Reference"/> to the state of the
    /// node being visited.
    /// </summary>
    AllowCycle
}
