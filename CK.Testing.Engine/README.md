# CK.Testing.Engine

Test helpers that run the CKomposable engine (it was CK.Testing.StObjEngine):
- `CreateDefaultEngineConfiguration`, `GetSuccessfulCollectorResult`, `GetFailedCollectorResult` (extensions of the
  test helper): configure an engine run, check the collection of a set of types;
- `EnsureAppContextConfiguration` (an extension of the `EngineConfiguration`): the configuration of the AppContext of
  the run, what the "ckonf.jsonc" of a solution's Builder gives to the engine (the sections of the configurable real
  objects, `"SqlServer"`...). The test `RunAsync` gives it to the engine;
- `SharedEngine`: one engine run shared by the tests of a test project (`EngineResult`, `Map`, `AutomaticServices`);
- `AutomaticServices` and `ServicedApplication`: a service provider or a started host built from an engine result.

The helpers are in the `CK.Testing` namespace. The testing packages that run the engine are named
`CK.Testing.Engine.*` (CK.Testing.Engine.HttpEndpoint, CK.Testing.Engine.SqlServer, CK.Testing.Engine.TypeScript...).
