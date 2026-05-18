# ECommerce.Production.Sample

Production-style ASP.NET Core e-commerce sample showing how to wire SensitiveFlow into a real EF Core + SQL Server application: attribute-based redaction, audit interception, pseudonymization, GDPR/LGPD primitives, and Prometheus metrics.

## Quick Start

### Prerequisites

- .NET 8.0+ SDK
- Docker & Docker Compose (SQL Server, Redis, Prometheus)

### Running the Sample

```bash
# 1. Navigate to the project folder
cd samples/ECommerce.Production.Sample

# 2. Start infrastructure (SQL Server + Redis + Prometheus)
docker-compose up -d

# 3. Run the application
#    - Migrations are applied automatically on startup
#    - Seed data is inserted on first run
dotnet run

# 4. Endpoints
# API:        http://localhost:5000/api/customers
# Docs:       http://localhost:5000/scalar              (interactive API reference)
# Health:     http://localhost:5000/health
# Metrics:    http://localhost:5000/metrics             (Prometheus scrape format)
# Prometheus: http://localhost:9090
```

## What this sample demonstrates

| Feature | Wiring |
|---------|--------|
| **Automatic audit** | `SaveChangesInterceptor` registered via `AddSensitiveFlowEFCore()` + `AddEfCoreAuditStore<ECommerceDbContext>()` |
| **JSON redaction** | `[PersonalData]` / `[SensitiveData]` / `[Mask]` / `[Redaction]` on `Customer`/`Order` + `AddJsonOptions(... WithSensitiveDataRedaction())` |
| **IP pseudonymization** | `AddHmacPseudonymizer(secret)` + `SensitiveFlowAuditMiddleware` |
| **Audit context from HTTP** | `AddSensitiveFlowAspNetCore()` extracts ActorId / IP / CorrelationId / TenantId |
| **GDPR primitives** | `AddSensitiveFlowAnonymization()` registers `IDataSubjectExporter`, `IDataSubjectErasureService`, `AnonymizationValidator`, `ExportDeltaTracker` |
| **Prometheus metrics** | `AddOpenTelemetry().WithMetrics(...).AddPrometheusExporter()` + `MapPrometheusScrapingEndpoint()` |

## API Endpoints

Only `CustomersController` is exposed via REST. The other services (`OrderService`, `ExportService`, `ComplianceService`, `AlertingService`) are registered in DI as examples of how to wire each SensitiveFlow piece — invoke them from your own controllers/tests as needed.

**Interactive API Documentation:** Open `http://localhost:5000/scalar` in a browser to explore all endpoints interactively.

```bash
# List all customers — sensitive fields masked/omitted automatically
GET /api/customers

# Get a single customer — same redaction rules apply
GET /api/customers/{id}

# Create customer (audit interceptor records each annotated field)
POST /api/customers
Content-Type: application/json
{
  "fullName": "Jane Doe",
  "email": "jane@example.com",
  "phone": "+1-555-0100",
  "address": "1 Market Street"
}

# Update customer (audit interceptor records before/after for annotated fields)
PUT /api/customers/{id}
Content-Type: application/json
{ "email": "newemail@example.com" }

# Soft-delete customer
DELETE /api/customers/{id}

# Infrastructure
GET /health     # Healthy / Unhealthy
GET /metrics    # Prometheus scrape format
GET /scalar     # Interactive API documentation
```

### Redaction in action

Request:
```bash
curl http://localhost:5000/api/customers
```

Response — `address` is omitted, others are masked:
```json
[
  {
    "id": "cust-001",
    "fullName": "J*** D**",
    "email": "j***@example.com",
    "phone": "+*-***-**00",
    "creditCard": "4***************",
    "profile": {
      "dateOfBirth": null,
      "preferredLanguage": "en-US",
      "optInMarketing": true
    },
    "orders": [],
    "createdAt": "2026-05-17T15:25:57.7404727",
    "isAnonymized": false
  }
]
```

The redaction is purely attribute-driven — the controller returns the raw entity; SensitiveFlow's `SensitiveJsonModifier` rewrites the JSON property pipeline before serialization.

## Domain Model — annotations and effect

