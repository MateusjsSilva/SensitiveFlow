using ECommerce.Production.Sample.Infrastructure;
using ECommerce.Production.Sample.Models;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Production.Sample.Services;

/// <summary>
/// Service for order management and fulfillment.
/// </summary>
public class OrderService
{
    private readonly ECommerceDbContext _context;
    private readonly ILogger<OrderService> _logger;

    /// <summary>Initializes a new instance of the <see cref="OrderService"/> class.</summary>
    public OrderService(ECommerceDbContext context, ILogger<OrderService> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Create a new order for a customer.
    /// </summary>
    public async Task<Order> CreateOrderAsync(string customerId, CreateOrderRequest request)
    {
        var customer = await _context.Customers.FindAsync(customerId);
        if (customer == null)
            throw new InvalidOperationException($"Customer {customerId} not found");

        var order = new Order
        {
            Id = Guid.NewGuid().ToString(),
            CustomerId = customerId,
            Status = OrderStatus.Pending,
            Amount = request.Items.Sum(i => i.Quantity * i.UnitPrice),
            PaymentMethod = request.PaymentMethod,
            Items = request.Items.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList()
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Order {OrderId} created for customer {CustomerId}", order.Id, customerId);

        return order;
    }

    /// <summary>
    /// Update order status.
    /// </summary>
    public async Task UpdateOrderStatusAsync(string orderId, OrderStatus status)
    {
        var order = await _context.Orders.FindAsync(orderId);
        if (order == null)
            throw new InvalidOperationException($"Order {orderId} not found");

        order.Status = status;
        order.UpdatedAt = DateTime.UtcNow;

        _context.Orders.Update(order);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Order {OrderId} status updated to {Status}", orderId, status);
    }
}

/// <summary>
/// Request model for creating an order.
/// </summary>
public class CreateOrderRequest
{
    /// <summary>Gets or sets the payment method.</summary>
    public string PaymentMethod { get; set; } = string.Empty;

    /// <summary>Gets or sets the order items.</summary>
    public List<OrderItemRequest> Items { get; set; } = new();
}

/// <summary>
/// Order item request model.
/// </summary>
public class OrderItemRequest
{
    /// <summary>Gets or sets the product ID.</summary>
    public string ProductId { get; set; } = string.Empty;

    /// <summary>Gets or sets the product name.</summary>
    public string ProductName { get; set; } = string.Empty;

    /// <summary>Gets or sets the quantity.</summary>
    public int Quantity { get; set; }

    /// <summary>Gets or sets the unit price.</summary>
    public decimal UnitPrice { get; set; }
}
