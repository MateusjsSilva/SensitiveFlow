using ECommerce.Production.Sample.Infrastructure;
using ECommerce.Production.Sample.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Metrics;
using SensitiveFlow.Anonymization;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.AspNetCore;
using SensitiveFlow.Core;
using SensitiveFlow.EFCore;
using SensitiveFlow.Json;
using SensitiveFlow.Logging;

var builder = WebApplication.CreateBuilder(args);

// ===== SensitiveFlow Configuration =====

// Core services
builder.Services.AddSensitiveFlowCore();
builder.Services.AddSensitiveFlowEFCore();

// Audit with EFCore persistence
builder.Services.AddEfCoreAuditStore<ECommerceDbContext>();

// Anonymization features for GDPR compliance
builder.Services.AddSensitiveFlowAnonymization();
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

// JSON redaction
builder.Services.AddSensitiveFlowJsonRedaction(options =>
{
    options.Enabled = true;
    options.DefaultContext = RedactionContext.CustomerView;
});

// Logging redaction
builder.Services.AddSensitiveFlowLogging(new SensitiveLoggingOptions
{
    Redaction = RedactionContext.SupportView,
    SensitivePropertyNames = new[] { "Password", "ApiKey", "Token", "CreditCard" }
});

// ===== Database =====

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=ECommerceDb;Trusted_Connection=true;";

builder.Services.AddDbContext<ECommerceDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelaySeconds: 5);
    })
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

// ===== Controllers & OpenAPI =====

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SensitiveFlow E-Commerce API (Production Sample)",
        Version = "1.0",
        Description = "Production-ready example demonstrating all SensitiveFlow features",
        Contact = new OpenApiContact
        {
            Name = "SensitiveFlow",
            Url = new Uri("https://github.com/sensitiveflow/sensitiveflow")
        }
    });
});

// ===== Health Checks =====

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ECommerceDbContext>("database");

// ===== OpenTelemetry Metrics =====

var meterProvider = new MeterProviderBuilder()
    .AddAspNetCoreInstrumentation()
    .AddPrometheusExporter()
    .Build();

// ===== Logging =====

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// ===== Build App =====

var app = builder.Build();

// ===== Middleware =====

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// SensitiveFlow middleware for audit context extraction
app.UseMiddleware<SensitiveFlowAuditMiddleware>();

app.UseRouting();
app.UseAuthorization();

// ===== Endpoints =====

app.MapControllers();
app.MapHealthChecks("/health");

// Prometheus metrics
app.UseOpenTelemetryPrometheusScrapingEndpoint();

// ===== Database Migration & Seeding =====

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

    // Run migrations
    if (context.Database.GetPendingMigrations().Any())
    {
        context.Database.Migrate();
    }

    // Seed sample data
    if (!context.Customers.Any())
    {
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

app.Run();

/// <summary>
/// Program class for API startup configuration.
/// </summary>
public partial class Program { }