| Property | Annotation | Effect on API response |
|---|---|---|
| `Customer.FullName` | `[PersonalData][Mask(Name)]` | `"John Doe"` → `"J*** D**"` |
| `Customer.Email` | `[PersonalData][Mask(Email)]` | `"john@example.com"` → `"j***@example.com"` |
| `Customer.Phone` | `[PersonalData][Mask(Phone)]` | `"+1-555-0100"` → `"+*-***-**00"` |
| `Customer.Address` | `[PersonalData][Redaction(ApiResponse=Omit)]` | Field omitted from JSON entirely |
| `Customer.CreditCard` | `[SensitiveData][Redaction(ApiResponse=Mask)]` | `"4532015112830366"` → `"4***************"` |
| `CustomerProfile.DateOfBirth` | `[PersonalData][Redaction(ApiResponse=Redact)]` | Date replaced with `null` |
| `Order.PaymentMethod` | `[SensitiveData][Redaction(ApiResponse=Mask)]` | Card token masked |

## Database Schema

Generated automatically by EF Core migration `InitialCreate` on first startup:

```sql
Customers   (Id, FullName, Email, Phone, Address, CreditCard,
             Profile_DateOfBirth, Profile_PreferredLanguage,
             Profile_OptInMarketing, Profile_LastLogin,
             CreatedAt, DeletedAt, IsAnonymized)
Orders      (Id, CustomerId, Status, Amount, PaymentMethod,
             CreatedAt, UpdatedAt, DeletedAt)
OrderItems  (Id, OrderId, ProductId, ProductName, Quantity, UnitPrice)
```

The audit store registered via `AddEfCoreAuditStore<ECommerceDbContext>()` adds its own audit table on first use.

## Key Configuration

### Pseudonymizer (required by `SensitiveFlowAuditMiddleware`)

```csharp
builder.Services.AddHmacPseudonymizer("ecommerce-sample-secret-key-32-byte-min!!");
```

`HmacPseudonymizer` is deterministic but non-reversible. For reversible tokens use `AddTokenStore<T>()` + `AddTokenPseudonymizer()` with a durable token store.

### Alert policies (consumed by `AlertingService`)

```csharp
new RealTimeAlertPolicy
{
    Name = "BulkDeleteDetector",
    PatternType = AlertPatternType.BulkDelete,
    Threshold = 50,
    TimeWindow = TimeSpan.FromMinutes(5),
    Severity = AlertSeverity.Critical,
}
```

### Snapshot / Encryption / Compression

`SnapshotOptions`, `EncryptionOptions`, and `CompressionOptions` are registered as DI singletons to show how to configure each subsystem. Hooking them into a live audit store is left as an exercise — see [docs/audit.md](../../docs/audit.md) for the integration recipe.

### JSON cycle handling

Because `Customer.Orders` ↔ `Order.Customer` is a bidirectional navigation, `AddJsonOptions` is configured with `ReferenceHandler.IgnoreCycles` to prevent System.Text.Json from looping. This is a generic EF Core + System.Text.Json concern unrelated to SensitiveFlow itself.

## Connection String

`appsettings.json`:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=ECommerceDb;User Id=sa;Password=Password123!;TrustServerCertificate=True;"
  }
}
```

Matches the `docker-compose.yml` SA password. Override via environment variable `ConnectionStrings__DefaultConnection`.

## Prometheus

The app exposes `/metrics` via `OpenTelemetry.Exporter.Prometheus.AspNetCore`. The bundled `prometheus.yml` scrapes `host.docker.internal:5000` so the container can reach the app running on the host (works on Docker Desktop).

Open Prometheus at `http://localhost:9090` and try:
- `aspnetcore_memory_pool_pooled_bytes`
- `http_server_request_duration_seconds_count` (after some requests)

## Cleanup

```bash
docker-compose down       # stop containers
docker-compose down -v    # also remove volumes (deletes SQL data)
```

## See also

- [BENCHMARK_SUMMARY.md](../../BENCHMARK_SUMMARY.md) — performance baselines
- [PACKAGES_OVERVIEW.md](../../PACKAGES_OVERVIEW.md) — package reference
- [docs/](../../docs/) — feature documentation (audit.md, efcore.md, anonymization.md)
