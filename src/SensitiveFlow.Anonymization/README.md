# SensitiveFlow.Anonymization

Provides masking, reversible token pseudonymization, HMAC pseudonymization, and data subject export and erasure helpers.

```csharp
using SensitiveFlow.Anonymization.Extensions;

builder.Services.AddDataSubjectExport();
builder.Services.AddDataSubjectErasure();
```

- `SensitiveFlow.Anonymization.Export.IDataSubjectExporter.Export(entity)` returns the current values of annotated properties on one entity. The application loads the subject's entities and authorizes access to the export.
- `SensitiveFlow.Anonymization.Erasure.IDataSubjectErasureService.Erase(entity)` applies the erasure strategy and returns the number of changed properties. The application saves the changes.
- Register an `ITokenStore` and use `AddTokenPseudonymizer()` for reversible pseudonyms. Use `AddHmacPseudonymizer()` for deterministic, non-reversible pseudonyms.

See the [anonymization guide](../../docs/anonymization.md) for masking, token stores, and a complete export and erasure workflow.
