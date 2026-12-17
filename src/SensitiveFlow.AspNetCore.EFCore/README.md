# SensitiveFlow.AspNetCore.EFCore

Composes ASP.NET Core integration, EF Core auditing, and JSON redaction through `AddSensitiveFlowWeb`.

```csharp
using SensitiveFlow.AspNetCore.EFCore.Extensions;

builder.Services.AddSensitiveFlowWeb(options =>
{
    options.EnableJsonRedaction();
});
```

`EnableJsonRedaction()` configures the default System.Text.Json options for MVC and Minimal APIs. DTOs must carry their own annotations when their JSON response relies on SensitiveFlow. For Minimal API handlers with endpoint-specific serializer options, use `.AddSensitiveFlowRedaction()` from `SensitiveFlow.AspNetCore.EFCore.EndpointFilters`.

See the [ASP.NET Core guide](../../docs/aspnetcore.md), [EF Core guide](../../docs/efcore.md), and [DTO pattern](../../docs/dto-pattern.md).
