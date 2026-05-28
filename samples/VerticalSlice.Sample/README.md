# SensitiveFlow + Vertical Slice Architecture sample

A minimal Vertical-Slice API showing how SensitiveFlow plugs in without leaking
into the per-feature code.

## What's in here

```
Features/
└── Customers/
    ├── Create/   POST   /customers
    ├── Get/      GET    /customers/{id}
    ├── List/     GET    /customers
    └── Erase/    DELETE /customers/{id}  (GDPR erasure)

Infrastructure/
├── Mediator/      In-house IMediator + IRequestHandler<,>
├── Endpoints/     IEndpoint self-registration
└── Persistence/   EF Core DbContext + Customer entity
```

Each slice is **one file** containing: request, response DTOs, validator (inline),
handler, and endpoint mapping. Adding a new feature = create a folder, drop a
single `.cs` in it, restart. `Program.cs` is untouched.

## How SensitiveFlow is wired

A single block in [`Program.cs`](Program.cs):

```csharp
builder.Services.AddSensitiveFlowWeb(
    builder.Configuration.GetSection("SensitiveFlow"),   // ← profile via appsettings
    options =>
    {
        options.UseEfCoreStores(audit, tokens);
        options.EnableJsonRedaction();
        options.EnableLoggingRedaction();
        options.EnableEfCoreAudit();
        options.EnableAspNetCoreContext();
        options.EnableDataSubjectErasure();
        options.EnableValidation();
        options.EnableHealthChecks();
    });
```

Slice code (e.g. `CreateCustomerHandler`) is unaware of the library. It just
calls `SaveChanges()` and the registered EF Core interceptor produces audit
records for every annotated property write. The JSON output is automatically
redacted by the registered `JsonRedactionOptions`. The DELETE flow injects
`IDataSubjectErasureService` — that's the only direct reference SensitiveFlow
makes inside a slice.

## Running

```
dotnet run --project samples/VerticalSlice.Sample
```

Then visit <http://localhost:5000/>.
