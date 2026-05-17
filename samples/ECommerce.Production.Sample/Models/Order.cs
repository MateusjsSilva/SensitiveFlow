using SensitiveFlow.Core;

namespace ECommerce.Production.Sample.Models;

/// <summary>
/// Order entity with audit trail and data subject linking.
/// </summary>
[DataSubjectId(nameof(CustomerId))]
public class Order
{
    /// <summary>Gets or sets the order identifier.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the associated customer identifier (links to data subject).</summary>
    public string CustomerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the associated customer.</summary>
    public Customer? Customer { get; set; }

    /// <summary>Gets or sets the order status.</summary>
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    /// <summary>Gets or sets the total order amount.</summary>
    [PersonalData(DataCategory.Financial)]
    [Redaction(OutputRedactionAction.Omit)]
    public decimal Amount { get; set; }

    /// <summary>Gets or sets the payment method (sensitive data).</summary>
    [SensitiveData(SensitiveDataCategory.Credential)]
    [Redaction(OutputRedactionAction.Mask, MaskingMethod.CreditCard)]
    public string? PaymentMethod { get; set; }

    /// <summary>Gets or sets the order items.</summary>
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    /// <summary>Gets or sets creation timestamp.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets last update timestamp.</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets logical deletion timestamp.</summary>
    public DateTime? DeletedAt { get; set; }
}

/// <summary>
/// Order item in an order.
/// </summary>
[DataSubjectId(nameof(Order.CustomerId))]
public class OrderItem
{
    /// <summary>Gets or sets the item identifier.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the order identifier.</summary>
    public string OrderId { get; set; } = string.Empty;

    /// <summary>Gets or sets the associated order.</summary>
    public Order? Order { get; set; }

    /// <summary>Gets or sets the product identifier.</summary>
    public string ProductId { get; set; } = string.Empty;

    /// <summary>Gets or sets the product name.</summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>Gets or sets the quantity ordered.</summary>
    public int Quantity { get; set; }

    /// <summary>Gets or sets the unit price.</summary>
    [PersonalData(DataCategory.Financial)]
    [Redaction(OutputRedactionAction.Omit)]
    public decimal UnitPrice { get; set; }
}

/// <summary>
/// Order status enumeration.
/// </summary>
public enum OrderStatus
{
    /// <summary>Order pending payment.</summary>
    Pending,

    /// <summary>Payment confirmed, processing order.</summary>
    Processing,

    /// <summary>Order shipped to customer.</summary>
    Shipped,

    /// <summary>Order delivered to customer.</summary>
    Delivered,

    /// <summary>Order cancelled.</summary>
    Cancelled,

    /// <summary>Order refunded.</summary>
    Refunded
}
