# Json Exchange Code Generator

This engine package generates code to support export and import of Poco types in Json format.

The work starts with the [CommonImpl](CommonImpl.cs) code generator that is triggered by the
[CommonPocoJsonSupport](../CK.Poco.Exc.Json/CommonPocoJsonSupport.cs) model package:
```csharp
[ContextBoundDelegation( "CK.Setup.PocoJson.CommonImpl, CK.Poco.Exc.Json.Engine" )]
public static class CommonPocoJsonSupport
{
}
```
This common code generator then:
- Registers itself as the `IPocoJsonService` so that other engines can know the Json names if they need them. 
- Waits for the PocoTypeSystem to be locked (this waits until no new types have  been registered into 
  the [IPocoTypeSystem](https://github.com/signature-opensource/CK-Engine/blob/stable/CK.Poco.Engine/IPocoTypeSystem.cs) (CK.Poco.Engine) by other code generators
- Builds the names that will be used for types (thanks to the [ExchangeableTypeNameBuilder](../CK.Poco.Exchange.Engine/ExchangeableTypeNameBuilder.cs) 
  in CK.Poco.Exchange.Engine).
- Creates the `CK.Poco.Exc.JsonGen` namespace and the 2 internal generated static classes `Exporter` and `Importer` 
  that will implement the different methods.
- Delegates the actual code generation to the [ExportCodeGenerator](Export/README.md) and [ImportCodeGenerator](Import/README.md).

