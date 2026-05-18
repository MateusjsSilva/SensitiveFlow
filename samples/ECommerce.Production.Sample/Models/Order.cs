using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

namespace ECommerce.Production.Sample.Models;

/// <summary>
/// Order entity representing a customer order.
/// </summary>
public class Order
{
    /// <summary>Gets or sets the order identifier.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the associated customer identifier. The customer is the data
    /// subject — audit rows for sensitive order fields (e.g. PaymentMethod) correlate to
    /// the customer who placed the order, not to the order id itself.</summary>
    [DataSubjectId]
    public string CustomerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the associated customer.</summary>
    public Customer? Customer { get; set; }

    /// <summary>Gets or sets the order status.</summary>
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    /// <summary>Gets or sets the total order amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Gets or sets the payment method (sensitive financial data).</summary>
    [SensitiveData(Category = SensitiveDataCategory.Financial)]
    [Redaction(ApiResponse = OutputRedactionAction.Mask)]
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
