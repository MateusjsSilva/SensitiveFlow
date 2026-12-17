# SensitiveFlow.SourceGenerators

The NuGet package installs `SensitiveMemberGenerator` as a Roslyn incremental source generator. It emits metadata for eligible types annotated with SensitiveFlow attributes. The Core runtime consumes that metadata and uses its reflection cache for types outside the generated set.

```bash
dotnet add package SensitiveFlow.SourceGenerators
```

Install the generator in the project that declares the annotated models. Add `SensitiveFlow.Core` for the attributes and runtime abstractions. JSON output still uses the serializer integration configured by the application.

See the [attributes guide](../../docs/attributes.md) and [JSON guide](../../docs/json.md).
