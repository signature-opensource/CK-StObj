using CK.Core;

namespace CK.StObj.Engine.Tests.CrisLike;

[CKTypeDefiner]
public partial interface ICommandAuthImpersonation : ICommandAuthUnsafe
{
    int ActualActorId { get; set; }
}
