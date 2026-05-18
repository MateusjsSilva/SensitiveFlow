using ECommerce.Production.Sample.Infrastructure;
using ECommerce.Production.Sample.Models;
using ECommerce.Production.Sample.Services;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using Scalar.AspNetCore;
using SensitiveFlow.Anonymization.Extensions;
using SensitiveFlow.Anonymization.IncrementalExport;
using SensitiveFlow.Anonymization.Streaming;
using SensitiveFlow.AspNetCore.Context;
using SensitiveFlow.AspNetCore.Extensions;
using SensitiveFlow.Audit.EFCore.Alerts;
using SensitiveFlow.Audit.EFCore.Compression;
using SensitiveFlow.Audit.EFCore.Encryption;
using SensitiveFlow.Audit.EFCore.Extensions;
using SensitiveFlow.Audit.EFCore.Snapshots;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Diagnostics.Extensions;
using SensitiveFlow.Diagnostics.Validation;
using SensitiveFlow.EFCore.Extensions;
using SensitiveFlow.EFCore.Interceptors;
using SensitiveFlow.Json.Extensions;
using SensitiveFlow.Logging.Configuration;
using SensitiveFlow.Logging.Extensions;

var builder = WebApplication.CreateBuilder(args);

// ===== SensitiveFlow Configuration =====
//
// Unified entry point — IntelliSense surfaces only what referenced packages expose.
// Equivalent to chaining AddSensitiveFlowCore / AddSensitiveFlowEFCore / AddEfCoreAuditStore
// / AddAuditHashChaining / AddHmacPseudonymizer / AddSensitiveFlowValidation in the right order.
builder.Services.AddSensitiveFlowCore();
builder.Services.AddSensitiveFlowEFCore();
builder.Services.AddSensitiveFlowAnonymization();
builder.Services.AddSensitiveFlow(sf =>
{
    sf.UseEfCoreAuditStore<ECommerceDbContext>();   // durable store on the user's DbContext
    sf.UseHashChaining();                            // SHA-256-linked, tamper-evident chain
    sf.UseHmacPseudonymizer("ecommerce-sample-secret-key-32-byte-min!!");
    sf.UseStartupValidation();                       // fail-fast on misconfigurations
});
builder.Services.AddSingleton(new IncrementalExportOptions { Enabled = true });
builder.Services.AddSingleton(new StreamingExportOptions
{
    Enabled = true,
    BufferSize = 5000,
    MaxMemoryMb = 200,
    Format = ExportFormat.Json
});

// Audit snapshot & encryption for data protection
builder.Services.AddSingleton(new SnapshotOptions
{
    Enabled = true,
    SnapshotIntervalRecords = 10000,
    SnapshotIntervalTime = TimeSpan.FromHours(24),
    ComputeContentHash = true
});

builder.Services.AddSingleton(new EncryptionOptions
{
    Enabled = true,
    Algorithm = "AES-256-GCM",
    KeyProvider = "Local"
});

// Compression for archived data
builder.Services.AddSingleton(new CompressionOptions
{
    Enabled = true,
    Algorithm = "Brotli",
    CompressAfterDays = 30,
    BatchSize = 50000
});

// Real-time alerting
var alertPolicies = new List<RealTimeAlertPolicy>
{
    new()
    {
        Name = "BulkDeleteDetector",
        PatternType = AlertPatternType.BulkDelete,
        Threshold = 50,
        TimeWindow = TimeSpan.FromMinutes(5),
        Severity = AlertSeverity.Critical,
        NotificationChannels = new List<string> { "Email" }
    },
    new()
    {
        Name = "SuspiciousAccessDetector",
        PatternType = AlertPatternType.MultipleIps,
        Threshold = 3,
        TimeWindow = TimeSpan.FromMinutes(30),
        Severity = AlertSeverity.Warning,
        NotificationChannels = new List<string> { "Email" }
    }
};
builder.Services.AddSingleton(alertPolicies);

// ===== Data Protection =====

// JSON redaction (use default options; DefaultMode = Mask)
builder.Services.AddSensitiveFlowJsonRedaction();

// Logging redaction with default options
builder.Services.AddSensitiveFlowLogging();

// ===== Database =====

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=ECommerceDb;Trusted_Connection=true;";

// IDbContextFactory<T> is needed by EfCoreAuditStore to open short-lived contexts for
// audit-row writes. The scoped DbContext (AddDbContext) is what controllers/services
// inject. The audit interceptor is a singleton — safe to share across both code paths.
builder.Services.AddDbContextFactory<ECommerceDbContext>((sp, options) =>
    options
        .UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 3,
                maxRetryDelay: TimeSpan.FromSeconds(5),
                errorNumbersToAdd: null);
        })
        .UseSensitiveFlowAudit(sp)
);

builder.Services.AddDbContext<ECommerceDbContext>((sp, options) =>
    options
        .UseSqlServer(connectionString)
        .UseSensitiveFlowAudit(sp)
);

// ===== AspNetCore Integration =====

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<HttpAuditContext>();
builder.Services.AddSensitiveFlowAspNetCore(options =>
{
    options.TrackSessionId = false;
    options.CorrelationId.GenerateIfMissing = true;
});

// ===== Services =====

builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<ComplianceService>();
builder.Services.AddScoped<AlertingService>();
builder.Services.AddScoped<ExportService>();

