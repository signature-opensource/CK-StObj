using System;

namespace CK.Core;

/// <summary>
/// Binds <see cref="PocoExchangeService"/> to its engine: its implementation (CK.Setup.PocoExchangeEngineAttributeImpl
/// in CK.Poco.Exchange.Engine) creates the serialization layer of every App that contains the decorated type (the names
/// of the serializable Poco types, the run time filters that the engines register) and writes the run time filters
/// (<see cref="ExchangeableRuntimeFilter"/>) in the generated code.
/// </summary>
[AttributeUsage( AttributeTargets.Class, AllowMultiple = false, Inherited = false )]
public sealed class PocoExchangeEngineAttribute : EngineAttribute
{
    /// <summary>
    /// Initializes a new <see cref="PocoExchangeEngineAttribute"/>.
    /// </summary>
    public PocoExchangeEngineAttribute()
        : base( "CK.Setup.PocoExchangeEngineAttributeImpl, CK.Poco.Exchange.Engine" )
    {
    }
}
