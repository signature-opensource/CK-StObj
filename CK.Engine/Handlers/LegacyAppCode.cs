using CK.CodeGen;
using CK.Core;

namespace CK.Setup;

/// <summary>
/// The product of <see cref="LegacyBridge.GenerateCode"/>: what the legacy engine leaves for an App once its code is
/// generated. An action that works on the code of the App after the legacy engine takes it.
/// </summary>
public sealed class LegacyAppCode
{
    readonly StObjEngine _engine;
    readonly int _groupIndex;
    readonly ITypeScope _rootType;

    internal LegacyAppCode( StObjEngine engine, int groupIndex, ITypeScope rootType )
    {
        _engine = engine;
        _groupIndex = groupIndex;
        _rootType = rootType;
    }

    /// <summary>
    /// Gets the generated <c>CK.StObj.GeneratedRootContext</c> (an <see cref="IStObjMap"/>) of the App.
    /// </summary>
    public ITypeScope RootType => _rootType;

    /// <summary>
    /// Gets the running group of the App in the legacy engine.
    /// </summary>
    public IRunningBinPathGroup Group => _engine.Groups[_groupIndex];

    /// <summary>
    /// Gets the service container of the legacy code generation of the App: what its generators published (the
    /// <c>IPocoTypeSystem</c>, a TypeScript package selection...). This is an escape hatch: a service is not a typed
    /// readiness, it becomes a product when its engine returns it as one.
    /// </summary>
    public ISimpleServiceContainer Services => _engine.GetServices( _groupIndex );

    /// <summary>
    /// Sets the signature of the source code of the App, once computed.
    /// </summary>
    /// <param name="runSignature">The signature.</param>
    internal void SetRunSignature( SHA1Value runSignature ) => _engine.SetRunSignature( _groupIndex, runSignature );
}
