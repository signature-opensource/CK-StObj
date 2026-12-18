using CK.Core;

namespace CK.StObj.Engine.Tests.Poco.AbstractImplTests;

public partial class CommonTypes
{
    [CKTypeDefiner]
    public partial interface IAbstractBase : IPoco { }

    [CKTypeDefiner]
    public partial interface IAbstract1 : IAbstractBase { }

    [CKTypeDefiner]
    public partial interface IAbstract1Closed : IClosedPoco, IAbstract1 { }

    [CKTypeDefiner]
    public partial interface IAbstract2 : IAbstractBase { }

    public partial interface IVerySimplePoco : IPoco
    {
        int Value { get; set; }
    }

    public partial interface ISecondaryVerySimplePoco : IVerySimplePoco, IAbstract1
    {
    }

    public partial interface IOtherSecondaryVerySimplePoco : IVerySimplePoco, IAbstract2
    {
    }

    public partial interface IClosed : IAbstract1Closed
    {
        int Value { get; set; }
    }

}