// ===== Controllers =====

// AddControllers() with SensitiveFlow JSON redaction applied to the default
// System.Text.Json options. Properties annotated with [PersonalData] / [SensitiveData]
// are automatically masked, omitted, or redacted in API responses.
builder.Services.AddControllers()
    .AddJsonOptions(jsonOptions =>
    {
        // Avoid Customer <-> Order cycle in EF navigation properties.
        jsonOptions.JsonSerializerOptions.ReferenceHandler =
            System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
        jsonOptions.JsonSerializerOptions.WithSensitiveDataRedaction();
    });

// OpenAPI/Swagger for documentation (JSON only, no UI - Scalar will provide the UI)
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "ECommerce API",
        Version = "1.0.0",
        Description = "GDPR/LGPD compliant e-commerce with automatic audit trails"
    });
});



// ===== Health Checks =====

builder.Services.AddHealthChecks();

// ===== OpenTelemetry Metrics =====

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddPrometheusExporter());

// ===== Logging =====

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// ===== Build App =====

var app = builder.Build();

// ===== Middleware =====

app.UseHttpsRedirection();

// Swagger JSON generation (must come before UseRouting)
app.UseSwagger();

// SensitiveFlow middleware for audit context extraction
// Use the extension (not UseMiddleware directly) so SensitiveFlowAspNetCorePipelineDiagnostics
// records that the middleware was wired and SF-CONFIG-011 stays clean at startup validation.
app.UseSensitiveFlowAudit();

app.UseRouting();
app.UseAuthorization();

// ===== Endpoints =====

app.MapControllers();
app.MapHealthChecks("/health");

// Scalar UI - interactive API documentation (reads from /swagger/v1/swagger.json)
app.MapScalarApiReference(options =>
{
    options.OpenApiRoutePattern = "/swagger/v1/swagger.json";
    options.Title = "ECommerce API";
});

// Prometheus scraping endpoint at /metrics
app.MapPrometheusScrapingEndpoint();

// ===== Database Migration & Seeding =====

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

    var pending = context.Database.GetPendingMigrations().ToList();
    if (pending.Count > 0)
    {
        app.Logger.LogInformation("Applying {Count} pending EF Core migrations.", pending.Count);
        context.Database.Migrate();
    }

    // Seed sample data
    if (!context.Customers.Any())
    {
        app.Logger.LogInformation("Seeding sample customers and orders.");
        var customers = new[]
        {
            new ECommerce.Production.Sample.Models.Customer
            {
                Id = "cust-001",
                FullName = "John Doe",
                Email = "john@example.com",
                Phone = "+1-555-0100",
                Address = "123 Main St, Springfield",
                CreditCard = "4532015112830366",
                Profile = new ECommerce.Production.Sample.Models.CustomerProfile
                {
                    DateOfBirth = new DateTime(1990, 1, 15),
                    PreferredLanguage = "en-US",
                    OptInMarketing = true
                }
            },
            new ECommerce.Production.Sample.Models.Customer
            {
                Id = "cust-002",
                FullName = "Jane Smith",
                Email = "jane@example.com",
                Phone = "+1-555-0101",
                Address = "456 Oak Ave, Shelbyville",
                CreditCard = "5425233010103010",
                Profile = new ECommerce.Production.Sample.Models.CustomerProfile
                {
                    DateOfBirth = new DateTime(1985, 6, 20),
                    PreferredLanguage = "en-US",
                    OptInMarketing = false
                }
            }
        };

        context.Customers.AddRange(customers);

        var orders = new[]
        {
            new ECommerce.Production.Sample.Models.Order
            {
                Id = "ord-001",
                CustomerId = "cust-001",
                Status = ECommerce.Production.Sample.Models.OrderStatus.Delivered,
                Amount = 299.99m,
                PaymentMethod = "4532015112830366",
                Items = new[]
                {
                    new ECommerce.Production.Sample.Models.OrderItem
                    {
                        ProductId = "prod-001",
                        ProductName = "Laptop",
                        Quantity = 1,
                        UnitPrice = 299.99m
                    }
                }.ToList()
            },
            new ECommerce.Production.Sample.Models.Order
            {
                Id = "ord-002",
                CustomerId = "cust-002",
                Status = ECommerce.Production.Sample.Models.OrderStatus.Processing,
                Amount = 149.98m,
                PaymentMethod = "5425233010103010",
                Items = new[]
                {
                    new ECommerce.Production.Sample.Models.OrderItem
                    {
                        ProductId = "prod-002",
                        ProductName = "Mouse",
                        Quantity = 2,
                        UnitPrice = 74.99m
                    }
                }.ToList()
            }
        };

        context.Orders.AddRange(orders);
        context.SaveChanges();
    }
}

// Validate SensitiveFlow wiring after the middleware pipeline is fully assembled.
// Throws on Error-severity diagnostics (FailOnError = true); Warnings go to the
// startup log so misconfigurations surface before the first request is served.
var validationReport = app.Services.ValidateSensitiveFlow();
foreach (var warning in validationReport.Diagnostics.Where(d => d.Severity == SensitiveFlowDiagnosticSeverity.Warning))
{
    app.Logger.LogWarning("[{Code}] {Message}", warning.Code, warning.Message);
}

app.Run();

/// <summary>
/// Program class for API startup configuration.
/// </summary>
public partial class Program { }
