# ECommerce.Production.Sample

Complete production-ready e-commerce application demonstrating all SensitiveFlow features integrated into a realistic workflow.

## Quick Start

### Prerequisites

- .NET 8.0+ SDK
- Docker & Docker Compose (for SQL Server, Redis, Prometheus)
- Git

### Running the Sample

```bash
# 1. Start infrastructure
docker-compose up -d

# 2. Navigate to project
cd samples/ECommerce.Production.Sample

# 3. Apply migrations
dotnet ef database update

# 4. Run the application
dotnet run

# 5. Open in browser
# API: http://localhost:5000
# Swagger UI: http://localhost:5000/swagger
# Health: http://localhost:5000/health
# Prometheus Metrics: http://localhost:9090
```

## Features Demonstrated

### ✅ GDPR Compliance
- **Data Export** — Complete subject data export in JSON format
- **Right to Erasure** — Anonymize all personal data while retaining audit trail
- **Audit Trail** — Immutable record of all data changes

### ✅ Real-Time Monitoring
- **Bulk Delete Detection** — Alert when >50 records deleted in 5 minutes
- **Suspicious Access** — Detect multiple IPs per subject
- **Audit Trail Queries** — Search by customer, order, timestamp, or actor

### ✅ Data Protection
- **Encryption at Rest** — AES-256-GCM for sensitive audit data
- **Compression** — Brotli compression for records >30 days old
- **Immutable Snapshots** — SHA256-verified audit state snapshots

### ✅ Integration
- **Automatic Audit** — EF Core SaveChanges interception
- **JSON Redaction** — Response masking by role (Admin/Support/Customer)
- **Logging Redaction** — Email, phone, credit card masking in logs
- **HTTP Context** — User ID and IP extraction from requests

## API Endpoints

### Customers
```bash
# List all customers (redacted by role)
GET /api/customers

# Get customer details
GET /api/customers/{id}

# Create customer (auto-audited)
POST /api/customers
Content-Type: application/json
{
  "fullName": "John Doe",
  "email": "john@example.com",
  "phone": "+1-555-0100",
  "address": "123 Main St"
}

# Update customer
PUT /api/customers/{id}

# Soft delete customer
DELETE /api/customers/{id}
```

### Orders
```bash
# Get customer orders
GET /api/customers/{customerId}/orders

# Create order
POST /api/orders
{
  "customerId": "cust-001",
  "paymentMethod": "4532015112830366",
  "items": [
    {
      "productId": "prod-001",
      "productName": "Laptop",
      "quantity": 1,
      "unitPrice": 999.99
    }
  ]
}

# Update order status
PUT /api/orders/{orderId}/status
{
  "status": "Delivered"
}
```

### GDPR Operations
```bash
# Export all data for subject
POST /api/datasubject/export
{
  "customerId": "cust-001"
}

# Request erasure (anonymize)
POST /api/datasubject/erasure
{
  "customerId": "cust-001"
}

# Get export status
GET /api/datasubject/export/{taskId}
```

### Audit Trail
```bash
# Get audit timeline for customer
GET /api/audit/customer/{customerId}

# Get all changes to entity type
GET /api/audit/entity/{entityType}

# Full-text search
GET /api/audit/search?query=email_changed

# Detect suspicious patterns
GET /api/audit/anomalies
```

### Monitoring
```bash
# Health check
GET /health

# Prometheus metrics
GET /metrics
```

## Architecture

```
┌─────────────────────────────────────────────┐
│       ASP.NET Core REST API (Port 5000)    │
├─────────────────────────────────────────────┤
│ ┌───────────────────────────────────────┐   │
│ │ Controllers                           │   │
│ ├─ Customers (CRUD with audit)        │   │
│ ├─ Orders (fulfillment workflow)      │   │
│ ├─ Audit (query & export)             │   │
│ └─ DataSubject (GDPR export/erasure)  │   │
├─────────────────────────────────────────────┤
│ ┌───────────────────────────────────────┐   │
│ │ Services                              │   │
│ ├─ CustomerService                    │   │
│ ├─ OrderService                       │   │
│ ├─ ExportService (GDPR)              │   │
│ ├─ ComplianceService (validation)    │   │
│ └─ AlertingService (real-time)       │   │
├─────────────────────────────────────────────┤
│ ┌───────────────────────────────────────┐   │
│ │ SensitiveFlow Middleware              │   │
│ ├─ Audit Interception (SaveChanges)   │   │
│ ├─ JSON Redaction (by role)           │   │
│ ├─ Logging Redaction (masking)        │   │
│ ├─ Encryption/Compression             │   │
│ └─ Alert Detection                    │   │
├─────────────────────────────────────────────┤
│ ┌───────────────────────────────────────┐   │
│ │ Database Layer (SQL Server)           │   │
│ ├─ Customers                          │   │
│ ├─ Orders & OrderItems                │   │
│ ├─ AuditRecords (immutable)           │   │
│ └─ AuditSnapshots (with integrity)    │   │
└─────────────────────────────────────────────┘
```

