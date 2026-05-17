using ECommerce.Production.Sample.Models;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.EFCore;

namespace ECommerce.Production.Sample.Infrastructure;

/// <summary>
/// E-commerce database context with audit trail configuration.
/// </summary>
public class ECommerceDbContext : DbContext
{
    /// <summary>Gets or sets the customers table.</summary>
    public DbSet<Customer> Customers { get; set; } = null!;

    /// <summary>Gets or sets the orders table.</summary>
    public DbSet<Order> Orders { get; set; } = null!;

    /// <summary>Gets or sets the order items table.</summary>
    public DbSet<OrderItem> OrderItems { get; set; } = null!;

    /// <summary>Gets or sets the audit records table.</summary>
    public DbSet<AuditRecord> AuditRecords { get; set; } = null!;

    /// <summary>Initializes a new instance of the <see cref="ECommerceDbContext"/> class.</summary>
    public ECommerceDbContext(DbContextOptions<ECommerceDbContext> options) : base(options)
    {
    }

    /// <summary>Configures the schema and relationships.</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Customer
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FullName).HasMaxLength(200).IsRequired();
            entity.Property(c => c.Email).HasMaxLength(255).IsRequired();
            entity.Property(c => c.Phone).HasMaxLength(20);
            entity.Property(c => c.Address).HasMaxLength(500);
            entity.Property(c => c.CreditCard).HasMaxLength(100);
            entity.OwnsOne(c => c.Profile);

            // Indexes for audit queries
            entity.HasIndex(c => c.CreatedAt);
            entity.HasIndex(c => c.DeletedAt);
            entity.HasIndex(c => new { c.Id, c.CreatedAt });
        });

        // Configure Order
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.CustomerId).IsRequired();
            entity.Property(o => o.Amount).HasPrecision(18, 2);
            entity.Property(o => o.PaymentMethod).HasMaxLength(100);

            entity.HasOne(o => o.Customer)
                .WithMany(c => c.Orders)
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            // Indexes for audit queries
            entity.HasIndex(o => o.CustomerId);
            entity.HasIndex(o => o.Status);
            entity.HasIndex(o => o.CreatedAt);
            entity.HasIndex(o => new { o.CustomerId, o.CreatedAt });
        });

        // Configure OrderItem
        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(oi => oi.Id);
            entity.Property(oi => oi.ProductId).HasMaxLength(50).IsRequired();
            entity.Property(oi => oi.ProductName).HasMaxLength(255).IsRequired();
            entity.Property(oi => oi.UnitPrice).HasPrecision(18, 2);

            entity.HasOne(oi => oi.Order)
                .WithMany(o => o.Items)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // Index for audit queries
            entity.HasIndex(oi => oi.OrderId);
        });

        // Configure AuditRecord (from SensitiveFlow.Audit.EFCore)
        modelBuilder.Entity<AuditRecord>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.DataSubjectId).HasMaxLength(255).IsRequired();
            entity.Property(a => a.Entity).HasMaxLength(255).IsRequired();
            entity.Property(a => a.Operation).HasMaxLength(50).IsRequired();
            entity.Property(a => a.Field).HasMaxLength(255);
            entity.Property(a => a.ActorId).HasMaxLength(255);
            entity.Property(a => a.IpAddressToken).HasMaxLength(255);

            // Critical indexes for audit queries
            entity.HasIndex(a => a.DataSubjectId).IsUnique(false);
            entity.HasIndex(a => a.Timestamp).IsDescending();
            entity.HasIndex(a => new { a.DataSubjectId, a.Timestamp }).IsDescending(false, true);
            entity.HasIndex(a => new { a.Entity, a.Operation });
            entity.HasIndex(a => a.ActorId);
            entity.HasIndex(a => a.IpAddressToken);
        });
    }
}
