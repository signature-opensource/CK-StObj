# Poco Exchange Engine

The engine of `PocoExchangeService` (its `[PocoExchangeEngine]`): in every App that contains the service, it builds
the **serialization layer** of the App and writes its run time filters in the generated code.

## The serialization layer

`PocoSerializationLayer` is a ReaDI product of the App, created from its locked Poco type system:

- the names of the serializable Poco types (`SerializableNames`, an `IPocoTypeNameMap` bound to "AllSerializable");
- the run time filters (`ExchangeableRuntimeFilter` at run time): "AllSerializable", "AllExchangeable", and the ones that
  the engines register. An action that takes the layer registers its sets:

```csharp
[ReaDI]
public void Register( IActivityMonitor monitor, AppGenContext app, PocoSerializationLayer layer )
    => layer.RegisterExchangeableRuntimeFilter( monitor, "Frontier:Public", set );
```

A set must be a subset of "AllSerializable", a name has one set. Once every action that takes the layer is done and the
legacy code exists, the filters are written in the generated `PocoDirectory_CK` (the filters with the same content share
their flags); a registration after this is an error.

The layer is also the `IPocoSerializationServiceEngine` of the legacy code generators of the App (the JSON
serialization, the legacy TypeScript generator that registers its "TypeScript{Name}" filters during the legacy code
generation, before the filters are written).
