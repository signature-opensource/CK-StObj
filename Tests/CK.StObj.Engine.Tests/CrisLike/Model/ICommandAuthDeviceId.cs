using CK.Core;

namespace CK.StObj.Engine.Tests.CrisLike;

[CKTypeDefiner]
public partial interface ICommandAuthDeviceId : ICommandAuthUnsafe
{
    string? DeviceId { get; set; }
}
