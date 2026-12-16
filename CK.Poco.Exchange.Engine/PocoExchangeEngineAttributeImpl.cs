using CK.Core;
using CK.Engine.ReaDI;
using CK.TypeCache;

namespace CK.Setup;

/// <summary>
/// The engine of <see cref="PocoExchangeService"/> (through its <see cref="PocoExchangeEngineAttribute"/>), in every App
/// that contains it:
/// <list type="number">
///     <item>creates the <see cref="PocoSerializationLayer"/> of the App from its locked Poco type system;</item>
///     <item>gives it to the legacy code generators as their <see cref="IPocoSerializationServiceEngine"/> (the JSON
///     serialization, the legacy TypeScript generator);</item>
///     <item>once every action that takes the layer has registered its run time filters and the legacy code exists,
///     writes the filters in the generated <c>PocoDirectory_CK</c>.</item>
/// </list>
/// </summary>
[ReaDI]
sealed class PocoExchangeEngineAttributeImpl : EngineAttributeImpl<ICachedType, PocoExchangeEngineAttribute>
{
    /// <summary>
    /// Creates the serialization layer of the App: the names of the serializable Poco types, the "AllSerializable" and
    /// "AllExchangeable" run time filters. The actions that take it register their filters.
    /// </summary>
    [ReaDI]
    public PocoSerializationLayer CreateLayer( IActivityMonitor monitor, AppGenContext app, IPocoTypeSystem typeSystem )
    {
        return new PocoSerializationLayer( monitor, typeSystem );
    }

    /// <summary>
    /// The legacy code generators take the layer from their services (as <see cref="IPocoSerializationServiceEngine"/>):
    /// the legacy TypeScript generator registers its filters there during the legacy code generation.
    /// </summary>
    [ReaDI]
    public void Publish( AppGenContext app, PocoSerializationLayer layer, LegacyServices services )
    {
        services.Add<IPocoSerializationServiceEngine>( layer );
    }

    /// <summary>
    /// Writes the run time filters in the generated <c>PocoDirectory_CK</c>, once every action that registers a filter is
    /// done and the legacy code (the Poco classes, the legacy TypeScript generator) exists.
    /// </summary>
    [ReaDI]
    public void WriteRuntimeFilters( IActivityMonitor monitor, AppGenContext app, Closed<PocoSerializationLayer> layer, LegacyAppCode legacy )
    {
        var pocoDirectory = app.Code.Global.FindOrCreateAutoImplementedClass( monitor, typeof( PocoDirectory ) );
        layer.Value.WriteRuntimeFilters( pocoDirectory );
    }
}
