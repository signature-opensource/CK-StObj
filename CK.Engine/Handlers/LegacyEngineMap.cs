using CK.Core;

namespace CK.Setup;

/// <summary>
/// The product of <see cref="LegacyBridge.GetEngineMap"/>: the result of the legacy collect for an App, its
/// <see cref="IStObjEngineMap"/> (the real objects and the auto services, their final classes) and the Reflection.Emit
/// stubs of its Poco families (<see cref="Setup.PocoStubs"/>).
/// <para>
/// This is temporary, like <see cref="LegacyAppCode.Services"/>: the engines that need the map take it until the type
/// cache knows the final classes.
/// </para>
/// </summary>
public sealed class LegacyEngineMap
{
    internal LegacyEngineMap( IStObjEngineMap engineMap, PocoStubs pocoStubs )
    {
        EngineMap = engineMap;
        PocoStubs = pocoStubs;
    }

    /// <summary>
    /// Gets the legacy map of the App.
    /// </summary>
    public IStObjEngineMap EngineMap { get; }

    /// <summary>
    /// Gets the stubs of the Poco families of the App: they locate the generated Poco classes and Poco factories.
    /// </summary>
    public PocoStubs PocoStubs { get; }
}