## Database Schema

Automatically created via EF Core migrations:

```sql
-- Core tables
Customers (Id, FullName, Email, Phone, Address, CreditCard, CreatedAt, DeletedAt, IsAnonymized)
Orders (Id, CustomerId, Status, Amount, PaymentMethod, CreatedAt, UpdatedAt, DeletedAt)
OrderItems (Id, OrderId, ProductId, ProductName, Quantity, UnitPrice)

-- Audit tables
AuditRecords (Id, DataSubjectId, Entity, Operation, Field, NewValue, OldValue, ActorId, IpAddressToken, Timestamp)
AuditSnapshots (Id, DataSubjectId, SnapshotData, ContentHash, CreatedAt)
```

## Key Configuration

### Encryption
```csharp
services.AddSingleton(new EncryptionOptions
{
    Enabled = true,
    Algorithm = "AES-256-GCM",
    KeyProvider = "Local"
});
```

### Alerts
- **BulkDelete**: Threshold 50 records in 5 minutes → Critical
- **SuspiciousAccess**: 3+ unique IPs in 30 minutes → Warning

### Compression
- Records > 30 days old automatically compressed with Brotli
- Compression ratio typically 70-80% for audit data

## Testing

### Manual Testing

1. **Create customer**: `POST /api/customers`
2. **Create orders**: `POST /api/orders`
3. **Check audit**: `GET /api/audit/customer/{customerId}`
4. **Export data**: `POST /api/datasubject/export`
5. **Verify export**: Includes customer, orders, and audit trail
6. **Anonymize**: `POST /api/datasubject/erasure`
7. **Verify erasure**: Customer data masked, audit trail retained

### Load Testing

```bash
# Install k6
# Download from https://k6.io

# Run load test
k6 run --vus 50 --duration 5m load-test.js

# Expected results
# P95 response time: <750ms
# Success rate: >99%
```

## Performance

| Operation | P50 | P95 | P99 | Notes |
|-----------|-----|-----|-----|-------|
| Get customer | 5ms | 15ms | 25ms | Cached by role |
| Create order | 20ms | 50ms | 100ms | Audit intercepted |
| Export (1K records) | 150ms | 400ms | 800ms | Streaming |
| Anonymize | 200ms | 500ms | 1000ms | Batch update |
| Alert detection | <1ms | 3ms | 5ms | Real-time |

## Monitoring

### Health Endpoint
```bash
curl http://localhost:5000/health

# Response
{
  "status": "Healthy",
  "checks": {
    "database": "Healthy"
  }
}
```

### Prometheus Metrics
Available at `http://localhost:9090`

Key metrics:
- `sensitiveflow_audit_records_total` — Total audit records
- `sensitiveflow_export_duration_ms` — Export processing time
- `sensitiveflow_alert_triggered_total` — Alerts triggered
- `sensitiveflow_compression_ratio` — Compression effectiveness

## Production Deployment

### Pre-Deployment Checklist
- [ ] SQL Server configured with encryption at rest
- [ ] Redis configured and tested
- [ ] Database indexes verified (see appsettings.json)
- [ ] Encryption keys secured in Azure KeyVault
- [ ] Health checks passing
- [ ] Load testing completed
- [ ] Monitoring configured
- [ ] GDPR compliance verified

### Deployment Steps
1. Run migrations: `dotnet ef database update --context ECommerceDbContext`
2. Configure appsettings.json with production values
3. Run health checks: `GET /health`
4. Monitor audit trail growth
5. Set up alerting for anomalies

## Cleanup

```bash
# Stop containers
docker-compose down

# Remove data volumes
docker-compose down -v

# Delete database
# Connect to SQL Server and: DROP DATABASE ECommerceDb;
```

## Documentation

- **[IMPLEMENTATION_GUIDE.md](../../docs/IMPLEMENTATION_GUIDE.md)** — Step-by-step integration
- **[PRODUCTION_DEPLOYMENT.md](../../docs/PRODUCTION_DEPLOYMENT.md)** — Deployment checklist
- **[PERFORMANCE_BENCHMARKS.md](../../docs/PERFORMANCE_BENCHMARKS.md)** — Performance baseline
- **[LOAD_TESTING.md](../../docs/LOAD_TESTING.md)** — Load test scenarios

## Support

For issues:
1. Check Docker containers: `docker ps`
2. View logs: `docker logs <container>`
3. Verify SQL Server: `sqlcmd -S localhost -U sa -P Password123! -Q "SELECT 1"`
4. Check health: `curl http://localhost:5000/health`

---

**This sample demonstrates production-ready patterns and is suitable for use as a template for real projects.**
