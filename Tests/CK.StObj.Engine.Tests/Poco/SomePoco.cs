using CK.Core;
using System.Collections.Generic;

namespace CK.StObj.Engine.Tests.Poco.Sample;


public partial interface IBasicPoco : IPoco
{
    int BasicProperty { get; set; }
}

public partial interface IEBasicPoco : IBasicPoco
{
    int ExtendProperty { get; set; }
}

public partial interface IEBasicPocoWithReadOnly : IEBasicPoco
{
    IList<int> ReadOnlyProperty { get; }
}

public partial interface IEAlternateBasicPoco : IBasicPoco
{
    int AlternateProperty { get; set; }
}

public partial interface IEExtraBasicPoco : IBasicPoco
{
    int ExtraProperty { get; set; }
}

public partial interface IEIndependentBasicPoco : IBasicPoco
{
    int IndependentProperty { get; set; }
}

public partial interface IECombineBasicPoco : IEAlternateBasicPoco, IEExtraBasicPoco
{
}
